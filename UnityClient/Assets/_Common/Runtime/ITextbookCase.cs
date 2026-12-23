namespace TechLab.Common
{
    /// <summary>切片主要靠哪一种方式把差异留在卡片上。</summary>
    public enum TextbookMetricKind
    {
        /// <summary>每帧跑同一段业务，比托管分配和这段业务的耗时。</summary>
        PerFrame = 0,
        /// <summary>准备阶段占用一份内存并保持，比快照差值。</summary>
        HoldMemory = 1,
    }

    /// <summary>
    /// 一个可单独阅读、单独运行的教科书切片。
    /// Bad 与 Good 必须完成同一件业务，差别只在写法。
    /// </summary>
    public interface ITextbookCase
    {
        string Title { get; }
        string ProblemSummary { get; }
        string GoodBenefit { get; }
        string BadCaption { get; }
        string GoodCaption { get; }
        string GameUseCases { get; }
        TextbookMetricKind MetricKind { get; }

        void Prepare();
        void TickBad();
        void TickGood();
        void Cleanup();

        /// <summary>卡片上的补充读数。没有则返回空串。</summary>
        string ExtraReadout(bool good);

        /// <summary>是否提供 OnGUI 原理可视化图解。</summary>
        bool HasVisual { get; }

        /// <summary>在给定区域内绘制该切片的原理可视化（仅在 OnGUI 调用，不影响性能采样）。</summary>
        void DrawVisual(UnityEngine.Rect rect, TextbookVisualContext ctx);
    }

    /// <summary>切片默认实现：补充读数为空，内存模式由子类覆盖。</summary>
    public abstract class TextbookCaseBase : ITextbookCase
    {
        public abstract string Title { get; }
        public abstract string ProblemSummary { get; }
        public abstract string GoodBenefit { get; }
        public abstract string BadCaption { get; }
        public abstract string GoodCaption { get; }

        public virtual string GameUseCases
        {
            get { return string.Empty; }
        }

        public virtual TextbookMetricKind MetricKind
        {
            get { return TextbookMetricKind.PerFrame; }
        }

        public abstract void Prepare();
        public abstract void TickBad();
        public abstract void TickGood();
        public abstract void Cleanup();

        public virtual string ExtraReadout(bool good)
        {
            return string.Empty;
        }

        public virtual bool HasVisual
        {
            get { return false; }
        }

        public virtual void DrawVisual(UnityEngine.Rect rect, TextbookVisualContext ctx) { }
    }
}
