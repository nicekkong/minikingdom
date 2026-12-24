using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

using UnityEngine.Rendering.Universal;

namespace MiniKingdom.Game.Tests
{
    /// <summary>가져오기 도구와 설정 도구가 파일에 남긴 값.</summary>
    public class ArtSettingsTests
    {
        [TestCase("Skeleton_Minion", "Walking_D_Skeletons", true)]
        [TestCase("Skeleton_Rogue", "Running_A", true)]
        [TestCase("Skeleton_Minion", "Death_C_Skeletons", false)]
        public void Only_moving_clips_loop(string model, string clip, bool loops)
        {
            AnimationClip found = AssetDatabase.LoadAllAssetsAtPath($"Assets/Art/KayKit/Skeletons/{model}.fbx")
                .OfType<AnimationClip>().First(c => c.name == clip);
            Assert.That(found.isLooping, Is.EqualTo(loops));
        }

        [TestCase("URP_High", true)]
        [TestCase("URP_Low", false)]
        public void Soft_shadows_are_only_for_high_quality(string name, bool soft) =>
            Assert.That(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"Assets/Settings/{name}.asset").supportsSoftShadows, Is.EqualTo(soft));

        // URP는 재질을 검사할 때 빛 설정이 꺼져 있으면 _EMISSION을 지운다. 둘이 함께 있어야 번쩍임이 남는다.
        [TestCase("EnemyFlash")]
        [TestCase("SkeletonGlow")]
        [TestCase("CrystalGlow")]
        [TestCase("ArcaneGlow")]
        public void Glowing_materials_stay_glowing(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Materials/{name}.mat");
            Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True);
            Assert.That(material.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive, Is.Not.EqualTo(MaterialGlobalIlluminationFlags.None));
        }

        // OFL은 글꼴이 든 앱마다 라이선스 글을 함께 넣으라고 한다.
        [Test]
        public void App_carries_the_font_licence_and_the_credits()
        {
            string shipped = File.ReadAllText("Assets/StreamingAssets/licenses.txt");
            Assert.That(shipped, Does.Contain(File.ReadAllText("Assets/Fonts/OFL.txt").Trim()));
            foreach (string author in new[] { "Kay Lousberg", "Kenney", "RandomMind", "rubberduck", "artisticdude", "congusbongus", "blukotek", "Trex0n", "PagDev" })
                Assert.That(shipped, Does.Contain(author));
        }

        // 받은 묶음이 늘면 앱 안의 라이선스 파일에도 묶음 이름이 함께 늘어야 한다.
        [Test]
        public void App_credits_every_external_pack_listed_in_assets_md()
        {
            string shipped = File.ReadAllText("Assets/StreamingAssets/licenses.txt");
            string[] rows = File.ReadAllText("docs/ASSETS.md").Split("## 외부 에셋")[1].Split("###")[0].Split('\n')
                .Where(line => line.StartsWith("| ") && !line.StartsWith("| 이름")).ToArray();
            Assert.That(rows.Length, Is.GreaterThan(10));
            foreach (string row in rows)
            {
                string pack = row.Split('|')[1].Trim();
                Assert.That(shipped, Does.Contain(pack), pack);
            }
        }
    }
}
