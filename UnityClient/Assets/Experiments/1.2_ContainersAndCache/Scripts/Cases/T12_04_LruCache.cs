using System.Collections.Generic;
using TechLab.Common;

namespace TechLab.E12
{
    /// <summary>
    /// 切片：固定容量 LRU（最近最少使用）缓存的实现方式。
    ///
    /// 痛点：用 <c>List&lt;Entry&gt;</c> 维护访问顺序，每次查找要线性扫描，命中后还要 <c>RemoveAt</c> 再 <c>Add</c>
    /// 挪到队尾，满容量淘汰最久未用时又要 <c>RemoveAt(0)</c>，单次操作 O(C)。
    ///
    /// 教科书写法：<c>Dictionary&lt;int, int&gt;</c> 映射键到节点下标 + 预分配结构体数组实现双向链表。
    /// 查找、提权到表头、淘汰表尾全都是 O(1)，且运行期零节点分配。
    /// 游戏场景与例子：开放世界/大地图按块（Chunk）流式加载与淘汰、动态图标/玩家头像纹理缓存、
    /// 音视频/AssetBundle 常驻上限管理、寻路路径或地形高度采样结果缓存。
    /// 边界：缓存容量极小（如 8~16 条）时，小数组线性扫描实现更简单、内存更省；
    /// 另外 LRU 在顺序大扫表（远超容量）场景下容易缓存抖动。
    /// </summary>
    public sealed class T12_04_LruCache : TextbookCaseBase
    {
        private struct ListEntry
        {
            public int Key;
            public int Value;
        }

        private struct LruNode
        {
            public int Key;
            public int Value;
            public int Prev;
            public int Next;
        }

        private const int Capacity = 512;
        private const int OpsPerFrame = 2500;

        private readonly int[] _accessPattern = new int[OpsPerFrame];
        private readonly List<ListEntry> _badList = new List<ListEntry>(Capacity);

        private readonly Dictionary<int, int> _indexMap = new Dictionary<int, int>(Capacity);
        private readonly LruNode[] _nodes = new LruNode[Capacity];
        private int _nodeUsed;
        private int _head = -1;
        private int _tail = -1;

        private int _hits;
        private int _checksum;

        public override string Title { get { return "LRU 缓存"; } }
        public override string ProblemSummary
        {
            get { return "容量 512 的 LRU 缓存，每帧处理 2500 次带热点的访问与淘汰。B 用 List 线性查找并搬移，A 用字典加数组双链表。"; }
        }
        public override string GoodBenefit
        {
            get { return "字典定位 O(1) + 数组双向链表改指针 O(1)，既免去线性扫描和数组搬移，也避免 LinkedListNode 堆分配。"; }
        }
        public override string BadCaption { get { return "List 线性扫描 + RemoveAt"; } }
        public override string GoodCaption { get { return "字典 + 数组双向链表 O(1)"; } }
        public override string GameUseCases
        {
            get { return "开放世界地块（Chunk）缓存淘汰、玩家头像/动态图标纹理缓存、AssetBundle 常驻上限管理、寻路结果缓存。"; }
        }

        public override void Prepare()
        {
            _badList.Clear();
            _indexMap.Clear();
            _nodeUsed = 0;
            _head = -1;
            _tail = -1;
            _hits = 0;
            _checksum = 0;

            for (int i = 0; i < OpsPerFrame; i++)
            {
                // 约 80% 落在 0..383 的热点键，20% 落在 384..1407 的冷键触发淘汰
                bool hot = (i % 5) != 0;
                _accessPattern[i] = hot ? ((i * 73 + 11) % 384) : (384 + ((i * 197 + 29) & 1023));
            }
        }

        public override void Cleanup()
        {
            _badList.Clear();
            _indexMap.Clear();
        }

        public override string ExtraReadout(bool good)
        {
            return "本帧命中：" + _hits + "/" + OpsPerFrame + "  校验和：" + _checksum;
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            int hits = 0;
            int sum = 0;

            for (int i = 0; i < OpsPerFrame; i++)
            {
                int key = _accessPattern[i];
                int found = -1;
                for (int j = 0; j < _badList.Count; j++)
                {
                    if (_badList[j].Key != key) continue;
                    found = j;
                    break;
                }

                if (found >= 0)
                {
                    ListEntry entry = _badList[found];
                    _badList.RemoveAt(found);
                    _badList.Add(entry);
                    hits++;
                    sum += entry.Value;
                    continue;
                }

                if (_badList.Count == Capacity)
                    _badList.RemoveAt(0);

                int value = key * 3 + 1;
                _badList.Add(new ListEntry { Key = key, Value = value });
                sum += value;
            }

            _hits = hits;
            _checksum = sum;
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            int hits = 0;
            int sum = 0;

            for (int i = 0; i < OpsPerFrame; i++)
            {
                int key = _accessPattern[i];
                if (_indexMap.TryGetValue(key, out int idx))
                {
                    MoveToHead(idx);
                    hits++;
                    sum += _nodes[idx].Value;
                    continue;
                }

                int value = key * 3 + 1;
                int slot = AcquireSlotForInsert(key, value);
                _indexMap[key] = slot;
                sum += value;
            }

            _hits = hits;
            _checksum = sum;
        }

        private int AcquireSlotForInsert(int key, int value)
        {
            if (_nodeUsed < Capacity)
            {
                int slot = _nodeUsed++;
                _nodes[slot] = new LruNode { Key = key, Value = value, Prev = -1, Next = _head };
                if (_head >= 0) _nodes[_head].Prev = slot;
                _head = slot;
                if (_tail < 0) _tail = slot;
                return slot;
            }

            int evict = _tail;
            _indexMap.Remove(_nodes[evict].Key);
            _nodes[evict].Key = key;
            _nodes[evict].Value = value;
            MoveToHead(evict);
            return evict;
        }

        private void MoveToHead(int idx)
        {
            if (idx == _head) return;

            int prev = _nodes[idx].Prev;
            int next = _nodes[idx].Next;

            if (prev >= 0) _nodes[prev].Next = next;
            if (next >= 0) _nodes[next].Prev = prev;
            if (idx == _tail) _tail = prev;

            _nodes[idx].Prev = -1;
            _nodes[idx].Next = _head;
            if (_head >= 0) _nodes[_head].Prev = idx;
            _head = idx;
        }

        #endregion
    }
}
