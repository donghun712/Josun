using Joseon.Gameplay.Pooling;
using NUnit.Framework;

namespace Joseon.Core.Tests
{
    public sealed class ReusablePoolTests
    {
        private sealed class Item
        {
            public int Acquired;
            public int Released;
        }

        [Test]
        public void GetAfterRelease_ReusesTheSameInstance()
        {
            var pool = new ReusablePool<Item>(
                () => new Item(),
                item => item.Acquired++,
                item => item.Released++);

            var first = pool.Get();
            Assert.That(pool.Release(first), Is.True);
            var second = pool.Get();

            Assert.That(second, Is.SameAs(first));
            Assert.That(pool.TotalCreated, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.EqualTo(1));
            Assert.That(second.Acquired, Is.EqualTo(2));
            Assert.That(second.Released, Is.EqualTo(1));
        }

        [Test]
        public void Release_RejectsDuplicateReturn()
        {
            var pool = new ReusablePool<Item>(() => new Item());
            var item = pool.Get();

            Assert.That(pool.Release(item), Is.True);
            Assert.That(pool.Release(item), Is.False);
            Assert.That(pool.ActiveCount, Is.Zero);
            Assert.That(pool.AvailableCount, Is.EqualTo(1));
        }
    }
}
