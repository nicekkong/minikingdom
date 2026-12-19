using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MiniKingdom.Game.Tests
{
    /// <summary>개발자가 저장해 둔 값을 건드리지 않도록 시험용 이름으로 저장한다.</summary>
    public class GameSettingsTests
    {
        int _level;

        [SetUp]
        public void SetUp()
        {
            _level = QualitySettings.GetQualityLevel();
            GameSettings.UseKeys("test.settings.");
            GameSettings.DeleteAll();
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.DeleteAll();
            GameSettings.UseKeys(GameSettings.DefaultKeys);
            QualitySettings.SetQualityLevel(_level, true);
        }

        [Test]
        public void First_launch_has_sensible_values()
        {
            Assert.That(GameSettings.Music, Is.EqualTo(0.7f));
            Assert.That(GameSettings.Sfx, Is.EqualTo(1f));
            Assert.That(GameSettings.Haptics, Is.True);
            Assert.That(GameSettings.HighQuality, Is.EqualTo(GameSettings.HighQualityByDefault(SystemInfo.systemMemorySize)));
        }

        // 6GB 폰은 시스템 몫을 뺀 5.5GB쯤으로 알려 준다.
        [TestCase(3700, false)]
        [TestCase(5600, true)]
        [TestCase(7500, true)]
        public void Quality_default_follows_memory(int megabytes, bool high) =>
            Assert.That(GameSettings.HighQualityByDefault(megabytes), Is.EqualTo(high));

        [Test]
        public void Settings_survive_reload()
        {
            bool high = !GameSettings.HighQuality;
            GameSettings.Music = 0.25f;
            GameSettings.Sfx = 0f;
            GameSettings.Haptics = false;
            GameSettings.HighQuality = high;
            GameSettings.Reload();
            Assert.That(GameSettings.Music, Is.EqualTo(0.25f));
            Assert.That(GameSettings.Sfx, Is.Zero);
            Assert.That(GameSettings.Haptics, Is.False);
            Assert.That(GameSettings.HighQuality, Is.EqualTo(high));
        }

        [Test]
        public void Volume_stays_between_zero_and_one()
        {
            GameSettings.Music = 3f;
            GameSettings.Sfx = -1f;
            Assert.That(GameSettings.Music, Is.EqualTo(1f));
            Assert.That(GameSettings.Sfx, Is.Zero);
        }

        [Test]
        public void Changed_is_raised_only_for_real_changes()
        {
            int heard = 0;
            void Hear() => heard++;
            GameSettings.Changed += Hear;
            GameSettings.Music = 0.7f;
            GameSettings.Haptics = true;
            Assert.That(heard, Is.Zero);
            GameSettings.Music = 0.4f;
            GameSettings.Haptics = false;
            GameSettings.Changed -= Hear;
            Assert.That(heard, Is.EqualTo(2));
        }

        // ---- 화질 ----

        [Test]
        public void Quality_switch_changes_the_pipeline_and_bloom_at_once()
        {
            var go = new GameObject("quality", typeof(GraphicsQuality));
            var noBloom = go.AddComponent<UnityEngine.Rendering.Volume>();
            var quality = go.GetComponent<GraphicsQuality>();
            quality.Init(noBloom);
            GameSettings.HighQuality = false;
            quality.Apply();
            Assert.That(QualitySettings.renderPipeline.name, Is.EqualTo("URP_Low"));
            Assert.That(noBloom.enabled, Is.True);
            GameSettings.HighQuality = true;
            quality.Apply();
            Assert.That(QualitySettings.renderPipeline.name, Is.EqualTo("URP_High"));
            Assert.That(noBloom.enabled, Is.False);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Low_quality_is_lighter()
        {
            var low = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/URP_Low.asset");
            Assert.That(low.mainLightShadowmapResolution, Is.EqualTo(1024));
            Assert.That(low.renderScale, Is.EqualTo(0.8f).Within(0.001f));
            Assert.That(low.shadowDistance, Is.EqualTo(32f), "카메라가 20쯤 떨어져 있다");
            Assert.That(low.supportsSoftShadows, Is.False);
            QualitySettings.SetQualityLevel(GraphicsQuality.LowLevel, false);
            Assert.That(QualitySettings.globalTextureMipmapLimit, Is.Zero, "글과 아이콘이 흐려지면 안 된다");
            Assert.That(QualitySettings.skinWeights, Is.Not.EqualTo(SkinWeights.OneBone), "뼈 하나만 쓰면 관절이 찢어져 보인다");
        }

        [Test]
        public void Low_quality_throws_half_the_bones()
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BoneBurst.prefab"));
            var burst = go.GetComponent<BoneBurst>();
            int Shown()
            {
                int shown = 0;
                foreach (Transform piece in go.transform) if (piece.gameObject.activeSelf) shown++;
                return shown;
            }
            GameSettings.HighQuality = true;
            burst.Show(Vector3.zero, Quaternion.identity, Core.EnemyKind.Minion, 1);
            int full = Shown();
            GameSettings.HighQuality = false;
            burst.Show(Vector3.zero, Quaternion.identity, Core.EnemyKind.Minion, 1);
            Assert.That(Shown(), Is.EqualTo(full / 2));
            GameSettings.HighQuality = true;
            burst.Show(Vector3.zero, Quaternion.identity, Core.EnemyKind.Rogue, 1);
            Assert.That(Shown(), Is.EqualTo(full + 1), "다시 높이면 모두 돌아온다");
            Object.DestroyImmediate(go);
        }
    }
}
