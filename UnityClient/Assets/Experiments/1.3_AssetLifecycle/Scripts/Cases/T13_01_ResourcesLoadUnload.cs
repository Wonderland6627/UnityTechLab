using TechLab.Common;
using UnityEngine;

namespace TechLab.E13
{
    /// <summary>
    /// 切片：Resources.Load 的缓存复用与成对卸载。
    ///
    /// 痛点：在热路径里反复调用 <c>Resources.Load</c> 并立刻 <c>Resources.UnloadAsset</c>（或不缓存反复查路径），
    /// 每次都要走 Resources 路径表查找、原生资产反序列化与托管字符串/包装对象分配。
    ///
    /// 推荐写法：首次加载后缓存资产引用（及解析结果），使用期间直接复用；
    /// 仅在生命周期结束时成对调用 <c>Resources.UnloadAsset</c> 释放原生数据。
    /// 游戏场景与例子：配置表/本地化文本读取、高频弹出的提示音效/图标加载、角色技能表/装备表查表。
    /// 边界：对于体积极大且整局只用一次的资源（如一次性过场大图），用完后应及时卸载，
    /// 不必常驻缓存；另外 <c>Resources.UnloadAsset</c> 不能直接卸载 GameObject/Component。
    /// </summary>
    public sealed class T13_01_ResourcesLoadUnload : TextbookCaseBase
    {
        private const string ResourcePath = "T13_SampleConfig";
        private const int ReadsPerFrame = 64;

        private TextAsset _cachedAsset;
        private string _cachedText;
        private int _loadCalls;
        private int _checksum;

        public override string Title { get { return "Resources 加载与成对卸载"; } }
        public override string ProblemSummary
        {
            get { return "每帧读取 64 次 Resources 配置文本并计算校验和。B 每次都 Resources.Load 再 UnloadAsset，A 首次加载后缓存复用，退出时成对卸载。"; }
        }
        public override string GoodBenefit
        {
            get { return "热路径零 IO/反序列化与零托管字符串分配，把加载成本摊平到生命周期首尾各一次。"; }
        }
        public override string BadCaption { get { return "每次 Load + UnloadAsset"; } }
        public override string GoodCaption { get { return "缓存复用 + 退出时成对卸载"; } }
        public override string GameUseCases
        {
            get { return "配置表/本地化文本读取、高频音效或图标加载、UI 面板重复打开时的静态资产复用。"; }
        }

        public override void Prepare()
        {
            ReleaseCached();
            _loadCalls = 0;
            _checksum = 0;
        }

        public override void Cleanup()
        {
            ReleaseCached();
            _loadCalls = 0;
            _checksum = 0;
        }

        public override string ExtraReadout(bool good)
        {
            return "累计 Load 次数：" + _loadCalls + "  校验和：" + _checksum;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int steps = 8;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            int badStep = ctx.BadTime > 0f ? ((int)(ctx.BadTime * 4f) % steps) : -1;
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 每次读取都 Load -> 读取 -> UnloadAsset（反复解析路径与反序列化）", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < steps; i++)
            {
                bool active = i == badStep;
                Color bg = active ? TextbookVisualGui.Bad : (i < badStep ? TextbookVisualGui.BadDim : TextbookVisualGui.BgSlot);
                string txt = active ? "Load+Unload" : ("读#" + (i + 1));
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, steps, 4f), bg, txt, !active);
            }

            int goodStep = ctx.GoodTime > 0f ? ((int)(ctx.GoodTime * 4f) % steps) : -1;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 首次 Load 进缓存 -> 热路径直接复用 -> Cleanup 成对 UnloadAsset", ctx.GoodRunning, ctx.GoodTime);
            for (int i = 0; i < steps; i++)
            {
                bool isFirst = i == 0;
                bool active = i == goodStep;
                Color bg = isFirst
                    ? TextbookVisualGui.Blue
                    : (active ? TextbookVisualGui.Good : TextbookVisualGui.GoodSubtle);
                string txt = isFirst ? "首次Load" : (active ? "缓存命中" : "复用");
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(goodArea, i, steps, 4f), bg, txt, !active && !isFirst);
            }
        }

        #region Bad (基线写法)

        // 思路：每次业务需要配置时都直接 Resources.Load，用完立刻 UnloadAsset。
        // 虽然没有泄漏，但在高频路径里反复触发路径查找、原生资源重载和 TextAsset.text 字符串分配。
        public override void TickBad()
        {
            int sum = 0;
            for (int i = 0; i < ReadsPerFrame; i++)
            {
                TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
                _loadCalls++;
                if (asset == null) continue;

                sum += ComputeChecksum(asset.text);
                Resources.UnloadAsset(asset);
            }
            _checksum = sum;
        }

        #endregion

        #region Good (推荐写法)

        // 思路：首次使用时加载并缓存 TextAsset 与文本，后续热路径直接读取缓存，
        // 在 Cleanup() 时成对调用 Resources.UnloadAsset，既无重复加载也无资源泄漏。
        public override void TickGood()
        {
            if (_cachedAsset == null)
            {
                _cachedAsset = Resources.Load<TextAsset>(ResourcePath);
                _loadCalls++;
                _cachedText = _cachedAsset != null ? _cachedAsset.text : string.Empty;
            }

            if (string.IsNullOrEmpty(_cachedText))
            {
                _checksum = 0;
                return;
            }

            int sum = 0;
            for (int i = 0; i < ReadsPerFrame; i++)
                sum += ComputeChecksum(_cachedText);

            _checksum = sum;
        }

        #endregion

        private void ReleaseCached()
        {
            if (_cachedAsset != null)
            {
                Resources.UnloadAsset(_cachedAsset);
                _cachedAsset = null;
            }
            _cachedText = null;
        }

        private static int ComputeChecksum(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int h = text.Length;
            for (int i = 0; i < text.Length; i += 7)
                h = (h * 31) ^ text[i];
            return h;
        }
    }
}
