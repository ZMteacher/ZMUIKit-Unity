using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Cross-platform (PC / Steam Deck / Console) gamepad &amp; keyboard focus guardian.
    /// - Prevents focus loss when mouse clicks empty space (automatically restores last valid Selectable);
    /// - Supports modal popup focus stack (<see cref="PushGroup"/> / <see cref="PopGroup"/>) memorizing and restoring
    ///   each layer's last focused control;
    /// - Automatically scrolls parent <see cref="ScrollRect"/> into view when directional navigation moves off-screen;
    /// - Zero persistent MonoBehaviour.Update() (runs lightweight focus guard on-demand via <see cref="ZMUITickManager"/>).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMNavigationGroup.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMNavigationGroup : MonoBehaviour, IZMTickable
    {
        private static readonly List<ZMNavigationGroup> s_GroupStack = new List<ZMNavigationGroup>(8);
        private static readonly List<Selectable> s_SelectableScratch = new List<Selectable>(16);

        [SerializeField] private Selectable m_DefaultSelectable;
        [SerializeField] private bool m_AutoPushOnEnable = true;
        [SerializeField] private bool m_RecoverLostFocus = true;
        [SerializeField] private bool m_AutoScrollSelectedIntoView = true;

        private GameObject m_LastFocusedObject;
        private GameObject m_LastTrackedSelection;
        private readonly Vector3[] m_WorldCorners = new Vector3[4];
        private readonly Vector3[] m_ViewportCorners = new Vector3[4];

        public int TickSlotIndex { get; set; } = -1;

        public Selectable DefaultSelectable
        {
            get => m_DefaultSelectable;
            set => m_DefaultSelectable = value;
        }

        public GameObject LastFocusedObject => m_LastFocusedObject;
        public static ZMNavigationGroup TopGroup => s_GroupStack.Count > 0 ? s_GroupStack[s_GroupStack.Count - 1] : null;
        public static int StackDepth => s_GroupStack.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            for (int i = 0; i < s_GroupStack.Count; i++)
            {
                if (s_GroupStack[i] != null)
                {
                    ZMUITickManager.Unregister(s_GroupStack[i]);
                }
            }
            s_GroupStack.Clear();
            s_SelectableScratch.Clear();
        }

        private void OnEnable()
        {
            if (m_AutoPushOnEnable)
            {
                PushGroup();
            }
        }

        private void OnDisable()
        {
            PopGroup();
        }

        /// <summary>
        /// Pushes this navigation group onto the focus stack, saving the previous top group's focus and focusing this group.
        /// </summary>
        public void PushGroup()
        {
            ZMNavigationGroup previousTop = TopGroup;
            if (previousTop != null && previousTop != this)
            {
                previousTop.CaptureCurrentFocusIfOwned();
                ZMUITickManager.Unregister(previousTop);
            }

            s_GroupStack.Remove(this);
            s_GroupStack.Add(this);

            RestoreOrFocusDefault();

            if (m_RecoverLostFocus || m_AutoScrollSelectedIntoView)
            {
                ZMUITickManager.Register(this);
            }
        }

        /// <summary>
        /// Pops this navigation group from the focus stack and restores focus to the next top group below it.
        /// </summary>
        public void PopGroup()
        {
            ZMUITickManager.Unregister(this);

            bool wasTop = TopGroup == this;
            if (!s_GroupStack.Remove(this)) return;

            if (wasTop && s_GroupStack.Count > 0)
            {
                ZMNavigationGroup nextTop = TopGroup;
                if (nextTop != null && nextTop.isActiveAndEnabled)
                {
                    nextTop.RestoreOrFocusDefault();
                    if (nextTop.m_RecoverLostFocus || nextTop.m_AutoScrollSelectedIntoView)
                    {
                        ZMUITickManager.Register(nextTop);
                    }
                }
            }
        }

        /// <summary>
        /// Restores the last valid focused control in this group, or falls back to <see cref="DefaultSelectable"/> / first interactable child.
        /// </summary>
        public GameObject RestoreOrFocusDefault()
        {
            EventSystem es = EventSystem.current;
            GameObject target = ResolveBestFocusTarget();
            if (target != null)
            {
                m_LastFocusedObject = target;
                m_LastTrackedSelection = target;
                if (es != null)
                {
                    es.SetSelectedGameObject(target);
                }
            }
            return target;
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (TopGroup != this || !isActiveAndEnabled)
            {
                ZMUITickManager.Unregister(this);
                return;
            }

            EventSystem es = EventSystem.current;
            if (es == null) return;

            GameObject current = es.currentSelectedGameObject;
            if (current == null || !IsValidInteractableTarget(current))
            {
                if (m_RecoverLostFocus)
                {
                    RestoreOrFocusDefault();
                }
                return;
            }

            if (current.transform.IsChildOf(transform))
            {
                m_LastFocusedObject = current;
                if (m_AutoScrollSelectedIntoView && current != m_LastTrackedSelection)
                {
                    m_LastTrackedSelection = current;
                    EnsureSelectedVisibleInParentScroll(current.transform as RectTransform);
                }
            }
        }

        private void CaptureCurrentFocusIfOwned()
        {
            EventSystem es = EventSystem.current;
            if (es == null) return;

            GameObject current = es.currentSelectedGameObject;
            if (IsValidInteractableTarget(current) && current.transform.IsChildOf(transform))
            {
                m_LastFocusedObject = current;
            }
        }

        private GameObject ResolveBestFocusTarget()
        {
            if (IsValidInteractableTarget(m_LastFocusedObject) && m_LastFocusedObject.transform.IsChildOf(transform))
            {
                return m_LastFocusedObject;
            }

            if (m_DefaultSelectable != null && IsValidInteractableTarget(m_DefaultSelectable.gameObject))
            {
                return m_DefaultSelectable.gameObject;
            }

            try
            {
                s_SelectableScratch.Clear();
                GetComponentsInChildren(includeInactive: false, s_SelectableScratch);
                for (int i = 0; i < s_SelectableScratch.Count; i++)
                {
                    Selectable sel = s_SelectableScratch[i];
                    if (sel != null && sel.IsActive() && sel.IsInteractable())
                    {
                        return sel.gameObject;
                    }
                }
            }
            finally
            {
                s_SelectableScratch.Clear();
            }

            return null;
        }

        private static bool IsValidInteractableTarget(GameObject go)
        {
            if (go == null || !go.activeInHierarchy) return false;
            Selectable sel = go.GetComponent<Selectable>();
            return sel == null || (sel.IsActive() && sel.IsInteractable());
        }

        private void EnsureSelectedVisibleInParentScroll(RectTransform selected)
        {
            if (selected == null) return;

            ScrollRect scroll = selected.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null) return;

            RectTransform vp = scroll.viewport != null ? scroll.viewport : (scroll.transform as RectTransform);
            if (vp == null) return;

            selected.GetWorldCorners(m_WorldCorners);
            vp.GetWorldCorners(m_ViewportCorners);

            Matrix4x4 worldToVp = vp.worldToLocalMatrix;
            Vector3 itemMin = worldToVp.MultiplyPoint3x4(m_WorldCorners[0]);
            Vector3 itemMax = worldToVp.MultiplyPoint3x4(m_WorldCorners[2]);
            Rect vpRect = vp.rect;

            Vector2 delta = Vector2.zero;
            if (scroll.vertical)
            {
                if (itemMax.y > vpRect.yMax) delta.y = -(itemMax.y - vpRect.yMax);
                else if (itemMin.y < vpRect.yMin) delta.y = vpRect.yMin - itemMin.y;
            }
            if (scroll.horizontal)
            {
                if (itemMax.x > vpRect.xMax) delta.x = -(itemMax.x - vpRect.xMax);
                else if (itemMin.x < vpRect.xMin) delta.x = vpRect.xMin - itemMin.x;
            }

            if (delta.sqrMagnitude > 0.25f)
            {
                scroll.content.anchoredPosition += delta;
            }
        }
    }
}
