using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Main-thread static object pool for <see cref="List{UIVertex}"/> used inside
    /// OnPopulateMesh / IMeshModifier to guarantee 0-GC UI mesh generation.
    /// </summary>
    public static class ZMVertexPool
    {
        public const int DefaultMaxPoolSize = 32;
        public const int MaxRetainedCapacity = 4096;

        private static readonly Stack<List<UIVertex>> s_Pool = new Stack<List<UIVertex>>(DefaultMaxPoolSize);

        public static int PooledCount => s_Pool.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            Clear();
        }

        public static void Clear()
        {
            s_Pool.Clear();
        }

        public static List<UIVertex> Rent(int minCapacity = 64)
        {
            if (s_Pool.Count > 0)
            {
                List<UIVertex> list = s_Pool.Pop();
                if (list.Capacity < minCapacity)
                {
                    list.Capacity = minCapacity;
                }
                return list;
            }

            return new List<UIVertex>(minCapacity);
        }

        public static void Return(List<UIVertex> list)
        {
            if (list == null) return;

            list.Clear();
            if (s_Pool.Count < DefaultMaxPoolSize && list.Capacity <= MaxRetainedCapacity)
            {
                s_Pool.Push(list);
            }
        }

        public static VertexListScope RentScope(out List<UIVertex> list, int minCapacity = 64)
        {
            list = Rent(minCapacity);
            return new VertexListScope(list);
        }

        /// <summary>
        /// Zero-allocation RAII scope returning the rented vertex list upon disposal.
        /// </summary>
        public readonly struct VertexListScope : IDisposable
        {
            private readonly List<UIVertex> m_List;

            public VertexListScope(List<UIVertex> list)
            {
                m_List = list;
            }

            public void Dispose()
            {
                Return(m_List);
            }
        }
    }
}
