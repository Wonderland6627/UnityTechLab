using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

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

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int demoMax = 64;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badFilled = ctx.BadTime <= 0f ? 0 : ((int)(ctx.BadTime * 22f) % (demoMax + 8));
            if (badFilled > demoMax) badFilled = demoMax;
            int badCap = 4;
            int resizes = 0;
            while (badCap < badFilled)
            {
                badCap *= 2;
                resizes++;
            }

            Rect badBar = TextbookVisualGui.DrawRowHeader(badRow,
                "B 翻倍扩容：" + badFilled + "/" + demoMax + "  容量=" + badCap + "  扩容 " + resizes + " 次（暗红=废弃旧数组）",
                ctx.BadRunning, ctx.BadTime);
            TextbookVisualGui.FillRect(badBar, TextbookVisualGui.BgDark);
            for (int c = 4; c < badCap; c *= 2)
            {
                float w = badBar.width * (c / (float)demoMax);
                TextbookVisualGui.DrawCell(new Rect(badBar.x, badBar.y, w, badBar.height * 0.45f),
                    TextbookVisualGui.BadDim, "废弃 " + c, true);
            }
            float badCapW = badBar.width * (badCap / (float)demoMax);
            float badFillW = badBar.width * (badFilled / (float)demoMax);
            TextbookVisualGui.FillRect(new Rect(badBar.x, badBar.y + badBar.height * 0.48f, badCapW, badBar.height * 0.52f), TextbookVisualGui.BadSubtle);
            TextbookVisualGui.DrawCell(new Rect(badBar.x, badBar.y + badBar.height * 0.48f, badFillW, badBar.height * 0.52f),
                TextbookVisualGui.Bad, badFilled > 6 ? ("写入 " + badFilled) : "");

            int goodFilled = ctx.GoodTime <= 0f ? 0 : ((int)(ctx.GoodTime * 22f) % (demoMax + 8));
            if (goodFilled > demoMax) goodFilled = demoMax;
            Rect goodBar = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 预分配：" + goodFilled + "/" + demoMax + "  容量=" + demoMax + "  扩容 0 次（一次分配到位）",
                ctx.GoodRunning, ctx.GoodTime);
            TextbookVisualGui.DrawBar(goodBar, goodFilled / (float)demoMax, TextbookVisualGui.GoodSubtle, TextbookVisualGui.Good,
                goodFilled > 6 ? ("直接写入 " + goodFilled) : "");
        }

        #region Bad (常见错误)

        // 思路：无参构造 List<int>()，初始容量为 0，首次 Add 扩到 4，之后按 4→8→16→…→2048 翻倍扩容。
        // 业务结果完全正确，但中途会额外分配 10 次旧数组并执行 Array.Copy，产生约一倍的废弃托管内存。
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

        // 思路：构造时直接传入已知容量 ItemCount，底层一次性分配好恰好能装下 2048 个 int 的数组。
        // 后续 2048 次 Add 全是直接写槽位，零扩容、零 Array.Copy、无中途废弃数组。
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
