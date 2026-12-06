# SDK v2 实战编写经验与避坑指南

本文档汇总了在真实 Vulkan GPU 渲染与 720 帧工坊准入验证中沉淀的核心模式，供编写复杂控制器、注音分离、逐字退场及混合图效果包时查阅。

---

## 1. 纯度分析器与零分配规范（`MKV2001`–`MKV2009`）

`mkfx check --compile --strict` 会把 `MKV2008` / `MKV2009` 分配提示也视为失败，确保正式效果包在 60fps 导出时零 GC 抖动：

1. **禁止 `out`/`ref` 与元组解构（`MKV2003` Error）**
   - `dict.TryGetValue(k, out var v)` 会直接报 `MKV2003` → 改写为 `dict.ContainsKey(k) ? dict[k] : fallback`。
   - `var (a, b) = Helper(...)` 同样会触发 `MKV2003` → 定义轻量 `readonly record struct` 承接多返回值。
2. **热路径资源全部前移至 `Declare` 预建（消除 `MKV2008` / `MKV2009`）**
   - 预建不可变查找表：`ImmutableDictionary<TokenId, ulong>`（确定性随机种子）、`ImmutableDictionary<RubyId, ImmutableArray<RubySegmentSpan>>`（注音分段表）。
   - 对于随动画进度变化的 `GlowValue` 或 `BindGraph` 绑定参数，在 `Declare` 预建 32~64 档量化 `ImmutableArray<GlowValue>` / `ImmutableArray<GraphBindingValue>`，在 `Evaluate` 按下标 `O(1)` 读取，完全零堆分配。
   - 热路径空数组写 `ImmutableArray<T>.Empty`，不写 `[]`；遍历几何与行装载使用索引 `for` 循环，避免 LINQ、委托闭包与临时 `List`/`Dictionary`。
3. **无分配同行字序统计**
   - 需要按从左到右 / 从右到左错峰入场或退场时，直接按 `token.BindingId` 筛选并对比 `AdvanceBounds.Center.X`（坐标相近时用帧内序号 `j < i` 破平）统计 `rank` 与 `count`。单行字符通常在几十以内，纯栈上二重循环即可做到零分配，并天然隔离正常行与 `ExitReplica`。

---

## 2. 目标粒度、可逆矩阵与模拟 3D 翻折

| 目标类型 | 取得方式 | 支持操作 | 限制 / 注意事项 |
| :--- | :--- | :--- | :--- |
| `TokenFamilyTarget` | `token.WithRuby` | 仿射、透明度、两态外观（填充/描边/阴影/辉光/扫字）、`BindGraph`、材质参数 | 连带主字与关联 Ruby 一同变换 |
| `BaseTokenTarget` | `token.BaseOnly` | 仿射、透明度、两态外观、扫字、材质参数 | 仅作用于主字，关联 Ruby 保持原位 |
| `TextClusterTarget` | `cluster.Target` | 字簇仿射（`cluster.affine`）、字簇网格（`cluster.warp`） | **不支持** `MultiplyOpacity`、`SetGlow`、`SetFill`、`SetStrokes` |

- **连字安全**：写入单字或字簇前，务必检查 `geometry.BaseGeometry.CanTransformIndependently` 与 `cluster.Geometry.CanTransformIndependently`，跳过共享字簇可避免 `UnsupportedGlyphPartition`。
- **可逆矩阵下限**：`new Affine2(a, b, c, d, tx, ty)` 在 `float32` 精度下必须可逆；缩放系数必须夹取正下限（如 `>= 0.05`），切勿直接缩至 `0` 导致 `InvalidTransform`。
- **模拟 3D 翻折投影**：在 `TokenFamilyTarget` 上使用 `Rx(rx) * Ry(ry) * Rz(rz)` 的正交 2D 投影：
  - `a = s * (cosY * cosZ)`、`c = s * (-cosY * sinZ)`
  - `b = s * (sinZ * cosX + cosZ * sinY * sinX)`、`d = s * (cosZ * cosX - sinZ * sinY * sinX)`
  - 矩阵行列式为 `s² * cosX * cosY`，经过 `±90°` 时须对 `cosX` 与 `cosY` 各自保留符号并夹取绝对值下限（如 `>= 0.05`）。
- **曲线过冲夹取**：若允许 `CurveValue` 过冲做弹性回弹，位置/缩放插值可保留过冲，但传给 `MultiplyOpacity` 或颜色 Alpha 的值仍须 `Math.Clamp(..., 0.0, 1.0)`。

---

## 3. 行级入场、逐字退场与 `ExitReplica`

1. **行入场基准时刻**：行显现时（含前奏或双槽位提前揭示）应通过 `frame.Indexes.Presentations.Get(token.BindingId)` 读取 `RevealTimeUs`，而不是仅依赖首字演唱时间；尚未轮到入场的字必须显式调用 `output.MultiplyOpacity(token.WithRuby, 0.0)`，否则会提前静止显示。
2. **退场完成持续写零透明**：某字退出完成（`u >= 1.0`）后，同行后续字仍在演唱期间**必须持续调用 `output.MultiplyOpacity(token.WithRuby, 0.0)`**，绝不可 `continue` 跳过（跳过会导致宿主按默认不透明度 `1` 将该字重新闪现出来）。
3. **句尾最后字续播**：在 `manifest.json` 中声明 `"lineExit": {"durationUs": 1500000}`（上限 `3_000_000` us）并加入 `"line.exit"` 能力。进入 `TextLinePhase.ExitReplica` 阶段后，读取 `load.HideTimeUs ?? presLoad?.HideTimeUs ?? frame.TimeUs` 与 `load.ExitDurationUs` 接续退场；无单字定时的元素可兜底使用 `load.ExitProgress`。
4. **超长行时序自适应**：若 `(count - 1) * staggerUs + charUs` 超过行可见时长（`HideTimeUs - RevealTimeUs`）或 `load.ExitDurationUs`，应按比例等比压缩单字时长与错峰间隔，防止行尾字符被截断。

---

## 4. 主字与注音（Ruby）分离控制及兜底切片

- `TextFrame.Presentations.TokensInBinding` 的 `Performance` 仅代表主字，不包含注音分段定时。
- 在 `Declare` 中遍历 `source.Content.Ruby` 的 `Segments`，按顺序累加 `Text.Length` 构造 `[Utf16Start, Utf16End)` 与 `TimeRange?` 查找表。
- 在 `Evaluate` 中按 `cluster.Utf16Start` 定位分段；若分段未独立定时或单分段含多个字簇，按字簇 `AdvanceBounds.Width` 占比（零宽则按序号均分）对主字/分段 `TimeRange` 做连续无重叠时间切片，即可让未定时注音也逐个自然响应。

---

## 5. 混合 `controller` + 局部 `BindGraph` 与 SkSL 坑点

1. **绑定范围对齐**：同时导出 `controller` 与 `graph` 时，`graph.bindingKinds` 必须覆盖 `controller.bindingKinds` 全集，否则在绑定到 `tokens` 等范围时会触发 `PackageBindingNotAllowed`。
2. **局部 `BindGraph`（如逐字 `Blur`）防裁切同行其余文字**：
   - 仅对行内部分 `tokenFamily` 绑定纯 `Blur` 图（不含 `Transform` 节点）时，宿主区域收紧会把整行 `WorkBounds` 缩到已绑图字族并集，裁掉同行右侧未退出字符。
   - **标准解法**：在 `tokenFamily` 图末尾串联一个单位 `Transform` 节点（`id: "fit"`），并在 `Declare` 通过 `GraphTransformValues` 将其 `outputBounds` 显式设为 `new Rect2(0, 0, source.CanvasSize.X, source.CanvasSize.Y)`（`mkfx init --template hybrid` 已内置该完整范式）。
3. **Blur 外扩与透明输出**：
   - `Blur` 节点 `bounds.expandPx` 必须声明 `"ceil(3 * parameter:sigmaParam)"`，且 `maxExpandPx`、`maxSampleOffsetPx` 及图根 `bounds.maxExpandPx` 均须覆盖 `3 * max(sigma)`。
   - SkSL 接收清单 `color` 参数时必须写 `layout(color) uniform float4 ...;`，并输出**预乘 Alpha** 颜色 `half4(rgb * alpha, alpha)`。
   - 依赖 `BackgroundMedia` / `BackdropBelow` 的材质必须声明 `fallback`（纯色或 `LinearRgb` 渐变，`#RRGGBBAA`）以及 `outputs[].bypass = {"kind": "materialFallback", "mapping": "identity"}`，确保透明导出时平滑回退且零 Error。
