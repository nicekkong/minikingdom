using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    public class SoundBankTests
    {
        const string AudioDir = "Assets/Audio";

        static SoundBank Bank => AssetDatabase.LoadAssetAtPath<SoundBank>(AudioDir + "/SoundBank.asset");

        static IEnumerable<Sfx> All => Enum.GetValues(typeof(Sfx)).Cast<Sfx>();

        static string[] Files => Directory.GetFiles(AudioDir, "*", SearchOption.AllDirectories)
            .Where(f => new[] { ".wav", ".flac", ".ogg", ".mp3", ".aif", ".aiff" }.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => f.Replace('\\', '/')).ToArray();

        [Test]
        public void Every_sfx_has_a_clip()
        {
            foreach (Sfx sfx in All)
            {
                Assert.That(Bank.Clips(sfx), Is.Not.Empty, sfx.ToString());
                Assert.That(Bank.Clips(sfx).All(c => c != null && c.length > 0.05f), Is.True, sfx.ToString());
                Assert.That(Bank.Volume(sfx), Is.InRange(0.05f, 1f), sfx.ToString());
                Assert.That(Bank._entries[(int)sfx].Sfx, Is.EqualTo(sfx), "순서가 enum과 같아야 한다");
            }
            Assert.That(Bank.MenuMusic != null && Bank.BattleMusic != null && Bank.FireLoop != null, Is.True);
        }

        [TestCase(Sfx.ArrowFire)]
        [TestCase(Sfx.ArrowHit)]
        [TestCase(Sfx.BoulderHit)]
        [TestCase(Sfx.EnemyDie)]
        [TestCase(Sfx.MagicFire)]
        [TestCase(Sfx.MagicHit)]
        public void Frequent_sfx_have_three_variants(Sfx sfx) =>
            Assert.That(Bank.Clips(sfx).Distinct().Count(), Is.GreaterThanOrEqualTo(3));

        // 새 효과음은 enum 맨 뒤에 붙는다. 저장된 값이나 장면이 가리키는 번호가 바뀌지 않는다.
        [Test]
        public void New_sfx_come_after_the_old_ones()
        {
            Assert.That((int)Sfx.Denied, Is.EqualTo(15));
            Assert.That(All.Skip(16), Is.EqualTo(new[] { Sfx.MagicFire, Sfx.MagicHit, Sfx.ChainZap, Sfx.BeamLoop, Sfx.FrostPulse, Sfx.Freeze, Sfx.MineCoins, Sfx.Revive, Sfx.KingRoar, Sfx.KingSummon,
                Sfx.HeroTaunt, Sfx.HeroWhirl, Sfx.MeteorCall, Sfx.MeteorImpact, Sfx.SwordClash }));
        }

        [Test]
        public void Same_clip_never_repeats_back_to_back()
        {
            AudioClip last = null;
            for (int i = 0; i < 20; i++)
            {
                AudioClip next = Bank.Next(Sfx.ArrowFire);
                Assert.That(next, Is.Not.SameAs(last));
                last = next;
            }
        }

        [Test]
        public void Every_audio_file_is_listed_in_assets_md()
        {
            string listed = File.ReadAllText("docs/ASSETS.md");
            Assert.That(Files, Is.Not.Empty);
            foreach (string file in Files) Assert.That(listed, Does.Contain("`" + Path.GetFileName(file) + "`"), file);
        }

        [Test]
        public void Every_audio_file_is_used_and_small()
        {
            string[] used = All.SelectMany(s => Bank.Clips(s)).Concat(new[] { Bank.MenuMusic, Bank.BattleMusic, Bank.FireLoop }).Select(AssetDatabase.GetAssetPath).ToArray();
            Assert.That(Files, Is.EquivalentTo(used.Distinct()));
            Assert.That(Files.Sum(f => new FileInfo(f).Length), Is.LessThan(15_000_000));
        }

        [Test]
        public void Effects_are_mono_and_music_streams()
        {
            foreach (AudioClip clip in All.Where(s => s != Sfx.Win && s != Sfx.Lose).SelectMany(s => Bank.Clips(s)).Append(Bank.FireLoop))
            {
                Assert.That(clip.channels, Is.EqualTo(1), clip.name);
                Assert.That(clip.loadType, Is.Not.EqualTo(AudioClipLoadType.Streaming), clip.name);
            }
            foreach (AudioClip music in new[] { Bank.MenuMusic, Bank.BattleMusic }) Assert.That(music.loadType, Is.EqualTo(AudioClipLoadType.Streaming), music.name);
        }

        [Test]
        public void Only_frequent_shots_change_pitch()
        {
            foreach (Sfx sfx in All)
            {
                float spread = sfx == Sfx.ArrowFire || sfx == Sfx.ArrowHit ? 0.08f
                    : sfx == Sfx.CatapultFire || sfx == Sfx.FireBurn || sfx == Sfx.MagicFire || sfx == Sfx.MagicHit || sfx == Sfx.SwordClash ? 0.05f : 0f;
                Assert.That(Bank.PitchSpread(sfx), Is.EqualTo(spread).Within(1e-5f), sfx.ToString());
            }
        }
    }
}
