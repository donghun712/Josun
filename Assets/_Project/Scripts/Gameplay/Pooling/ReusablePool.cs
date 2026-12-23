using System;
using System.Collections.Generic;

namespace Joseon.Gameplay.Pooling
{
    public sealed class ReusablePool<T> where T : class
    {
        private readonly Func<T> factory;
        private readonly Action<T> onAcquire;
        private readonly Action<T> onRelease;
        private readonly Queue<T> available = new Queue<T>();
        private readonly HashSet<T> availableSet = new HashSet<T>();

        public ReusablePool(Func<T> factory, Action<T> onAcquire = null, Action<T> onRelease = null)
        {
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            this.onAcquire = onAcquire;
            this.onRelease = onRelease;
        }

        public int TotalCreated { get; private set; }
        public int ActiveCount { get; private set; }
        public int AvailableCount => available.Count;

        public T Get()
        {
            T item;
            if (available.Count > 0)
            {
                item = available.Dequeue();
                availableSet.Remove(item);
            }
            else
            {
                item = factory();
                if (item == null)
                {
                    throw new InvalidOperationException("Pool factory returned null.");
                }

                TotalCreated++;
            }

            ActiveCount++;
            onAcquire?.Invoke(item);
            return item;
        }

        public bool Release(T item)
        {
            if (item == null || availableSet.Contains(item))
            {
                return false;
            }

            onRelease?.Invoke(item);
            available.Enqueue(item);
            availableSet.Add(item);
            ActiveCount = Math.Max(0, ActiveCount - 1);
            return true;
        }
    }
}
