using System;
using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：临时订阅事件后忘了注销。
    ///
    /// 痛点：每次处理前 <c>+=</c> 一个新订户，却不在用完后 <c>-=</c>。
    /// 订户会被发布者的调用列表一直引用，托管对象滞留在堆上收不走，
    /// 后续每次发布还要把全部旧订户多调用一遍，分配之外还多出重复处理。
    ///
    /// 教科书写法：订阅一次，并在清理时成对注销。临时订阅也要在那次用完后立刻 -=。
    /// 边界：发布者与订户同生同死、且只发布一次的短流程，滞留不明显；但规则仍是成对。
    /// 本切片演示时 B 会不断累积订户，停止或切到 A 都会在 Cleanup 里把 B 的订阅全部注销。
    /// </summary>
    public sealed class T11_11_EventRetention : TextbookCaseBase
    {
        private const int Messages = 12;
        private readonly Publisher _publisher = new Publisher();
        private readonly List<Action<int>> _leaked = new List<Action<int>>(8192);
        private int _lastMessage;
        private int _sink;
        private bool _goodSubscribed;

        public override string Title { get { return "事件订阅滞留"; } }
        public override string ProblemSummary
        {
            get { return "每帧依次发布 12 条消息。B 每次发布前新订一个处理者却不注销，订户越积越多；A 只在运行后订阅一次，清理时成对注销。两边的最后一条消息相同，B 的重复调用却逐帧变多。"; }
        }
        public override string GoodBenefit
        {
            get { return "处理者只订阅一次，不会被调用列表越拖越多。省下的是每次 += 的委托与数组分配，也避免同一条消息被旧订户重复处理。"; }
        }
        public override string BadCaption { get { return "只订阅、不注销"; } }
        public override string GoodCaption { get { return "订阅一次、成对注销"; } }
        public override string GameUseCases
        {
            get { return "UI 面板开关监听全局事件总线、角色/怪物销毁时注销战斗广播、切场景后旧面板被静态事件拉住不释放。"; }
        }

        public override void Prepare()
        {
            _leaked.Clear();
            _lastMessage = 0;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 10;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int leaked = ctx.BadTime <= 0f ? 0 : Mathf.Min(slots, (int)(ctx.BadTime * 4f) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 只 += 不 -=：订户不断滞留（当前 " + leaked + " 个），每次发布都重复触发全部旧订户", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < leaked;
                Color bg = !on ? TextbookVisualGui.BgSlot : (i == leaked - 1 ? TextbookVisualGui.Bad : TextbookVisualGui.Warn);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 4f), bg, on ? ("订户#" + (i + 1)) : "", !on);
            }

            bool goodOn = ctx.GoodTime > 0f;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 订阅一次、清理时 -=：调用列表始终只有 1 个订户，无泄漏无重复触发", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < slots; i++)
            {
                bool first = i == 0;
                Color bg = first ? (goodOn ? TextbookVisualGui.Good : TextbookVisualGui.GoodSubtle) : TextbookVisualGui.BgDark;
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, slots, 4f), bg,
                    first ? "唯一订户" : "", !first || !goodOn);
            }
        }

        public override void Cleanup()
        {
            for (int i = 0; i < _leaked.Count; i++)
                _publisher.Message -= _leaked[i];
            _leaked.Clear();
            _sink = 0;
            _lastMessage = 0;

            if (!_goodSubscribed) return;
            _publisher.Message -= OnMessage;
            _goodSubscribed = false;
        }

        public override string ExtraReadout(bool good)
        {
            int count = _publisher.SubscriberCount;
            return good ? "当前订户 " + count + "（只订一次）" : "当前订户 " + count + "（逐帧累积）";
        }

        #region Bad (常见错误)

        // 思路：每次发布前都 += 新订户但从不 -= 注销，导致发布者的调用列表无限增长。
        // 注意：这不仅是性能问题，还属于生命周期管理错误——旧订户滞留无法释放，且每条消息会被重复处理越来越多次。
        public override void TickBad()
        {
            for (int i = 0; i < Messages; i++)
            {
                Action<int> handler = OnMessage;
                _publisher.Message += handler;
                _leaked.Add(handler);
                _publisher.Publish(i);
            }
            _sink = _lastMessage;
        }

        #endregion

        #region Good (教科书写法)

        // 思路：运行期间只订阅一次，直接复用该订户接收全部消息，并在 Cleanup 时成对 -= 注销。
        // 既避免每帧 += 产生委托与数组分配，也保证每条消息只被处理一次、无对象滞留。
        public override void TickGood()
        {
            if (!_goodSubscribed)
            {
                _publisher.Message += OnMessage;
                _goodSubscribed = true;
            }

            for (int i = 0; i < Messages; i++)
                _publisher.Publish(i);
            _sink = _lastMessage;
        }

        #endregion

        private void OnMessage(int value)
        {
            _lastMessage = value;
        }

        private sealed class Publisher
        {
            public event Action<int> Message;

            public int SubscriberCount
            {
                get { return Message == null ? 0 : Message.GetInvocationList().Length; }
            }

            public void Publish(int value)
            {
                if (Message == null) return;
                Message(value);
            }
        }
    }
}
