using System.Linq;
using MiniKingdom.Game;
using NUnit.Framework;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    public class BattleCameraTests
    {
        const float Frame = 1f / 60f;

        static readonly Vector3[] Points =
        {
            new Vector3(-8f, 0f, -4f), new Vector3(8f, 0f, -4f),
            new Vector3(-8f, 0f, 4f), new Vector3(8f, 0f, 4f), new Vector3(7f, 4f, 1.5f),
        };

        GameObject _go;
        Camera _cam;
        BattleCamera _battleCamera;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("camera", typeof(Camera), typeof(BattleCamera));
            _go.transform.rotation = Quaternion.Euler(52f, 0f, 0f);
            _cam = _go.GetComponent<Camera>();
            _cam.fieldOfView = 38f;
            _battleCamera = _go.GetComponent<BattleCamera>();
            _battleCamera.SetFrame(Points);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [Test]
        public void Combined_shake_never_exceeds_the_cap()
        {
            Vector3 rest = _battleCamera.RestPosition;
            float largest = 0f;
            for (int i = 0; i < 120; i++)
            {
                _battleCamera.Shake(0.2f, 1f);
                _battleCamera.Step(Frame);
                largest = Mathf.Max(largest, Vector3.Distance(rest, _go.transform.position));
            }
            Assert.That(largest, Is.LessThanOrEqualTo(BattleCamera.MaxShake + 1e-4f));
            Assert.That(largest, Is.GreaterThan(0.1f), "흔들림이 보여야 한다");
        }

        [Test]
        public void Shake_returns_exactly_to_rest()
        {
            Vector3 rest = _go.transform.position;
            for (int round = 0; round < 5; round++)
            {
                _battleCamera.Shake(0.2f, 0.3f);
                for (int i = 0; i < 30; i++) _battleCamera.Step(Frame);
            }
            Assert.That(_go.transform.position.Equals(rest), Is.True);
        }

        [Test]
        public void Refitting_during_a_shake_does_not_drift()
        {
            _battleCamera.Fit(16f / 9f);
            Vector3 rest = _go.transform.position;
            _battleCamera.Shake(0.25f, 0.3f);
            _battleCamera.Step(0.1f);
            _battleCamera.Fit(16f / 9f);
            _battleCamera.Step(1f);
            Assert.That(_go.transform.position.Equals(rest), Is.True);
        }

        // 지도를 바꾸면 그 판의 틀로 바로 다시 맞춘다. 흔들리던 중이어도 새 자리로 돌아간다.
        [Test]
        public void Changing_the_frame_refits_at_once()
        {
            _cam.aspect = 16f / 9f;
            _battleCamera.Fit(16f / 9f);
            Vector3 wide = _battleCamera.RestPosition;
            Vector3[] small = Points.Select(p => p * 0.5f).ToArray();
            _battleCamera.Shake(0.25f, 0.3f);
            _battleCamera.Step(0.1f);
            _battleCamera.SetFrame(small);
            Assert.That(_battleCamera.FramePoints, Is.EqualTo(small));
            Assert.That(Vector3.Distance(_battleCamera.RestPosition, wide), Is.GreaterThan(1f), "작은 틀이면 더 가까이 간다");
            _battleCamera.Step(1f);
            Assert.That(_go.transform.position.Equals(_battleCamera.RestPosition), Is.True);
            foreach (Vector3 point in small)
            {
                Vector3 v = _cam.WorldToViewportPoint(point);
                Assert.That(v.x, Is.InRange(0.0199f, 0.9801f));
                Assert.That(v.y, Is.InRange(0.1799f, 0.8801f));
            }
        }

        [TestCase(4f / 3f)]
        [TestCase(16f / 9f)]
        [TestCase(20f / 9f)]
        [TestCase(2176f / 1812f)]
        public void Frame_points_stay_between_hud_and_cards(float aspect)
        {
            _cam.aspect = aspect;
            _battleCamera.Fit(aspect);
            float tightest = 1f;
            foreach (Vector3 point in Points)
            {
                Vector3 v = _cam.WorldToViewportPoint(point);
                Assert.That(v.x, Is.InRange(0.0199f, 0.9801f));
                Assert.That(v.y, Is.InRange(0.1799f, 0.8801f));
                tightest = Mathf.Min(tightest, v.x - 0.02f, 0.98f - v.x, v.y - 0.18f, 0.88f - v.y);
            }
            Assert.That(tightest, Is.LessThan(1e-3f), "더 가까이 갈 수 있으면 안 된다");
        }
    }
}
