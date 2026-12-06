# MakoKaraGenerator-MkfxDevKit

MakoKaraGenerator SDK v2（`.mkfx` / `packageVersion: 3`）独立开发者工具链：集成**单文件无头 C# CLI（`mkfx`）**与**面向“许愿式 Agent”的自包含 Skill 及专题参考文档**。

支持平台：**Linux x64** 与 **Windows x64**（自包含单文件，免装 .NET 10 SDK，内置完整 **Noto Serif CJK** 字库与 `.NET 10` 脚本编译参考集）。

---

## 快速安装

### 1. 安装预编译单文件 CLI（推荐，无需 .NET SDK）

- **Linux x64**：
  ```bash
  curl -fsSL https://raw.githubusercontent.com/Zydr114/MakoKaraGenerator-MkfxDevKit/main/scripts/install.sh | bash
  # 国内可附带镜像前缀：MKFX_MIRROR=https://ghfast.top/ ...
  ```
- **Windows x64（PowerShell）**：
  ```powershell
  irm https://raw.githubusercontent.com/Zydr114/MakoKaraGenerator-MkfxDevKit/main/scripts/install.ps1 | iex
  ```

### 2. 为 AI Agent 安装 Skill

将本仓库的 [`skills/mkfx-v2-authoring/`](skills/mkfx-v2-authoring/) 目录复制到你的 Agent Skill 目录（如项目根目录 `.agents/skills/mkfx-v2-authoring/` 或用户全局 Skills 目录），即可直接用自然语言“许愿”驱动 Agent 完成设计、编码、Vulkan 渲染自检、生成动效预览和确定性打包。

---

## CLI 核心命令速览（`mkfx`）

所有子命令均支持 `--json` 结构化输出（进度与诊断走 `stderr`，`stdout` 为纯 JSON）及稳定退出码（`0` 成功、`1` 校验/渲染失败、`2` 参数错误、`3` 环境不可用）。

```bash
# 1. 环境体检（Vulkan/CPU 读回、SDK 参考集、内嵌字体、FFmpeg）
mkfx doctor

# 2. 创建效果包骨架（controller / visual / graph / material / hybrid）
mkfx init MyEffect --template controller --id author.my-effect --name "我的效果"

# 3. 修改代码/资源后刷新 manifest.json 摘要并做准入编译（--strict 拦截 MKV2008/MKV2009 分配）
mkfx refresh MyEffect
mkfx check MyEffect --compile --strict

# 4. Vulkan GPU 渲染验证 + 自动生成 normal/transparent 关键帧拼图（Contact Sheet）
mkfx verify MyEffect
# 可选：运行与 App 完全一致的 720 帧官方工坊严苛验证（360 普通 + 360 透明）
mkfx verify MyEffect --workshop

# 5. 生成循环预览短视频（webm/mp4）与静态封面（cover.webp），供人类验收并可复用为官方市场素材
mkfx preview MyEffect --format webm --size 640x360 --fps 30

# 6. 准入编译并确定性打包 .mkfx（含往返重读一致性验证）
mkfx pack MyEffect --refresh --strict -o dist

# 7. 查看展开目录或 .mkfx 归档的结构化元数据
mkfx inspect dist/MyEffect.mkfx --json
```

---

## 目录结构与包闭包隔离约定

`mkfx` 同时兼容直接传入含 `manifest.json` 的目录，以及推荐的隔离结构：

```text
MyEffect/
├── package/            # 纯净 SDK v2 包目录（仅此目录被打进 .mkfx）
│   ├── manifest.json
│   ├── README.md
│   └── src/ ...
└── verify.json         # 可选：声明式多变体渲染与预览配置（不打进 .mkfx）
```

---

## 从源码构建（需要 .NET 10 SDK）

```bash
git clone --recursive https://github.com/Zydr114/MakoKaraGenerator-MkfxDevKit.git
cd MakoKaraGenerator-MkfxDevKit

# 运行单元测试与端到端测试
dotnet test MakoKaraGenerator.MkfxDevKit.slnx -c Release --artifacts-path .artifacts

# 发布自包含单文件二进制（linux-x64 或 win-x64）
dotnet publish src/MkfxCli/MkfxCli.csproj -c Release -r linux-x64 \
  --self-contained true --artifacts-path .artifacts \
  -p:PublishSingleFile=true \
  -p:EnableCompressionInSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:DebugType=none \
  -o release/linux-x64
```

同步 Submodule 中的最新 SDK v2 参考文档到 Skill：

```bash
python3 scripts/sync-sdk-docs.py
```

---

## 开源许可与第三方声明

- 本工具链源码采用 [MIT License](LICENSE)。
- 内嵌的完整 Noto Serif CJK 字体采用 SIL Open Font License 1.1，详见 [`third-party/noto-serif-cjk/OFL-1.1.txt`](third-party/noto-serif-cjk/OFL-1.1.txt)。
- 后端编译器与渲染引擎通过 Git Submodule 复用 [`MakoKaraGenerator-App`](https://github.com/Zydr114/MakoKaraGenerator-App)。
