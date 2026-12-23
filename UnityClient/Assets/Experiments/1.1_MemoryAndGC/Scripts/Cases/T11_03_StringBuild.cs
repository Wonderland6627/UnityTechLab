using System.Text;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：一帧里拼出一段会变的文字。
    ///
    /// 痛点：用 <c>+</c> 循环拼接。string 不可变，每一次 <c>+</c> 都新建一个更长的字符串，
    /// 中间结果全部变成垃圾。
    ///
    /// 教科书写法：复用一个 <see cref="StringBuilder"/>，先清空再追加，最后只 <c>ToString</c> 一次。
    /// 边界：只拼两三段、而且不在每帧热路径上时，<c>+</c> 更直观，不必上 StringBuilder。
    /// 注意：<c>ToString</c> 仍会得到一个新字符串；若文字没变，应把上次结果留下来。
    /// </summary>
    public sealed class T11_03_StringBuild : TextbookCaseBase
    {
        private const int Parts = 80;
        private readonly StringBuilder _builder = new StringBuilder(256);
        private object _sink;

        public override string Title { get { return "字符串拼接"; } }
        public override string ProblemSummary
        {
            get { return "每帧把 80 段文字拼成一行。B 用 + 循环拼接，A 复用 StringBuilder。"; }
        }
        public override string GoodBenefit
        {
            get { return "中间不再产生一串越来越长的临时字符串。分配从「大约按段数平方增长」收成「最后那一次 ToString」。"; }
        }
        public override string BadCaption { get { return "循环里用 + 拼接"; } }
        public override string GoodCaption { get { return "复用 StringBuilder"; } }
        public override string GameUseCases
        {
            get { return "HUD 调试信息/战绩面板拼装、技能描述动态富文本拼接、高频战斗日志格式化。"; }
        }

        public override void Prepare() { }

        public override void Cleanup()
        {
            _sink = null;
            _builder.Length = 0;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int steps = 8;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badCur = ctx.BadTime <= 0f ? 0 : (((int)(ctx.BadTime * 5f) % steps) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 循环用 + 拼接：每次生成更长的新 string，前面的中间字符串全部废弃", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < steps; i++)
            {
                bool created = i < badCur;
                Color bg = !created ? TextbookVisualGui.BgSlot : (i == badCur - 1 ? TextbookVisualGui.Bad : TextbookVisualGui.BadDim);
                string txt = !created ? "" : ("长" + (i + 1) + (i == badCur - 1 ? " 新" : " 弃"));
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, steps, 4f), bg, txt, !created || i < badCur - 1);
            }

            int goodCur = ctx.GoodTime <= 0f ? 0 : (((int)(ctx.GoodTime * 5f) % steps) + 1);
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 复用 StringBuilder：在单一内部缓冲里顺序追加，仅末尾 ToString 分配 1 次", ctx.GoodRunning, ctx.GoodTime);
            TextbookVisualGui.DrawBar(goodArea, goodCur / (float)steps, TextbookVisualGui.GoodSubtle, TextbookVisualGui.Good,
                goodCur > 0 ? ("StringBuilder 缓冲追加 " + goodCur + "/" + steps + (goodCur == steps ? " → ToString(1次)" : "")) : "等待运行",
                goodCur == 0);
        }

        #region Bad (常见错误)

        // 思路：在循环里反复用 string += 拼接 80 段文字；因为 string 不可变，
        // 每次拼接都会分配一个更长的新字符串并拷贝旧内容，总分配量近似按段数平方增长。
        public override void TickBad()
        {
            string text = string.Empty;
            for (int i = 0; i < Parts; i++)
                text = text + "item" + i + ",";
            _sink = text;
        }

        #endregion

        #region Good (教科书写法)

        // 思路：先将复用的 StringBuilder 长度清零，在内部字符缓冲中顺序 Append 全部片段，
        // 最后只调用一次 ToString() 生成最终结果，彻底省掉中间几十个废弃字符串。
        public override void TickGood()
        {
            _builder.Length = 0;
            for (int i = 0; i < Parts; i++)
            {
                _builder.Append("item");
                _builder.Append(i);
                _builder.Append(',');
            }
            _sink = _builder.ToString();
        }

        #endregion
    }
}
