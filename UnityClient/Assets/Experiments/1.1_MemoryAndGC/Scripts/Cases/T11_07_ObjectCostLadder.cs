using TechLab.Common;
using UnityEngine;

namespace TechLab.E11
{
    /// <summary>
    /// 切片：同样 400 个「单位」，数据放在哪一层。
    ///
    /// 痛点：把每个单位都做成 GameObject。看得见，但每个物体都有 Transform 和引擎侧的固定开销。
    /// 几何网格可以共享，贵的是「每个对象一份」的那部分。
    ///
    /// 教科书写法：只需要位置和速度时，先放进结构体数组。真的要渲染、碰撞、挂脚本时再升级成 GameObject。
    /// 边界：数量很少、又必须用引擎组件时，GameObject 更省事。这个切片比的是占用，不是每帧分配。
    /// </summary>
    public sealed class T11_07_ObjectCostLadder : TextbookCaseBase
    {
        private const int Count = 400;
        private Agent[] _agents;
        private GameObject[] _objects;
        private GameObject _root;
        private MemReading _before;
        private bool _captured;

        public override string Title { get { return "对象成本"; } }
        public override string ProblemSummary
        {
            get { return "同样表示 400 个单位。B 为每个单位创建一个带渲染的 GameObject，A 只用结构体数组保存位置和速度。"; }
        }
        public override string GoodBenefit
        {
            get { return "结构体数组只付数据本身的内存，没有每对象一份的 Transform 和原生对象。上万单位时，先改数据结构，再考虑对象设计。"; }
        }
        public override string BadCaption { get { return "400 个 GameObject"; } }
        public override string GoodCaption { get { return "400 个结构体"; } }
        public override string GameUseCases
        {
            get { return "割草/RTS 大规模小兵、海量弹幕与掉落物逻辑层、纯数据驱动的地图格子与草丛实例。"; }
        }
        public override TextbookMetricKind MetricKind { get { return TextbookMetricKind.HoldMemory; } }

        public override void Prepare()
        {
            Cleanup();
            _before = MemProbe.Capture();
            _captured = true;
        }

        public override bool HasVisual { get { return true; } }

        public override void DrawVisual(Rect rect, TextbookVisualContext ctx)
        {
            const int units = 4;
            TextbookVisualGui.SplitTwoRows(rect, out Rect badRow, out Rect goodRow);

            bool badOn = ctx.BadTime > 0f;
            Rect badArea = TextbookVisualGui.DrawRowHeader(badRow,
                "B 400 个 GameObject：每个单位都要背着原生 GO + Transform + MeshFilter + Renderer", ctx.BadRunning, ctx.BadTime);
            for (int i = 0; i < units; i++)
            {
                Color bg = badOn ? TextbookVisualGui.Bad : TextbookVisualGui.BgSlot;
                TextbookVisualGui.DrawCell(TextbookVisualGui.SlotRect(badArea, i, units, 6f), bg,
                    "GO+Transform+Renderer", !badOn);
            }

            bool goodOn = ctx.GoodTime > 0f;
            Rect goodArea = TextbookVisualGui.DrawRowHeader(goodRow,
                "A 400 个结构体：仅占一块连续的 Agent[] 内存，只存位置与速度数据", ctx.GoodRunning, ctx.GoodTime);
            TextbookVisualGui.DrawCell(new Rect(goodArea.x, goodArea.y, goodArea.width * 0.35f, goodArea.height),
                goodOn ? TextbookVisualGui.Good : TextbookVisualGui.GoodSubtle,
                "struct Agent[400] 连续平铺（无原生壳）", !goodOn);
        }

        public override void Cleanup()
        {
            _agents = null;
            _captured = false;
            if (_objects != null)
            {
                for (int i = 0; i < _objects.Length; i++)
                {
                    if (_objects[i] != null) Object.Destroy(_objects[i]);
                }
                _objects = null;
            }
            if (_root == null) return;
            Object.Destroy(_root);
            _root = null;
        }

        public override string ExtraReadout(bool good)
        {
            if (!_captured) return string.Empty;
            MemReading now = MemProbe.Capture();
            return "Total " + MemProbe.Signed(now.Total - _before.Total)
                 + "    Native~ " + MemProbe.Signed(now.Native - _before.Native)
                 + (good ? "    数据在托管数组里" : "    每个物体还有一份原生对象");
        }

        #region Bad (常见错误)

        // 思路：为每个单位实例化一个带渲染组件的 GameObject，挂到场景根节点下。
        // 即使网格和材质共享，每个单位仍要支付 GameObject、Transform、Renderer 等原生与托管固定开销。
        public override void TickBad()
        {
            if (_objects != null) return;
            _root = new GameObject("T11_CostLadder");
            _objects = new GameObject[Count];
            for (int i = 0; i < Count; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Collider collider = go.GetComponent<Collider>();
                if (collider != null) Object.Destroy(collider);
                go.name = "Unit";
                go.transform.SetParent(_root.transform, false);
                go.transform.position = new Vector3((i % 20) * 0.3f, 0f, (i / 20) * 0.3f);
                _objects[i] = go;
            }
        }

        #endregion

        #region Good (教科书写法)

        // 思路：只用一块连续的 Agent 结构体数组存放 400 个单位的位置与速度数据。
        // 没有任何引擎原生对象或 Transform 壳子，内存只为单位数据本身买单。
        public override void TickGood()
        {
            if (_agents != null) return;
            _agents = new Agent[Count];
            for (int i = 0; i < Count; i++)
            {
                _agents[i].Position = new Vector3((i % 20) * 0.3f, 0f, (i / 20) * 0.3f);
                _agents[i].Velocity = Vector3.forward;
            }
        }

        #endregion

        private struct Agent
        {
            public Vector3 Position;
            public Vector3 Velocity;
        }
    }
}
