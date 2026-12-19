#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MiniKingdom.Game.PlayTests
{
    /// <summary>한 프레임에서 화면 맞추기(LateUpdate)까지 모두 끝난 뒤에 확인한다.</summary>
    [DefaultExecutionOrder(1000)]
    class AfterViews : MonoBehaviour
    {
        public Action Check;

        void LateUpdate() => Check?.Invoke();
    }

    /// <summary>실행 모드에서 초원 마을을 실제로 재생해 본다. 오류가 기록되면 테스트가 실패한다.</summary>
    public class MeadowPlayTests
    {
        const float PlaySeconds = 5f;

        [UnityTest]
        public IEnumerator First_wave_plays_at_double_speed()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Meadow.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var runner = Object.FindAnyObjectByType<BattleRunner>();
            var views = Object.FindAnyObjectByType<BattleViews>();
            Transform enemies = GameObject.Find("Enemies").transform;
            int prewarmed = enemies.childCount;
            Assert.That(prewarmed, Is.GreaterThanOrEqualTo(80), "불러올 때 미리 만든다");

            Assert.That(runner.Battle.TryPlace(TowerKind.Archer, new Vec2(-3f, 2.4f), out Tower tower), Is.True);
            runner.Speed = 2;
            runner.Battle.StartNextWave();

            var firstSeen = new Dictionary<int, Vector3>();
            var travelled = new Dictionary<int, float>();
            int shots = 0, frames = 0;
            runner.OnBattleEvent += e => { if (e.Type == BattleEventType.TowerFired) shots++; };
            int mismatched = 0;
            var probe = new GameObject("Probe").AddComponent<AfterViews>();
            probe.Check = () =>
            {
                frames++;
                if (views.EnemyCount != runner.Battle.Enemies.Count(e => e.Alive)) mismatched++;
                foreach (Enemy enemy in runner.Battle.Enemies)
                {
                    if (!views.TryGetEnemy(enemy.Id, out EnemyView view))
                    {
                        mismatched++;
                        continue;
                    }
                    Vector3 at = view.transform.position;
                    if (!firstSeen.ContainsKey(enemy.Id)) firstSeen.Add(enemy.Id, at);
                    travelled[enemy.Id] = Vector3.Distance(firstSeen[enemy.Id], at);
                }
            };
            float end = Time.realtimeSinceStartup + PlaySeconds;
            while (Time.realtimeSinceStartup < end) yield return null;

            Assert.That(mismatched, Is.Zero, "매 프레임 살아 있는 적마다 화면 오브젝트가 하나씩 있다");
            Assert.That(firstSeen.Count, Is.GreaterThanOrEqualTo(5));
            Assert.That(travelled.Values.Max(), Is.GreaterThan(3f), "적이 길을 따라 움직인다");
            Assert.That(shots, Is.GreaterThan(0), "타워가 쏜다");
            Assert.That(views.TryGetTower(tower.Id, out _), Is.True);
            Assert.That(enemies.childCount, Is.EqualTo(prewarmed), "도중에 새로 만들지 않는다");
            LogAssert.NoUnexpectedReceived();
            TestContext.WriteLine($"{PlaySeconds}초 동안 {frames}프레임, 나온 적 {firstSeen.Count}, 발사 {shots}, 가장 멀리 간 거리 {travelled.Values.Max():0.0}");
        }
    }
}
#endif
