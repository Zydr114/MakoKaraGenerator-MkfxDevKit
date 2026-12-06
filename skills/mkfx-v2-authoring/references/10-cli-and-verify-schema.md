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

### 2.3 官方工坊 720 帧准入场景（`mkfx verify --workshop`）

`--workshop` 直接复用 App 内正式工坊验证场景（**640×360 @ 30fps，12 秒，360 帧普通 + 360 帧透明**）：
- 3 行中文歌词：`模板预览`（`0..4000ms`，含 Ruby `mó`）、`喜欢喜欢`（`6000..9000ms`，含 `2000ms` 前奏 LeadIn）、`光在远方`（`9000..11000ms`），附带真实 `AudioFeatureAnalyzer` 分析的 12s 音频与棋盘格背景。
- 编写效果时务必确保 `0ms` 起点、空档 `4000..6000ms`、前奏提前揭示和 `ExitReplica` 均零异常、零 Error 诊断。

---

## 3. `verify.json` 完整 Schema 参考

```json
{
  "schemaVersion": 1,
  "canvas": {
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
      "materialSlots": ["unsungFill", "sungFill", "stroke"],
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
| `fixture.background` / `variants[].background` / `preview.background` | `"checkerboard"`（彩色高反差棋盘格，默认验证背景）、`"dark-stage"`（深蓝微渐变舞台底，默认预览背景）、`"solid"`（纯深色 `#141A2C`）、或相对 `verify.json` 的图片路径 |
| `fixture.font` | `"embedded"`（默认内置完整 Noto Serif CJK）、本地 `.ttf/.otf/.ttc` 路径、或系统字体族名 |
| `fixture.audioAnalysis` / `variants[].audioAnalysis` | `"none"`（无音频分析，测 `fallbackBpm`）或 `"synthetic-120bpm"`（120 BPM 合成低频/脉冲音频分析） |
| `fixture.customLines` | 可选数组；省略时使用 `preset` 内置歌词；提供后按字均分单字时间 |
| `variants[].mount` | `"instance"`（`controller` / `graph` 默认）或 `"material"`（`material` 默认） |
| `variants[].binding` | `"project"`（默认）、`"branch"`、`"lines"`、`"tokens"` |
| `variants[].materialSlots` | 仅 `mount: "material"` 生效，如 `["fill", "stroke"]` 或 `["unsungFill", "sungFill", "stroke"]` |
| `variants[].overrides` | JSON 对象，覆盖 `manifest.json` 中的参数默认值（注意 `default` 变体建议保持 `{}`） |
| `variants[].timesMs` | 整数毫秒数组，决定 `mkfx verify` 渲染并拼进 Contact Sheet 的采样帧时刻 |
| `variants[].preview` | `mkfx preview` 默认截取区间：`startMs`、`durationMs`、`coverMs`、`background` |

---

## 4. `mkfx` 常用命令速查

```bash
mkfx doctor --json                                        # 检查 Vulkan、SDK、缓存路径、字体、FFmpeg
mkfx init MyFx --template <controller|visual|graph|material|hybrid> --id author.my-fx --name "我的效果"
mkfx refresh MyFx                                         # 刷新 manifest.json 的 files[].sha256
mkfx check MyFx --compile --strict --json                 # 准入编译 + 零 MKV2008/MKV2009 分配检查
mkfx verify MyFx --focus-sheet --json                     # 多变体 Vulkan 渲染 + 生成 *-contact-sheet.png 与深底特写 *-focus-sheet.png
mkfx verify MyFx --background dark-stage --focus-sheet --only-contact-sheet
mkfx verify MyFx --variant default,with-ruby --only-contact-sheet
mkfx verify MyFx --workshop --strict --json               # 官方工坊 720 帧（360 普通 + 360 透明）严苛验证
mkfx preview MyFx --format webm --size 640x360 --fps 30   # 生成 preview.webm + cover.webp
mkfx preview MyFx --format webp --cover-time 3.25s        # 无 FFmpeg 时导出静态 cover.webp
mkfx pack MyFx --refresh --strict -o dist --json          # 确定性打包 .mkfx + 往返一致性校验
mkfx inspect dist/MyFx.mkfx --json                        # 导出归档结构化元数据
```

> **沙盒 / CI 缓存隔离**：所有子命令均支持全局参数 `--cache-dir <目录>` 或环境变量 `MKFX_CACHE_DIR=<目录>`，将内嵌 SDK 参考集与编译缓存固定在指定目录（如工作目录内的 `.mkfx-cache/`），避免写入 `~/.cache/mkfx-cli`。
>
> **浅色光效检视建议**：彩色 `checkerboard` 适合验证折射、毛玻璃与半透明边缘；检视浅青/淡白辉光、细水波纹、微粒子与 Ruby 细节时，直接添加 `--focus-sheet`（输出 `*-focus-sheet.png` 深底高清裁切特写网格）或在变体中设置 `"background": "dark-stage"`（也可临时传 `--background dark-stage`），无需手写外部裁图脚本。
