# 1.3 资源加载与卸载

在 Unity **2021.3.45f2** 打开 `UnityClient`，进入 [T13_AssetLifecycle.unity](Scenes/T13_AssetLifecycle.unity) 并点 **Play**。左侧选一个切片，先读说明，再运行 **B（基线写法）** 或 **A（推荐写法）**，或直接点 **一键 AB 对比**。

`F1` 显示或隐藏性能 HUD。卡片上的「每帧分配」只统计该切片这一帧业务代码，不含界面。操作栏右侧的 **显示图解** 默认关闭，手动打开后会在运行 B / A 时同步播放 OnGUI 原理动画（不计入采样耗时与分配）。

## 切片索引

| 切片 | 解决什么问题 | 游戏开发典型场景与例子 | 文件 |
| --- | --- | --- | --- |
| Resources 加载与成对卸载 | 热路径不要反复 `Resources.Load` + `UnloadAsset`，应缓存复用并在结束时成对卸载 | 配置表/本地化文本读取、高频音效或图标加载、UI 面板重复打开时的静态资产复用 | [T13_01_ResourcesLoadUnload.cs](Scripts/Cases/T13_01_ResourcesLoadUnload.cs) |
| 引用计数管理共享资源 | 多处共用同一批原生纹理时，不要各自创建副本，用引用计数共享并在归零时释放 | 多怪物共享贴图/材质、背包与商店共用道具图标、AssetBundle 公共依赖包引用计数 | [T13_02_RefCountLifecycle.cs](Scripts/Cases/T13_02_RefCountLifecycle.cs) |
| UnloadUnusedAssets 职责边界 | 不要在热路径靠 `Resources.UnloadUnusedAssets()` 替代显式 `Object.Destroy` | 战斗/UI 热路径临时纹理即时释放 vs 切场景 Loading 界面统一兜底卸载 | [T13_03_UnloadUnusedAssets.cs](Scripts/Cases/T13_03_UnloadUnusedAssets.cs) |
| 原生资源泄漏复现 | 运行时 `new Texture2D` / `Material` 不会被托管 GC 收走，必须复用或显式 `Destroy` | 战争迷雾/小地图动态贴图、玩家头像裁剪、截图预览、`renderer.material` 实例化未销毁 | [T13_04_NativeLeakRepro.cs](Scripts/Cases/T13_04_NativeLeakRepro.cs) |

每个文件上半是痛点、好处和边界，下面分成 `Bad` 与 `Good` 两段，业务结果完全一致（卡片下方校验和可对照）。

## A vs B

| 切片 | B 基线写法 | A 推荐写法 | 跑起来应看到 |
| --- | --- | --- | --- |
| Resources 加载与成对卸载 | 每次读取都 `Load` + `UnloadAsset` | 首次加载缓存复用，退出时成对 `UnloadAsset` | B 耗时与每帧分配远高于 A，A 累计 Load 仅 1 次 |
| 引用计数管理共享资源 | 24 次借用各自 `new Texture2D` 并 `Destroy` | 引用计数表共享 4 张纹理，归零时 `Destroy` | 峰值纹理数从 24 降到 4，A 的中位耗时明显低于 B |
| UnloadUnusedAssets 职责边界 | 置 `null` 后周期性调 `UnloadUnusedAssets()` | 用完当帧立即显式 `Object.Destroy` | B 因全图扫描出现周期性卡顿尖峰，A 耗时平稳 |
| 原生资源泄漏复现 | 每帧 `new Texture2D` 不 `Destroy` | 预分配并复用单张 `Texture2D`，退出时 `Destroy` | B 的存活纹理数与原生内存逐帧攀升，A 恒定 1 张 |

## 底层原理

Unity 的资产分两层：**C# 托管包装壳**（很小，归 GC 管）和 **C++ 原生资产/显存数据**（占大头，归引擎生命周期管）。丢掉 C# 引用并不会自动释放原生纹理/材质/网格；反过来，在热路径反复 `Load/Unload` 或调用 `UnloadUnusedAssets()` 做全图扫描，会把本该平摊到加载期的开销全部打在主线程帧时间上。

一句话：热路径靠缓存与引用计数复用，动态原生对象谁创建谁 `Destroy`，`UnloadUnusedAssets` 留给切场景兜底。

## 边界

- 体积很大且整局只用一次的资产（如一次性过场大图），用完后应立即卸载，不要为了“复用”而常驻内存。
- `Resources.UnloadAsset` 只能卸载贴图、文本、音频、网格等非场景对象资产，不能直接传 `GameObject` 或 `Component`。
- 引用计数必须严格成对 `Acquire`/`Release`，实际项目应封装成句柄或集中管理器，避免业务代码漏掉释放导致永久常驻。
- 整关结束、场景实例全部销毁后，调用一次 `Resources.UnloadUnusedAssets()` 清理 Prefab 间接依赖是合理且常见的兜底手段。
- Editor 里的毫秒数只适合同一次 Play 里相对比较；要看真实的原生内存与显存曲线，建议在 Development Build 中配合 Memory Profiler 观察。
