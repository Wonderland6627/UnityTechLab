# 1.1 内存分配与 GC

在 Unity **2021.3.45f2** 打开 `UnityClient`，进入 [T11_MemoryAndGC.unity](Scenes/T11_MemoryAndGC.unity) 并点 **Play**。左侧选一个切片，先读说明，再运行 **B（常见错误）** 或 **A（教科书）**。同一时刻只跑一侧。**一键 AB 对比** 会先跑 B 约 3 秒，清场后再跑 A，左右卡片留下成绩。

不要把 A 和 B 放到两个线程里同时跑。Unity 的对象 API 只能在主线程调用，而且 GC 会停住整个进程：B 一旦触发回收，A 也会被卡住。

`F1` 显示或隐藏性能 HUD。卡片上的「每帧分配」只统计该切片这一帧业务代码，不含界面。

## 切片索引

| 切片 | 解决什么问题 | 文件 |
| --- | --- | --- |
| 数组复用 | 每帧都要一块临时缓冲时，不要每次 `new byte[]` | [T11_01_ArrayReuse.cs](Scripts/Cases/T11_01_ArrayReuse.cs) |
| 对象池 | 高频出生、用完即弃的 C# 对象 | [T11_02_ObjectPool.cs](Scripts/Cases/T11_02_ObjectPool.cs) |
| 字符串拼接 | 一帧里用 `+` 循环拼字符串 | [T11_03_StringBuild.cs](Scripts/Cases/T11_03_StringBuild.cs) |
| 避免装箱 | 把 `int` 放进 `ArrayList` 这类只接受 `object` 的容器 | [T11_04_AvoidBoxing.cs](Scripts/Cases/T11_04_AvoidBoxing.cs) |
| 避免闭包 | 循环里新建捕获局部变量的 lambda | [T11_05_AvoidClosure.cs](Scripts/Cases/T11_05_AvoidClosure.cs) |
| GetComponents | `GetComponents<T>()` 每次返回新数组 | [T11_06_GetComponentsNonAlloc.cs](Scripts/Cases/T11_06_GetComponentsNonAlloc.cs) |
| 对象成本 | 同样数量的单位，放进 GameObject 还是结构体数组 | [T11_07_ObjectCostLadder.cs](Scripts/Cases/T11_07_ObjectCostLadder.cs) |

每个文件上半是痛点、好处和边界，下面分成 `Bad` 与 `Good` 两段，业务结果相同。

## A vs B

| 切片 | B 常见错误 | A 教科书写法 | 跑起来应看到 |
| --- | --- | --- | --- |
| 数组复用 | 每次 `new byte[128]` | 反复写同一块缓冲 | B 每帧分配明显更高，A 接近 0 |
| 对象池 | 每帧 `new` 临时对象 | 预热后的池借出再归还 | 稳定后 A 的每帧分配接近 0 |
| 字符串拼接 | 循环里 `+` | 复用 `StringBuilder`，最后 `ToString` 一次 | B 的分配随段数迅速变大 |
| 避免装箱 | `ArrayList.Add(int)` | `List<int>` | B 每次放入都多一个装箱对象 |
| 避免闭包 | 捕获局部变量的 lambda | 静态方法，把上下文当参数 | B 每次回调多出闭包和委托 |
| GetComponents | 返回新数组的重载 | `GetComponents(List<T>)` | A 在列表容量稳定后接近 0 |
| 对象成本 | 400 个带渲染的 GameObject | 400 个结构体 | B 的 Total / Native 明显高于 A |

对象成本这一片比的是占用，不是每帧分配。B 会在场景里生成方块，停止或对比结束后清掉。

## 底层原理

托管对象在 `new` 的那一刻进入托管堆，由 GC **之后**回收，所以「这一帧分配了多少」「现在堆有多大」「GC 跑了几次」是三件事。GameObject、Transform、Renderer 在原生侧另有一份，要靠销毁来还。被许多物体共用的 Mesh、Material 是共享资源，没人引用之后才由卸载回收。

一句话：托管是延迟付账，原生是立刻付账，共享资源是最后一并结账。

## 边界

- 缓冲要交给别人长期保存，或每次长度都不同，不能复用同一块数组。
- 对象很少、活得很久，或归还后很难恢复干净，不要上对象池。
- 只拼两三段、又不在每帧热路径上，`+` 更清楚。
- 文字内容没变时，连 `StringBuilder.ToString` 的那一次分配也可以省掉，把上次的字符串留下来。
- 回调只注册一次，闭包只分配一次，通常不必改。
- `GetComponents` 只在启动时取一次，新数组可以接受。
- 数量很少、又必须用引擎组件时，直接用 GameObject。
- Editor 里的毫秒数只适合同一次 Play 里比较。要写进结论的绝对值，到 Development Build 里再看。
