using System;
using System.Collections.Generic;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>전투 계산을 실제 시간에 맞춰 진행하고, 일어난 일을 순서대로 알린다.</summary>
    [DefaultExecutionOrder(-10)]
    public class BattleRunner : MonoBehaviour
    {
        readonly List<BattleEvent> _events = new List<BattleEvent>(64);
        BattleConfig _config;
        Battle _battle;
        BattleClock _clock;
        int _speed = 1;

        /// <summary>지금 전투. 아직 없으면 새로 시작한다.</summary>
        public Battle Battle
        {
            get
            {
                if (_battle == null) Restart();
                return _battle;
            }
        }

        public MapDef Map
        {
            get
            {
                if (_battle == null) Restart();
                return _config.Map;
            }
        }

        public int WaveCount
        {
            get
            {
                if (_battle == null) Restart();
                return _config.Waves.Count;
            }
        }

        /// <summary>이번 전투를 시작할 때의 목숨.</summary>
        public int StartLives
        {
            get
            {
                if (_battle == null) Restart();
                return _config.StartLives;
            }
        }

        /// <summary>이번 전투에서 쓰러뜨린 적의 수.</summary>
        public int Kills { get; private set; }

        /// <summary>배속. 1 또는 2.</summary>
        public int Speed
        {
            get => _speed;
            set => _speed = Mathf.Clamp(value, 1, 2);
        }

        /// <summary>멈춰 있는 동안에는 전투도 화면 동작도 나아가지 않는다.</summary>
        public bool Paused { get; set; }

        public bool Finished => Battle.State == BattleState.Won || Battle.State == BattleState.Lost;

        /// <summary>화면 동작이 실제 시간보다 빠른 배율. 멈추면 0.</summary>
        public float TimeScale => Paused ? 0f : _speed;

        public event Action<BattleEvent> OnBattleEvent;

        void Awake()
        {
            if (_battle == null) Restart();
        }

        void Update() => Step(Time.deltaTime);

        /// <summary>같은 설정(같은 지도)으로 처음부터 다시 시작한다. 아직 설정이 없으면 첫 지도다. 첫 웨이브는 StartNextWave를 불러야 나온다.</summary>
        public void Restart() => Begin(_config ?? MapCatalog.All[0].Create());

        public void Begin(BattleConfig config) => Use(config, new Battle(config), 0);

        /// <summary>저장한 웨이브 사이에서 이어 한다. 이어 할 수 없는 저장이면 false이고 지금 전투는 그대로다.</summary>
        public bool Resume(BattleConfig config, BattleSave save)
        {
            Battle resumed = Battle.Resume(config, save);
            if (resumed == null) return false;
            Use(config, resumed, save.Kills);
            return true;
        }

        void Use(BattleConfig config, Battle battle, int kills)
        {
            _config = config;
            _battle = battle;
            _clock = new BattleClock();
            _events.Clear();
            Paused = false;
            Speed = 1;
            Kills = kills;
        }

        /// <summary>앱이 뒤로 가면 멈춘다. 돌아와도 저절로 다시 움직이지 않는다. 끝난 전투는 멈출 것이 없다.</summary>
        public void HandleAppPause(bool paused)
        {
            if (paused && !Finished) Paused = true;
        }

        /// <summary>deltaTime초만큼 진행한다. Update가 매 프레임 부르며, 테스트와 화면 저장에서는 직접 부른다.</summary>
        public void Step(float deltaTime)
        {
            Battle battle = Battle;
            // 배치나 판매처럼 계산 사이에 일어난 일은 멈춰 있어도 바로 알린다.
            if (!RaiseEvents(battle) || Paused) return;

            int steps = _clock.Advance(deltaTime, _speed);
            for (int i = 0; i < steps; i++)
            {
                battle.Tick(BattleClock.Step);
                // 듣는 쪽에서 다시 시작하거나 멈추면 남은 계산은 버린다.
                if (!RaiseEvents(battle) || Paused) return;
            }
        }

        // 듣는 쪽이 전투를 새로 시작했으면 false.
        bool RaiseEvents(Battle battle)
        {
            _events.Clear();
            battle.DrainEvents(_events);
            for (int i = 0; i < _events.Count; i++)
            {
                if (_events[i].Type == BattleEventType.EnemyDied) Kills++;
                Keep(battle, _events[i].Type);
                OnBattleEvent?.Invoke(_events[i]);
                if (_battle != battle) return false;
            }
            return true;
        }

        // 웨이브를 막을 때마다 저장하고, 끝난 판은 지운다. 듣는 쪽이 전투를 바꾸기 전에 한다.
        void Keep(Battle battle, BattleEventType type)
        {
            if (type == BattleEventType.WaveCleared)
            {
                // 마지막 웨이브였으면 Snapshot이 없다. 뒤따르는 Won이 지운다.
                BattleSave save = battle.Snapshot(_config.Map.Id);
                if (save == null) return;
                save.Kills = Kills;
                SaveSlot.Save(save);
            }
            else if (type == BattleEventType.Won || type == BattleEventType.Lost) SaveSlot.Clear();
        }
    }
}
