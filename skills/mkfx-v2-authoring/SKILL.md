---
name: mkfx-v2-authoring
description: >-
  End-to-end guide for wish-driven authoring, debugging, Vulkan rendering verification,
  preview generation, and deterministic .mkfx packaging of MakoKaraGenerator SDK v2
  effect packages using the standalone mkfx CLI.
---

# MKFX SDK v2 效果包开发与验收工作流（`mkfx` DevKit）

面向开发者与“许愿式 Agent”的 MakoKaraGenerator SDK v2（`packageVersion: 3`、`sdkVersion: "2.0.0"` 至 `"2.10.0"`、`shaderProfile: "skia-ganesh-3.119.4-v2"`）完整闭环指南。所有操作统一通过单文件 CLI `mkfx` 完成。

用 `mkfx --version` 确认本地 SDK。初始化模板保留 2.0 兼容性。临时光、临时阴影、图权重和 `optionalRequires` 需要 2.1 或更高版本。按用到的最高能力选择清单次版本。

- SDK 2.3 提供 [字形轮廓、Path2 与扫字交点探针](references/sdk-v2-p2-manual.md)。`frame.Shapes` 需要 `geometry.outline`，`frame.Sweep` 需要 `sweep.ink`。只读查询无需额外写入目标。SDK 自带的 `TryGetOutline`、`TryArrivalTime`、`TryAge` 可使用 `out var`。
- [P3 手测 · SDK 2.4.0 局部纹理与连续参数](references/sdk-v2-p3-manual.md)。图与材质可在 Declare 中取得类型化槽。帧内绑定句柄不能保存在准备记录中。
- [P4 手测 · SDK 2.5.0 变形链与自由绘制](references/sdk-v2-p4-manual.md)。固定网格与路径放进 Declare。使用 DrawProbe 检查分层，使用 WaveProbe 检查变形链。
- [P5 手测 · SDK 2.6.0 临时材质层、浮点表面与字形光照](references/sdk-v2-p5-manual.md)。LayerProbe 从原样式叠色，LightProbe 演示有符号距离与法线。
- [P6 手测 · SDK 2.7.0 音画联动与粒子](references/sdk-v2-p6-manual.md) · [新增 API](references/sdk-v2-p6-api.md)
- [P7 手测 · SDK 2.8.0 投影、文字表面与残影](references/sdk-v2-p7-manual.md) · [新增 API](references/sdk-v2-p7-api.md)
- [P8 手测 · SDK 2.9.0 本体替换、碎散与快门](references/sdk-v2-p8-manual.md) · [新增 API](references/sdk-v2-p8-api.md)
- [P9 手测 · SDK 2.10.0 留边切片](references/sdk-v2-p9-manual.md) · [新增 API](references/sdk-v2-p9-api.md)

音画联动可先选 `synthetic-120bpm` 夹具，再用主音轨复核。投影或残影要测切点两侧和重新装载。本体接管需要同时声明 `visuals.textSurface`、`visuals.replacement` 与目标的 `VisualTransform`，逐项提交获权结果。用 `canvas.motionBlur.enabled` 分别测试单时刻与多样本，比较透明输出和非顺序跳转，注意八次采样共享一帧的图元与历史预算。

SDK 2.2 起可使用下列查询和作者库。

- 逐簇动画先按 `load.Line.BindingId` 定位，再用 `frame.Text.Select().InLoad(load.Line.BindingId).BaseOnly().WithInk().IndependentOnly().InVisualOrder()` 筛选。时间起点用 `load.RevealTimeUs`。保留原有 `frame.Geometry` 数组，索引入口为 `frame.GeometryIndex`。
- `Animation`、`Window`、`Stagger`、`Ease`、`MathEx`、`Noise` 均按显式输入求值。窗口压缩用 `Window.Fit`，写透明度前对过冲曲线限幅。详见[作者库](references/01-manifest-and-basics.md)。
- `frame.Events` 需要声明 `timeline.events.v2`，沿用实例的源订阅。读取事件不需要专门的输出目标。见[事件查询](references/04-timeline-particles-visuals-svg.md)。

## 1. 许愿式开发 5 步闭环

1. **环境体检（首次执行）**
   ```bash
   mkfx doctor --json
   ```
   - 确认 `vulkanReady: true`、`scriptSdk.ready: true`、`embeddedFont.ready: true`。
   - 若处于严格工作目录沙盒或只读 `$HOME` / CI 环境，可通过环境变量 `MKFX_CACHE_DIR=./.mkfx-cache` 或全局参数 `mkfx --cache-dir ./.mkfx-cache ...` 将 SDK 解压与编译缓存隔离到当前目录。
   - 若系统未安装 `mkfx`，请先按 DevKit 仓库 `scripts/install.sh`（Linux x64）或 `scripts/install.ps1`（Windows x64）安装预编译单文件二进制；若未装 `ffmpeg`，仍可完整运行 `verify` 拼图与 `preview --format webp`。
2. **愿望拆解与方案对齐（写代码前先与用户确认）**
   - 将用户的自然语言效果需求拆解为：
     - **架构选型**：纯控制器 `controller` / 零 C# 纯图 `graph` / 纯材质 `material` / 控制器+图混合 `hybrid`；
     - **生命周期**：入场（`RevealTimeUs`）、演唱中（`Performance.Progress` / `SungCoverage` / 音频 / 背景特征）、注音响应（`Ruby`）、退场（`lineExit` + `ExitReplica`）；
     - **核心可调参数**（控制在实用、清晰的范围内，带合理上下界与中文 `label`）。
   - 若存在重要审美/交互分歧，先向用户简明确认方案再动手实现。
3. **脚手架创建与编码**
   ```bash
   mkfx init <effect-dir> --template <controller|visual|graph|material|hybrid> --id <packageId> --name "<中文名>"
   ```
   - 模板选择：`controller`（纯文字变换/辉光）、`visual`（文字入场/退场 + 画布晚期绘制 `IPureVisualEffect` + `lineExit`）、`graph`（零 C# 纯图 + SkSL）、`material`（纯材质含透明兜底）、`hybrid`（控制器 + 局部 `BindGraph` 防裁切）。
   - 默认生成隔离目录 `<effect-dir>/{package/, verify.json}`：**仅 `package/` 会被打进 `.mkfx`**，`verify.json` 留在外层避免触发 `PackageFileUndeclared`。
   - **配置 `verify.json` 或挑选采样时刻时，直接查阅 [10-cli-and-verify-schema.md](references/10-cli-and-verify-schema.md)**，切勿逆向 `mkfx` 二进制或写探测包猜内置时间轴！
   - 按需查阅下方第 2 节的专题文档，**不要一次全量读取 80KB+ 的签名速查表**。
4. **自动校验、Vulkan 真机验证与拼图自检**
   ```bash
   mkfx refresh <effect-dir>
   mkfx check --compile --strict --json <effect-dir>
   mkfx verify --focus-sheet --json <effect-dir>
   ```
   - 根据效果特点完善 `<effect-dir>/verify.json`（补齐 Ruby 变体、音频变体、入场/退场精确采样时刻 `timesMs`，并**按题材主动从内置背景预设选景**，勿千篇一律只用 `dark-stage` / `checkerboard`；完整选景表与 `customLines` 优先级规则见 [10-cli-and-verify-schema.md](references/10-cli-and-verify-schema.md)）。
   - **必做目视自检**：直接读取 `out/<effect-name>/*-contact-sheet.png`（上行 `normal`、下行 `transparent`）与 `*-focus-sheet.png`（基于透明帧联合包围盒自动裁切并叠深色舞台底的高清多列特写拼图，**无需手写 ImageMagick / PIL 裁图脚本**），重点核查：
     - 同行未退场字符是否被意外裁切；
     - 缩放/旋转支点是否偏移、3D 翻折侧立是否奇异；
     - 半透明、发光、模糊与材质透明兜底（`fallback`）边缘是否自然；
     - 分段与未分段 Ruby 是否正常跟随或独立响应。
5. **生成动效预览 -> 交由人类把控 -> 工坊准入打包**
   ```bash
   mkfx preview <effect-dir> --format webm --size 640x360 --fps 30
   ```
   - 在 `verify.json` 的 `variants[0].preview.background` 中挑选最契合氛围的内置背景预设（详表见 [10-cli-and-verify-schema.md](references/10-cli-and-verify-schema.md) 第 3.1 节），让预览视频与封面图凸显材质与光影特色。
   - 将 **Contact Sheet 拼图 + `preview.webm` / `cover.webp` 路径 + 默认参数清单** 交给用户审查，按反馈微调缓动、色彩与节奏。
   - 用户确认定稿后，执行官方工坊 300 帧严苛准入（150 普通 + 150 透明）并打包交付：
     ```bash
     mkfx verify --workshop --strict <effect-dir>
     # 材质完整验收，按导出与兼容槽位分别运行
     mkfx verify <material-dir> --workshop --all-exports --all-material-slots --strict --json
     mkfx pack --refresh --strict --json <effect-dir> -o dist
     ```

---

## 2. 按需查阅参考文档（`references/`）

按当前任务只读对应专题，节省上下文：

| 主题 | 参考文件 | 何时查阅 |
| :--- | :--- | :--- |
| **`mkfx` CLI 与 `verify.json` 规范** | [10-cli-and-verify-schema.md](references/10-cli-and-verify-schema.md) | **必看**：编写 `verify.json`、查 4 套内置测试歌词精确时间轴、配置采样点与预览 |
| 实战避坑与高频完整骨架 | [09-authoring-pitfalls.md](references/09-authoring-pitfalls.md) | **推荐先看**：预建查找表、`IPureVisualEffect` + `lineExit` 完整骨架、局部 `BindGraph` 防裁切、3D 翻折、Ruby 切片 |
| 清单、能力、参数与基础类型 | [01-manifest-and-basics.md](references/01-manifest-and-basics.md) | 编写 `manifest.json`、参数定义、曲线/随机数、坐标/颜色 |
| 入口生命周期与帧数据 | [02-lifecycle-and-frame.md](references/02-lifecycle-and-frame.md) | `Declare` / `Evaluate`、源歌词与当前帧结构 |
| 几何、注音、变换、样式与行退场 | [03-text-geometry-style-and-exit.md](references/03-text-geometry-style-and-exit.md) | 仿射、`GridWarp`、`BaseOnly`/`TextClusterTarget`、填充/描边/辉光/扫字、`BindGraph`、`ExitReplica` |
| 时间线、粒子、晚期绘制与 SVG | [04-timeline-particles-visuals-svg.md](references/04-timeline-particles-visuals-svg.md) | `TokenStarted`/`Completed`、`CursorEmissionPlan`/`EventBurstPlan`、`DrawTrails`/`DrawPaths`/`DrawAtlasSprites` |
| 图效果、SkSL 着色器与材质 | [05-image-graph-shader-material.md](references/05-image-graph-shader-material.md) | `*.graph.json`、`*.program.json`、SkSL 着色器、`material` 透明兜底 |
| 音频分析与背景媒体特征 | [06-audio-and-media-features.md](references/06-audio-and-media-features.md) | `Audio.GetAt`/`GetRange`、`fallbackBpm`、`mediaQueries` 与 `frame.Media.Sample` |
| 规模预算与诊断排查 | [07-limits-and-diagnostics.md](references/07-limits-and-diagnostics.md) | 触发预算上限、`MKV2001`–`MKV2009` 或运行时诊断码时 |
| 完整类型与成员签名速查 | [08-api-signature-index.md](references/08-api-signature-index.md) | 先读文件顶部「快速类型名索引」确认准确类名，再按 `#### <类名>` grep 检索（勿通篇读取） |

---

## 3. 高频硬红线（编写时时刻遵守）

- **严格纯度与分配诊断（`MKV2001`–`MKV2009`）**：
  - Builder 保持为局部变量，或直接传递给辅助方法。通过属性访问 Builder 时，分析器可能无法确认局部所有权。受支持的 SDK 查询可用局部 `out var`。
  - 在 `Declare` 预建固定数据。严格模式拒绝已报告的分配警告，不能保证运行时零分配。`sdk2-purity-15` 对真实 `Mesh2D` 构造器、单元素 `ImmutableArray<Affine2>` 和 `SetStrokes` 的有界隐式参数数组作了精确处理。仍须检查参数中的分配和绘制预算。
  - 切片需要保留框外样式时，选择 SDK 2.10 的 `Mesh.FragmentsPadded`。`TextSurface.Bounds` 为墨迹框，`TextSurfaceParts.All` 不会自动扩大网格。
- **合同严格闭合**：
  - `manifest.json` 根字段仅允许 SDK 规范内字段（不得混入市场元数据或自定义字段）；每次改完文件必须运行 `mkfx refresh`。
  - `manifest.json` 根级 `requires` 及带静态回退的 `optionalRequires` 必须覆盖全部 `outputs[].requires`，且**目标级写能力必须有对应 `outputs[].target` 声明**（如 `cluster.affine`/`cluster.warp` 必须配 `VisualTransform/cluster`，`line.affine` 配 `VisualTransform/line`，否则运行期报 `UndeclaredPackageOutput`）；`lineExit > 0` 必须声明 `"line.exit"`；发射器必须对应声明 `particles.continuous` / `particles.burst`。
- **目标能力、连字与 SVG 资源安全**：
  - 任何逐字/字簇操作前必须检查 `CanTransformIndependently`；`TextClusterTarget` 支持 `AppendTransform` 与 `SetWarp`，SDK 2.2 起也支持 `MultiplyOpacity`。逐簇透明度声明 `cluster.opacity` 与 `StyleModulation/cluster`，行透明度声明 `line.opacity` 与 `StyleModulation/line`。字簇不能直接写辉光、填充或描边。
  - 构造 `Affine2` 时行列式不得接近 0（缩放与 3D 翻折投影余弦均须保留非零下限如 `>= 0.05`）。
  - SkSL 中对应清单 `color` 参数的 uniform 必须标注 `layout(color) uniform float4 ...;`，返回像素必须是**已预乘 Alpha 的 `half4(rgb * a, a)`**。
  - SVG 矢量/图集中的 `<linearGradient>` / `<radialGradient>` **必须显式声明 `gradientUnits="objectBoundingBox"`（或 `"userSpaceOnUse"`）**，否则触发 `PackageSvgSyntaxInvalid`。
- **逐字/整行退场与局部 `BindGraph`**：
  - 已退场完成的字必须持续调用 `output.MultiplyOpacity(token.WithRuby, 0.0)`，切勿 `continue` 跳过导致重新闪现。
  - 混合包仅对行内部分字族调用 `BindGraph`（如逐字 `Blur`）时，图末尾必须串联全画布 `outputBounds` 的单位 `Transform`（`fit` 节点），防止裁切同行其余未退出文字。
