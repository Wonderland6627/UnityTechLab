using System.Collections;
using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：把 int 放进「只接受 object」的容器。
    ///
    /// 痛点：<see cref="ArrayList"/>、非泛型接口、把值类型赋给 object，都会装箱。
    /// 每次装箱在托管堆上新建一个包装对象，取值时还要拆箱。
    ///
    /// 教科书写法：用 <see cref="List{T}"/> 这类泛型容器，值类型按原样存放。
    /// 边界：API 本身就要求 object（例如某些旧序列化入口）时，装箱省不掉，应把次数降下来。
    /// </summary>
    public sealed class T11_04_AvoidBoxing : TextbookCaseBase
    {
        private const int Count = 2000;
        private readonly ArrayList _boxed = new ArrayList(Count);
        private readonly List<int> _plain = new List<int>(Count);
        private int _sink;

        public override string Title { get { return "避免装箱"; } }
        public override string ProblemSummary
        {
            get { return "每帧把 2000 个 int 放进列表再读出来求和。B 用 ArrayList，A 用 List<int>。"; }
        }
        public override string GoodBenefit
        {
            get { return "List<int> 直接存整数，没有装箱对象。ArrayList 每放进一个 int 就分配一次包装，读取时再拆箱。"; }
        }
        public override string BadCaption { get { return "ArrayList 装箱"; } }
        public override string GoodCaption { get { return "List<int> 不装箱"; } }
        public override string GameUseCases
        {
            get { return "通用事件系统传递 int/float/Vector3 参数、属性系统黑板（Blackboard）存值类型、枚举做字典键。"; }
        }

        public override void Prepare() { }

        public override void Cleanup()
        {
            _boxed.Clear();
            _plain.Clear();
            _sink = 0;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 8;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badCur = ctx.BadTime <= 0f ? 0 : (((int)(ctx.BadTime * 6f) % slots) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B ArrayList 装箱：每个 int 都要在堆上套一层 object 外壳再存引用", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < badCur;
                Color bg = !on ? TextbookVisualGui.BgSlot : TextbookVisualGui.Bad;
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 4f), bg, on ? ("Box(" + i + ")") : "", !on);
            }

            int goodCur = ctx.GoodTime <= 0f ? 0 : (((int)(ctx.GoodTime * 6f) % slots) + 1);
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A List<int> 泛型数组：值类型直接平铺在连续内存里，无装箱无拆箱", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < goodCur;
                Color bg = !on ? TextbookVisualGui.BgSlot : TextbookVisualGui.Good;
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, slots, 2f), bg, on ? ("int " + i) : "", !on);
            }
        }

        #region Bad (常见错误)

        // 思路：把值类型 int 放进只存 object 的 ArrayList，每次 Add 都会在堆上分配一个装箱对象，
        // 读取求和时还要逐个拆箱，带来大量额外堆分配和类型检查开销。
        public override void TickBad()
        {
            _boxed.Clear();
            for (int i = 0; i < Count; i++) _boxed.Add(i);

            int sum = 0;
            for (int i = 0; i < _boxed.Count; i++) sum += (int)_boxed[i];
            _sink = sum;
        }

        #endregion

        #region Good (教科书写法)

        // 思路：使用泛型容器 List<int>，底层是连续的 int[] 数组，值类型直接按原样存取。
        // 全程零装箱、零拆箱，也没有每元素一份的堆包装对象。
        public override void TickGood()
        {
            _plain.Clear();
            for (int i = 0; i < Count; i++) _plain.Add(i);

            int sum = 0;
            for (int i = 0; i < _plain.Count; i++) sum += _plain[i];
            _sink = sum;
        }

        #endregion
    }
}
