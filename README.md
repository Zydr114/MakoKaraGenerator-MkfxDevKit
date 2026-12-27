# MakoKaraGenerator-MkfxDevKit

MakoKaraGenerator SDK v2（`.mkfx` / `packageVersion: 3`）独立开发者工具链：包含自包含单文件无头 CLI（`mkfx`）与面向 AI Agent 的 [`mkfx-v2-authoring`](skills/mkfx-v2-authoring/SKILL.md) Skill。

- 支持 **Linux x64** 与 **Windows x64**，免装 .NET SDK，内置完整 **Noto Serif CJK** 字库与 `.NET 10` 脚本编译参考集。
- 后端编译器与渲染引擎通过 Git Submodule 直接复用 [`MakoKaraGenerator-App`](https://github.com/Zydr114/MakoKaraGenerator-App)。

此分支只接收包格式 3、SDK `2.10.x` 的清单。五种 `mkfx init` 模板均从引擎读取当前 SDK 版本。用 `mkfx --version` 查看安装版本，按[SDK 专题与示例](skills/mkfx-v2-authoring/references/README.md)填写实际能力和输出。

SDK 2.10 新增 [`Mesh.FragmentsPadded`](skills/mkfx-v2-authoring/references/guide-padded-fragments.md)，用于在切片弯曲时保留描边、辉光和阴影。旧包须迁移清单和源码。无留边切片改用 `Mesh.FragmentsPadded(bounds, bounds, columns, rows, transforms)`。`mkfx doctor --json` 的 `sdkVersion` 和 `scriptSdk.analysisRulesVersion` 可用于记录开发环境。

## AI Agent 一键配置（推荐）

直接复制下面这句话发给你的 AI 编程 Agent，让它自行完成初期环境配置：

```text
请帮我配置 MakoKaraGenerator .mkfx 开发环境：参考 https://github.com/Zydr114/MakoKaraGenerator-MkfxDevKit 按当前系统安装 mkfx 二进制，拉取并加载仓库中的 skills/mkfx-v2-authoring/ Skill，完成后运行 mkfx doctor 确认环境就绪。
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

**2. 加载 AI Agent Skill**

将 [`skills/mkfx-v2-authoring/`](skills/mkfx-v2-authoring/) 复制到项目的 `.agents/skills/mkfx-v2-authoring/`（或全局 Skills 目录），即可直接用自然语言“许愿”生成、渲染自检并打包 `.mkfx`。

## 常用命令

```bash
mkfx doctor                                               # 检查 Vulkan、SDK、字体与 FFmpeg
mkfx init MyFx --template visual --id author.my-fx        # 创建骨架（controller/visual/graph/material/hybrid）
mkfx refresh MyFx                                         # 刷新 manifest.json 文件 SHA-256
mkfx check MyFx --compile --strict                        # Roslyn 纯度与资源准入编译（将性能警告视为失败）
mkfx verify MyFx --focus-sheet                            # Vulkan 真机验证 + 全景拼图 + 深底特写拼图
mkfx verify MyFx --workshop --strict                      # 官方工坊 300 帧（150 普通 + 150 透明）严苛验收
mkfx verify MyMaterial --workshop --material-slot sungFill,stroke --json
mkfx verify MyPack --workshop --all-exports --all-material-slots --strict
mkfx preview MyFx --format webm --size 640x360 --fps 30   # 生成循环预览视频与 cover.webp
mkfx pack MyFx --refresh --strict -o dist                 # 确定性打包 .mkfx（含往返重读校验）
mkfx inspect dist/MyFx.mkfx --json                        # 导出归档结构化元数据
```

> 所有子命令支持 `--json` 输出；沙盒或 CI 环境可通过 `--cache-dir <目录>` 或 `MKFX_CACHE_DIR` 指定缓存目录。
在 `verify.json` 的 `canvas` 中设置 `"motionBlur": {"enabled": true}`，即可让 verify 和 preview 采用居中 180°、8 个均匀子样本的工程快门。省略时默认关闭。完整范围与示例见[配置参考](skills/mkfx-v2-authoring/references/10-cli-and-verify-schema.md)。

> `verify` 与 `preview` 内置多套程序化高清背景预设：`dark-stage`、`neon-stage`（别名 `material-stage`）、`sunset-stage`、`aurora-stage`、`sakura-stage`、`prism-studio`、`daylight-paper`、`checkerboard` 与 `solid`，可通过 `--background` 或 `verify.json` 按场景自由选用。

`--all-exports` 遍历导出，材质默认只验首个槽位。`--all-material-slots` 遍历所有兼容槽位，每个各 300 帧。用 `workshop[].materialSlot` 核对实际选择。`verify.json` 中的字体文件和背景图优先相对于场景目录，命令行 `--font` 和 `--background` 优先相对于当前目录。缺失的显式字体文件将报错。详见[场景选择和资源解析](skills/mkfx-v2-authoring/references/10-cli-and-verify-schema.md)。

## 从源码构建（需 .NET 10 SDK）

```bash
git clone --recursive https://github.com/Zydr114/MakoKaraGenerator-MkfxDevKit.git
cd MakoKaraGenerator-MkfxDevKit

dotnet test MakoKaraGenerator.MkfxDevKit.slnx -c Release --artifacts-path .artifacts
dotnet publish src/MkfxCli/MkfxCli.csproj -c Release -r linux-x64 --self-contained true --artifacts-path .artifacts -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o release/linux-x64
```

App 子模块的 `docs/style-reference/` 是 SDK 专题与示例的来源。更新子模块后，运行 `python3 scripts/sync-sdk-docs.py` 同步文档，用 `python3 scripts/sync-sdk-docs.py --check` 检查差异。编写经验和 CLI 参考由 DevKit 单独维护。

## 许可

本仓库代码采用 [GNU AGPL v3.0](LICENSE)；内嵌 Noto Serif CJK 字库采用 [SIL OFL 1.1](third-party/noto-serif-cjk/OFL-1.1.txt)。
