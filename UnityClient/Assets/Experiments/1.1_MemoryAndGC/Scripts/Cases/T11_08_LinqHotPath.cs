using System.Collections.Generic;
using System.Linq;
using TechLab.Common;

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

        #region Bad (常见错误)

        public override void TickBad()
        {
            for (int i = 0; i < Repeats; i++)
                _sink = _source.Where(IsEven).ToArray();
        }

        #endregion

        #region Good (教科书写法)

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
