# UnityTechLab

一个独立的 Unity 底层机制实验工程。每个专题一次做完，拆成若干可单独阅读的切片：每个切片用同一件业务对照 **B 基线写法** 和 **A 推荐写法**，并在场景里跑出差异。

## 环境

- Unity **2021.3.45f2**（内置渲染管线）
- Windows / 无额外依赖（Addressables、Collections、Burst、Input System 均未安装）

## 目录

```
UnityClient/
└── Assets/
    ├── _Common/        全局唯一的共享层（切片运行壳、HUD、内存探针等）
    ├── Experiments/    17 个专题，每个独立目录 + 独立场景 + README
    │   └── SYLLABUS.md 专题清单与对比方式
    └── Scenes/         实验入口场景（后续）
```

规则：`Experiments/**` 之间互不引用，只允许依赖 `_Common`；一个专题 = 一个主场景。

## 17 个专题

| 阶段 | 专题 | 对比方式 |
| --- | --- | --- |
| 一 · 内存与资源 | 1.1 托管堆/原生内存与 GC ｜ 1.2 容器与缓存 ｜ 1.3 资源加载与卸载 ｜ 1.4 多场景流式加载 | AB 连跑 |
| 二 · 空间与调度 | 2.1 空间变换与插值 ｜ 2.2 几何碰撞检测 ｜ 2.3 空间索引 ｜ 2.4 分帧调度 | 同屏分屏 |
| 三 · 寻路与群体 | 3.1 BFS/DFS/Dijkstra ｜ 3.2 A*/JPS ｜ 3.3 流场与避让 | 同屏分屏 |
| 四 · 渲染与合批 | 4.1 管线与剔除 ｜ 4.2 SRP Batcher ｜ 4.3 Static/Dynamic Batching 与 Instancing ｜ 4.4 Overdraw 与透明排序 | AB 连跑 |
| 五 · UGUI | 5.1 Canvas 合批与重建 ｜ 5.2 Raycast 射线检测 | AB 连跑 |

各专题的切片方向见 [SYLLABUS.md](UnityClient/Assets/Experiments/SYLLABUS.md)。目前完整落地的是 **1.1**、**1.2**。

## 运行方式

1. 用 Unity 2021.3.45f2 打开 `UnityClient/`。
2. 打开某专题的 `Scenes/Txx_*.unity`，直接 Play。
3. 左侧选切片，阅读顶部的说明与「游戏开发常见场景与例子」，再运行 B / A 或一键 AB 对比。
4. 需要看底层过程时，可手动点击操作栏的 **显示图解**（默认关闭，展开后与 B/A 运行同步播放，不影响采样数据）。

性能、GC、渲染、UGUI 用 AB 连跑：同一时刻只跑一侧，避免互相污染。插值、碰撞、寻路这类要看行为的专题，用主线程同屏分屏。不要用多线程同时跑 A 和 B。

## 新增一个专题

```
Experiments/X.Y_Name/
├── Scenes/    TXY_Name.unity
├── Scripts/
│   ├── TXY_Runner.cs
│   └── Cases/   每个切片一个文件，内含 Bad 与 Good
└── README.md  切片索引 / A vs B / 原理一句话 / 边界
```

一个专题一次交付。切片只依赖 `_Common`，业务结果在 A 与 B 之间保持一致。
