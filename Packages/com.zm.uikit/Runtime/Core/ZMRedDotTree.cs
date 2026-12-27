using System;
using System.Collections.Generic;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// High-performance Trie-based RedDot aggregation tree with O(depth) zero-GC bubbling.
    /// Supports slash-delimited paths such as "Main/Bag/Equip" and "Main/Bag/Material".
    /// Updating any leaf count automatically aggregates all ancestors and notifies subscribed views.
    /// </summary>
    public sealed class ZMRedDotTree : IDisposable
    {
        private sealed class Node
        {
            public readonly string Segment;
            public readonly Node Parent;
            public int SelfCount;
            public int TotalCount;
            public List<Node> Children;
            public event Action<int> OnCountChanged;

            public Node(string segment, Node parent)
            {
                Segment = segment;
                Parent = parent;
            }

            public void Notify()
            {
                OnCountChanged?.Invoke(TotalCount);
            }

            public void ClearSubscribers()
            {
                OnCountChanged = null;
            }
        }

        private readonly Node m_Root = new Node(string.Empty, null);

        /// <summary>
        /// Sets the leaf count at <paramref name="path"/> (clamped to >= 0) and bubbles the delta up all ancestors in O(depth).
        /// Hot path performs zero string.Split() allocations once nodes exist.
        /// </summary>
        public void SetCount(string path, int count)
        {
            if (string.IsNullOrEmpty(path)) return;
            int clamped = count > 0 ? count : 0;

            Node node = GetOrCreateNode(path);
            if (node == null || node == m_Root) return;

            int delta = clamped - node.SelfCount;
            if (delta == 0) return;

            node.SelfCount = clamped;
            PropagateDeltaUpward(node, delta);
        }

        /// <summary>
        /// Adds a signed delta to the leaf count at <paramref name="path"/> (result clamped to >= 0).
        /// </summary>
        public void AddCount(string path, int delta)
        {
            if (string.IsNullOrEmpty(path) || delta == 0) return;
            Node node = GetOrCreateNode(path);
            if (node == null || node == m_Root) return;

            int next = node.SelfCount + delta;
            if (next < 0) next = 0;
            int actualDelta = next - node.SelfCount;
            if (actualDelta == 0) return;

            node.SelfCount = next;
            PropagateDeltaUpward(node, actualDelta);
        }

        /// <summary>
        /// Returns the aggregated total count at <paramref name="path"/> (0-GC lookup).
        /// </summary>
        public int GetCount(string path)
        {
            if (string.IsNullOrEmpty(path)) return 0;
            Node node = FindNode(path);
            return node != null ? node.TotalCount : 0;
        }

        /// <summary>
        /// Resets <paramref name="path"/> and its entire subtree to 0, bubbling the removed total up all ancestors.
        /// </summary>
        public void Clear(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            Node node = FindNode(path);
            if (node == null || node == m_Root || node.TotalCount == 0) return;

            int removedTotal = node.TotalCount;
            ClearSubtreeRecursive(node);

            // Bubble removed total up to parents above `node`
            Node parent = node.Parent;
            while (parent != null && parent != m_Root)
            {
                parent.TotalCount -= removedTotal;
                if (parent.TotalCount < 0) parent.TotalCount = 0;
                parent.Notify();
                parent = parent.Parent;
            }
        }

        /// <summary>
        /// Clears all counts across the entire tree and notifies subscribed listeners.
        /// </summary>
        public void ClearAll()
        {
            if (m_Root.Children == null) return;
            for (int i = 0; i < m_Root.Children.Count; i++)
            {
                ClearSubtreeRecursive(m_Root.Children[i]);
            }
            m_Root.TotalCount = 0;
        }

        /// <summary>
        /// Subscribes a listener to aggregated count changes at <paramref name="path"/>.
        /// </summary>
        public void Subscribe(string path, Action<int> listener, bool notifyImmediately = true)
        {
            if (string.IsNullOrEmpty(path) || listener == null) return;
            Node node = GetOrCreateNode(path);
            if (node == null || node == m_Root) return;

            node.OnCountChanged -= listener;
            node.OnCountChanged += listener;

            if (notifyImmediately)
            {
                listener.Invoke(node.TotalCount);
            }
        }

        public void Unsubscribe(string path, Action<int> listener)
        {
            if (string.IsNullOrEmpty(path) || listener == null) return;
            Node node = FindNode(path);
            if (node != null)
            {
                node.OnCountChanged -= listener;
            }
        }

        public void Dispose()
        {
            DisposeNodeRecursive(m_Root);
            m_Root.Children?.Clear();
            m_Root.TotalCount = 0;
        }

        private Node FindNode(string path)
        {
            Node current = m_Root;
            int len = path.Length;
            int segStart = 0;

            while (segStart < len)
            {
                while (segStart < len && path[segStart] == '/') segStart++;
                if (segStart >= len) break;

                int segEnd = segStart;
                while (segEnd < len && path[segEnd] != '/') segEnd++;

                Node child = FindChildBySpan(current, path, segStart, segEnd - segStart);
                if (child == null) return null;

                current = child;
                segStart = segEnd + 1;
            }

            return current == m_Root ? null : current;
        }

        private Node GetOrCreateNode(string path)
        {
            Node current = m_Root;
            int len = path.Length;
            int segStart = 0;

            while (segStart < len)
            {
                while (segStart < len && path[segStart] == '/') segStart++;
                if (segStart >= len) break;

                int segEnd = segStart;
                while (segEnd < len && path[segEnd] != '/') segEnd++;

                int segLen = segEnd - segStart;
                Node child = FindChildBySpan(current, path, segStart, segLen);
                if (child == null)
                {
                    current.Children ??= new List<Node>(4);
                    child = new Node(path.Substring(segStart, segLen), current);
                    current.Children.Add(child);
                }

                current = child;
                segStart = segEnd + 1;
            }

            return current == m_Root ? null : current;
        }

        private static Node FindChildBySpan(Node parent, string path, int segStart, int segLen)
        {
            List<Node> children = parent.Children;
            if (children == null) return null;

            for (int i = 0; i < children.Count; i++)
            {
                Node candidate = children[i];
                if (EqualsSegment(candidate.Segment, path, segStart, segLen))
                {
                    return candidate;
                }
            }
            return null;
        }

        private static bool EqualsSegment(string segment, string path, int start, int length)
        {
            if (segment.Length != length) return false;
            for (int i = 0; i < length; i++)
            {
                if (segment[i] != path[start + i]) return false;
            }
            return true;
        }

        private void PropagateDeltaUpward(Node leaf, int delta)
        {
            Node curr = leaf;
            while (curr != null && curr != m_Root)
            {
                curr.TotalCount += delta;
                if (curr.TotalCount < 0) curr.TotalCount = 0;
                curr.Notify();
                curr = curr.Parent;
            }
        }

        private static void ClearSubtreeRecursive(Node node)
        {
            if (node == null) return;
            bool hadCount = node.TotalCount != 0 || node.SelfCount != 0;
            node.SelfCount = 0;
            node.TotalCount = 0;

            if (node.Children != null)
            {
                for (int i = 0; i < node.Children.Count; i++)
                {
                    ClearSubtreeRecursive(node.Children[i]);
                }
            }

            if (hadCount)
            {
                node.Notify();
            }
        }

        private static void DisposeNodeRecursive(Node node)
        {
            if (node == null) return;
            node.ClearSubscribers();
            if (node.Children != null)
            {
                for (int i = 0; i < node.Children.Count; i++)
                {
                    DisposeNodeRecursive(node.Children[i]);
                }
            }
        }
    }
}
