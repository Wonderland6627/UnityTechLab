# UnityTechLab 实验大纲（Syllabus v1）

> 工程：Unity **2021.3.45f2** ｜ 本目录是唯一的学习路线图。
> 执行方式：每轮指定一个编号（如 `开始执行 [1.1-Step1]`），只实现该步，做完即停。

## Context

**现状**：`UnityClient/` 是 Unity 2021.3.45f2 工程，`Assets/` 此前只有空的 `Scenes/`。渲染走**内置管线**（manifest 中没有 URP/HDRP），已装 UGUI 1.0.0、TMP 3.0.6、Timeline、Visual Scripting、Test Framework、Unity MCP；**没有** Addressables / Collections / Burst / Input System。因此：输入用旧版 `Input`，Jobs 与 NativeArray 不可直接用，原生内存走 `Marshal` / `UnsafeUtility`。

**目标**：把 17 个底层机制专题做成「原理拆解 + 最小可运行 Demo + Profiler/Frame Debugger 实测对比」的实验集合——每个专题独立目录、独立场景、独立 README，互不引用，可单独运行、可视化、复盘。

**范围**：本阶段只产出这份规划；第一条代码改动从 `[1.1-Step1]` 开始。

---

## 0. 测量方法论（先立规矩，否则所有实验都是娱乐）

1. **Editor 下的 Profiler 只能做「同会话内相对比较」**，不能当绝对值。写进 README 的绝对值必须在 Development Build 下用 `ProfilerRecorder` 或 `Stopwatch` 再测一次，两者分开标注。
2. **Deep Profile 默认关闭**。只有 `[1.1-Step1]` 讲托管分配时开一次，并注明「Deep Profile 本身会让耗时虚高 3～20 倍，只可信『相对』与『分配点』」。
3. **统计口径固定为 min / median / p95 / max**，禁止只看平均值——本工程很多结论藏在尾部。
4. **每次只变一个变量**；同一组数据至少跑 3 次取中位数；首轮丢弃（预热 / JIT / shader 变体编译）。
5. **固定环境**：`vSyncCount = 0` + 固定 `targetFrameRate`、分辨率固定、跑分期间关闭 Console 刷新与 Profiler Record。
6. **先量化，再优化**。每个专题的 `Step1` 永远是基线，先把「痛」测出来。
7. **数据落盘**：`Results/*.csv` + `Results/*.png`，README 引用；同一专题的 CSV 列名保持一致。

### 0.1 测量分工（已确认）

Claude 看不到编辑器窗口，因此每个实验按三档分工，**A 档为标配**：

| 档 | 谁做 | 覆盖内容 |
|---|---|---|
| **A 自动采集（标配）** | Claude 写采集/跑分脚本，CSV 落到 `Results/`，Claude 直接读文件分析 | `Stopwatch` 纯 CPU 耗时、`GC.CollectionCount`、`GC.GetTotalMemory` / `Profiler.GetMonoUsedSizeLong` / `GetTotalAllocatedMemoryLong`、`ProfilerRecorder`（`GC.Alloc` 与渲染计数）、压测矩阵、min/median/p95 |
| **B GUI 操作** | 你执行 1～3 个动作，截图或数字回传 | Frame Debugger、Memory Profiler 快照、Occlusion 烘焙、Project/Build Settings |
| **C 主观目测** | 你看，然后给结论 | Overdraw 白度、插值手感、寻路访问顺序动画、UI 跟手度 |

配套约定：
- **渲染计数**（Batches / SetPass / Tris）优先用 `ProfilerRecorder` 取；marker 名在实现时用 `ProfilerRecorderHandle.GetAvailable` 枚举确认，不猜。取不到则回退到 `UnityStats` 或人工读 Frame Debugger。
- **`GC.Alloc` 可靠性**：`ProfilerRecorder("GC.Alloc")` 在 Development Build 最可靠；Editor 下若取不到，降级为 `GC.GetTotalMemory` 差值 + Profiler 窗口交叉验证。
- **Profiler 窗口的角色是交叉验证**，不是唯一数据源；对不上说明埋点写错了。
- **不启用 Unity MCP**（D3 已定）：每步手动 Play。

---

## 1. 工程基础约定

### 1.1 顶层目录

```
UnityClient/Assets/
├── _Common/                    # 全局唯一共享层，禁止被专题反向依赖
│   ├── Runtime/
│   ├── Shaders/
│   ├── Editor/
│   └── Resources/              # 通用测试资源（Cube、棋盘贴图、材质）
├── Experiments/                # 17 个专题，一一对应，互不引用
│   ├── 1.1_MemoryAndGC/
│   ├── 1.2_ContainersAndCache/
│   └── ...
├── Scenes/                     # 保留；后续作为「实验入口菜单」场景
└── Settings/                   # 阶段四若切 URP 时使用
```

**硬规则**：
- `Experiments/**` **不允许** `using` 另一个专题命名空间，只允许依赖 `_Common`。结论可复用，代码不可复用。
- 命名空间：`TechLab.Common.*` 与 `TechLab.E11.*`（专题号）。
- 前期不引入 asmdef；整体编译时间超 ~5 秒或专题噪音过大时，再按**阶段**加 5 个 asmdef。

### 1.2 `_Common/Runtime` 最小辅助（起步 6 个文件，禁止膨胀）

| 文件 | 职责 |
|---|---|
| `PerformanceHud.cs` | `OnGUI` 单文件 HUD：FPS（120 帧滑动）、帧耗时 ms、`GC.CollectionCount(0/1/2)`、`GC.GetTotalMemory(false)`、`Profiler.GetTotalAllocatedMemoryLong()`、`GetMonoUsedSizeLong()`；`F1` 显隐 |
| `ExperimentBase.cs` | 抽象基类：`enum ExperimentMode { Baseline, Variant }`、`ResetExperiment()`、`Tick()`、`IEnumerator RunBench(int frames)`、CSV 写入 |
| `BenchStats.cs` | `Stopwatch` 封装：warmup + N 次采样 + min/median/p95/max + 标准差 |
| `ProfilerScope.cs` | `ProfilerMarker` 的 `using` 包装（`Unity.Profiling`） |
| `GizmosStyle.cs` | 统一配色（Baseline 灰 / Variant 青 / 命中 红 / 路径 黄）、`DrawLabel`、`DrawAABB`、`DrawArrow` |
| `MemProbe.cs` | `Total / Managed / Mono-Used / Native` 四读数 + 快照对比 |

`_Common/Shaders/` 起步只放一个 `OverdrawView.shader`（4.4 用）。

### 1.3 单专题标准结构

```
1.1_MemoryAndGC/
├── Scenes/      T11_MemoryAndGC.unity          # 主场景，1 个
├── Scripts/     T11_*.cs                       # 只有本专题逻辑
├── Resources/   仅 1.3 / 1.4 需要
├── Data/        生成的网格/图数据，保证可复现
├── Results/     *.csv + *.png
└── README.md    固定 6 节：原理 / 实验设计 / 观测口径 / 实测数据 / 结论与边界 / 踩坑与延伸
```

- **一个专题 = 一个主场景**；步骤差异靠模式开关。只有 1.4（Chunk 场景）或 4.2/4.3（不同管线）才开子场景，后缀 `_Builtin` / `_URP`。
- 场景固定放一个 `ExperimentRoot`，挂 `ExperimentBase` 子类 + `PerformanceHud`。

### 1.4 命名与编号

- **目录**：`{阶段}.{专题}_{PascalCase}`，如 `3.2_AStarJPS`
- **场景**：`T{阶段}{专题}_{PascalCase}.unity`，如 `T32_AStarJPS.unity`
- **脚本**：`T{阶段}{专题}_{What}.cs`，如 `T32_AStar.cs`；Editor 脚本放同级 `Editor/`
- **编号**：`[3.2-Step1]`，全工程唯一，是对话的唯一寻址方式
- **CSV**：`Results/T32_step3_bench.csv`，表头 `case,count,min_ms,median_ms,p95_ms,max_ms,gc_alloc_b,extra`

### 1.5 前置决策门

| 门 | 触发时机 | 默认建议 |
|---|---|---|
| **D1 渲染管线** | `[4.1-Step1]` 之前 | 4.1 在 Built-in 做剔除；4.2/4.3 切 URP（阶段三结束后一次性完成） |
| **D2 Addressables** | `[1.3-Step1]` 之前 | 先不做，README 留延伸 |
| **D3 Unity MCP** | — | **已定：不用**，全手动 Play |
| **D4 asmdef** | 编译变慢时 | 阶段级 5 个 asmdef |

---

## 2. 索引表（17 专题）

| 编号 | 目录 | 场景 | 基线 vs 对照 | 主指标 |
|---|---|---|---|---|
| 1.1 | `1.1_MemoryAndGC` | `T11_MemoryAndGC` | 每帧分配 vs 池化/预分配 | GC Alloc、GC 次数、Managed 堆 |
| 1.2 | `1.2_ContainersAndCache` | `T12_Containers` | BCL 容器 vs 自写开放寻址/环形缓冲/LRU | 纯 CPU ms、内存、扩容次数 |
| 1.3 | `1.3_AssetLifecycle` | `T13_AssetLifecycle` | Resources 一把梭 vs 引用计数 + AB 精确卸载 | 纹理/总内存、卸载残留、加载 ms |
| 1.4 | `1.4_SceneStreaming` | `T14_SceneStreaming` | 整关 `LoadScene` vs 分块 Additive 流式 | 单帧尖峰、p95、场景对象数 |
| 2.1 | `2.1_TransformMath` | `T21_TransformMath` | 帧率相关的 Lerp/Slerp vs 帧率无关插值 | 轨迹误差、收敛时间、CPU |
| 2.2 | `2.2_CollisionMath` | `T22_CollisionMath` | PhysX 查询 vs 手写几何检测 | PhysX 耗时、分配、命中一致性 |
| 2.3 | `2.3_SpatialIndex` | `T23_SpatialIndex` | O(N²) 暴力 vs 均匀网格/四叉树 | 候选对数、构建/查询 ms |
| 2.4 | `2.4_TimeSlicing` | `T24_TimeSlicing` | 每帧全量 Update vs 时间片/优先级调度 | 帧耗时分布、饥饿率 |
| 3.1 | `3.1_GraphSearch` | `T31_GraphSearch` | BFS/DFS/Dijkstra 同一张图 | 访问节点数、路径代价、ms |
| 3.2 | `3.2_AStarJPS` | `T32_AStarJPS` | A*（多启发+堆） vs JPS | 扩展节点数、ms、路径一致性 |
| 3.3 | `3.3_FlowField` | `T33_FlowField` | 每人一次 A* vs 一次流场查表 | 总 ms、波峰、拥堵率 |
| 4.1 | `4.1_Culling` | `T41_Culling` | 全放给 Unity vs 手动/分组/遮蔽剔除 | Batches、SetPass、Tris、Camera.Render |
| 4.2 | `4.2_SRPBatcher` | `T42_SRPBatcher` | SRP Batcher 关 vs 开 + 打断因素矩阵 | SetPass Calls、SRP Batch 数 |
| 4.3 | `4.3_BatchingInstancing` | `T43_Batching` | 无合批 vs Static/Dynamic/Instancing | Batches、CPU Render、显存 |
| 4.4 | `4.4_Overdraw` | `T44_Overdraw` | 叠层半透明 vs 合并/裁剪/降覆盖 | GPU ms、Overdraw 可视化 |
| 5.1 | `5.1_UGUI_Canvas` | `T51_UGUICanvas` | 单 Canvas 频繁改 vs 分层/隔离 | Canvas rebuild ms、Batches |
| 5.2 | `5.2_UGUI_Raycast` | `T52_UGUIRaycast` | 全量 raycastTarget vs 裁剪后候选集 | `EventSystem.RaycastAll` ms、候选数 |

**节奏**：17 专题 × 3 步 = **51 轮**；每轮 30～90 分钟（含实测与复盘）。

---

## 3. 阶段一：内存、容器与资源底座

```
1.1_MemoryAndGC/        T11_AllocBaseline.cs / T11_AllocOptimized.cs / T11_SimplePool.cs
                        T11_NativeBuffer.cs / T11_BenchMatrix.cs
1.2_ContainersAndCache/ T12_*
1.3_AssetLifecycle/     T13_*（Editor/ 下有打包脚本）
1.4_SceneStreaming/     T14_*（Scenes/ 下另有 Chunk_A/B/C）
```

### [1.1] 托管堆 / 原生内存 / GC

- **场景** `T11_MemoryAndGC.unity`
- **对照**：Baseline = 每帧 `new byte[128]`×N、字符串 `+`、闭包 lambda、`object` 装箱、`GetComponents<T>()`、LINQ；Variant = `SimplePool<T>` + 预分配 capacity + `StringBuilder` + 结构体/数组。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[1.1-Step1]` | 基线可量化（唯一一次开 Deep Profile） | `T11_AllocBaseline.cs` | Profiler `GC Alloc` 列、`GC.CollectionCount(0/1/2)`、`GetMonoUsedSizeLong()` |
| `[1.1-Step2]` | 零分配对照 | `T11_AllocOptimized.cs`、`T11_SimplePool.cs` | GC Alloc → 目标 0 B/帧、GC 次数 → 0、帧耗时是否真的下降 |
| `[1.1-Step3]` | 原生内存对照 + 压测矩阵 | `T11_NativeBuffer.cs`、`T11_BenchMatrix.cs` | Total/Managed/Native 三线、p50/p95、`Results/T11_step3_bench.csv` |

**结论要点**：托管内存是「延迟付账（GC 尖峰）」，原生内存是「立刻付账（显式泄漏风险）」。

### [1.2] 高频容器与缓存数据结构

- **场景** `T12_Containers.unity`
- **对照**：Baseline = `List<T>` 无预分配、`Dictionary`、`LinkedList`、`Queue`；Variant = `OpenAddressMap`（线性探测 + 预分配）、`RingBuffer`、`LruCache`。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[1.2-Step1]` | 基线：容器真实代价（Add/Lookup/Remove × 1k/10k/100k） | `T12_ContainerBaseline.cs` | 各操作 ms、`Capacity` 变化与扩容次数、GC Alloc |
| `[1.2-Step2]` | 自实现对照 | `T12_OpenAddressMap.cs`、`T12_RingBuffer.cs`、`T12_LruCache.cs`、`T12_IProbe.cs` | 同规模 ms、常驻内存、负载因子 0.9 退化曲线 |
| `[1.2-Step3]` | 规模矩阵 + 局部性对照 | `T12_BenchMatrix.cs`、`T12_SoAVsAoS.cs` | ms/元素曲线拐点、SoA vs AoS 耗时差、`Results/T12_step3_bench.csv` |

### [1.3] 资源加载与卸载生命周期

- **场景** `T13_AssetLifecycle.unity`
- **对照**：Baseline = `Resources.Load` + `UnloadUnusedAssets` 一把清；Variant = AssetBundle + 引用计数 + `bundle.Unload(false)`。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[1.3-Step1]` | 造资源 + 基线 | `Editor/T13_BuildBundles.cs`、`T13_LoadResourcesBaseline.cs` | `GetTotalAllocatedMemoryLong`、`Texture.currentTextureMemory`、加载耗时 |
| `[1.3-Step2]` | 生命周期对照 | `T13_AssetRefCounter.cs`、`T13_LoadModeSwitcher.cs` | 卸载前后内存差、物体是否变粉、`UnloadUnusedAssets` 尖峰 |
| `[1.3-Step3]` | 泄漏复现 + 压测 | `T13_LeakStress.cs`、`T13_RefChainDump.cs` | 内存是否回落基线、每轮 ms、`Results/T13_step3_leak.csv` |

**结论要点**：引用计数管「谁还在用」，`UnloadUnusedAssets` 管「谁都没引用」，两者不是一回事。

### [1.4] 多场景与关卡流式加载

- **场景** `T14_SceneStreaming.unity` + `Scenes/Chunk_A/B/C.unity`
- **对照**：Baseline = `LoadScene(Single)` 整关切换；Variant = `LoadSceneAsync(Additive)` + `allowSceneActivation=false` + 触发体分区加载/卸载。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[1.4-Step1]` | 基线：整关切换 | `T14_SceneSwitchBaseline.cs` | `LoadSceneAsync` 帧的 GC Alloc 与尖峰、帧率跌落 |
| `[1.4-Step2]` | 分块流式加载 | `T14_StreamingLoader.cs`、`T14_StreamingTrigger.cs` | 逐帧耗时（目标无 >16.7ms 尖峰）、总加载时长 |
| `[1.4-Step3]` | 压测与内存曲线 | `T14_StreamingStress.cs`、`T14_SceneObjectCounter.cs` | Mono/Total 曲线、对象数、p95、`Results/T14_step3_stream.csv` |

---

## 4. 阶段二：空间计算、碰撞与调度

```
2.1_TransformMath/   2.2_CollisionMath/   2.3_SpatialIndex/   2.4_TimeSlicing/
```

### [2.1] 空间变换与插值数学

- **场景** `T21_TransformMath.unity`
- **对照**：Baseline = `Lerp(a,b,k)` 每帧、`position += dir * speed` 无 dt；Variant = `Lerp(a,b,1-exp(-k·dt))`、`MoveTowards`、`SmoothDamp`、`RotateTowards`。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[2.1-Step1]` | 基线：帧率相关的插值 | `T21_InterpBaseline.cs` | Gizmos 轨迹、同刻位置偏差（30/60/144fps） |
| `[2.1-Step2]` | 帧率无关化对照（四曲线） | `T21_FrameRateIndependent.cs` | 到 95% 时间、超调量、终点误差 |
| `[2.1-Step3]` | 曲线手感 + 开销压测 | `T21_CurveBench.cs`、`T21_CurveGizmo.cs` | 单帧 ms、分配、参数→手感对照表 |

### [2.2] 基础几何与异形碰撞检测

- **场景** `T22_CollisionMath.unity`
- **对照**：Baseline = `Physics.OverlapSphere` / 触发体；Variant = 手写 AABB/球/胶囊/2D SAT-OBB + `OverlapSphereNonAlloc`。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[2.2-Step1]` | 基线：PhysX 查询成本 | `T22_PhysicsQueryBaseline.cs` | `Physics.Processing`、GC Alloc、命中对数 |
| `[2.2-Step2]` | 手写检测 | `T22_GeometryTests.cs`、`T22_CustomCollisionSystem.cs` | 命中数、Gizmos 高亮、耗时 |
| `[2.2-Step3]` | 压测 + 正确性校验 | `T22_CollisionStress.cs`、`T22_CorrectnessCheck.cs` | ms p50/p95、差异数（必须为 0）、`Results/T22_step3.csv` |

### [2.3] 空间索引与宽相查询

- **场景** `T23_SpatialIndex.unity`
- **对照**：Baseline = O(N²)；Variant = 均匀网格 / 四叉树（统一 `IBroadPhase`）。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[2.3-Step1]` | 基线 O(N²) | `T23_BruteForceBroadphase.cs` | ms、检测对数量 |
| `[2.3-Step2]` | 两种索引 | `T23_UniformGrid.cs`、`T23_QuadTree.cs`、`T23_IBroadPhase.cs`、`T23_IndexGizmo.cs` | 候选对数、构建 vs 查询耗时 |
| `[2.3-Step3]` | 调参压测（找退化拐点） | `T23_BroadPhaseBench.cs` | cell 太大/太小两个拐点、内存 |

### [2.4] 分帧调度与时间片轮询

- **场景** `T24_TimeSlicing.unity`
- **对照**：Baseline = 每帧全量 Update；Variant = 时间片（固定 budget）+ 优先级调度。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[2.4-Step1]` | 基线：一次性 spike | `T24_UpdateAllBaseline.cs` | 帧耗时直方图、长帧计数 |
| `[2.4-Step2]` | 调度器 | `T24_TimeSliceScheduler.cs`、`T24_PriorityScheduler.cs`、`T24_IAgentTask.cs` | 单帧最大耗时是否被压到 budget 内 |
| `[2.4-Step3]` | 公平性压测 | `T24_SchedulerBench.cs`、`T24_StarvationGizmo.cs` | p50/p95/max、单 agent 最大间隔、吞吐 |

---

## 5. 阶段三：寻路与群体移动

```
3.1_GraphSearch/   3.2_AStarJPS/   3.3_FlowField/
```

### [3.1] 图与网格基础搜索（BFS / DFS / Dijkstra）

- **场景** `T31_GraphSearch.unity`
- **对照**：同一张随机障碍网格上四种算法并列。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[3.1-Step1]` | 地图与可视化 | `T31_GridMap.cs`、`T31_GridMapGizmo.cs`、`T31_PathTester.cs` | 格子数、可通行率、Gizmos 图 |
| `[3.1-Step2]` | 四种算法 | `T31_BFS.cs`、`T31_DFS.cs`、`T31_Dijkstra.cs`、`T31_IPathFinder.cs` | 扩展节点数、路径长度、ms、访问顺序回放 |
| `[3.1-Step3]` | 加权地形 + 压测 | `T31_TerrainCost.cs`、`T31_SearchBench.cs` | 节点/耗时/路径代价比（同长度不同代价的例子） |

### [3.2] 启发式与跳点寻路（A* / JPS）

- **场景** `T32_AStarJPS.unity`
- **对照**：Dijkstra / A*(曼哈顿) / A*(Octile + 权重) / 堆 vs 线性 open list / JPS。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[3.2-Step1]` | A* 与启发函数 | `T32_AStar.cs`、`T32_MinHeap.cs`、`T32_Heuristics.cs` | 扩展节点数、ms、路径是否最优 |
| `[3.2-Step2]` | JPS | `T32_JPS.cs`、`T32_JPSGizmo.cs` | 扩展节点下降倍数、与 A* 路径长度一致 |
| `[3.2-Step3]` | 压测与适用边界 | `T32_PathBench.cs`（可选 `T32_JPSPlus.cs`） | ms p50/p95、扩展节点数；JPS 在动态障碍/多单位下的维护成本 |

### [3.3] 流场寻路（Flow Field）与群体避让

- **场景** `T33_FlowField.unity`
- **对照**：Baseline = 200 单位各自 A*；Variant = 一次流场（cost → integration → vector）+ 查表 + 分离力。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[3.3-Step1]` | 基线：每人一次 A* | `T33_PerAgentAStar.cs` | 总耗时、波峰、50/200/500 单位曲线 |
| `[3.3-Step2]` | 流场构建 | `T33_FlowFieldBuilder.cs`、`T33_FlowFieldMover.cs`、`T33_FlowFieldGizmo.cs` | 建场耗时、每帧查表耗时 |
| `[3.3-Step3]` | 避让与压测 | `T33_BoidsSteering.cs`、`T33_FlowBench.cs` | 走廊拥堵度、p95、`Results/T33_step3.csv` |

---

## 6. 阶段四：渲染管线与合批（先过 D1）

```
4.1_Culling/（Built-in）  4.2_SRPBatcher/（URP）  4.3_BatchingInstancing/  4.4_Overdraw/
```

### [4.1] 渲染管线与相机剔除

- **场景** `T41_Culling.unity`
- **对照**：Baseline = 全丢给 Unity、单相机；Variant = 手动视锥剔除 + `cullingMask` 分组 + `CullingGroup` + 烘焙遮蔽。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[4.1-Step1]` | 基线：先看数字 | `T41_RenderStatsHud.cs`、`T41_SceneOrbit.cs` | Batches、SetPass、Tris、Shadow Casters |
| `[4.1-Step2]` | 剔除三种手段 | `T41_ManualFrustumCulling.cs`、`T41_CullingGroupDemo.cs`、`T41_MultiCameraDemo.cs` | `enabled` 数量、Batches、每相机 Render 耗时 |
| `[4.1-Step3]` | 遮蔽剔除 + 多相机代价 | `T41_OcclusionSetup.cs`、`T41_CameraCostBench.cs` | 烘焙前后 Batches、`Camera.Render` ms |

### [4.2] SRP Batcher 合批机制

- **场景** `T42_SRPBatcher.unity` ｜ **前置**：D1（装 URP）
- **对照**：Baseline = SRP Batcher 关 / 不兼容写法；Variant = 开 + 同 shader + 同材质。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[4.2-Step1]` | 环境与基线 | `T42_BatchStats.cs`、`T42_Spawner.cs` | SRP Batcher 统计段、SetPass、Batches |
| `[4.2-Step2]` | 打断因素矩阵（核心） | `T42_SRPSwitch.cs` | CBUFFER / 变体 / MPB / 材质实例 / Skinned 各组的 SetPass |
| `[4.2-Step3]` | 压测与选型结论 | `T42_BatchBench.cs` | 帧耗时、SetPass；「省 SetPass，不省 DrawCall 数」 |

### [4.3] Static / Dynamic Batching 与 GPU Instancing

- **场景** `T43_Batching.unity`
- **对照**：无合批 → Static → Dynamic → Instancing → `CombineMeshes`，五模式切换。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[4.3-Step1]` | Static / Dynamic 真实边界 | `T43_BatchModeSwitcher.cs`、`T43_StaticBatchSetup.cs` | Batches/SetPass、CPU Render；实测顶点上限 |
| `[4.3-Step2]` | GPU Instancing | `T43_InstancingDemo.cs`、`T43_RenderMeshInstancedDemo.cs` | DrawCall 1000 → 1~N/1023、显存、GPU 时间 |
| `[4.3-Step3]` | 选型矩阵压测 | `T43_BatchBench.cs` | FPS、Batches、内存；决策表 |

### [4.4] Overdraw 与透明排序

- **场景** `T44_Overdraw.unity`
- **对照**：Baseline = 50 层全屏半透明；Variant = ZWrite/ZTest、排序、Alpha 裁剪、合并、缩小覆盖。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[4.4-Step1]` | 基线 + Overdraw 可视化 | `T44_OverdrawScenario.cs`、`_Common/Shaders/OverdrawView.shader` | Overdraw 对比图、GPU ms |
| `[4.4-Step2]` | 透明排序 | `T44_TransparentSortDemo.cs`、`T44_SortingInspector.cs` | Frame Debugger 绘制顺序、GPU ms |
| `[4.4-Step3]` | 降 Overdraw 压测 | `T44_FullScreenStackBench.cs` | GPU ms、`Results/T44_step3.csv` |

---

## 7. 阶段五：UGUI 性能机制

### [5.1] UGUI Canvas 合批与重建

- **场景** `T51_UGUICanvas.unity`
- **对照**：Baseline = 单 Canvas + 每帧改一个 `Text`；Variant = 分层 Canvas + `CanvasGroup` + TMP。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[5.1-Step1]` | 基线：重建有多贵 | `T51_UguiBaseline.cs` | `Canvas.SendWillRenderCanvases`、`BuildBatch`、Batches |
| `[5.1-Step2]` | 分层与隔离 | `T51_CanvasSplitter.cs`、`T51_ElementChurner.cs` | rebuild 耗时、Canvas 数 vs Batches 的反向代价 |
| `[5.1-Step3]` | 手段对照 + 压测 | `T51_UguiBench.cs` | ms p50/p95、顶点数、LayoutGroup/SetActive 结论 |

### [5.2] UGUI Raycast 射线检测

- **场景** `T52_UGUIRaycast.unity`
- **对照**：Baseline = 全屏遮罩 + 全部 `raycastTarget=true`；Variant = 关非交互 target + `RectMask2D` + 拆 Canvas + `ICanvasRaycastFilter`。

| 编号 | 内容 | 产出脚本 | 观测指标 |
|---|---|---|---|
| `[5.2-Step1]` | 基线 | `T52_RaycastBaseline.cs` | `EventSystem.RaycastAll`、候选数、`List<RaycastResult>` 分配 |
| `[5.2-Step2]` | 裁剪对照 | `T52_RaycastOptimizer.cs` | 候选数 N → k、ms、分配 |
| `[5.2-Step3]` | 压测 + 交互开销 | `T52_RaycastBench.cs`、`T52_DragStress.cs` | ms、事件数；「成本 ≈ 遍历 Graphic 数」 |

---

## 8. 执行流程（每轮固定契约）

1. 你指定编号，如 `开始执行 [1.1-Step1]`。
2. Claude 先给**原理简述 + 设计意图 + 验收标准**（3～8 行，不写代码）。
3. 然后**只实现该编号的最小代码**（2～3 个脚本 + 挂载说明），**必须包含一个 A 档采集/跑分脚本**，自动写 `Results/Txx_stepN_*.csv`。
4. Claude 给操作步骤：进 Play、按哪个键、切哪个开关、需要你做的 B/C 档动作。
5. 你反馈截图 / 报错 / 手感（**数字不用念**）。
6. Claude 直接读 CSV 分析，写进 README 的「实测数据」与「结论与边界」，再决定下一步。CSV 与 Profiler 对不上先查埋点；数据与预期不符先修实验设计。

**每轮不做**：不提前实现下一步、不重构上一步、不为好看加功能。

---

## 9. 里程碑

| 里程碑 | 内容 | 验收 |
|---|---|---|
| M0 | `_Common` 6 个辅助 + `[1.1-Step1]` | 任意实验场景 HUD 正常显示 FPS / GC / 内存 |
| M1 | 阶段一 12 轮 | 4 个 README 都有 CSV 与截图，能回答「为什么」 |
| M2 | 阶段二 12 轮 | 能画出「规模 → 耗时」曲线并指出拐点 |
| M3 | 阶段三 9 轮 | 同一张图跑 5 种寻路，对比表完整 |
| M4 | 阶段四 12 轮 | Overdraw 图 + SRP Batcher 矩阵 + 选型表 |
| M5 | 阶段五 6 轮 | 定量说出 rebuild 与 raycast 各花多少 |

## 10. 验证方式（每个 Step 同一套）

1. **功能**：场景直接 Play，无 Console 报错；切换开关后可视化随之变化。
2. **数值**：CSV 生成且行数正确；3 次中位数波动 < 15%（否则先怀疑噪声）。
3. **机制**：对照必须能「复现—解释—关闭再反转」三句话讲清。
4. **文档**：「结论与边界」必须包含至少一条「这个机制**不**解决什么问题」。
