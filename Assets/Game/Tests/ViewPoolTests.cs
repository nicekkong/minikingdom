using NUnit.Framework;
using UnityEngine;

namespace MiniKingdom.Game.Tests
{
    public class ViewPoolTests
    {
        GameObject _root;
        ViewPool<Transform> _pool;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("pool");
            _pool = new ViewPool<Transform>(() =>
            {
                Transform t = new GameObject("view").transform;
                t.SetParent(_root.transform);
                return t;
            });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void Pool_reuses_released_views()
        {
            Transform first = _pool.Get();
            _pool.Release(first);
            Assert.That(first.gameObject.activeSelf, Is.False);
            Assert.That(_pool.Get(), Is.SameAs(first));
            Assert.That(first.gameObject.activeSelf, Is.True);
            Assert.That(_pool.CreatedCount, Is.EqualTo(1));
        }

        [Test]
        public void Releasing_twice_does_not_hand_out_the_same_view_twice()
        {
            Transform first = _pool.Get();
            _pool.Release(first);
            _pool.Release(first);
            Assert.That(_pool.Get(), Is.Not.SameAs(_pool.Get()));
        }
    }
}
