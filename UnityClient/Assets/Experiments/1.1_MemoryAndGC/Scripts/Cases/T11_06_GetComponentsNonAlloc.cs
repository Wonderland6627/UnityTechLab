using System.Collections.Generic;
using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：读取一个物体上的全部组件。
    ///
    /// 痛点：<c>GetComponents&lt;T&gt;()</c> 每次都返回一个新数组。
    /// 放在 Update 里对很多物体调用时，托管分配来自这个返回数组，而不是组件本身。
    ///
    /// 教科书写法：准备一个 <see cref="List{T}"/>，调用 <c>GetComponents(list)</c>。
    /// Unity 会先清空再填入，列表容量稳定后不再为结果数组分配。
    /// 边界：只在启动时取一次，数组分配可以忽略。不要把返回的列表再存给别人长期改。
    /// </summary>
    public sealed class T11_06_GetComponentsNonAlloc : TextbookCaseBase
    {
        private const int Repeats = 200;
        private readonly List<Component> _buffer = new List<Component>(8);
        private GameObject _probe;
        private object _sink;

        public override string Title { get { return "GetComponents"; } }
        public override string ProblemSummary
        {
            get { return "每帧对同一个物体取 200 次全部组件。B 用返回新数组的重载，A 把结果填进复用的 List。"; }
        }
        public override string GoodBenefit
        {
            get { return "结果写进已经存在的列表，不再每次 new 一个 Component[]。组件数量不变时，这条路径的托管分配接近 0。"; }
        }
        public override string BadCaption { get { return "GetComponents<T>() 新数组"; } }
        public override string GoodCaption { get { return "GetComponents(List<T>)"; } }
        public override string GameUseCases
        {
            get { return "角色换装/隐身时批量开关子物体 Renderer、受击检测查物体上全部伤害接收组件、UI 刷新查子控件。"; }
        }

        public override void Prepare()
        {
            if (_probe != null) return;
            _probe = new GameObject("T11_ComponentProbe");
            _probe.AddComponent<BoxCollider>();
            _probe.AddComponent<Rigidbody>();
        }

        public override void Cleanup()
        {
            _sink = null;
            _buffer.Clear();
            if (_probe == null) return;
            Object.Destroy(_probe);
            _probe = null;
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            if (_probe == null) return;
            for (int i = 0; i < Repeats; i++)
                _sink = _probe.GetComponents<Component>();
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            if (_probe == null) return;
            for (int i = 0; i < Repeats; i++)
            {
                _probe.GetComponents(_buffer);
                _sink = _buffer;
            }
        }

        #endregion
    }
}
