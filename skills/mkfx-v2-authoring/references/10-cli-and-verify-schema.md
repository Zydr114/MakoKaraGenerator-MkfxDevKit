# `mkfx` CLI 与 `verify.json` 完整配置规范（含内置测试工程时间轴）

本文档完整列出 `mkfx` 工具链的验证配置 Schema 与全部内置基准测试工程的精确时间轴。编写 `verify.json` 或挑选采样时刻 `timesMs` 时**直接查阅本表即可，无需探测或反查 `mkfx` 二进制**。

---

## 1. 隔离目录约定

```text
<EffectName>/
├── package/            # 纯净 SDK v2 包目录（仅此目录被打进 .mkfx；禁止放入 verify.json 或市场元数据）
│   ├── manifest.json
│   ├── README.md
│   └── src/ ...
└── verify.json         # 可选：声明式验收与预览配置（执行 mkfx verify/preview <EffectName> 时自动探测）
```

> 若直接传入展开包目录（`<dir>/manifest.json`），CLI 也完全支持，可通过 `--scenario <path>` 显式指定 `verify.json`，否则按 `manifest.json` 导出自动推导默认变体。

---

### SDK 2.2 校验与注音场景

用 `mkfx check MyFx --compile --strict` 检查清单与源码。声明 `cluster.opacity` 的控制器需要 `StyleModulation/cluster` 输出，`line.opacity` 对应 `StyleModulation/line`。这两个目标的仿射变换仍使用 `VisualTransform`。`timeline.events.v2` 是只读查询，不需要额外的输出。

未指定验收配置时，若主控制器获得上述任一新能力，CLI 将自动加入 `with-ruby` 变体。用 `mkfx verify MyFx --backend vulkan --variant with-ruby --no-images --json` 检查普通和透明输出。自定义配置中需要自行启用 `ruby`。注音事件只来自有实际定时的分段，切换预览位置不会制造新的事件。

## 2. 内置测试工程预设（`fixture.preset`）与精确时间轴

所有内置预设默认使用 **1280×720 @ 30fps**、总时长 **20,000 ms（20s）**、字体大小 **104 px**、内嵌完整 **Noto Serif CJK**（日语预设默认 `Noto Serif CJK JP`，中文预设默认 `Noto Serif CJK SC`）。

### 2.1 `ja-standard`（默认预设）

共 6 行日语歌词，每行 6 字，每字 **500 ms**，无前置准备/前奏，**每行的 `RevealTimeUs` 等于行起点，`HideTimeUs` 等于行终点**（启用 `lineExit` 后，`ExitReplica` 在 `[HideTimeUs, HideTimeUs + lineExit.durationUs)` 期间继续渲染）：

| 行 ID | 文本 | 行时间（ms） | 单字时间（每字 500ms） |
| :--- | :--- | :--- | :--- |
| `line-0` | `朝の光浴びて` | `2000 .. 5000` | `朝`(2000-2500) `の`(2500-3000) `光`(3000-3500) `浴`(3500-4000) `び`(4000-4500) `て`(4500-5000) |
| `line-1` | `青い空見上げ` | `5000 .. 8000` | `青`(5000-5500) `い`(5500-6000) `空`(6000-6500) `見`(6500-7000) `上`(7000-7500) `げ`(7500-8000) |
| `line-2` | `風の声を聞く` | `8000 .. 11000` | `風`(8000-8500) … |
| `line-3` | `君と歩く道に` | `11000 .. 14000` | `君`(11000-11500) … |
| `line-4` | `夢の花が咲く` | `14000 .. 17000` | `夢`(14000-14500) … |
| `line-5` | `明日へ続いて` | `17000 .. 20000` | `明`(17000-17500) … |

**常用精确采样时刻 `timesMs` 推荐**：
- **行入场刚显现**：`2100`（`+100ms`）、`2250`（`+250ms`）
- **行中段演唱（第 3 字「光」中点）**：`3250`
- **行尾末字（「て」尾部）**：`4900`
- **行退场副本（`ExitReplica`，当 `lineExit > 0`）**：`5200`（`line-0` 隐藏后 `+200ms`，同时 `line-1` 入场中）、`5500`（`+500ms`）、`5900`（`+900ms`）
- **后续正常行**：`6400`（`line-1` 第 3 字「空」）

### 2.2 其他 3 套内置预设

| `preset` 名称 | 歌词与特性 |
| :--- | :--- |
| `ja-ruby` | 基于 `ja-standard`，为 `line-0` 自动附加 3 种 Ruby：`朝`→分段 `あ`(2000-2250)+`さ`(2250-2500)、`光`→未分段 `ひかり`（测兜底切片）、`浴`→单段 `あ`(3500-4000)。也可在任意变体设 `"ruby": true` 叠加 |
| `zh-workshop` | 6 行中文歌词（`晨光照亮天际`、`微风拂过耳畔`…，时间同上 `2000..20000ms`），自动切换 `Noto Serif CJK SC`；开启 `"ruby": true` 时附加拼音注音 `chén` / `guāng` |
| `repeated-chorus` | 基于 `ja-standard`，将第 0~4 行第 2 字统一替换为 `光`（分别在 `2500/5500/8500/11500/14500ms` 达到第 1~5 次重复），专用于验证 `TimelineIndex` 重复词素递进效果 |

### 2.3 官方工坊 300 帧准入场景（`mkfx verify --workshop`）

`--workshop` 直接复用 App 内正式工坊验证场景（**1920×1080 @ 30fps，5 秒，150 帧普通 + 150 帧透明**）：
- 2 行日文歌词（含注音）：`桜舞う夜空`（`1200..2700ms`，含 `800ms` 前奏 LeadIn）与 `光る未来`（`2700..4200ms`），附带真实 `AudioFeatureAnalyzer` 分析音频与棋盘格背景。
- 编写效果时务必确保 `0ms` 起点、前奏提前揭示、`1200..4200ms` 演唱交错与 `4200..5000ms` 退场缓冲均零异常、零 Error 诊断。

场景变体与工坊分两步执行。工坊沿用 App 试样工程的歌词、样式、字体族和背景。命令行或场景提供的字体文件会加入可用字库，顶层 `font` 记录场景选择的字体族，不能据此断定工坊中的每个字形都使用该字体。

工坊默认选择首个导出，材质选择首个兼容槽位。`--all-exports` 遍历导出。`--all-material-slots` 在每个选定的材质导出上分别验证所有兼容槽位。也可重复使用 `--material-slot` 或传逗号列表，指定每个选定材质都支持的槽位。两种选槽模式互斥，均需 `--workshop` 并至少选中一个材质导出。未知名称、空项或不兼容的槽位会报错。

填充名为 `unsungFill` 和 `sungFill`，`fill` 选择两者。描边从内到外为 `stroke`、`stroke2`、`stroke3`、`stroke4` 和 `sungStroke`、`sungStroke2`、`sungStroke3`、`sungStroke4`。**工坊参数 `stroke` 仅选择未唱首层**。兼容十个槽位的导出全部验证共 3,000 帧。混合包里的非材质导出仍单独验证一次。JSON 的 `workshop[]` 按导出、实际目标、材质槽位 `materialSlot` 记录结果，任一项失败都会使整个验证失败。

`materialSlot` 表示提交给 App 工坊的挂载槽位。已唱描边跟随未唱描边时，挂在未唱槽位的材质也可能出现在已唱区。需要隔离两态像素时，在场景变体中单独指定 `materialSlots` 为 `["unsungStroke"]` 或 `["sungStroke"]`，并核对两态各自的基准图。

```bash
mkfx verify MyMaterial --workshop --material-slot sungFill,stroke --material-slot sungStroke2 --json
mkfx verify MyPack --workshop --all-exports --all-material-slots --strict --no-images --json
```

---

## 3. `verify.json` 完整 Schema 参考

```json
{
  "schemaVersion": 1,
  "canvas": {
    "motionBlur": { "enabled": false, "shutterAngle": 180, "sampleCount": 8, "samplePattern": "Uniform" },
    "width": 1280,
    "height": 720,
    "fps": 30
  },
  "fixture": {
    "preset": "ja-standard",
    "background": "checkerboard",
    "font": "embedded",
    "fontSizePx": 104,
    "audioAnalysis": "none",
    "ruby": false,
    "customLines": [
      { "text": "自定义第一行", "startMs": 1000, "endMs": 4000 }
    ]
  },
  "variants": [
    {
      "name": "default",
      "exportId": "my-effect",
      "mount": "instance",
      "binding": "project",
      "subscription": "project",
      "overrides": { "peakScale": 1.25 },
      "timesMs": [2150, 3250, 4900, 5300, 6400],
      "ruby": false,
      "audioAnalysis": "synthetic-120bpm",
      "preset": "ja-standard",
      "background": "checkerboard",
      "seed": 7,
      "preview": {
        "startMs": 1900,
        "durationMs": 4200,
        "coverMs": 3250,
        "background": "dark-stage"
      }
    }
  ]
}
```

### 字段速查

| 字段 | 可选值 / 说明 |
| :--- | :--- |
| `fixture.preset` / `variants[].preset` | `"ja-standard"`（默认）、`"ja-ruby"`、`"zh-workshop"`、`"repeated-chorus"` |
| `fixture.background` / `variants[].background` / `preview.background` | 内置背景预设名（见下方第 3.1 节：`checkerboard`、`dark-stage`、`neon-stage`/`material-stage`、`sunset-stage`、`aurora-stage`、`sakura-stage`、`prism-studio`、`daylight-paper`、`solid`）或相对 `verify.json` 的本地图片路径 |
| `fixture.font` | `"embedded"`（默认内置完整 Noto Serif CJK）、本地 `.ttf/.otf/.ttc` 路径、或系统字体族名 |
| `canvas.motionBlur` | 可选。verify 与 preview 均继承。默认关闭，角度 180°（0 到 360），8 个均匀样本（1 到 16），只支持 `Uniform`。若设置，使用上方 JSON 中的字段名。 |
| `fixture.audioAnalysis` / `variants[].audioAnalysis` | `"none"`（无音频分析，测 `fallbackBpm`）或 `"synthetic-120bpm"`（120 BPM 合成低频/脉冲音频分析） |
| `fixture.customLines` / `variants[].customLines` | 可选歌词数组（每项 `{text, startMs, endMs}`，按字均分单字时间）。**优先级**：变体显式 `customLines`（含显式 `null` 清空） > 变体显式 `preset`（自动忽略根 `fixture.customLines`，避免与 `ja-ruby` 等内置预设串行） > 根 `fixture.customLines` > 内置 `preset` |
| `variants[].mount` | `"instance"`（`controller` / `graph` 默认）或 `"material"`（`material` 默认） |
| `variants[].binding` | `"project"`（默认）、`"branch"`、`"lines"`、`"tokens"` |
| `variants[].subscription` | 仅实例可用。`project`（默认）、`branch` 或 `boundSources`。`binding` 决定写入目标，`subscription` 决定可读取的事件范围。 |
| `variants[].materialSlots` | 仅工程级材质可用。多个槽位同时挂载，基准图与效果图使用相同描边厚度和层数。沿用上方槽名，但**场景中的 `stroke` 兼容旧配置，表示两态首层**。精确指定未唱首层用 `unsungStroke`。场景 JSON 结果列出实际展开的 `materialSlots`。 |
| `variants[].overrides` | JSON 对象，覆盖 `manifest.json` 中的参数默认值（注意 `default` 变体建议保持 `{}`） |
| `variants[].timesMs` | 整数毫秒数组，决定 `mkfx verify` 渲染并拼进 Contact Sheet 的采样帧时刻 |
| `variants[].preview` | `mkfx preview` 默认截取区间：`startMs`、`durationMs`、`coverMs`、`background` |

场景的 `fixture.font` 文件优先按 `verify.json` 所在目录解析。`--font` 的显式文件优先按当前工作目录解析。命令行 `--background` 同样优先按工作目录解析。配置字体和命令行背景支持旧路径回退，回退或重名会提示采用的路径。跨机器复现时请携带同一字体文件并核对 `fontSource.kind`、`fontSource.path` 和 `font`。TTC 选择首个可用字体族，`fontSource.families` 列出候选。指定路径或字体扩展名的文件缺失时明确失败。纯族名仍按系统字体匹配，`embedded` 使用内置字体。`variants[].font` 反映该场景预设选定的字体族。

### 3.1 内置背景预设选型指南（`background`）

> **Agent 选景提醒**：编写 `verify.json` 与生成市场 `preview` 时，**请根据效果包的风格定位、色彩冷暖与光学特性主动挑选最合适的内置背景**，不要所有效果包千篇一律只用 `dark-stage` 或 `checkerboard`。对 `media.features`（背景采样）或浅色可读性敏感的效果，建议在多变体中同时覆盖深色与浅色背景（如 `neon-stage` + `daylight-paper`）。

| 预设名 | 视觉特征（原生分辨率程序化渲染） | 推荐适用场景 |
| :--- | :--- | :--- |
| `dark-stage` | 深蓝微渐变舞台底 + 细腻参考网格 | 通用默认预览底、浅色辉光、细腻粒子 |
| `neon-stage` *(别名 `material-stage`)* | 深蓝紫夜舞台 + 坐标网格 + 青/品红/暖金/紫/薄荷交叉霓虹激光束与散景光环 | 金属箔反射、玻璃折射、赛博/电音/炫彩高潮、`media.features` 彩色环境采样 |
| `sunset-stage` | 暮紫酒红至暖琥珀渐变 + 暖金/珊瑚斜向剧场光束与柔焦光斑 | 抒情副歌、火焰灼烧、暖金流光、浪漫复古主题 |
| `aurora-stage` | 午夜深青底 + 多层流动极光贝塞尔光带 + 星尘光晕 | 水波涟漪、冰晶、星尘、治愈/空灵风格 |
| `sakura-stage` | 靛蓝暮紫过渡柔粉樱霞 + 柔和斜光与散景光圈/失焦光瓣 | 日系动漫 OP/ED、樱花飘落、柔光抒情旋律 |
| `prism-studio` | 中性暗石墨棚底（零色偏）+ 双级精密刻度网格 + 光谱棱镜色散光带 + 中性白对照束 | 客观验收色散、折射、毛玻璃、半透明边缘与 `media.features` 色彩响应 |
| `daylight-paper` | 暖白至晴空浅蓝晨光纸感底 + 淡雅彩带与微细坐标线（**浅色背景**） | 水墨、手写、深色描边、检验效果在亮底下的可读性与适应性 |
| `checkerboard` | 彩色高反差棋盘格 | 严格像素级技术验收、折射扭曲与透明遮罩边缘定位 |
| `solid` | 纯深色 `#141A2C` | 极简纯色基准对照 |

---

## 4. `mkfx` 常用命令速查

```bash
mkfx doctor --json                                        # 检查 Vulkan、SDK、缓存路径、字体、FFmpeg
mkfx init MyFx --template <controller|visual|graph|material|hybrid> --id author.my-fx --name "我的效果"
mkfx refresh MyFx                                         # 刷新 manifest.json 的 files[].sha256
mkfx check MyFx --compile --strict --json                 # 准入编译 + 零 MKV2008/MKV2009 分配检查
mkfx verify MyFx --focus-sheet --json                     # 多变体 Vulkan 渲染 + 生成 *-contact-sheet.png 与深底特写 *-focus-sheet.png
mkfx verify MyFx --background neon-stage --focus-sheet --only-contact-sheet
mkfx verify MyFx --variant default,with-ruby --only-contact-sheet
mkfx verify MyFx --workshop --strict --json               # 官方工坊 300 帧（150 普通 + 150 透明）严苛验证
mkfx preview MyFx --background sunset-stage --format webm --size 640x360 --fps 30   # 指定场景背景生成 preview.webm + cover.webp
mkfx preview MyFx --format webp --cover-time 3.25s        # 无 FFmpeg 时导出静态 cover.webp
mkfx pack MyFx --refresh --strict -o dist --json          # 确定性打包 .mkfx + 往返一致性校验
mkfx inspect dist/MyFx.mkfx --json                        # 导出归档结构化元数据
```

> **沙盒 / CI 缓存隔离**：所有子命令均支持全局参数 `--cache-dir <目录>` 或环境变量 `MKFX_CACHE_DIR=<目录>`，将内嵌 SDK 参考集与编译缓存固定在指定目录（如工作目录内的 `.mkfx-cache/`），避免写入 `~/.cache/mkfx-cli`。
>
> **检视建议**：选景详见第 3.1 节；检验半透明与细节时配合 `--focus-sheet`，水墨/深色描边效果请额外覆盖 `daylight-paper` 亮底变体，无需手写外部裁图或背景脚本。
