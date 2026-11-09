using System;
using System.Collections.Generic;

namespace Hearthwitch
{
    /// <summary>Minimal object pool. Activation is the caller's job via the hooks.</summary>
    public class Pool<T> where T : class
    {
        readonly Stack<T> free = new Stack<T>();
        readonly Func<T> create;
        readonly Action<T> onGet, onRelease;

        public Pool(Func<T> create, Action<T> onGet, Action<T> onRelease)
        {
            this.create = create; this.onGet = onGet; this.onRelease = onRelease;
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var t = create();
                onRelease?.Invoke(t);
                free.Push(t);
            }
        }

        public T Get()
        {
            var t = free.Count > 0 ? free.Pop() : create();
            onGet?.Invoke(t);
            return t;
        }

        public void Release(T t)
        {
            onRelease?.Invoke(t);
            free.Push(t);
        }
    }
}
