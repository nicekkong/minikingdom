using System;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.Tests
{
    public class PrefabTests
    {
        static readonly string[] Names = { "Enemy_Minion", "Enemy_Rogue", "Arrow", "Boulder", "FirePatch", "BoneBurst" };

        // 그림이 있는 타워만. 마법, 서리, 금광은 그림이 생기면 더한다.
        static IEnumerable<(TowerKind kind, Tier tier)> Towers() =>
            from kind in new[] { TowerKind.Archer, TowerKind.Catapult } from Tier tier in Enum.GetValues(typeof(Tier)) select (kind, tier);

        static GameObject Load(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab");
            Assert.That(prefab != null, Is.True, name + " 프리팹이 없다");
            return prefab;
        }

        static GameObject Load((TowerKind kind, Tier tier) tower) => Load($"Towers/{tower.kind}_{tower.tier}");

        [Test]
        public void Every_tower_tier_has_a_prefab()
        {
            var bodies = new HashSet<Mesh>();
            foreach (var tower in Towers())
            {
                var view = Load(tower).GetComponent<TowerView>();
                Assert.That((view.Kind, view.Tier), Is.EqualTo(tower));
                Mesh body = view.transform.Find("Body").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(bodies.Add(body), Is.True, $"{tower}: 다른 타워와 몸체가 같다");
            }
            Assert.That(bodies.Count, Is.EqualTo(12));
        }

        [Test]
        public void Tower_base_fits_placement_radius()
        {
            foreach (var tower in Towers())
            {
                MeshFilter body = Load(tower).transform.Find("Body").GetComponent<MeshFilter>();
                Vector3[] low = body.sharedMesh.vertices.Where(v => v.y < 0.5f).ToArray();
                float width = low.Max(v => v.x) - low.Min(v => v.x), depth = low.Max(v => v.z) - low.Min(v => v.z);
                Assert.That(Mathf.Max(width, depth), Is.InRange(1f, 2f * TowerCatalog.Radius + 0.1f), tower.ToString());
                Assert.That(low.Min(v => v.y), Is.EqualTo(0f).Within(0.02f), $"{tower}: 땅에 닿아야 한다");
            }
        }

        [Test]
        public void Towers_stay_low_enough_to_see_the_road_behind()
        {
            foreach (var tower in Towers())
            {
                float top = Load(tower).GetComponentsInChildren<MeshFilter>()
                    .SelectMany(f => f.sharedMesh.vertices.Select(f.transform.TransformPoint)).Max(v => v.y);
                bool sniper = tower.kind == TowerKind.Archer && (tower.tier == Tier.BranchB || tower.tier == Tier.FinalB);
                Assert.That(top, Is.LessThan(sniper ? 2.5f : 2.05f), tower.ToString());
            }
        }

        [Test]
        public void No_missing_material_on_any_prefab()
        {
            foreach (GameObject prefab in Names.Select(Load).Concat(Towers().Select(Load)))
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                Assert.That(renderer.sharedMaterials, Is.Not.Empty, renderer.name);
                foreach (Material material in renderer.sharedMaterials)
                {
                    Assert.That(material != null, Is.True, $"{prefab.name}/{renderer.name}");
                    Assert.That(material.shader.name, Does.StartWith("Universal Render Pipeline/"), $"{prefab.name}/{renderer.name}");
                }
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh != null && mesh.vertexCount > 0, Is.True, $"{prefab.name}/{renderer.name}");
                Assert.That(mesh.subMeshCount, Is.EqualTo(renderer.sharedMaterials.Length), $"{prefab.name}/{renderer.name}");
            }
        }

        [TestCase("Enemy_Minion")]
        [TestCase("Enemy_Rogue")]
        public void Enemy_is_one_light_skinned_mesh(string name)
        {
            GameObject prefab = Load(name);
            var skin = prefab.GetComponentsInChildren<Renderer>().Single() as SkinnedMeshRenderer;
            Assert.That(skin != null, Is.True);
            Assert.That(skin.bones.All(b => b != null), Is.True);
            Assert.That(skin.sharedMesh.vertexCount, Is.LessThan(3000));
            Assert.That(prefab.GetComponentInChildren<Animator>().cullingMode, Is.Not.EqualTo(AnimatorCullingMode.AlwaysAnimate));
        }

        [TestCase("Enemy_Minion")]
        [TestCase("Enemy_Rogue")]
        public void Enemy_clips_move_the_trimmed_skeleton(string name)
        {
            GameObject enemy = Object.Instantiate(Load(name));
            try
            {
                var animator = enemy.GetComponentInChildren<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Transform foot = enemy.GetComponentsInChildren<Transform>().First(t => t.name == "toes.l");
                Transform head = enemy.GetComponentsInChildren<Transform>().First(t => t.name == "head");
                animator.Play("Move", 0, 0f);
                animator.Update(0f);
                Vector3 before = foot.position;
                float standing = head.position.y;
                animator.Play("Move", 0, 0.4f);
                animator.Update(0f);
                Assert.That(Vector3.Distance(before, foot.position), Is.GreaterThan(0.1f));
                animator.Play("Death", 0, 0.95f);
                animator.Update(0f);
                Assert.That(head.position.y, Is.LessThan(standing * 0.6f), "쓰러져야 한다");
            }
            finally
            {
                Object.DestroyImmediate(enemy);
            }
        }
    }
}
