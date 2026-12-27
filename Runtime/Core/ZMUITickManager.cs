using System;
using UnityEngine;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Pure C# O(1) swap-back tick scheduler with iteration-safe deferred add/remove.
    /// Decoupled from MonoBehaviour so EditMode unit tests can drive ticks deterministically.
    /// </summary>
    public sealed class ZMUITickScheduler
    {
        private enum PendingOpType : byte
        {
            Add = 0,
            Remove = 1
        }

        private struct PendingOp
        {
            public PendingOpType Type;
            public IZMTickable Item;
        }

        private IZMTickable[] m_Items = new IZMTickable[32];
        private int m_Count;
        private bool m_IsTicking;

        private PendingOp[] m_Pending = new PendingOp[16];
        private int m_PendingCount;

        public int ActiveCount => m_Count;
        public bool HasWork => m_Count > 0 || m_PendingCount > 0;

        public void Register(IZMTickable item)
        {
            if (item == null) return;

            if (m_IsTicking)
            {
                EnqueuePending(PendingOpType.Add, item);
                return;
            }

            AddImmediate(item);
        }

        public void Unregister(IZMTickable item)
        {
            if (item == null) return;

            if (m_IsTicking)
            {
                EnqueuePending(PendingOpType.Remove, item);
                return;
            }

            RemoveImmediate(item);
        }

        public void Tick(float deltaTime, float unscaledDeltaTime)
        {
            if (m_Count == 0)
            {
                if (m_PendingCount > 0)
                {
                    FlushPending();
                }
                return;
            }

            m_IsTicking = true;
            try
            {
                for (int i = 0; i < m_Count; i++)
                {
                    IZMTickable item = m_Items[i];
                    if (item != null && item.TickSlotIndex == i)
                    {
                        item.OnZMTick(deltaTime, unscaledDeltaTime);
                    }
                }
            }
            finally
            {
                m_IsTicking = false;
                if (m_PendingCount > 0)
                {
                    FlushPending();
                }
            }
        }

        public void Clear()
        {
            for (int i = 0; i < m_Count; i++)
            {
                if (m_Items[i] != null)
                {
                    m_Items[i].TickSlotIndex = -1;
                    m_Items[i] = null;
                }
            }
            m_Count = 0;

            for (int i = 0; i < m_PendingCount; i++)
            {
                m_Pending[i] = default;
            }
            m_PendingCount = 0;
            m_IsTicking = false;
        }

        private void AddImmediate(IZMTickable item)
        {
            if (item.TickSlotIndex >= 0) return;

            if (m_Count == m_Items.Length)
            {
                Array.Resize(ref m_Items, m_Items.Length * 2);
            }

            item.TickSlotIndex = m_Count;
            m_Items[m_Count] = item;
            m_Count++;
        }

        private void RemoveImmediate(IZMTickable item)
        {
            int idx = item.TickSlotIndex;
            if (idx < 0 || idx >= m_Count || !ReferenceEquals(m_Items[idx], item))
            {
                item.TickSlotIndex = -1;
                return;
            }

            int lastIdx = m_Count - 1;
            if (idx != lastIdx)
            {
                IZMTickable lastItem = m_Items[lastIdx];
                m_Items[idx] = lastItem;
                if (lastItem != null)
                {
                    lastItem.TickSlotIndex = idx;
                }
            }

            m_Items[lastIdx] = null;
            m_Count = lastIdx;
            item.TickSlotIndex = -1;
        }

        private void EnqueuePending(PendingOpType type, IZMTickable item)
        {
            if (m_PendingCount == m_Pending.Length)
            {
                Array.Resize(ref m_Pending, m_Pending.Length * 2);
            }

            m_Pending[m_PendingCount++] = new PendingOp
            {
                Type = type,
                Item = item
            };
        }

        private void FlushPending()
        {
            for (int i = 0; i < m_PendingCount; i++)
            {
                PendingOp op = m_Pending[i];
                m_Pending[i] = default;
                if (op.Item == null) continue;

                if (op.Type == PendingOpType.Add)
                {
                    AddImmediate(op.Item);
                }
                else
                {
                    RemoveImmediate(op.Item);
                }
            }
            m_PendingCount = 0;
        }
    }

    /// <summary>
    /// Single-instance on-demand MonoBehaviour driver for all ZMUIKit animations and timers.
    /// Automatically disables itself (zero Engine Update callbacks) when no tickables are active.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZMUITickManager : MonoBehaviour
    {
        private static ZMUITickManager s_Instance;
        private static ZMUITickScheduler s_Scheduler = new ZMUITickScheduler();
        private static bool s_IsQuitting;

        public static int ActiveCount => s_Scheduler.ActiveCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            s_Scheduler.Clear();
            s_Instance = null;
            s_IsQuitting = false;
        }

        public static void Register(IZMTickable tickable)
        {
            if (tickable == null || s_IsQuitting) return;

            s_Scheduler.Register(tickable);

            if (Application.isPlaying)
            {
                ZMUITickManager inst = EnsureInstance();
                if (inst != null && !inst.enabled)
                {
                    inst.enabled = true;
                }
            }
        }

        public static void Unregister(IZMTickable tickable)
        {
            if (tickable == null) return;
            s_Scheduler.Unregister(tickable);

            if (s_Instance != null && !s_Scheduler.HasWork)
            {
                s_Instance.enabled = false;
            }
        }

        /// <summary>
        /// Deterministic manual tick entry point for EditMode/automated testing.
        /// </summary>
        public static void TickManual(float deltaTime, float unscaledDeltaTime)
        {
            s_Scheduler.Tick(deltaTime, unscaledDeltaTime);
        }

        private static ZMUITickManager EnsureInstance()
        {
            if (s_Instance != null || s_IsQuitting) return s_Instance;

            var go = new GameObject("[ZMUITickManager]")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<ZMUITickManager>();
            return s_Instance;
        }

        private void Update()
        {
            if (!s_Scheduler.HasWork)
            {
                enabled = false;
                return;
            }

            s_Scheduler.Tick(Time.deltaTime, Time.unscaledDeltaTime);

            if (!s_Scheduler.HasWork)
            {
                enabled = false;
            }
        }

        private void OnApplicationQuit()
        {
            s_IsQuitting = true;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(s_Instance, this))
            {
                s_Instance = null;
            }
        }
    }
}
