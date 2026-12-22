using TechLab.Common;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：短生命周期的字节缓冲。
    ///
    /// 痛点：每帧都要一块 128 字节的临时缓冲时，写成 <c>new byte[128]</c>。
    /// 业务结果一样，但每次都会在托管堆上多一块，随后只能等 GC 回收。
    ///
    /// 教科书写法：缓冲只创建一次，之后反复写入同一块。
    /// 边界：缓冲要交给别人长期持有、或每次长度都不同时，不能无脑复用同一块。
    /// </summary>
    public sealed class T11_01_ArrayReuse : TextbookCaseBase
    {
        private const int Operations = 2000;
        private readonly byte[] _reused = new byte[128];
        private object _sink;

        public override string Title { get { return "数组复用"; } }
        public override string ProblemSummary
        {
            get { return "每帧要写 2000 次 128 字节缓冲。B 每次新建数组，A 始终写同一块事先建好的数组。"; }
        }
        public override string GoodBenefit
        {
            get { return "采样期间不再产生新的托管块。分配从「次数 × 数组大小」变成接近 0，GC 也不再为这批临时数组工作。"; }
        }
        public override string BadCaption { get { return "每次 new byte[128]"; } }
        public override string GoodCaption { get { return "复用同一块缓冲"; } }
        public override string GameUseCases
        {
            get { return "网络协议收发包序列化缓冲、音频 PCM 采样缓冲、文件/存档流式读写临时块。"; }
        }

        public override void Prepare() { }

        public override void Cleanup()
        {
            _sink = null;
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            for (int i = 0; i < Operations; i++)
            {
                byte[] buffer = new byte[128];
                buffer[0] = (byte)(i & 255);
                _sink = buffer;
            }
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            for (int i = 0; i < Operations; i++)
            {
                _reused[0] = (byte)(i & 255);
                _sink = _reused;
            }
        }

        #endregion
    }
}
