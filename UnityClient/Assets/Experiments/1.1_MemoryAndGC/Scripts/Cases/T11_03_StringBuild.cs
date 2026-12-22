using System.Text;
using TechLab.Common;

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

        #region Bad (常见错误)

        public override void TickBad()
        {
            string text = string.Empty;
            for (int i = 0; i < Parts; i++)
                text = text + "item" + i + ",";
            _sink = text;
        }

        #endregion

        #region Good (教科书写法)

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
