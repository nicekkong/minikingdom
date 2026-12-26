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
        static readonly string[] Names = { "Arrow", "Boulder", "FirePatch", "BoneBurst" };

        static IEnumerable<EnemyKind> EnemyKinds => Enum.GetValues(typeof(EnemyKind)).Cast<EnemyKind>();

        static IEnumerable<string> Enemies => EnemyKinds.Select(kind => "Enemy_" + kind);

        static IEnumerable<(TowerKind kind, Tier tier)> Towers() =>
            from kind in TowerCatalog.Kinds from Tier tier in Enum.GetValues(typeof(Tier)) select (kind, tier);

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
            Assert.That(bodies.Count, Is.EqualTo(TowerCatalog.Kinds.Count * 6));
        }

        // 같은 받침을 쓰더라도 단계마다 모습이 달라야 한다. 꼭짓점 수까지 같으면 거의 같은 모습이다.
        [Test]
        public void Each_tier_of_a_tower_looks_different()
        {
            foreach (TowerKind kind in TowerCatalog.Kinds)
            {
                var shapes = new HashSet<int>();
                foreach (Tier tier in Enum.GetValues(typeof(Tier)))
                    shapes.Add(Load((kind, tier)).GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount));
                Assert.That(shapes.Count, Is.EqualTo(6), kind.ToString());
            }
        }

        [Test]
        public void Every_enemy_kind_has_a_prefab()
        {
            foreach (EnemyKind kind in EnemyKinds)
                Assert.That(Load("Enemy_" + kind).GetComponent<EnemyView>().Kind, Is.EqualTo(kind));
        }

        // 왕은 해골 전사를 1.7배로 키운 모습이고, 체력 막대도 크다.
        [Test]
        public void King_is_a_big_warrior_with_a_big_health_bar()
        {
            EnemyView king = Load("Enemy_King").GetComponent<EnemyView>(), shield = Load("Enemy_Shield").GetComponent<EnemyView>();
            Assert.That(king.Height / shield.Height, Is.EqualTo(1.7f).Within(0.01f));
            foreach (EnemyKind kind in EnemyKinds.Where(k => k != EnemyKind.King))
                Assert.That(king.BarScale, Is.GreaterThan(Load("Enemy_" + kind).GetComponent<EnemyView>().BarScale * 1.5f), kind.ToString());
        }

        // 세 영웅은 휴대폰 1배 화면에서도 구별되어야 한다. 경계 상자(실루엣)와 주색이 서로 다르다.
        [Test]
        public void Hero_prefabs_exist_and_differ()
        {
            var heroes = HeroCatalog.Kinds.Select(kind => (kind, view: Load("Hero_" + kind).GetComponent<HeroView>())).ToArray();
            foreach ((HeroKind kind, HeroView view) in heroes)
            {
                Assert.That(view != null && view.Kind == kind, Is.True, kind.ToString());
                Transform grave = view.transform.Find("Grave");
                Assert.That(grave != null && !grave.gameObject.activeSelf, Is.True, kind + ": 묘비는 꺼 둔다");
                Assert.That(view.transform.Find("Halo"), Is.Not.Null, kind + ": 발밑 빛");
                Assert.That(view.Height, Is.InRange(1.0f, 1.3f), kind + ": 해골 병사(0.78)보다 크고 해골 왕(1.43)보다 작다");
                var controller = (UnityEditor.Animations.AnimatorController)view.GetComponentInChildren<Animator>().runtimeAnimatorController;
                string[] states = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
                Assert.That(states, Is.EquivalentTo(new[] { "Idle", "Move", "Attack", "Special", "Death", "Rise" }), kind.ToString());
                Assert.That(controller.layers[0].stateMachine.states.All(s => s.state.motion != null), Is.True, kind.ToString());
            }
            for (int i = 0; i < heroes.Length; i++)
            for (int j = i + 1; j < heroes.Length; j++)
            {
                string pair = $"{heroes[i].kind}, {heroes[j].kind}";
                Vector3 a = Silhouette(heroes[i].view), b = Silhouette(heroes[j].view);
                Assert.That(Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z)), Is.GreaterThan(0.04f), pair + ": 실루엣");
                Color.RGBToHSV(heroes[i].view.MainColor, out float hueA, out _, out _);
                Color.RGBToHSV(heroes[j].view.MainColor, out float hueB, out _, out _);
                float hue = Mathf.Abs(hueA - hueB);
                Assert.That(Mathf.Min(hue, 1f - hue), Is.GreaterThan(0.08f), pair + ": 주색");
            }
        }

        // 월드 크기의 경계 상자. 무기와 방패가 달라 모양이 달라진다.
        static Vector3 Silhouette(HeroView view)
        {
            var skin = view.GetComponentInChildren<SkinnedMeshRenderer>(true);
            return Vector3.Scale(skin.sharedMesh.bounds.size, skin.transform.lossyScale);
        }

        // 영웅 모델은 쓰는 동작 여섯 개만 가져와 APK가 커지지 않는다.
        [Test]
        public void Hero_models_import_only_the_clips_they_use()
        {
            foreach (string model in new[] { "Knight", "Barbarian", "Mage" })
            {
                AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath($"Assets/Art/KayKit/Adventurers/{model}.fbx").OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__")).ToArray();
                Assert.That(clips.Length, Is.EqualTo(6), model + ": " + string.Join(", ", clips.Select(c => c.name)));
            }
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
            foreach (GameObject prefab in Names.Concat(Enemies).Select(Load).Concat(Towers().Select(Load)))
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

        [Test]
        public void Enemy_is_one_light_skinned_mesh([Values] EnemyKind kind)
        {
            GameObject prefab = Load("Enemy_" + kind);
            var skin = prefab.GetComponentsInChildren<Renderer>().Single() as SkinnedMeshRenderer;
            Assert.That(skin != null, Is.True);
            Assert.That(skin.bones.All(b => b != null), Is.True);
            Assert.That(skin.sharedMesh.vertexCount, Is.LessThan(3000));
            Assert.That(prefab.GetComponentInChildren<Animator>().cullingMode, Is.Not.EqualTo(AnimatorCullingMode.AlwaysAnimate));
        }

        [Test]
        public void Enemy_clips_move_the_trimmed_skeleton([Values] EnemyKind kind)
        {
            GameObject enemy = Object.Instantiate(Load("Enemy_" + kind));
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
