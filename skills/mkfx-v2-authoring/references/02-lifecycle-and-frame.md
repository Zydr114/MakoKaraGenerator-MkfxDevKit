# SDK v2 入口生命周期、准备数据与当前帧

> 本文档由 `scripts/sync-sdk-docs.py` 自动从 `deps/MakoKaraGenerator-App/docs/style-reference/script-sdk-v2.md` 按专题同步切分。

---

## 5. 入口与准备数据

### 5.1 生命周期

固定输入准备时调用一次 `Declare`。对请求时刻，宿主按需要依次执行文字阶段、合成文字结果、解析粒子，再执行晚期绘制阶段。预览跳转、重复取帧和乱序取帧都通过目标歌曲时刻直接求值。

| 接口 | 作者实现的方法 |
| --- | --- |
| `IPureKaraokeEffect<TPrepared>` | `TPrepared Declare(DeclareContext source)`；`void Evaluate(in TextFrame frame, TPrepared data, TextOutput output)` |
| `IPureVisualEffect<TPrepared>` | 上述两个方法，加 `void EvaluateVisuals(in VisualFrame frame, TPrepared data, VisualOutput output)` |
| `IPureKaraokeEffect` | 相同入口，准备类型统一写成 `PreparedEffect` |
| `IPureVisualEffect` | 使用 `PreparedEffect` 的晚期入口，搭配非泛型文字入口 |

泛型入口的 `TPrepared` 派生自 `PreparedEffect`，文字与晚期阶段共用同一个准备类型。接口负责泛型与非泛型调用之间的转接。

固定参数、源码、包资源、工程内容、字体布局、分析输入、画布或成片时长变化时，会建立对应的新准备结果。单纯跳转时刻可复用同一准备数据。

### 5.2 准备结果

推荐用 `sealed record` 保存数值、源身份、资源句柄和不可变集合。嵌套成员也使用只读数据。临时计算可使用局部变量、数组和局部集合，结束后转为 `ImmutableArray` 等固定值。

`PreparedEffect` 提供三个可初始化成员：

| 成员 | 默认值 | 用途 |
| --- | --- | --- |
| `Particles` | `ParticleSchedule.Empty` | 连续与事件爆发计划 |
| `VisualOutputs` | `[]` | 晚期绘制的具名输出 |
| `GeometrySampling` | `GeometrySamplingPolicy.Exact` | 粒子最终锚点的几何采样策略 |

没有准备数据时返回 `PreparedEffect.Empty`。在派生记录上用对象初始化器设置上述成员。

`DeclareContext`、帧、输出 writer、`ParticleFrame`、源查询服务和媒体采样服务在各自阶段调用内使用。长期使用的数据以返回的只读值或准备记录保存。

### 5.3 `DeclareContext`

| 成员 | 类型 | 内容 |
| --- | --- | --- |
| `Content` | `ContentCatalog` | 完整源歌词目录 |
| `Scene` | `SceneCatalog` | 完整场景目录 |
| `Parameters` | `ParameterValues` | 当前导出的固定参数 |
| `Audio` | `AudioFeatures` | 固定音频分析 |
| `Media` | `MediaQueryCatalog` | 当前导出的背景查询目录 |
| `Resources` | `ResourceCatalog` | 当前包修订的资源 |
| `Seed` | `ulong` | 固定种子 |
| `InstanceId` | `EffectInstanceId` | 当前实例身份 |
| `Random` | `DeterministicRandom` | 固定种子与实例的随机服务 |
| `Timeline` | `TimelineIndex` | 真实源事件索引 |
| `Indexes` | `SourceIndexes` | 时间线、装载、基础布局和基础播放头索引 |
| `CanvasSize` | `Vector2` | 画布逻辑宽高 |
| `ProjectDurationUs` | `long?` | 工程明确设置的成片时长；未设置时为 `null` |

脚本使用同步、确定性的 C# 计算。数学函数、自定义纯辅助方法、明确使用 ordinal 规则的文本比较、局部集合和不可变集合都可用于组织效果。时间、随机、资源和分析数据通过以上输入取得。

### 5.4 C# 辅助计算

以下标准库写法可配合 SDK 组织效果：

| 用途 | 常用写法 |
| --- | --- |
| 数学与插值 | `Math`、`MathF`，例如 `Sin`、`Cos`、`Clamp`、`Min`、`Max` |
| 文本处理 | `Concat`、`Join`、`Substring`、`Replace`、`Trim`、`Split`、`ToLowerInvariant`、`ToUpperInvariant` |
| 文本比较 | `StringComparison.Ordinal` / `OrdinalIgnoreCase`，`StringComparer.Ordinal` / `OrdinalIgnoreCase` |
| 局部集合 | 当前调用内创建的数组、`List<T>`、`Dictionary<TKey,TValue>`、`HashSet<T>` 和 immutable builder |
| 固定集合 | `System.Collections.Immutable`、`System.Collections.Frozen`，用于准备数据或固定查询结果 |
| 筛选与投影 | `Enumerable.Where`、`Select`、`ToArray` 等；排序显式传入 comparer / comparison |
| 向量与矩阵计算 | `System.Numerics` 的向量、矩阵、四元数与复数；SDK 坐标使用本参考的 `Point2` / `Vector2` |

字符串的搜索、前后缀和比较使用带 `StringComparison` 的重载，或字符重载。集合排序及二分查找显式传入比较规则。固定的网格、渐变、材质值和参数集合可在 `Declare` 中建立，逐时刻调用只计算与当前时刻有关的值。

## 6. 源歌词、场景与当前帧

### 6.1 源歌词目录

`source.Content` 提供 `Branches`、`Lines`、`Tokens`、`Ruby`。集合保持原始分支、行和行内元素顺序，序号从 0 开始。

| 类型 | 主要字段 |
| --- | --- |
| `SourceBranch` | `Id`、`Name`、`Role`、`SourceOrder`、`LineIds` |
| `SourceLine` | `Id`、`BranchId`、`Text`、`TimeRange?`、`TimingStatus`、`SourceOrder`、`TokenIds`、`RubyIds` |
| `SourceToken` | `Id`、`BranchId`、`LineId`、`Text`、`TimeRange?`、`TimingStatus`、`SourceOrder` |
| `SourceRuby` | `Id`、`LineId`、`BaseTokenId`、`Text`、`Language?`、`Segments` |
| `SourceRubySegment` | `Id`、`Text`、`TimeRange?`、`TimingStatus` |

查找方法：`GetBranch(id)`、`GetLine(id)`、`GetToken(id)`、`TryGetToken(id, out token)`、`GetRuby(id)`；`FindTokens(text, comparison = StringComparison.Ordinal)` 按文本找元素，比较方式可取 `Ordinal` 或 `OrdinalIgnoreCase`。

`SourceTimingStatus` 为 `Missing`、`Imported`、`Estimated`、`Edited`、`Confirmed`、`Invalid`。可用于执行的定时数据具有有效时间区间；`Missing` 对应空时间。注音片段保留各自的源时间，适合在准备阶段构造与注音同步的动画表。

### 6.2 场景目录

`source.Scene` 的 `Nodes`、`Programs`、`Clips`、`LeadIns` 描述固定的场景结构：

| 类型 | 字段与含义 |
| --- | --- |
| `SourceNode` | `Id`、`ParentId?`、`Kind`、`Layout`、`ReferenceRatio`、`BranchId?`、`LineId?`、`RubyId?`、`Order` |
| `SourceProgram` | `Id`、`BranchId`、`RootNodeId`、`DefaultNodeId` |
| `SourceClip` | `Id`、`ProgramId`、`ContainerId`、`LineIds`、`TimeRange` |
| `SourceCue` | `Id`、`ProgramId`、`TargetLineId`、`ContainerId`、`Enabled`、`TimeRange?` |

`SceneNodeKind` 为 `Group`、`Text`；`NodeLayoutKind` 为 `None`、`FreeLine`、`SlotSequence`、`TranslationFlow`、`Ruby`。`GetNode(id)` 查询指定节点。运行中某行具体装载到哪个槽位，可从当前帧的 `FrameLine` 读取。

### 6.3 `TextFrame`

`frame.Source` 为该实例的 `DeclareContext`；`frame.TimeUs` 为当前时刻。以下快捷属性与固定输入对应：`Parameters`、`Audio`、`Resources`、`Random`、`Timeline`、`Indexes`、`CanvasSize`、`ProjectDurationUs`。

| 其他成员 | 内容 |
| --- | --- |
| `Presentations` | 当前输出绑定内的文字和标记 |
| `LineLoads` | 行的正常装载与退场阶段 |
| `Geometry` | 各字族的基础几何 |
| `Clusters` | 当前真实字簇，按目标身份去重 |
| `LineGeometry` | 行基础几何 |
| `MarkGeometry` | 提示文字标记基础几何 |
| `GroupGeometry` | 场景组基础几何 |
| `Baseline` | 静态继承后的外观基线 |
| `Binding` | 当前实例的输出绑定 |
| `OutputMode` | `Opaque` 或 `Transparent` |
| `Media` | 本次调用的背景媒体采样入口 |

文字阶段读取源几何与源样式，宿主随后按实例顺序合成各实例的输出。每次文字调用完整成功返回时发布该次输出。

### 6.4 当前展示与演唱进度

`FramePresentations` 提供 `LinesInBinding`、`TokensInBinding`、`MarksInBinding`，以及真实组目录 `Groups`。

从工程 Schema v36（0.121.0）起，开启 `ParticipateInTextEffects` 的内联前奏单元以合成字词 `__mako_leadin__/{cueId}/{unitIndex}` 出现在 `TokensInBinding` 中，排在同一行的歌词字词之前。遍历字词的现有文字过渡、强调和材质 `.mkfx` 可直接作用于这些单元。开启 `SyncSingingEmphasis` 时，强调效果可读取各单元推进区间的演唱进度，默认进度来源为 `Missing`。SDK 为二进制兼容保留 `MarksInBinding` 和 `TextMarkTarget`，内联前奏在 `MarksInBinding` 中没有条目。

`FrameLine` 包括 `LineId`、`BranchId`、`BindingId`、`NodeId`、`ParentId`、`ProgramId`、可空的 `ClipId` / `CueId`、`DisplayPhase`、`EnterProgress` 和 `Target`。`DisplayPhase` 为 `Preparing`、`Performing`、`Retained`。

`FrameToken` 包括 `TokenId`、`BranchId`、`LineId`、`BindingId`、可空的 `OccurrenceId`、`SourceText`、`Performance`、`WithRuby`、`BaseOnly`。

`PerformanceSample` 的完整字段：

| 字段 | 含义 |
| --- | --- |
| `TimeRange?`、`DurationUs?` | 演唱区间及其时长 |
| `ElapsedUs?` | 相对演唱起点的局部时间，起唱前可为负数 |
| `Progress?` | `[0,1]` 演唱进度 |
| `IsCurrent` | 当前时刻处于演唱半开区间 |
| `IsSung` | 已到演唱终点 |
| `ProgressSource` | `Token`、`RubySegment`、`Line`、`Missing`、`Unavailable` |

展示阶段、入场进度、布局退出进度与演唱进度分别表达各自的动画时钟。常用逐字效果以 `IsCurrent` 和 `Progress` 判断当前字。`FrameMark` 描述真实提示标记，包含 `Target`、`TargetLine`、`ParentId`、`Text`、`IsElapsed`、`AnimationOpacity`。
