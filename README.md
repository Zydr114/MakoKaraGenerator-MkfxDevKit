# MakoKaraGenerator-MkfxDevKit

MakoKaraGenerator SDK v2（`.mkfx` / `packageVersion: 3`）独立开发者工具链，包含单文件无头 CLI（`mkfx`）和两个可配合使用的 AI Agent 技能。

- [`mkfx-v2-authoring`](skills/mkfx-v2-authoring/SKILL.md) 负责效果实现、编译、渲染验证与打包。
- [`mkfx-pv-direction`](skills/mkfx-pv-direction/SKILL.md) 根据原片设计全曲歌词演出，制作专属字形、编排段落并将字幕叠回原片检查。

- 支持 **Linux x64** 与 **Windows x64**，免装 .NET SDK，内置 **资源圆体（Resource Han Rounded）700** 与 `.NET 10` 脚本编译参考集。
- 后端编译器与渲染引擎通过 Git Submodule 直接复用 [`MakoKaraGenerator-App`](https://github.com/Zydr114/MakoKaraGenerator-App)。

当前内置 **SDK 2.10.0**，只接收包格式 3、SDK `2.10.x` 的清单。五种 `mkfx init` 模板均从引擎读取 SDK 版本。用 `mkfx --version` 查看安装版本，用 `mkfx api RequestReplacement --json` 离线查询方法签名、参数类型和清单声明。更多示例见 [SDK 专题与示例](skills/mkfx-v2-authoring/references/README.md)。

SDK 2.10 新增 [`Mesh.FragmentsPadded`](skills/mkfx-v2-authoring/references/guide-padded-fragments.md)，用于在切片弯曲时保留描边、辉光和阴影。2.10 之前的包须迁移清单和源码。无留边切片改用 `Mesh.FragmentsPadded(bounds, bounds, columns, rows, transforms)`。`mkfx doctor --json` 的 `sdkVersion` 和 `scriptSdk.analysisRulesVersion` 可用于记录开发环境。

同为 2.10.x 的构建可能提供不同扩展。本版随 App 同步 [包内字体与字形集](skills/mkfx-v2-authoring/references/guide-glyph-resources.md)、[手绘字面](skills/mkfx-v2-authoring/references/guide-custom-glyphs.md)、[字簇样式](skills/mkfx-v2-authoring/references/guide-cluster-style.md)、[附着与扫字](skills/mkfx-v2-authoring/references/guide-sweep-attachment.md)、[笔画与时钟](skills/mkfx-v2-authoring/references/guide-glyph-helpers.md)。用下列命令核实当前编译器和离线索引，再对使用到的功能执行严格编译与渲染验证。

**声明最低 API**　当 `mkfx api` 的结果带 `apiRequirement` 时，把它加入清单顶层 `requires`。例如 `BeatClock` 和 `SectionMap<T>` 需要 `sdk.api.2.10.r1`，`sdkVersion` 仍为 `2.10.0`。该标记只约束宿主版本，实际读写权限单独声明。原版 2.10 API 可继续使用原清单。

`mkfx check --compile` 和默认的 `mkfx pack` 会用 `MKFX2101` 提示漏写的修订。普通模式允许继续，`--strict` 会阻止通过。工具不会自动添加声明。[最低 API 与输出权限](skills/mkfx-v2-authoring/references/10-cli-and-verify-schema.md#11-离线-api-查询)说明了检查和打包流程。

```bash
mkfx doctor --json
mkfx api BeatClock.Phase --exact --json
mkfx api ResourceCatalog.GetGlyphSet --exact --json
mkfx api TextOutput.SetGlyphFace --exact --json
mkfx api VisualOutput.DrawSweptSprite --exact --json
```

## AI Agent 一键配置（推荐）

直接复制下面这句话发给你的 AI 编程 Agent，让它自行完成初期环境配置：

```text
请参考 https://github.com/Zydr114/MakoKaraGenerator-MkfxDevKit 为当前系统配置 .mkfx 开发环境。安装支持 SDK 2.10.0 的 mkfx，加载 skills/mkfx-v2-authoring/ 和 skills/mkfx-pv-direction/，运行 mkfx doctor --json 和 mkfx api RequestReplacement --json，确认渲染环境及离线 API 查询可用。
```

## 手动安装

**1. 安装 `mkfx` CLI**

```bash
# Linux x64（国内可加前缀 MKFX_MIRROR=https://ghfast.top/）
curl -fsSL https://raw.githubusercontent.com/Zydr114/MakoKaraGenerator-MkfxDevKit/main/scripts/install.sh | bash
```

```powershell
# Windows x64 (PowerShell)
irm https://raw.githubusercontent.com/Zydr114/MakoKaraGenerator-MkfxDevKit/main/scripts/install.ps1 | iex
```

安装脚本默认下载最新发布版。安装后运行 `mkfx --version` 和 `mkfx api RequestReplacement --json`。若发布版尚未包含本分支的命令，请用下方源码构建步骤生成匹配的 CLI。

**2. 加载 AI Agent Skill**

将 [`skills/mkfx-v2-authoring/`](skills/mkfx-v2-authoring/) 整个目录复制到项目的 `.agents/skills/` 或全局 Skills 目录。参考 PV 制作全曲演出时，再将 [`skills/mkfx-pv-direction/`](skills/mkfx-pv-direction/) 连同子目录复制到同一位置。CLI 安装脚本只安装命令行工具。

### 参考 PV 制作全曲演出

> 用 $mkfx-pv-direction 参考我提供的 PV，为这首歌制作一套可跟唱的 MKFX。设计专属字形和材质，按唱句自动切换段落，给我看一处标志性重音和一处快句叠回原片的效果。

附带的 [Python 脚本](skills/mkfx-pv-direction/references/tools.md) 支持抽帧与节奏分析、生成 C# 分段表、手绘笔画制版与制字、混排能力检测及透明字幕试叠。按需安装依赖。当前仓库支持精确选择包内字体、独立字簇替换与原生扫字。交付前请同时核对用户的 App 和 Worker 是否具有所需能力。

## 从效果构想到预览

可以让 Agent 按下面的目标开发效果。

> 做一个逐字发光的日文歌词效果，注音跟随正文。检查双行换句和单行长句，分别在深色绸缎与浅色和纸上看清晰度。给我干净的预览视频、两套拼图，再附一张标出注音归属和播放头的调试图。

```bash
mkfx doctor                                               # 检查 Vulkan、SDK、字体与 FFmpeg
mkfx api RequestReplacement --json                        # 离线查签名、所需能力与目标
mkfx init MyFx --template visual --id author.my-fx        # 创建骨架（controller/visual/graph/material/hybrid）
mkfx refresh MyFx                                         # 刷新 manifest.json 文件 SHA-256
mkfx check MyFx --compile --strict                        # Roslyn 纯度与资源准入编译（警告视为失败）
mkfx verify MyFx --layout both --focus-sheet --json       # 两套普通/透明拼图与特写
mkfx preview MyFx --layout single --background washi --format webp -o out/MyFx/washi
mkfx preview MyFx --debug-layers ruby,cursors --format webp --cover-time 3850ms
mkfx preview MyFx --format webm --size 640x360 --fps 30   # 生成双行视频与 cover.webp
mkfx verify MyFx --workshop --strict                      # 官方工坊 300 帧（150 普通 + 150 透明）严苛验收
mkfx pack MyFx --refresh --strict -o dist                 # 确定性打包 .mkfx（含往返重读校验）
mkfx inspect dist/MyFx.mkfx --json                        # 导出归档结构化元数据
```

### 预览、拼图与调试

渲染 SDK v2 效果需要 Vulkan。请确认 `mkfx doctor --json` 返回 `vulkanReady: true`。没有 Vulkan 时仍可离线查询 API、编译检查和打包。

- **布局**　`preview` 和 `verify` 默认使用 `tori` 场景，内置《鳥よ》前三行的逐字时间和分段注音。`--layout double` 用前两行左上、右下交错展示，`--layout single` 将第三行居中，`--layout both` 在 `double/` 与 `single/` 分别输出。两种布局均从 2 秒开始演唱。已有的显式歌词预设和自定义歌词继续可用。
- **字体**　预览、验证、工坊、拼图和调试标注统一使用资源圆体 700。日语场景用 J 字形，`zh-workshop` 和拼图标注用 SC 字形。预览保留粉白渐变、唱前唱后换色和双层描边。验证沿用原有配色，更换字体后请重新生成像素对照图。
- **纹理**　`--background` 可选 `midnight-silk`（默认深蓝绸缎）、`tide`（水纹）、`ember`（铜箔）、`halftone`（网点）、`washi`（亮底和纸）或 `optics`（折射测试网格）。旧背景名自动映射至新纹理，仍可用 `solid` 或本地图片。
- **调试**　`--debug-overlay` 绘制工坊的字簇、注音归属、播放头、粒子出生点与效果范围。`--debug-layers ruby,cursors` 可单独选层。`verify` 在绘制标记前计算像素差异，逐帧 PNG 另附 `.inspection.json`。默认调试输出写入各自的 `debug/` 子目录。显式指定 `-o` 时，请为调试和干净画面选择不同目录。
- **自动化**　使用 `--json` 获取结果，双布局时按 `variants[].layout`（验证）或 `previews[].layout`（预览）读取实际文件路径。沙盒或 CI 可用 `--cache-dir <目录>` 或 `MKFX_CACHE_DIR` 指定缓存目录。

### 配置与工坊验收

在 `verify.json` 的 `canvas` 中设置 `"motionBlur": {"enabled": true}`，即可让 `verify` 和 `preview` 采用居中 180°、8 个均匀子样本的工程快门。省略时默认关闭。背景图文件在配置中相对于场景目录，在命令行优先相对于当前目录。

旧版 `--font` 和 `fixture.font` 仍可传入。指定外部字体文件或系统字体族时，CLI 会提示已忽略该设置。自定义歌词缺字时会显示 `□`，并在标准错误中列出原字符和 Unicode 编号。

`--workshop` 使用 App 的固定验收场景。材质默认只验首个槽位，用 `workshop[].materialSlot` 核对实际选择。完整配置、时间轴和调试输出示例见 [CLI 与场景参考](skills/mkfx-v2-authoring/references/10-cli-and-verify-schema.md)。

```bash
mkfx verify MyMaterial --workshop --material-slot sungFill,stroke --json
mkfx verify MyPack --workshop --all-exports --all-material-slots --strict
```

## 从源码构建（需 .NET 10 SDK）

```bash
git clone --recursive https://github.com/Zydr114/MakoKaraGenerator-MkfxDevKit.git
cd MakoKaraGenerator-MkfxDevKit

dotnet test MakoKaraGenerator.MkfxDevKit.slnx -c Release --artifacts-path .artifacts
dotnet publish src/MkfxCli/MkfxCli.csproj -c Release -r linux-x64 --self-contained true --artifacts-path .artifacts -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o release/linux-x64
```

App 子模块的 `docs/style-reference/` 是 SDK 专题与示例的来源。更新子模块后，运行 `python3 scripts/sync-sdk-docs.py` 同步文档，用 `python3 scripts/sync-sdk-docs.py --check` 检查差异。编写经验和 CLI 参考由 DevKit 单独维护。

## 许可

本仓库代码采用 [GNU AGPL v3.0](LICENSE)。内置字体来自 [Resource Han Rounded v0.990](https://github.com/CyanoHao/Resource-Han-Rounded/releases/tag/v0.990) 的 `RHR-TTC-0.990.7z`，仅收录 `ResourceHanRounded-Bold.ttc`，使用 Brotli 无损压缩。字体采用 [SIL OFL 1.1](third-party/resource-han-rounded/LICENSE.txt)。
