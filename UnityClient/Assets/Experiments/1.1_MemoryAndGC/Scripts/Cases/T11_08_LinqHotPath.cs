using System.Collections.Generic;
using System.Linq;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：每帧热路径上的 LINQ 筛选。
    ///
    /// 痛点：为了可读性在 Update 里写 <c>Where(...).ToArray()</c>。LINQ 的声明式写法背后
    /// 要分配枚举器和结果数组，每次调用都付一份。
    ///
    /// 教科书写法：手写循环，把结果填进复用的列表。逻辑多一行，分配却可以收成 0。
    /// 边界：启动时、编辑器工具或只跑一次的代码里，LINQ 的可读性更值这个钱。
    /// </summary>
    public sealed class T11_08_LinqHotPath : TextbookCaseBase
    {
        private const int SourceCount = 200;
        private const int Repeats = 30;
        private static readonly System.Func<int, bool> IsEven = IsEvenImpl;

        private readonly int[] _source = BuildSource(SourceCount);
        private readonly List<int> _filtered = new List<int>(SourceCount);
        private object _sink;

        public override string Title { get { return "LINQ 热路径"; } }
        public override string ProblemSummary
        {
            get { return "每帧对同一批 200 个编号做 30 次筛选，取其中的偶数。B 用 LINQ，A 手写循环填进复用的列表。"; }
        }
        public override string GoodBenefit
        {
            get { return "手写循环只读写已经存在的列表。LINQ 每次调用都要新建枚举器和结果数组，次数一多就是每帧的新块。"; }
        }
        public override string BadCaption { get { return "Where + ToArray"; } }
        public override string GoodCaption { get { return "手写循环填复用列表"; } }
        public override string GameUseCases
        {
            get { return "AI 每帧筛选最近敌人/可交互目标、背包实时过滤排序、技能索敌在 Update 中筛选存活单位。"; }
        }

        public override void Prepare() { }

        public override void Cleanup()
        {
            _filtered.Clear();
            _sink = null;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 8;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badCur = ctx.BadTime <= 0f ? 0 : (((int)(ctx.BadTime * 6f) % slots) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B Where + ToArray：每次筛选都新建 WhereIterator 与 int[] 结果数组", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < badCur;
                Color bg = !on ? TextbookVisualGui.BgSlot : (i == badCur - 1 ? TextbookVisualGui.Bad : TextbookVisualGui.BadDim);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 4f), bg, on ? "Iter+int[]" : "", !on || i < badCur - 1);
            }

            int goodCur = ctx.GoodTime <= 0f ? 0 : (((int)(ctx.GoodTime * 8f) % slots) + 1);
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 手写循环填复用列表：Clear 后原地写入 _filtered，零枚举器零新数组", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < goodCur;
                bool even = (i & 1) == 0;
                Color bg = !on ? TextbookVisualGui.BgSlot : (even ? TextbookVisualGui.Good : TextbookVisualGui.BgDark);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, slots, 4f), bg,
                    on ? (even ? ("写 " + i) : ("跳过 " + i)) : "", !on || !even);
            }
        }

        #region Bad (常见错误)

        // 思路：用 LINQ 的 Where + ToArray 声明式筛选偶数；写法简洁且结果正确，
        // 但每次调用都会在堆上新建迭代器对象和结果数组，热路径高频调用会持续制造 GC 垃圾。
        public override void TickBad()
        {
            for (int i = 0; i < Repeats; i++)
                _sink = _source.Where(IsEven).ToArray();
        }

        #endregion

        #region Good (教科书写法)

        // 思路：先清空预分配的复用列表 _filtered，再手写 for 循环逐个判断并 Add。
        // 筛选结果与 LINQ 完全一致，但全程不创建迭代器也不分配新数组，托管分配为 0。
        public override void TickGood()
        {
            for (int r = 0; r < Repeats; r++)
            {
                _filtered.Clear();
                for (int i = 0; i < _source.Length; i++)
                {
                    int value = _source[i];
                    if ((value & 1) == 0) _filtered.Add(value);
                }
                _sink = _filtered;
            }
        }

        #endregion

        private static bool IsEvenImpl(int value)
        {
            return (value & 1) == 0;
        }

        private static int[] BuildSource(int count)
        {
            int[] source = new int[count];
            for (int i = 0; i < count; i++) source[i] = i;
            return source;
        }
    }
}
