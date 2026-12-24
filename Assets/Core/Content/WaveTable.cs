using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>지도의 웨이브 표를 웨이브 목록으로 바꾼다.</summary>
    internal static class WaveTable
    {
        const float RogueDelay = 6f;
        const float ShieldDelay = 3f;
        const float MageDelay = 9f;
        const float KingDelay = 8f;

        /// <summary>
        /// 한 줄이 한 웨이브다. 종류마다 span초에 걸쳐 고르게 나오고, 병사가 아닌 적은 조금 늦게 나오기 시작한다.
        /// 마지막 줄에는 해골 왕 한 마리를 더한다.
        /// </summary>
        public static WaveDef[] Build((float span, int minions, int rogues, int shields, int mages)[] rows)
        {
            var waves = new WaveDef[rows.Length];
            var groups = new List<SpawnGroup>();
            for (int i = 0; i < rows.Length; i++)
            {
                (float span, int minions, int rogues, int shields, int mages) = rows[i];
                groups.Clear();
                Add(groups, EnemyKind.Minion, minions, span, 0f);
                Add(groups, EnemyKind.Rogue, rogues, span, minions > 0 ? RogueDelay : 0f);
                Add(groups, EnemyKind.Shield, shields, span, ShieldDelay);
                Add(groups, EnemyKind.Mage, mages, span, MageDelay);
                if (i == rows.Length - 1) groups.Add(new SpawnGroup(EnemyKind.King, 1, 0f, KingDelay));
                waves[i] = new WaveDef(groups.ToArray());
            }
            return waves;
        }

        static void Add(List<SpawnGroup> groups, EnemyKind kind, int count, float span, float delay)
        {
            if (count > 0) groups.Add(new SpawnGroup(kind, count, span / count, delay));
        }
    }
}
