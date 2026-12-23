# 1.1 内存分配与 GC

在 Unity **2021.3.45f2** 打开 `UnityClient`，进入 [T11_MemoryAndGC.unity](Scenes/T11_MemoryAndGC.unity) 并点 **Play**。左侧选一个切片，先读说明，再运行 **B（基线写法）** 或 **A（推荐写法）**。同一时刻只跑一侧。**一键 AB 对比** 会先跑 B 约 3 秒，清场后再跑 A，左右卡片留下成绩。

不要把 A 和 B 放到两个线程里同时跑。Unity 的对象 API 只能在主线程调用，而且 GC 会停住整个进程：B 一旦触发回收，A 也会被卡住。

`F1` 显示或隐藏性能 HUD。卡片上的「每帧分配」只统计该切片这一帧业务代码，不含界面。操作栏右侧的 **显示图解** 默认关闭，手动打开后会在运行 B / A 时同步播放 OnGUI 原理动画（不计入采样耗时与分配）。

## 切片索引

| 切片 | 解决什么问题 | 游戏开发典型场景与例子 | 文件 |
| --- | --- | --- | --- |
| 数组复用 | 每帧都要一块临时缓冲时，不要每次 `new byte[]` | 网络收发包序列化缓冲、音频 PCM 采样缓冲、存档流式读写临时块 | [T11_01_ArrayReuse.cs](Scripts/Cases/T11_01_ArrayReuse.cs) |
| 对象池 | 高频出生、用完即弃的 C# 对象 | 弹幕子弹与命中特效、战斗伤害飘字、高频技能/伤害事件参数 | [T11_02_ObjectPool.cs](Scripts/Cases/T11_02_ObjectPool.cs) |
| 字符串拼接 | 一帧里用 `+` 循环拼字符串 | HUD 调试/战绩面板拼装、技能动态富文本拼接、高频战斗日志 | [T11_03_StringBuild.cs](Scripts/Cases/T11_03_StringBuild.cs) |
| 避免装箱 | 把 `int` 放进 `ArrayList` 这类只接受 `object` 的容器 | 通用事件系统传值类型参数、属性黑板存值类型、枚举做字典键 | [T11_04_AvoidBoxing.cs](Scripts/Cases/T11_04_AvoidBoxing.cs) |
| 避免闭包 | 循环里新建捕获局部变量的 lambda | DOTween/计时器高频注册回调、列表排序传捕获 lambda、AI 行为树回调 | [T11_05_AvoidClosure.cs](Scripts/Cases/T11_05_AvoidClosure.cs) |
| GetComponents | `GetComponents<T>()` 每次返回新数组 | 角色换装/隐身批量开关 Renderer、受击查全部伤害组件、UI 查子控件 | [T11_06_GetComponentsNonAlloc.cs](Scripts/Cases/T11_06_GetComponentsNonAlloc.cs) |
| 对象成本 | 同样数量的单位，放进 GameObject 还是结构体数组 | 割草/RTS 大规模小兵、海量弹幕与掉落物逻辑层、纯数据地图格子 | [T11_07_ObjectCostLadder.cs](Scripts/Cases/T11_07_ObjectCostLadder.cs) |
| LINQ 热路径 | 在 Update 里用 LINQ 筛同一批数据 | AI 每帧筛选最近敌人、背包实时过滤排序、技能索敌筛选存活单位 | [T11_08_LinqHotPath.cs](Scripts/Cases/T11_08_LinqHotPath.cs) |
| 协程迭代器 | 每帧新建 yield 迭代器，只推进一步 | 技能冷却/Buff 倒计时、受击闪白计时器、高频延迟回收或状态步进 | [T11_09_CoroutineIterator.cs](Scripts/Cases/T11_09_CoroutineIterator.cs) |
| 标签比较 | 每帧读 `.tag` 反复判断身份 | OnTriggerEnter/OnCollisionEnter 判定阵营、射线检测、子弹命中过滤 | [T11_10_CompareTag.cs](Scripts/Cases/T11_10_CompareTag.cs) |
| 事件订阅滞留 | 订阅后不注销，处理者越积越多 | UI 面板开关监听全局事件总线、角色销毁注销广播、切场景内存泄漏 | [T11_11_EventRetention.cs](Scripts/Cases/T11_11_EventRetention.cs) |

每个文件上半是痛点、好处和边界，下面分成 `Bad` 与 `Good` 两段，业务结果相同。

## A vs B

| 切片 | B 基线写法 | A 推荐写法 | 跑起来应看到 |
| --- | --- | --- | --- |
| 数组复用 | 每次 `new byte[128]` | 反复写同一块缓冲 | B 每帧分配明显更高，A 接近 0 |
| 对象池 | 每帧 `new` 临时对象 | 预热后的池借出再归还 | 稳定后 A 的每帧分配接近 0 |
| 字符串拼接 | 循环里 `+` | 复用 `StringBuilder`，最后 `ToString` 一次 | B 的分配随段数迅速变大 |
| 避免装箱 | `ArrayList.Add(int)` | `List<int>` | B 每次放入都多一个装箱对象 |
| 避免闭包 | 捕获局部变量的 lambda | 静态方法，把上下文当参数 | B 每次回调多出闭包和委托 |
| GetComponents | 返回新数组的重载 | `GetComponents(List<T>)` | A 在列表容量稳定后接近 0 |
| 对象成本 | 400 个带渲染的 GameObject | 400 个结构体 | B 的 Total / Native 明显高于 A |
| LINQ 热路径 | `Where(...).ToArray()` | 手写循环填进复用列表 | B 每次筛选都新建枚举器和结果数组 |
| 协程迭代器 | 每步新建 yield 迭代器 | 普通方法推进同一状态对象 | B 每帧多出一批状态机对象 |
| 标签比较 | `.tag == "Player"` | `CompareTag("Player")` | B 每次读取标签都可能新建字符串 |
| 事件订阅滞留 | 只 `+=` 从不 `-=` | 订阅一次，清理时成对注销 | B 的订户逐帧累积，重复调用越来越多 |

对象成本这一片比的是占用，不是每帧分配。B 会在场景里生成方块，停止或对比结束后清掉。

事件订阅这一片同理：演示时 B 的订户会不断累积并重复处理消息，停止或对比结束后由清理代码统一注销。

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
- LINQ 和协程在启动流程、编辑器工具和一次性分段流程里仍然好用；把它们放进每帧热路径前先看分配。
- 真的需要标签字符串本身时再读 `.tag`，判断身份用 `CompareTag`。
- 事件订阅必须成对：临时订户用完立刻 `-=`，长期订户在清理时注销。
- Editor 里的毫秒数只适合同一次 Play 里比较。要写进结论的绝对值，到 Development Build 里再看。
