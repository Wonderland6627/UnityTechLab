using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;
using UnityEngine.Profiling;

namespace TechLab.E13
{
    /// <summary>
    /// 切片：原生资源泄漏复现（new Texture2D 不销毁）。
    ///
    /// 痛点：在 C# 里 <c>new Texture2D(...)</c> 并在用完后丢弃 C# 引用，
    /// 很多初学者以为托管 GC 会帮着把贴图收走。实际上 C# 包装对象很小，
    /// 真正占大头的像素数据在 C++ 原生内存 / 显存里，不显式 <c>Object.Destroy</c> 就会持续泄漏，
    /// 直到 OOM 闪退。
    ///
    /// 推荐写法：高频更新的动态纹理应预分配并复用同一张 <c>Texture2D</c>（或在不再需要时成对 <c>Object.Destroy</c>）。
    /// 游戏场景与例子：玩家头像裁剪、运行时小地图/战争迷雾贴图更新、截图预览、动态合图与变色材质。
    /// 边界：本切片为了防止把 Unity Editor 跑崩，内部悄悄记录了 B 泄漏出来的纹理并在 <c>Cleanup</c> 时统一兜底销毁；
    /// 真实项目里没人替你兜底，泄漏会一直留到切场景调用 <c>UnloadUnusedAssets</c> 或进程被系统杀掉。
    /// </summary>
    public sealed class T13_04_NativeLeakRepro : TextbookCaseBase
    {
        private const int TexSize = 128;
        private const int MaxTrackedLeak = 240;

        private readonly List<Texture2D> _leakedForSafeCleanup = new List<Texture2D>(MaxTrackedLeak);
        private Texture2D _reusedTex;
        private long _nativeBytes;
        private int _aliveCount;
        private int _checksum;

        public override string Title { get { return "原生资源泄漏复现"; } }
        public override string ProblemSummary
        {
            get { return "每帧准备一张 128×128 RGBA32 动态纹理。B 每帧 new Texture2D 却不 Destroy，原生内存持续攀升；A 预分配并复用同一张纹理，退出时成对销毁。"; }
        }
        public override string GoodBenefit
        {
            get { return "原生内存/显存恒定只占 1 张纹理（约 64 KB），彻底杜绝随着游玩时长不断上涨的隐性泄漏。"; }
        }
        public override string BadCaption { get { return "每帧 new Texture2D 不 Destroy"; } }
        public override string GoodCaption { get { return "预分配并复用单张纹理"; } }
        public override string GameUseCases
        {
            get { return "战争迷雾/小地图动态贴图、玩家头像裁剪、截图预览、运行时实例化 Material（renderer.material）未销毁。"; }
        }

        public override void Prepare()
        {
            Cleanup();
        }

        public override void Cleanup()
        {
            for (int i = 0; i < _leakedForSafeCleanup.Count; i++)
            {
                if (_leakedForSafeCleanup[i] != null) Object.Destroy(_leakedForSafeCleanup[i]);
            }
            _leakedForSafeCleanup.Clear();

            if (_reusedTex != null)
            {
                Object.Destroy(_reusedTex);
                _reusedTex = null;
            }

            _nativeBytes = 0;
            _aliveCount = 0;
            _checksum = 0;
        }

        public override string ExtraReadout(bool good)
        {
            double mb = _nativeBytes / (1024.0 * 1024.0);
            return "存活纹理：" + _aliveCount + " 张  估算原生内存：" + mb.ToString("F2") + " MB  校验和：" + _checksum;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int slots = 10;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int leaked = ctx.BadTime <= 0f ? 0 : Mathf.Min(slots, (int)(ctx.BadTime * 4f) + 1);
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 每帧 new Texture2D 不 Destroy：原生像素缓冲不断堆积，托管 GC 收不走", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < slots; i++)
            {
                bool on = i < leaked;
                Color bg = !on ? TextbookVisualGui.BgSlot : (i == leaked - 1 ? TextbookVisualGui.Bad : TextbookVisualGui.Warn);
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, slots, 4f), bg, on ? ("泄漏#" + (i + 1)) : "", !on);
            }

            bool goodOn = ctx.GoodTime > 0f;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 预分配并复用单张 Texture2D：原生内存恒定 1 份，Cleanup 成对 Destroy", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < slots; i++)
            {
                bool first = i == 0;
                Color bg = first ? (goodOn ? TextbookVisualGui.Good : TextbookVisualGui.GoodSubtle) : TextbookVisualGui.BgDark;
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, slots, 4f), bg,
                    first ? "复用纹理" : "", !first || !goodOn);
            }
        }

        #region Bad (基线写法)

        // 思路：每帧新建一张 128×128 Texture2D 却不调用 Object.Destroy。
        // 即使托管引用被覆盖，原生层纹理依旧存活（这里仅用上限列表兜底，防止把 Editor 跑崩）。
        public override void TickBad()
        {
            Texture2D tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
            tex.name = "T13_LeakedTex";

            if (_leakedForSafeCleanup.Count < MaxTrackedLeak)
            {
                _leakedForSafeCleanup.Add(tex);
                _nativeBytes += Profiler.GetRuntimeMemorySizeLong(tex);
                _aliveCount = _leakedForSafeCleanup.Count;
            }
            else
            {
                // 达到安全演示上限后立即销毁新纹理，避免长时间挂机把 Editor 内存撑爆
                Object.Destroy(tex);
            }

            _checksum = TexSize * TexSize;
        }

        #endregion

        #region Good (推荐写法)

        // 思路：首次创建并缓存一张 Texture2D，后续每帧直接复用该纹理，
        // 退出时在 Cleanup() 中成对 Object.Destroy，原生内存始终恒定。
        public override void TickGood()
        {
            if (_reusedTex == null)
            {
                _reusedTex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
                _reusedTex.name = "T13_ReusedTex";
                _nativeBytes = Profiler.GetRuntimeMemorySizeLong(_reusedTex);
                _aliveCount = 1;
            }

            _checksum = _reusedTex.width * _reusedTex.height;
        }

        #endregion
    }
}
