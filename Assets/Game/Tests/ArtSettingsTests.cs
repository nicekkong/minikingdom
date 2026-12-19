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
    }
}
