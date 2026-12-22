using TechLab.Common;

namespace TechLab.E11
{
    /// <summary>1.1 的场景入口：注册本专题全部教科书切片。</summary>
    public sealed class T11_Runner : TextbookCompareRunner
    {
        protected override string TopicTitle
        {
            get { return "1.1  内存与 GC"; }
        }

        protected override ITextbookCase[] CreateCases()
        {
            return new ITextbookCase[]
            {
                new T11_01_ArrayReuse(),
                new T11_02_ObjectPool(),
                new T11_03_StringBuild(),
                new T11_04_AvoidBoxing(),
                new T11_05_AvoidClosure(),
                new T11_06_GetComponentsNonAlloc(),
                new T11_07_ObjectCostLadder(),
                new T11_08_LinqHotPath(),
                new T11_09_CoroutineIterator(),
                new T11_10_CompareTag(),
                new T11_11_EventRetention(),
            };
        }
    }
}
