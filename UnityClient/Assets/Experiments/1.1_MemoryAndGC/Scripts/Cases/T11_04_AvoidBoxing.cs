using System.Collections;
using System.Collections.Generic;
using TechLab.Common;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：把 int 放进「只接受 object」的容器。
    ///
    /// 痛点：<see cref="ArrayList"/>、非泛型接口、把值类型赋给 object，都会装箱。
    /// 每次装箱在托管堆上新建一个包装对象，取值时还要拆箱。
    ///
    /// 教科书写法：用 <see cref="List{T}"/> 这类泛型容器，值类型按原样存放。
    /// 边界：API 本身就要求 object（例如某些旧序列化入口）时，装箱省不掉，应把次数降下来。
    /// </summary>
    public sealed class T11_04_AvoidBoxing : TextbookCaseBase
    {
        private const int Count = 2000;
        private readonly ArrayList _boxed = new ArrayList(Count);
        private readonly List<int> _plain = new List<int>(Count);
        private int _sink;

        public override string Title { get { return "避免装箱"; } }
        public override string ProblemSummary
        {
            get { return "每帧把 2000 个 int 放进列表再读出来求和。B 用 ArrayList，A 用 List<int>。"; }
        }
        public override string GoodBenefit
        {
            get { return "List<int> 直接存整数，没有装箱对象。ArrayList 每放进一个 int 就分配一次包装，读取时再拆箱。"; }
        }
        public override string BadCaption { get { return "ArrayList 装箱"; } }
        public override string GoodCaption { get { return "List<int> 不装箱"; } }
        public override string GameUseCases
        {
            get { return "通用事件系统传递 int/float/Vector3 参数、属性系统黑板（Blackboard）存值类型、枚举做字典键。"; }
        }

        public override void Prepare() { }

        public override void Cleanup()
        {
            _boxed.Clear();
            _plain.Clear();
            _sink = 0;
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            _boxed.Clear();
            for (int i = 0; i < Count; i++) _boxed.Add(i);

            int sum = 0;
            for (int i = 0; i < _boxed.Count; i++) sum += (int)_boxed[i];
            _sink = sum;
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            _plain.Clear();
            for (int i = 0; i < Count; i++) _plain.Add(i);

            int sum = 0;
            for (int i = 0; i < _plain.Count; i++) sum += _plain[i];
            _sink = sum;
        }

        #endregion
    }
}
