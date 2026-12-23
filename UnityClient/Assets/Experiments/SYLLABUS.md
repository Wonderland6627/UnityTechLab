# UnityTechLab 专题清单

> 工程：Unity **2021.3.45f2**。每个专题一次做完，不再拆成多轮压测步骤。

## 怎么学一个专题

1. 打开该专题 README 的切片索引，再打开对应源文件。
2. 先读文件顶部的痛点、好处和边界，再上下对照 `Bad` 与 `Good`。
3. Play 场景，运行 B、运行 A，或点一键 AB 对比，看卡片上的差异。
4. 用三句话收口：发生在哪一层，谁付账，什么时候付。

A 和 B 完成同一件业务。差异必须能从代码读出来，也能从运行结果看出来。

## 对比方式

不要用多线程同时跑 A 和 B。Unity API 受主线程限制，GC 会停住整个进程，两个高负载还会互相抢 CPU。

| 方式 | 用在哪些专题 | 怎么比 |
| --- | --- | --- |
| AB 连跑 | 1.1、1.2、1.3、1.4、4.1、4.2、4.3、4.4、5.1、5.2 | 同一时刻只跑 B 或只跑 A。一键对比先跑完 B，清场，再跑 A，左右卡片留痕 |
| 同屏分屏 | 2.1、2.2、2.3、2.4、3.1、3.2、3.3 | 主线程左右两个世界同时跑，肉眼看轨迹、搜索范围或拥堵，耗时各自计时 |

共享运行壳在 `_Common/Runtime`：`ITextbookCase`、`TextbookCompareRunner`、`AllocMeter`、`TextbookVisualGui`。同屏分屏的专题在实现时再补分屏驱动，切片仍然是 Bad / Good 成对。

## 工程约定

- `Experiments/**` 互不引用，只依赖 `_Common`。
- 命名空间：`TechLab.Common.*` 与 `TechLab.E11.*` 这种专题号。
- 一个专题一个主场景。场景根物体挂该专题的 Runner 和 `PerformanceHud`。
- 每个切片一个文件：顶部注释（痛点、写法、游戏场景、边界）+ `GameUseCases` 属性，下面 `#region Bad` 与 `#region Good` 各自带实现思路注释；需要时用 `TextbookVisualGui` 实现 `DrawVisual`（面板默认关闭，手动打开后与 B/A 运行同步播放）。
- README 固定 4 节：切片索引（含游戏开发典型场景与例子）、A vs B、原理一句话、边界。
- Editor 里的耗时只做同一次 Play 的相对比较。

渲染管线：4.1 留在内置管线；4.2、4.3 开始前再决定是否切到 URP。Addressables 不作为 1.3 的前置。

## 17 个专题

### 1.1 托管堆 / 原生内存与 GC

- 目录 `1.1_MemoryAndGC`，场景 `T11_MemoryAndGC`，对比方式：AB 连跑
- 状态：已完成
- 切片：数组复用、对象池、字符串拼接、避免装箱、避免闭包、GetComponents、对象成本、LINQ 热路径、协程迭代器、标签比较、事件订阅滞留

### 1.2 容器与缓存数据结构

- 目录 `1.2_ContainersAndCache`，场景 `T12_Containers`，对比方式：AB 连跑
- 状态：已完成
- 切片：`List<T>` 预分配、字典查找、环形缓冲、LRU 缓存、顺序访问与跳访问

### 1.3 资源加载与卸载

- 目录 `1.3_AssetLifecycle`，场景 `T13_AssetLifecycle`，对比方式：AB 连跑
- 状态：已完成
- 切片：`Resources.Load` 与成对卸载、引用计数、`UnloadUnusedAssets` 职责边界、原生资源泄漏复现

### 1.4 多场景流式加载

- 目录 `1.4_SceneStreaming`，场景 `T14_SceneStreaming`，对比方式：AB 连跑
- 切片方向：整关 `LoadScene`、Additive 分块加载、激活时机、卸载后的残留

### 2.1 空间变换与插值

- 目录 `2.1_TransformMath`，场景 `T21_TransformMath`，对比方式：同屏分屏
- 切片方向：与帧率绑死的 Lerp、帧率无关插值、`MoveTowards`、`SmoothDamp`

### 2.2 几何碰撞

- 目录 `2.2_CollisionMath`，场景 `T22_CollisionMath`，对比方式：同屏分屏
- 切片方向：PhysX 查询、手写 AABB / 球 / 胶囊、NonAlloc 查询

### 2.3 空间索引

- 目录 `2.3_SpatialIndex`，场景 `T23_SpatialIndex`，对比方式：同屏分屏
- 切片方向：O(N²) 暴力、均匀网格、四叉树、格子过大或过小

### 2.4 分帧调度

- 目录 `2.4_TimeSlicing`，场景 `T24_TimeSlicing`，对比方式：同屏分屏
- 切片方向：每帧全量 Update、固定时间片、优先级与饥饿

### 3.1 图搜索

- 目录 `3.1_GraphSearch`，场景 `T31_GraphSearch`，对比方式：同屏分屏
- 切片方向：BFS、DFS、Dijkstra、加权地形

### 3.2 A* 与 JPS

- 目录 `3.2_AStarJPS`，场景 `T32_AStarJPS`，对比方式：同屏分屏
- 切片方向：启发函数、开放列表用堆、JPS、动态障碍下的边界

### 3.3 流场与避让

- 目录 `3.3_FlowField`，场景 `T33_FlowField`，对比方式：同屏分屏
- 切片方向：每人一次 A*、一次流场查表、分离力

### 4.1 剔除

- 目录 `4.1_Culling`，场景 `T41_Culling`，对比方式：AB 连跑
- 切片方向：全部交给相机、视锥、`cullingMask`、`CullingGroup`、遮蔽剔除

### 4.2 SRP Batcher

- 目录 `4.2_SRPBatcher`，场景 `T42_SRPBatcher`，对比方式：AB 连跑
- 切片方向：开关 SRP Batcher、CBUFFER 不一致、材质属性块、多 shader 变体

### 4.3 合批与 Instancing

- 目录 `4.3_BatchingInstancing`，场景 `T43_Batching`，对比方式：AB 连跑
- 切片方向：不合批、Static Batching、Dynamic Batching、GPU Instancing、`CombineMeshes`

### 4.4 Overdraw 与透明排序

- 目录 `4.4_Overdraw`，场景 `T44_Overdraw`，对比方式：AB 连跑
- 切片方向：多层全屏半透明、排序、Alpha 裁剪、缩小覆盖面积

### 5.1 UGUI Canvas

- 目录 `5.1_UGUI_Canvas`，场景 `T51_UGUICanvas`，对比方式：AB 连跑
- 切片方向：单 Canvas 每帧改文字、分层 Canvas、`CanvasGroup`、Layout 重建

### 5.2 UGUI Raycast

- 目录 `5.2_UGUI_Raycast`，场景 `T52_UGUIRaycast`，对比方式：AB 连跑
- 切片方向：全部 `raycastTarget`、关掉非交互目标、`RectMask2D`、拆分 Canvas

## 交付顺序

按 1.1 → 5.2 的编号推进。每一轮交付一个完整专题：切片代码、场景、README。不提前做下一个专题，也不把测量面板重新做成专题的主体。
