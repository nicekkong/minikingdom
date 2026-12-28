using System;
using UnityEngine;

namespace MiniKingdom.Game
{
    public enum Sfx
    {
        Place, Upgrade, Sell, ArrowFire, ArrowHit, CatapultFire, BoulderHit, FireBurn, EnemyDie, Leak,
        WaveStart, WaveClear, Win, Lose, Button, Denied,
        MagicFire, MagicHit, ChainZap, BeamLoop, FrostPulse, Freeze, MineCoins, Revive, KingRoar, KingSummon,
        HeroTaunt, HeroWhirl, MeteorCall, MeteorImpact, SwordClash
    }

    /// <summary>효과음마다 쓰는 소리와 크기. FxBuilder.Build가 Assets/Audio에서 만든다.</summary>
    public class SoundBank : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public Sfx Sfx;
            public AudioClip[] Clips = new AudioClip[0];
            [Range(0f, 1f)] public float Volume = 1f;
            [Tooltip("낼 때마다 높낮이를 이 비율까지 위아래로 바꾼다")]
            [Range(0f, 0.2f)] public float PitchSpread;
        }

        [Tooltip("Sfx 순서")]
        [SerializeField] internal Entry[] _entries = new Entry[0];
        [SerializeField] internal AudioClip _menuMusic;
        [SerializeField] internal AudioClip _battleMusic;
        [SerializeField] internal AudioClip _fireLoop;
        [Range(0f, 1f)] [SerializeField] internal float _menuVolume = 1f, _battleVolume = 1f, _fireVolume = 1f;

        [NonSerialized] int[] _last;

        public AudioClip MenuMusic => _menuMusic;
        public AudioClip BattleMusic => _battleMusic;
        public AudioClip FireLoop => _fireLoop;
        public float MenuVolume => _menuVolume;
        public float BattleVolume => _battleVolume;
        public float FireVolume => _fireVolume;

        public AudioClip[] Clips(Sfx sfx) => _entries[(int)sfx].Clips;

        public float Volume(Sfx sfx) => _entries[(int)sfx].Volume;

        public float PitchSpread(Sfx sfx) => _entries[(int)sfx].PitchSpread;

        /// <summary>이번에 낼 소리를 고른다. 둘 이상이면 바로 앞에 낸 것은 피한다.</summary>
        public AudioClip Next(Sfx sfx)
        {
            AudioClip[] clips = Clips(sfx);
            if (clips.Length == 1) return clips[0];
            if (_last == null) _last = new int[_entries.Length];
            // 앞에 낸 것에서 1~(개수-1)칸 옮기면 같은 것이 나올 수 없다.
            int pick = (_last[(int)sfx] + UnityEngine.Random.Range(1, clips.Length)) % clips.Length;
            _last[(int)sfx] = pick;
            return clips[pick];
        }
    }
}
