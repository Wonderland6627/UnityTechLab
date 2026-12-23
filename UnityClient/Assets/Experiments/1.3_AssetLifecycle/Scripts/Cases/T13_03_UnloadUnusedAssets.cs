using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E13
{
    /// <summary>
    /// 切片：Resources.UnloadUnusedAssets 的职责边界。
    ///
    /// 痛点：动态创建了原生资源（如 Texture2D / Material / Mesh）后不显式 <c>Object.Destroy</c>，
    /// 而是把引用置 null 后频繁调用 <c>Resources.UnloadUnusedAssets()</c> 企图“顺手清理”。
    /// <c>UnloadUnusedAssets</c> 会遍历整个场景与托管堆的对象引用图，开销极高且异步滞后，
    /// 在战斗/UI 热路径里调用会造成明显卡顿。
    ///
    /// 推荐写法：明确边界——<c>UnloadUnusedAssets</c> 只用于切场景/加载界面等低频兜底；
    /// 已知生命周期的动态原生资源，用完立即显式 <c>Object.Destroy</c>。
    /// 游戏场景与例子：切关卡 Loading 界面统一兜底卸载 vs 战斗中动态贴图/截图/临时材质的即时释放。
    /// 边界：如果是通过 <c>Resources.Load</c> 加载的 Prefab 及其间接依赖的大量贴图/网格，
    /// 在整关结束、实例化对象全部销毁后，调用一次 <c>UnloadUnusedAssets</c> 是合理的。
    /// </summary>
    public sealed class T13_03_UnloadUnusedAssets : TextbookCaseBase
    {
        private const int BatchPerFrame = 8;
        private const int TexSize = 64;
        private const int UnloadIntervalFrames = 15;

        private readonly List<Texture2D> _tempBatch = new List<Texture2D>(BatchPerFrame);
        private int _frameCounter;
        private int _unloadCalls;
        private int _checksum;
        private AsyncOperation _pendingUnload;

        public override string Title { get { return "UnloadUnusedAssets 职责边界"; } }
        public override string ProblemSummary
        {
            get { return "每帧创建并使用 8 张临时纹理。B 只置 null 并周期性调用 Resources.UnloadUnusedAssets() 兜底，A 用完立即显式 Object.Destroy。"; }
        }
        public override string GoodBenefit
        {
            get { return "避免全场景对象图扫描带来的主线程卡顿，原生内存当帧归还，帧耗时平稳。"; }
        }
        public override string BadCaption { get { return "置 null + 频繁 UnloadUnusedAssets"; } }
        public override string GoodCaption { get { return "用完立即显式 Object.Destroy"; } }
        public override string GameUseCases
        {
            get { return "战斗/UI 热路径临时纹理释放 vs 切场景 Loading 界面统一调用 UnloadUnusedAssets 兜底。"; }
        }

        public override void Prepare()
        {
            Cleanup();
            _frameCounter = 0;
            _unloadCalls = 0;
            _checksum = 0;
        }

        public override void Cleanup()
        {
            for (int i = 0; i < _tempBatch.Count; i++)
            {
                if (_tempBatch[i] != null) Object.Destroy(_tempBatch[i]);
            }
            _tempBatch.Clear();
            _pendingUnload = null;
            _frameCounter = 0;
            _unloadCalls = 0;
            _checksum = 0;
        }

        public override string ExtraReadout(bool good)
        {
            return good
                ? ("UnloadUnusedAssets 次数：0  校验和：" + _checksum)
                : ("UnloadUnusedAssets 次数：" + _unloadCalls + "  校验和：" + _checksum);
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int frames = 10;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badCur = ctx.BadTime > 0f ? ((int)(ctx.BadTime * 5f) % frames) : -1;
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 置 null 等 UnloadUnusedAssets：全图扫描造成周期性尖峰卡顿", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < frames; i++)
            {
                bool spike = (i % 4) == 3;
                bool active = i == badCur;
                Color bg = spike
                    ? (active ? TextbookVisualGui.Bad : TextbookVisualGui.Warn)
                    : (active ? TextbookVisualGui.Blue : TextbookVisualGui.BgSlot);
                string txt = spike ? "全图扫描!" : ("帧" + (i + 1));
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, frames, 4f), bg, txt, !spike && !active);
            }

            int goodCur = ctx.GoodTime > 0f ? ((int)(ctx.GoodTime * 5f) % frames) : -1;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 显式 Object.Destroy：每帧即时释放，无全图扫描尖峰", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < frames; i++)
            {
                bool active = i == goodCur;
                Color bg = active ? TextbookVisualGui.Good : TextbookVisualGui.GoodSubtle;
                string txt = active ? "Destroy" : ("帧" + (i + 1));
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, frames, 4f), bg, txt, !active);
            }
        }

        #region Bad (基线写法)

        // 思路：创建临时 Texture2D 用完后只清空列表（置 null），不调 Destroy，
        // 而是每隔若干帧调用一次 Resources.UnloadUnusedAssets() 企图回收。
        // 每次触发都会扫描整个场景与托管对象图，导致明显帧耗时尖峰。
        public override void TickBad()
        {
            int sum = 0;
            for (int i = 0; i < BatchPerFrame; i++)
            {
                Texture2D tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
                _tempBatch.Add(tex);
                sum += tex.width + tex.height;
            }

            // 错误做法：仅丢弃托管引用，不显式 Destroy
            _tempBatch.Clear();
            _frameCounter++;

            if (_frameCounter % UnloadIntervalFrames == 0 && (_pendingUnload == null || _pendingUnload.isDone))
            {
                _pendingUnload = Resources.UnloadUnusedAssets();
                _unloadCalls++;
            }

            _checksum = sum;
        }

        #endregion

        #region Good (推荐写法)

        // 思路：对已知生命周期的临时原生资源，用完当帧立即显式 Object.Destroy，
        // 不在热路径调用 Resources.UnloadUnusedAssets()。
        public override void TickGood()
        {
            int sum = 0;
            for (int i = 0; i < BatchPerFrame; i++)
            {
                Texture2D tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
                _tempBatch.Add(tex);
                sum += tex.width + tex.height;
            }

            for (int i = 0; i < _tempBatch.Count; i++)
                Object.Destroy(_tempBatch[i]);
            _tempBatch.Clear();

            _checksum = sum;
        }

        #endregion
    }
}
