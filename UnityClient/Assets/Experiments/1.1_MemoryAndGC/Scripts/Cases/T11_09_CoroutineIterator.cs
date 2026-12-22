using System.Collections;
using TechLab.Common;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：每帧新建一个只推进一步的协程迭代器。
    ///
    /// 痛点：协程适合「启动一次、走一段流程」。若每帧都新建一个 yield 方法的迭代器，
    /// 只取第一步就丢掉，状态机对象每次都会在托管堆上新建一份。
    ///
    /// 教科书写法：每帧重复推进同一件事，就写成普通方法加一个可复用的状态对象。
    /// 边界：真正的一次性等待和分段流程仍然用协程，不要为了省小 allocation 把流程拆碎。
    /// </summary>
    public sealed class T11_09_CoroutineIterator : TextbookCaseBase
    {
        private const int Steps = 600;
        private readonly Waiter _waiter = new Waiter();
        private object _sink;
        private int _stepResult;

        public override string Title { get { return "协程迭代器"; } }
        public override string ProblemSummary
        {
            get { return "每帧要启动 600 个一次性的等待步骤，每个只推进一步。B 每次新建 yield 迭代器，A 用普通方法逐步推进同一个状态对象。"; }
        }
        public override string GoodBenefit
        {
            get { return "状态对象只建一次。普通方法调用不产生迭代器对象，省下的是每帧重复新建状态机的那批托管块。"; }
        }
        public override string BadCaption { get { return "每步新建 yield 迭代器"; } }
        public override string GoodCaption { get { return "普通方法推进复用状态"; } }
        public override string GameUseCases
        {
            get { return "技能冷却/Buff 倒计时、受击闪白计时器、高频触发的延迟回收或状态机步进。"; }
        }

        public override string ExtraReadout(bool good)
        {
            return "第一步结果 " + _stepResult;
        }

        public override void Prepare() { }

        public override void Cleanup()
        {
            _sink = null;
            _stepResult = 0;
            _waiter.Reset();
        }

        #region Bad (常见错误)

        public override void TickBad()
        {
            for (int i = 0; i < Steps; i++)
            {
                IEnumerator step = WaitOneStep();
                if (step.MoveNext()) _sink = step;
            }
        }

        #endregion

        #region Good (教科书写法)

        public override void TickGood()
        {
            for (int i = 0; i < Steps; i++)
            {
                _waiter.Restart();
                _stepResult = _waiter.Step();
                _sink = _waiter;
            }
        }

        #endregion

        private IEnumerator WaitOneStep()
        {
            _stepResult = 1;
            yield return null;
            _stepResult = 2;
        }

        private sealed class Waiter
        {
            public int Value;

            public void Restart()
            {
                Value = 0;
            }

            public int Step()
            {
                if (Value != 0) return Value;
                Value = 1;
                return Value;
            }

            public void Reset()
            {
                Value = 0;
            }
        }
    }
}
