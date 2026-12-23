using TechLab.Common;
using UnityEngine;

namespace TechLab.E12
{
    /// <summary>
    /// 切片：同一份数组的顺序访问与大步长跳访问（CPU 缓存局部性）。
    ///
    /// 痛点：数据总大小超过 L1/L2 缓存后，按大步长或散落指针跳跃读取，
    /// 每次取一个 4 字节整数都要把整条 64 字节缓存行拉进缓存，却只用其中 4 字节，硬件预取器也难以命中。
    ///
    /// 教科书写法：把热路径要连续遍历的数据紧密排布并按顺序读取，让每条缓存行和硬件预取器物尽其用。
    /// 游戏场景与例子：ECS / 数据导向设计（DoD）的紧凑组件数组、大规模弹幕/粒子系统的位置与速度更新（SoA 布局）、
    /// 网格顶点/骨骼矩阵批量蒙皮、二维地图按行主序（先 y 后 x）遍历而非按列跳着扫。
    /// 边界：数据总量很小（全部能常驻 L1 缓存）时，顺序与跳访问的差距会大幅缩小；
    /// 另外如果每个元素本身的计算量极大，瓶颈在算力而非内存带宽时，缓存未命中的占比也会下降。
    /// </summary>
    public sealed class T12_05_SequentialVsStrided : TextbookCaseBase
    {
        // 262,144 个 int = 1 MB，远超典型 L1 缓存（32~64 KB）
        private const int ElementCount = 1 << 18;
        private const int Mask = ElementCount - 1;
        // 步长 1031 为奇数，与 2^18 互质，保证精确访问每个元素恰好一次，且每次跨越 4 KB 以上
        private const int Stride = 1031;

        private int[] _data;
        private long _sum;

        public override string Title { get { return "顺序访问与跳访问"; } }
        public override string ProblemSummary
        {
            get { return "对同一块 1 MB 整型数组（262,144 个元素）全部求和。B 按大步长 1031 跳着读，A 按下标顺序读，求和结果完全一致。"; }
        }
        public override string GoodBenefit
        {
            get { return "顺序读取一次拉进 64 字节缓存行就能连续命中 16 个 int，并触发 CPU 硬件预取；跳访问几乎每次都在等内存。"; }
        }
        public override string BadCaption { get { return "步长 1031 跳访问（频繁 Cache Miss）"; } }
        public override string GoodCaption { get { return "顺序访问（吃满缓存行与预取）"; } }
        public override string GameUseCases
        {
            get { return "ECS 紧凑组件数组、大规模弹幕/粒子位置更新（SoA 布局）、二维网格按行主序遍历、批量骨骼蒙皮。"; }
        }

        public override void Prepare()
        {
            if (_data == null)
            {
                _data = new int[ElementCount];
                for (int i = 0; i < ElementCount; i++)
                    _data[i] = (i & 255) + 1;
            }
            _sum = 0;
        }

        public override void Cleanup()
        {
            _sum = 0;
        }

        public override string ExtraReadout(bool good)
        {
            return "求和结果：" + _sum;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int lines = 4;
            const int perLine = 8;
            const int total = lines * perLine;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            bool badActive = ctx.BadTime > 0f;
            int badIdx = badActive ? (((int)(ctx.BadTime * 8f) * 9) & (total - 1)) : -1;
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 跳访问（步长跨缓存行）：每次只用 64B 缓存行里的 1 格就跳走，频繁 Cache Miss",
                ctx.BadRunning, ctx.BadTime);
            DrawCacheLines(badArea, lines, perLine, badIdx, false);

            bool goodActive = ctx.GoodTime > 0f;
            int goodIdx = goodActive ? ((int)(ctx.GoodTime * 8f) % total) : -1;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 顺序访问（步长 1）：拉入 1 条 64B 缓存行后连续命中全部槽位，触发硬件预取",
                ctx.GoodRunning, ctx.GoodTime);
            DrawCacheLines(goodArea, lines, perLine, goodIdx, true);
        }

        private static void DrawCacheLines(Rect area, int lines, int perLine, int activeIdx, bool sequential)
        {
            int activeLine = activeIdx >= 0 ? activeIdx / perLine : -1;
            for (int l = 0; l < lines; l++)
            {
                Rect lineRect = TextbookVisualGui.SlotRect(area, l, lines, 8f);
                for (int c = 0; c < perLine; c++)
                {
                    int idx = l * perLine + c;
                    Color bg = TextbookVisualGui.BgSlot;
                    bool light = true;
                    string txt = "";

                    if (activeIdx >= 0 && !sequential)
                    {
                        if (idx == activeIdx) { bg = TextbookVisualGui.Bad; light = false; txt = "M"; }
                        else if (l == activeLine) bg = TextbookVisualGui.BadSubtle;
                    }
                    else if (activeIdx >= 0)
                    {
                        if (idx == activeIdx) { bg = TextbookVisualGui.Good; light = false; txt = "H"; }
                        else if (idx < activeIdx && l == activeLine) bg = TextbookVisualGui.GoodDim;
                        else if (l == activeLine) bg = TextbookVisualGui.GoodSubtle;
                        else if (l == (activeLine + 1) % lines) bg = TextbookVisualGui.BlueDim;
                    }

                    TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(lineRect, c, perLine, 2f), bg, txt, light);
                }
            }
        }

        #region Bad (常见错误)

        // 思路：每次按大步长 Stride(1031) 跳跃访问数组，并用掩码回绕；因 1031 与 2^18 互质，会精确遍历每个元素一次。
        // 求和结果与顺序遍历完全一致，但每次跨越 4 KB 以上，导致缓存行利用率和硬件预取命中率极低。
        public override void TickBad()
        {
            int[] data = _data;
            long sum = 0;
            int idx = 0;
            for (int i = 0; i < ElementCount; i++)
            {
                sum += data[idx];
                idx = (idx + Stride) & Mask;
            }
            _sum = sum;
        }

        #endregion

        #region Good (教科书写法)

        // 思路：保持与 TickBad 完全对称的循环结构，仅把步长改为 1 顺序读取。
        // 每次拉入 64 字节缓存行可连续命中 16 个 int，并充分触发 CPU 硬件预取器，显著减少等内存的时间。
        public override void TickGood()
        {
            int[] data = _data;
            long sum = 0;
            int idx = 0;
            for (int i = 0; i < ElementCount; i++)
            {
                sum += data[idx];
                idx = (idx + 1) & Mask;
            }
            _sum = sum;
        }

        #endregion
    }
}
