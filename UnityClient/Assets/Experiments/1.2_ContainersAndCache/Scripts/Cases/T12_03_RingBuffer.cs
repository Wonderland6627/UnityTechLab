using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E12
{
    /// <summary>
    /// 切片：固定窗口历史记录用环形缓冲替代 <c>List.RemoveAt(0)</c>。
    ///
    /// 痛点：保留最近 256 条采样/日志/输入历史，新记录进来时往 <c>List&lt;int&gt;</c> 末尾 <c>Add</c>，
    /// 满容量就 <c>RemoveAt(0)</c>。每次删头部都要把后面 255 个元素整体前移一格，复杂度 O(N)。
    ///
    /// 教科书写法：固定长度数组加写入游标（环形缓冲），覆盖最老槽位后游标回绕，入队 O(1)、零分配。
    /// 游戏场景与例子：动作/格斗游戏的输入缓冲与指令历史、FPS 延迟补偿/回滚（最近 1~2 秒位置快照）、
    /// 帧耗时滑动窗口统计（如本工程的耗时波形）、战斗伤害/聊天滚动日志、刀光拖尾顶点队列。
    /// 边界：需要在中间任意位置插入或删除，或者窗口容量频繁动态伸缩时，环形缓冲不合适。
    /// </summary>
    public sealed class T12_03_RingBuffer : TextbookCaseBase
    {
        private const int WindowSize = 256;
        private const int WindowMask = WindowSize - 1;
        private const int PushesPerFrame = 8000;

        private readonly List<int> _badWindow = new List<int>(WindowSize);
        private readonly int[] _ring = new int[WindowSize];
        private int _ringHead;
        private int _ringCount;
        private int _sampleSeq;
        private int _windowSum;

        public override string Title { get { return "环形缓冲"; } }
        public override string ProblemSummary
        {
            get { return "维护最近 256 条采样窗口，每帧写入 8000 条新数据并维持窗口总和。B 满后 RemoveAt(0)，A 用数组游标覆盖。"; }
        }
        public override string GoodBenefit
        {
            get { return "环形缓冲写入始终只改一个槽位并前移游标，省掉每次 RemoveAt(0) 的整段数组搬移。"; }
        }
        public override string BadCaption { get { return "List 满后 RemoveAt(0)"; } }
        public override string GoodCaption { get { return "定长数组 + 游标回绕 O(1)"; } }
        public override string GameUseCases
        {
            get { return "动作游戏输入缓冲、FPS 回滚/延迟补偿位置快照、帧耗时滑动窗口（如本页波形）、战斗滚动日志。"; }
        }

        public override void Prepare()
        {
            _badWindow.Clear();
            System.Array.Clear(_ring, 0, _ring.Length);
            _ringHead = 0;
            _ringCount = 0;
            _sampleSeq = 0;
            _windowSum = 0;
        }

        public override void Cleanup()
        {
            _badWindow.Clear();
        }

        public override string ExtraReadout(bool good)
        {
            return "窗口总和：" + _windowSum;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 8;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badStep = (int)(ctx.BadTime * 3f);
            bool badActive = ctx.BadTime > 0f;
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B List.RemoveAt(0)：删队首后，其余 7 格每次整体前移（← 橙色搬移开销 O(N)）",
                ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                int val = badStep + i;
                Color bg = !badActive
                    ? TextbookVisualGui.BgSlot
                    : (i == 0 ? TextbookVisualGui.Bad : (i == slots - 1 ? TextbookVisualGui.Blue : TextbookVisualGui.Warn));
                string tag = !badActive ? ("#" + i) : (i == 0 ? ("删 " + val) : (i == slots - 1 ? ("新 " + val) : ("← " + val)));
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 6f), bg, tag, !badActive);
            }

            int goodStep = (int)(ctx.GoodTime * 3f);
            bool goodActive = ctx.GoodTime > 0f;
            int writeSlot = goodStep % slots;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 环形缓冲：游标 Head=" + (goodActive ? writeSlot.ToString() : "-") + " 直接覆盖最老槽位，其余 7 格不动  O(1)",
                ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < slots; i++)
            {
                bool isHead = goodActive && i == writeSlot;
                Color bg = isHead ? TextbookVisualGui.Good : TextbookVisualGui.BgSlot;
                string tag = isHead ? ("Head 写#" + (goodStep + slots - 1)) : ("槽 " + i);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, slots, 6f), bg, tag, !isHead);
            }
        }

        #region Bad (常见错误)

        // 思路：用 List 维护最近 WindowSize 条记录，满容量时先扣除队首值并 RemoveAt(0)，再把新值 Add 到队尾。
        // 窗口内容与总和完全正确，但每次 RemoveAt(0) 都会把后面 255 个元素整体前移一格，复杂度 O(N)。
        public override void TickBad()
        {
            int sum = _windowSum;
            for (int i = 0; i < PushesPerFrame; i++)
            {
                int value = (_sampleSeq++ * 13) & 1023;
                if (_badWindow.Count == WindowSize)
                {
                    sum -= _badWindow[0];
                    _badWindow.RemoveAt(0);
                }
                _badWindow.Add(value);
                sum += value;
            }
            _windowSum = sum;
        }

        #endregion

        #region Good (教科书写法)

        // 思路：用定长数组 + 写入游标 _ringHead 实现环形缓冲；满容量时直接扣除并覆盖 _ringHead 处的最老元素，
        // 再用位掩码 (& WindowMask) 将游标回绕。全程不搬移数组，单次写入严格 O(1) 且零分配。
        public override void TickGood()
        {
            int sum = _windowSum;
            for (int i = 0; i < PushesPerFrame; i++)
            {
                int value = (_sampleSeq++ * 13) & 1023;
                if (_ringCount == WindowSize)
                    sum -= _ring[_ringHead];
                else
                    _ringCount++;

                _ring[_ringHead] = value;
                _ringHead = (_ringHead + 1) & WindowMask;
                sum += value;
            }
            _windowSum = sum;
        }

        #endregion
    }
}
