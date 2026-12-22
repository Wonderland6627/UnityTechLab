using TechLab.Common;

namespace TechLab.E12
{
    /// <summary>1.2 的场景入口：注册本专题全部教科书切片。</summary>
    public sealed class T12_Runner : TextbookCompareRunner
    {
        protected override string TopicTitle
        {
            get { return "1.2  容器与缓存"; }
        }

        protected override ITextbookCase[] CreateCases()
        {
            return new ITextbookCase[]
            {
                new T12_01_ListCapacity(),
                new T12_02_DictionaryLookup(),
                new T12_03_RingBuffer(),
                new T12_04_LruCache(),
                new T12_05_SequentialVsStrided(),
            };
        }
    }
}
