using System;
using TechLab.Common;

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

        #region Bad (常见错误)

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
