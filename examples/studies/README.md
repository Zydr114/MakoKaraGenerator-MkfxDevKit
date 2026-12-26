# SDK v2 四个效果包的手测指南

先看 Four.mp4 四格预览，再逐个导入 .mkfx。四包互相独立，使用支持 SDK 2.6 的 Mako 可以全部打开。MintRuby.mp4 单独展示日文注音。

## 在 Mako 里复现

1. 新建临时工程，使用 Studies.mp4 作为背景视频，导入 Studies.ass 作为逐字字幕。视频是 12 秒的 1080p 无声深色底片，单独播放时没有文字。两句分别在 2.00～5.60 秒和 6.60～10.20 秒，每字 600 毫秒。
2. 居中排版，建议字号约 150～168 px。先关掉其他特效、粗描边和外辉光。将一个包挂到工程或歌词行，播放器从第一句出现前开始。四包各有四个可调参数。
3. 在 2.14、2.82、3.60、5.50 和 6.08 秒暂停检查，再倒拖到同一帧。用透明预览查看字孔、注音和退场。实际入场取决于布局给出的展示时刻。换用真实工程时保留逐字时间。
4. 每次只启用一个包。试叠加时可以让 Kite 做变形、Lagoon 着色。Mint 会自己控制颜色和退场，建议独立检查。

| 阶段与文件 | 选择的导出 | 本包展示的 API | 重点观察 |
| --- | --- | --- | --- |
| P2 · 2.3.0 · Mint.mkfx | 薄荷留痕 · mint | Shapes.TryGetOutline、Contour、Path2.Sample、Sweep.Get | 轮廓错开出现，淡蓝字填实，唱到时扫成薄荷色，唱后只剩线再收尽 |
| P3 · 2.4.0 · Lagoon.mkfx | 海湾来信 · lagoon | mako.glyphUV、lineUV、sweepAge、time、内置 noise | 每个字都有自己的水位，浪峰贯穿整行。扫到后海水上涨，白色气泡沿笔画浮动 |
| P4 · 2.5.0 · Kite.mkfx | 风起纸鸢 · kite | AppendDeformer、Bulge、Shear、FinalGeometry、Mesh2D、DrawInstances、DrawRibbon | 字族随音节鼓起回弹。四色纸鸢和三枚蝴蝶结沿变形后的字形跳跃 |
| P5 · 2.6.0 · Press.mkfx | 汽水套印 · press | Dilate、RGBA16F、mako.glyphDistance、glyphNormal | 网点从青色变为橙黄，错位色版沿边缘摆动，观察内孔压纹和透明边缘 |

### 薄荷留痕

选 mint，包内的 trace 图由控制器调用。默认入场走线 260 ms，唱后停留 160 ms，收线 530 ms，线条半宽 1.45 px。拉长走线或收线可慢看轨迹。整行隐藏后最多延续 700 ms。第一句最后一字在约 6.29 秒收尽，下一句前应当能看到空底。

走线跟随字体给出的外轮廓和字孔，无法推断书写笔顺。正文和注音共享 60 个路径样点，复杂字的局部显隐会有分段感。计时粒度跟随工程词元，整词共用一个时间段时会一起收笔。没有可用轮廓时降级为淡入淡出。无有效时间或无法单独变换的词元保留原样。

### 海湾来信

试调初始水位和唱后涨幅。水流速度设为 0 时浪形停止漂移，演唱仍能推动水位。浪花与气泡设为 0 时，白色泡沫消失。加上行平移或旋转，观察水纹是否跟着笔画移动。

### 风起纸鸢

调纸鸢半径、跃升高度、尾带长度和字形弹性。上方预留约 120 px，有注音时多留一点。弹性设为 0 时只跟唱、无鼓起。多个词元同时演唱时，单个实例的纸鸢跟随首个活动词元。

### 汽水套印

用粗黑体放大看网点，缩小网点间距可让网点更密。套印偏移设为 0 可让色版合拢，速度设为 0 可固定错位角度。降低压纹强度，比较内孔的明暗变化。原有辉光和粗描边会影响色版的可见范围。

## 开发者复测

发布压缩包内源码在 source 下。仓库里直接进入 examples/studies。每个子目录的 verify.json 都带中文和日文注音场景。独立预览使用 1280×720、30 fps。四格视频裁取文字区，较短片段停在末帧，P4 使用日文场景。

```sh
mkfx check Mint --compile
mkfx verify Mint --backend vulkan --workshop --no-images
mkfx preview Mint --variant ruby --duration 3s --format mp4 --size 1280x720 --fps 30
for name in Lagoon Kite Press
do
  mkfx check "$name" --compile --strict
  mkfx verify "$name" --backend vulkan --strict --workshop --no-images
done
```

Mint 在描线时动态构造路径及图参数，编译器会提示 MKV2008 逐帧分配，严格模式会拦下这些警告。密集长行建议同时检查播放流畅度。其余三个包通过严格检查。
