using System;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：回调里用到了外面的局部变量。
    ///
    /// 痛点：<c>x =&gt; x + captured</c> 这种写法会生成一个闭包对象，再加一个委托对象。
    /// 循环里每次新建 lambda，这两份分配都会按次数叠上去。
    ///
    /// 教科书写法：不捕获局部变量。能写成静态方法就缓存委托；必须带上下文时，把上下文当参数传进去。
    /// 边界：回调只注册一次、之后反复调用，分配只发生一次，通常可以接受。
    /// </summary>
    public sealed class T11_05_AvoidClosure : TextbookCaseBase
    {
        private const int Count = 800;
        private static readonly Func<int, int, int> Add = AddImpl;
        private object _sink;

        public override string Title { get { return "避免闭包"; } }
        public override string ProblemSummary
        {
            get { return "每帧创建 800 个「把当前帧号加进去」的回调并立刻调用。B 用捕获局部变量的 lambda，A 把帧号当参数传入。"; }
        }
        public override string GoodBenefit
        {
            get { return "静态方法加缓存委托，循环里不再生成闭包和委托。同样的加法，托管堆不再为回调本身买单。"; }
        }
        public override string BadCaption { get { return "捕获局部变量的 lambda"; } }
        public override string GoodCaption { get { return "显式传参、缓存委托"; } }
        public override string GameUseCases
        {
            get { return "DOTween/计时器每帧注册完成回调、列表排序传捕获局部变量的 Comparison、AI 行为树条件回调。"; }
        }

        public override void Prepare() { }

        public override void Cleanup()
        {
            _sink = null;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 8;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badCur = ctx.BadTime <= 0f ? 0 : (((int)(ctx.BadTime * 6f) % slots) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 捕获局部变量的 lambda：循环每次都多分配「闭包类 + 委托」对象", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < badCur;
                Color bg = !on ? TextbookVisualGui.BgSlot : (i == badCur - 1 ? TextbookVisualGui.Bad : TextbookVisualGui.BadDim);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 4f), bg, on ? "闭包+委托" : "", !on || i < badCur - 1);
            }

            bool goodActive = ctx.GoodTime > 0f;
            int calls = (int)(ctx.GoodTime * 10f);
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 显式传参 + 缓存静态委托：全过程复用同一个静态委托（已调用 " + calls + " 次）", ctx.GoodRunning, ctx.GoodTime);
            TextbookVisualGui.DrawCell(new Rect(goodArea.x, goodArea.y, goodArea.width * 0.45f, goodArea.height),
                goodActive ? TextbookVisualGui.Good : TextbookVisualGui.GoodSubtle,
                "静态缓存委托 Add(i, captured)  [0 分配]", !goodActive);
        }

        #region Bad (常见错误)

        // 思路：在循环内定义捕获局部变量 captured 的 lambda，编译器会为它生成闭包类并每次 new 委托对象。
        // 业务计算完全正确，但每帧 800 次调用都会堆出成批闭包/委托垃圾。
        public override void TickBad()
        {
            int captured = Count;
            int sum = 0;
            for (int i = 0; i < Count; i++)
            {
                Func<int, int> callback = x => x + captured;
                sum += callback(i);
                _sink = callback;
            }
            _sink = sum;
        }

        #endregion

        #region Good (教科书写法)

        // 思路：不捕获外部局部变量，改用静态方法 + 缓存好的静态委托 Add，把上下文 captured 当参数显式传入。
        // 运行期零闭包分配、零委托分配。
        public override void TickGood()
        {
            int captured = Count;
            int sum = 0;
            for (int i = 0; i < Count; i++)
                sum += Add(i, captured);
            _sink = sum;
        }

        #endregion

        private static int AddImpl(int value, int captured)
        {
            return value + captured;
        }
    }
}
