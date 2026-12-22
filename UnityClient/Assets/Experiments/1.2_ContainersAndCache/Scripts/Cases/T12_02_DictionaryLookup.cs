using System.Collections.Generic;
using TechLab.Common;

namespace TechLab.E12
{
    /// <summary>
    /// 切片：高频按 ID 查找时的容器选择。
    ///
    /// 痛点：在 2000 条配置或实体里每帧按 ID 查 600 次，却把数据放在 <c>List&lt;T&gt;</c> 里做线性遍历。
    /// 平均每次查找要扫过一半元素，总工作量是 O(N × M)。
    ///
    /// 教科书写法：预先建立 <c>Dictionary&lt;int, T&gt;</c> 索引，查找时用 <c>TryGetValue</c>，均摊 O(1)。
    /// 游戏场景与例子：按 EntityId / NetId 查网络同步实体、按 ItemId / SkillId 查静态配置表、
    /// 背包按道具 ID 查堆叠槽位、事件总线按 EventId 分发监听者。
    /// 边界：元素很少（如十几个以内）时，连续数组线性扫描往往比算哈希更快；
    /// 如果整份数据只查一次，建字典的开销比直接扫一遍更高。
    /// </summary>
    public sealed class T12_02_DictionaryLookup : TextbookCaseBase
    {
        private struct ItemEntry
        {
            public int Id;
            public int Score;
        }

        private const int EntryCount = 2000;
        private const int QueriesPerFrame = 600;

        private readonly List<ItemEntry> _list = new List<ItemEntry>(EntryCount);
        private readonly Dictionary<int, ItemEntry> _dict = new Dictionary<int, ItemEntry>(EntryCount);
        private readonly int[] _queries = new int[QueriesPerFrame];
        private int _checksum;

        public override string Title { get { return "字典查找"; } }
        public override string ProblemSummary
        {
            get { return "在 2000 条记录里每帧按 ID 查找 600 次并累加分值。B 在 List 上线性扫描，A 用 Dictionary.TryGetValue。"; }
        }
        public override string GoodBenefit
        {
            get { return "查找从 O(N) 降到均摊 O(1)，零分配前提下耗时下降一个数量级以上。"; }
        }
        public override string BadCaption { get { return "List 线性扫描 O(N)"; } }
        public override string GoodCaption { get { return "Dictionary.TryGetValue O(1)"; } }
        public override string GameUseCases
        {
            get { return "按 NetId/EntityId 查找同步实体、按 ItemId/SkillId 查配置表、背包按 ID 查道具槽位。"; }
        }

        public override void Prepare()
        {
            _list.Clear();
            _dict.Clear();

            for (int i = 0; i < EntryCount; i++)
            {
                int id = i * 7 + 3;
                var entry = new ItemEntry { Id = id, Score = (i & 31) + 1 };
                _list.Add(entry);
                _dict[id] = entry;
            }

            for (int q = 0; q < QueriesPerFrame; q++)
            {
                int targetIndex = (q * 137 + 19) % EntryCount;
                _queries[q] = targetIndex * 7 + 3;
            }

            _checksum = 0;
        }

        public override void Cleanup()
        {
            _list.Clear();
            _dict.Clear();
        }

        public override string ExtraReadout(bool good)
        {
            return "校验和：" + _checksum;
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            int sum = 0;
            for (int q = 0; q < QueriesPerFrame; q++)
            {
                int id = _queries[q];
                for (int i = 0; i < _list.Count; i++)
                {
                    if (_list[i].Id != id) continue;
                    sum += _list[i].Score;
                    break;
                }
            }
            _checksum = sum;
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            int sum = 0;
            for (int q = 0; q < QueriesPerFrame; q++)
            {
                if (_dict.TryGetValue(_queries[q], out ItemEntry entry))
                    sum += entry.Score;
            }
            _checksum = sum;
        }

        #endregion
    }
}
