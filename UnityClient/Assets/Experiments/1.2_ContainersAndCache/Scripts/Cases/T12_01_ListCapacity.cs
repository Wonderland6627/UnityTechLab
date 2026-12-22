using System.Collections.Generic;
using TechLab.Common;

namespace TechLab.E12
{
    /// <summary>
    /// 切片：已知大致规模的 <c>List&lt;T&gt;</c> 预分配容量。
    ///
    /// 痛点：明明知道本次要装 2048 个元素，却写成 <c>new List&lt;int&gt;()</c>。
    /// 列表会从容量 4 开始一路翻倍扩容（4→8→16→…→2048），中途每次扩容都要重新分配更大的数组并拷贝旧数据。
    ///
    /// 教科书写法：构造时直接传入容量 <c>new List&lt;int&gt;(Count)</c>，一次分配到位，零拷贝。
    /// 游戏场景与例子：AOE 技能范围收集命中目标、合批/网格合并前收集顶点与三角形索引、
    /// 读表/反序列化已知条数的配置列表、寻路时收集当前视野内的候选单位。
    /// 边界：元素数量完全不可预测、且大多数时候只有寥寥几个时，盲目预分配超大容量会白占内存；
    /// 如果列表本身可以跨帧复用，直接保留字段并 <c>Clear()</c> 还能把这一次分配也省掉。
    /// </summary>
    public sealed class T12_01_ListCapacity : TextbookCaseBase
    {
        private const int ItemCount = 2048;
        private const int BatchesPerFrame = 16;

        private int _lastCount;
        private object _sink;

        public override string Title { get { return "List 预分配"; } }
        public override string ProblemSummary
        {
            get { return "每帧构造 16 个列表，各装入 2048 个整数。B 用无参构造任其翻倍扩容，A 在构造时直接给出容量。"; }
        }
        public override string GoodBenefit
        {
            get { return "省掉 4→8→16→…→2048 一路翻倍产生的废弃数组与 Array.Copy，每帧分配直接减半，耗时也更低。"; }
        }
        public override string BadCaption { get { return "new List<int>() 反复扩容"; } }
        public override string GoodCaption { get { return "new List<int>(2048) 一次到位"; } }
        public override string GameUseCases
        {
            get { return "AOE 技能收集命中目标、动态 Mesh 合并前收集顶点/索引、按表头长度反序列化配置列表。"; }
        }

        public override void Prepare()
        {
            _lastCount = 0;
        }

        public override void Cleanup()
        {
            _sink = null;
        }

        public override string ExtraReadout(bool good)
        {
            return "单批元素数：" + _lastCount;
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            for (int b = 0; b < BatchesPerFrame; b++)
            {
                var list = new List<int>();
                for (int i = 0; i < ItemCount; i++)
                    list.Add(i);

                _lastCount = list.Count;
                _sink = list;
            }
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            for (int b = 0; b < BatchesPerFrame; b++)
            {
                var list = new List<int>(ItemCount);
                for (int i = 0; i < ItemCount; i++)
                    list.Add(i);

                _lastCount = list.Count;
                _sink = list;
            }
        }

        #endregion
    }
}
