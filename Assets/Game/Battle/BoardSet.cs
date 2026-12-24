using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 한 장면에 구워 둔 지도마다의 판. 한 번에 하나만 켜고, 카메라도 그 판의 틀에 맞춘다.
    /// 전투 지도가 바뀌면 다음 프레임에 저절로 따라가지만, 화면을 바꾸는 쪽은 Show를 바로 불러 한 프레임도 어긋나지 않게 한다.
    /// </summary>
    public class BoardSet : MonoBehaviour
    {
        [Serializable]
        internal class Board
        {
            public string MapId;
            public GameObject Root;
            [Tooltip("항상 보여야 하는 점(월드 좌표). BattleCamera에 넘긴다")]
            public Vector3[] Frame = new Vector3[0];
        }

        [SerializeField] BattleRunner _runner;
        [SerializeField] BattleCamera _camera;
        [SerializeField] Board[] _boards = new Board[0];

        /// <summary>지금 켜 둔 판의 지도. 켜 둔 판이 없으면 null.</summary>
        public string Shown
        {
            get
            {
                foreach (Board board in _boards)
                    if (board.Root.activeSelf) return board.MapId;
                return null;
            }
        }

        /// <summary>그 지도의 판만 켜고 카메라 틀을 바꾼다. 모르는 지도면 예외.</summary>
        public void Show(string mapId)
        {
            Board shown = Find(mapId);
            foreach (Board board in _boards)
                if (board.Root.activeSelf != (board == shown)) board.Root.SetActive(board == shown);
            _camera.SetFrame(shown.Frame);
        }

        public GameObject Root(string mapId) => Find(mapId).Root;

        public IReadOnlyList<Vector3> Frame(string mapId) => Find(mapId).Frame;

        void LateUpdate()
        {
            string battleMap = _runner.Map.Id;
            if (battleMap != Shown) Show(battleMap);
        }

        Board Find(string mapId)
        {
            foreach (Board board in _boards)
                if (board.MapId == mapId) return board;
            throw new ArgumentException($"[MK] {mapId} 지도의 판이 없다.");
        }

        // ---- 장면을 만들 때 ----

        internal void Set(BattleRunner runner, BattleCamera camera, Board[] boards)
        {
            _runner = runner;
            _camera = camera;
            _boards = boards;
        }
    }
}
