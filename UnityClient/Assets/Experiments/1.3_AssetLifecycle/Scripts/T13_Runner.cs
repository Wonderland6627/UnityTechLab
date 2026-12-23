using TechLab.Common;

namespace TechLab.E13
{
    /// <summary>1.3 的场景入口：注册本专题全部对比切片。</summary>
    public sealed class T13_Runner : TextbookCompareRunner
    {
        protected override string TopicTitle
        {
            get { return "1.3  资源加载与卸载"; }
        }

        protected override ITextbookCase[] CreateCases()
        {
            return new ITextbookCase[]
            {
                new T13_01_ResourcesLoadUnload(),
                new T13_02_RefCountLifecycle(),
                new T13_03_UnloadUnusedAssets(),
                new T13_04_NativeLeakRepro(),
            };
        }
    }
}
