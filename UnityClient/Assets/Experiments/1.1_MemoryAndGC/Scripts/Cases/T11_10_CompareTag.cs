using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：每帧反复判断一个物体的标签。
    ///
    /// 痛点：读 <c>.tag</c> 再和字符串比较会产生托管字符串。判断做一两次看不出来，
    /// 放进每帧、每个物体的碰撞或触发回调里，分配就成批出现。
    ///
    /// 教科书写法：用 <c>CompareTag</c> 直接在原生侧比较，不取字符串出来。
    /// 边界：真的需要标签字符串本身（拼接日志、查表）时再读 .tag，判断身份一律用 CompareTag。
    /// </summary>
    public sealed class T11_10_CompareTag : TextbookCaseBase
    {
        private const int Checks = 4000;
        private GameObject _probe;
        private int _hits;

        public override string Title { get { return "标签比较"; } }
        public override string ProblemSummary
        {
            get { return "每帧判断同一个物体是不是 Player，共判断 4000 次。B 读 .tag 再比字符串，A 用 CompareTag。"; }
        }
        public override string GoodBenefit
        {
            get { return "CompareTag 不把标签取成托管字符串。B 每次读取都可能新建一个字符串，判断次数一多就变成每帧分配。"; }
        }
        public override string BadCaption { get { return ".tag == \"Player\""; } }
        public override string GoodCaption { get { return "CompareTag(\"Player\")"; } }
        public override string GameUseCases
        {
            get { return "OnTriggerEnter / OnCollisionEnter 碰撞判定阵营、射线检测识别命中目标、子弹命中过滤。"; }
        }

        public override void Prepare()
        {
            if (_probe != null) return;
            _probe = new GameObject("T11_TagProbe");
            _probe.tag = "Player";
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 8;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badCur = ctx.BadTime <= 0f ? 0 : (((int)(ctx.BadTime * 6f) % slots) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B .tag == \"Player\"：每次跨边界读取 .tag 都在托管堆新建 string 副本", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < badCur;
                Color bg = !on ? TextbookVisualGui.BgSlot : (i == badCur - 1 ? TextbookVisualGui.Bad : TextbookVisualGui.BadDim);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 4f), bg, on ? "\"Player\"" : "", !on || i < badCur - 1);
            }

            bool goodOn = ctx.GoodTime > 0f;
            int checks = (int)(ctx.GoodTime * 12f);
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A CompareTag(\"Player\")：直接在引擎原生侧比对，不导出托管字符串", ctx.GoodRunning, ctx.GoodTime);
            TextbookVisualGui.DrawCell(new Rect(goodArea.x, goodArea.y, goodArea.width * 0.5f, goodArea.height),
                goodOn ? TextbookVisualGui.Good : TextbookVisualGui.GoodSubtle,
                "原生侧直接比较（已完成 " + checks + " 轮，托管堆 0 新增）", !goodOn);
        }

        public override void Cleanup()
        {
            _hits = 0;
            if (_probe == null) return;
            Object.Destroy(_probe);
            _probe = null;
        }

        #region Bad (常见错误)

        // 思路：通过 _probe.tag 从原生侧取出托管 string 再做 == 比较。
        // 判断结果正确，但每次读 .tag 都可能产生新的托管字符串分配，高频碰撞/射线判定时会放大成每帧 GC 压力。
        public override void TickBad()
        {
            if (_probe == null) return;

            int hits = 0;
            for (int i = 0; i < Checks; i++)
            {
                if (_probe.tag == "Player") hits++;
            }
            _hits = hits;
        }

        #endregion

        #region Good (教科书写法)

        // 思路：调用 CompareTag("Player") 直接在引擎原生侧比对标签，不向托管堆导出字符串。
        // 判断结果与 == 完全一致，且全程零分配。
        public override void TickGood()
        {
            if (_probe == null) return;

            int hits = 0;
            for (int i = 0; i < Checks; i++)
            {
                if (_probe.CompareTag("Player")) hits++;
            }
            _hits = hits;
        }

        #endregion
    }
}
