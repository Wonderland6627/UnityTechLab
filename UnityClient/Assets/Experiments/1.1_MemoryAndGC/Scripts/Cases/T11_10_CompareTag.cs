using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：每帧反复判断一个物体的标签。
    ///
    /// 痛点：读 <c>.tag</c> 再和字符串比较会产生托管字符串。判断做一两次看不出来，
    /// 放进每帧、每个物体的碰撞或触发回调里，分配就成批出现。
    ///
    /// 教科书写法：用 <c>CompareTag</c> 直接在原生侧比较，不取字符串出来。
    /// 边界：真的需要标签字符串本身（拼接日志、查表）时再读 .tag，判断身份一律用 CompareTag。
    /// </summary>
    public sealed class T11_10_CompareTag : TextbookCaseBase
    {
        private const int Checks = 4000;
        private GameObject _probe;
        private int _hits;

        public override string Title { get { return "标签比较"; } }
        public override string ProblemSummary
        {
            get { return "每帧判断同一个物体是不是 Player，共判断 4000 次。B 读 .tag 再比字符串，A 用 CompareTag。"; }
        }
        public override string GoodBenefit
        {
            get { return "CompareTag 不把标签取成托管字符串。B 每次读取都可能新建一个字符串，判断次数一多就变成每帧分配。"; }
        }
        public override string BadCaption { get { return ".tag == \"Player\""; } }
        public override string GoodCaption { get { return "CompareTag(\"Player\")"; } }
        public override string GameUseCases
        {
            get { return "OnTriggerEnter / OnCollisionEnter 碰撞判定阵营、射线检测识别命中目标、子弹命中过滤。"; }
        }

        public override void Prepare()
        {
            if (_probe != null) return;
            _probe = new GameObject("T11_TagProbe");
            _probe.tag = "Player";
        }

        public override void Cleanup()
        {
            _hits = 0;
            if (_probe == null) return;
            Object.Destroy(_probe);
            _probe = null;
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            if (_probe == null) return;

            int hits = 0;
            for (int i = 0; i < Checks; i++)
            {
                if (_probe.tag == "Player") hits++;
            }
            _hits = hits;
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            if (_probe == null) return;

            int hits = 0;
            for (int i = 0; i < Checks; i++)
            {
                if (_probe.CompareTag("Player")) hits++;
            }
            _hits = hits;
        }

        #endregion
    }
}
