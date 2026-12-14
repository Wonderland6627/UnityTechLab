# UnityTechLab

一个独立的 Unity 底层机制与性能实验工程。每个专题都是一个可单独运行的小实验：**原理拆解 → 最小可运行 Demo → Profiler / Frame Debugger 实测对比**。

## 环境

- Unity **2021.3.45f2**（内置渲染管线）
- Windows / 无额外依赖（Addressables、Collections、Burst、Input System 均未安装）

## 目录

```
UnityClient/
└── Assets/
    ├── _Common/        全局唯一的共享层（HUD、压测统计、内存探针等）
    ├── Experiments/    17 个专题，每个独立目录 + 独立场景 + README
    │   └── SYLLABUS.md 实验大纲：编号、步骤、观测指标
    └── Scenes/         实验入口场景（后续）
```

规则：`Experiments/**` 之间互不引用，只允许依赖 `_Common`；一个专题 = 一个主场景。

## 17 个专题

| 阶段 | 专题 |
| --- | --- |
| 一 · 内存与资源 | 1.1 托管堆/原生内存与 GC ｜ 1.2 容器与缓存数据结构 ｜ 1.3 资源加载与卸载 ｜ 1.4 多场景流式加载 |
| 二 · 空间与调度 | 2.1 空间变换与插值 ｜ 2.2 几何碰撞检测 ｜ 2.3 空间索引 ｜ 2.4 分帧调度 |
| 三 · 寻路与群体 | 3.1 BFS/DFS/Dijkstra ｜ 3.2 A*/JPS ｜ 3.3 流场与避让 |
| 四 · 渲染与合批 | 4.1 管线与剔除 ｜ 4.2 SRP Batcher ｜ 4.3 Static/Dynamic Batching 与 Instancing ｜ 4.4 Overdraw 与透明排序 |
| 五 · UGUI | 5.1 Canvas 合批与重建 ｜ 5.2 Raycast 射线检测 |

完整编号（如 `[1.1-Step1]`）、每步的产出脚本与观测指标见 [SYLLABUS.md](UnityClient/Assets/Experiments/SYLLABUS.md)。

## 运行方式

1. 用 Unity 2021.3.45f2 打开 `UnityClient/`。
2. 打开某专题的 `Scenes/Txx_*.unity`，直接 Play。
3. 每个实验的指标由脚本自动写入该专题的 `Results/*.csv`，不需要手工从 Profiler 抄数；Frame Debugger 截图等 GUI 操作在对应专题的 README 里说明。

## 测量约定

- Editor 下的 Profiler 只做**同会话相对比较**；绝对值以 Development Build 为准。
- 统计口径固定 `min / median / p95 / max`，每组数据至少跑 3 次取中位数，首轮丢弃。
- 每次只变一个变量；先量化「痛」，再谈优化。

## 新增一个实验

```
Experiments/X.Y_Name/
├── Scenes/    TXY_Name.unity
├── Scripts/   TXY_*.cs
├── Data/      可复现的输入数据
├── Results/   *.csv / *.png
└── README.md  原理 / 实验设计 / 观测口径 / 实测数据 / 结论与边界 / 踩坑与延伸
```
