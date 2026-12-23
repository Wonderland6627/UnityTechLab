using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：高频出生、用完即弃的普通 C# 对象。
    ///
    /// 痛点：子弹、飘字、临时事件参数每帧 new，用完丢给 GC。
    /// 对象本身不大，次数一高，托管分配和回收就会叠在帧时间上。
    ///
    /// 教科书写法：对象池借出、用完归还，稳定后不再 new。
    /// 边界：对象很少、生命周期很长，或归还后状态很难清干净时，池化的收益小、出错成本高。
    /// </summary>
    public sealed class T11_02_ObjectPool : TextbookCaseBase
    {
        private const int Count = 400;
        private readonly AgentPool _pool = new AgentPool(Count);
        private readonly List<Agent> _live = new List<Agent>(Count);
        private object _sink;

        public override string Title { get { return "对象池"; } }
        public override string ProblemSummary
        {
            get { return "每帧创建 400 个临时对象，用完就丢掉。B 每次 new，A 从池里借出再归还。"; }
        }
        public override string GoodBenefit
        {
            get { return "池预热之后，借还不再分配新对象。省下的是反复创建和随后的 GC，不是对象本身变小了。"; }
        }
        public override string BadCaption { get { return "每帧 new 对象"; } }
        public override string GoodCaption { get { return "对象池借还"; } }
        public override string GameUseCases
        {
            get { return "弹幕子弹与命中特效、战斗伤害飘字、高频派发的技能/伤害事件参数对象。"; }
        }

        public override void Prepare()
        {
            _pool.Prewarm(Count);
        }

        public override void Cleanup()
        {
            ReleaseLive();
            _sink = null;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 10;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badStep = ctx.BadTime <= 0f ? 0 : (((int)(ctx.BadTime * 7f) % slots) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 每帧 new 对象：新建 → 用完即弃 → 变成托管堆垃圾等待 GC", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                bool born = i < badStep;
                Color bg = !born ? TextbookVisualGui.BgSlot : (i == badStep - 1 ? TextbookVisualGui.Bad : TextbookVisualGui.BadDim);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 4f), bg,
                    !born ? "" : (i == badStep - 1 ? "new" : "垃圾"), !born || i < badStep - 1);
            }

            bool goodActive = ctx.GoodTime > 0f;
            int phase = goodActive ? ((int)(ctx.GoodTime * 4f) % 2) : -1;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 对象池借还：预热槽位在「借出(蓝) ↔ 归还(青)」间循环复用，零新建", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < slots; i++)
            {
                bool borrowed = goodActive && ((i + phase) % 2 == 0);
                Color bg = !goodActive ? TextbookVisualGui.GoodSubtle : (borrowed ? TextbookVisualGui.Blue : TextbookVisualGui.Good);
                string txt = !goodActive ? ("池#" + i) : (borrowed ? "借出" : "归还");
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, slots, 4f), bg, txt, !goodActive);
            }
        }

        #region Bad (常见错误)

        // 思路：每帧直接 new 出 400 个临时对象，用完后直接丢弃等待 GC 回收。
        // 逻辑简单正确，但高频创建会持续推高托管堆分配速率。
        public override void TickBad()
        {
            for (int i = 0; i < Count; i++)
            {
                Agent agent = new Agent();
                agent.Spawn(i);
                _sink = agent;
            }
        }

        #endregion

        #region Good (教科书写法)

        // 思路：从 Prepare 阶段预热好的对象池中借出对象，使用完毕后统一归还入池。
        // 池容量稳定后不再产生新对象分配，把“反复 new + GC”换成“重置并复用”。
        public override void TickGood()
        {
            ReleaseLive();
            for (int i = 0; i < Count; i++)
            {
                Agent agent = _pool.Get();
                agent.Spawn(i);
                _live.Add(agent);
            }
        }

        #endregion

        private void ReleaseLive()
        {
            for (int i = 0; i < _live.Count; i++) _pool.Release(_live[i]);
            _live.Clear();
        }

        private sealed class Agent
        {
            public int Id;
            public float Life;

            public void Spawn(int id)
            {
                Id = id;
                Life = 1f;
            }

            public void Reset()
            {
                Id = 0;
                Life = 0f;
            }
        }

        /// <summary>只服务这一个切片的最小对象池。Get 在池空时才 new。</summary>
        private sealed class AgentPool
        {
            private readonly Stack<Agent> _stack;

            public AgentPool(int capacity)
            {
                _stack = new Stack<Agent>(capacity);
            }

            public void Prewarm(int count)
            {
                while (_stack.Count < count) _stack.Push(new Agent());
            }

            public Agent Get()
            {
                return _stack.Count > 0 ? _stack.Pop() : new Agent();
            }

            public void Release(Agent item)
            {
                item.Reset();
                _stack.Push(item);
            }
        }
    }
}
