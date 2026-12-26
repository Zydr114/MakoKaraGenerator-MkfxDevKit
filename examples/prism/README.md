# 同一行字的三种演出

两份 SDK 2.6 测试效果和一份 SDK 2.0 对照。三者都由同一台机器上的 SDK 2.6 宿主渲染，Classic 使用 DevKit 的 SDK 2.0 控制器模板。对照展示这几份包的实际视觉区别，不代表旧版效果的上限。

## 在 App 中复现

1. 解压后，用支持 SDK 2.6 的 App 建立临时工程。导入同名的 Prism.mp4 和 Prism.lrc，歌词格式为增强 LRC。视频是 8 秒的无声深色底片。两行文字从第 2 秒和第 5 秒开始，每字 500 毫秒。预览可用 1280×720、30 fps、思源宋体或 Noto Serif CJK SC、104 px，歌词居中。
2. 独立导入三个 .mkfx，分别挂载到工程，每次只启用一个。切换时确认上一包已禁用。用自己的工程时，建议先选逐字时轴与有矢量轮廓的字体。
3. 停在工程 3.23 秒，观察“落”字。在 2.26、4.24 和 5.72 秒做相同检查。拖回同一帧，检查光点位置和扫字状态。再对照透明导出。
4. Compare.mp4 是从 2 秒开始的 6 秒同步对照。Compare.png 对应工程约 3.23 秒。对照视频裁出了文字区，使用 DevKit 深色舞台底。Prism.mp4 为导入测试提供纯色背景。

| 文件 | 选择的导出 | 应当看到 |
| --- | --- | --- |
| Classic.mkfx | 逐字浮光 · classic | 演唱中的字上浮、放大，已唱区出现粉色辉光 |
| Corona.mkfx | 熔金潮汐 · corona | 冷蓝铬面随实际演唱进度变成金铜色。内孔和外缘都有斜面高光 |
| Flux.mkfx | 星轨拾光 · flux | 字形弯曲后回弹。交点出现青色星芒，遇到多段墨迹再出现紫色星芒 |

**Flux 请选择控制器 flux。** tracer 是内部图，由控制器逐帧写入交点与强度。请勿单独挂载。

## 调参和边界

- 熔金潮汐使用 P3 字簇 UV 和行 UV，以及 P5 距离场、法线和 Emission。默认倒角 3.2 px、流光强度 1、速度 1、外辉 0.65、鎏金比例 1。速度归零后看静态反射，鎏金比例归零后看纯冷色版。外辉按已唱覆盖生成，避免相邻未唱区域提前变金。
- 星轨拾光使用 P2 轮廓与扫字笔画交点、P3 类型化图参数槽、P4 波形及剪切变形、P5 临时双色材质层。默认波幅 8 px、倾斜 0.15、星芒亮度 1、彗尾 52 px、染墨 0.92。染墨设为 0 可留下工程原配色。星芒取扫线最上、最下两段墨迹的中心，遇空隙会熄灭。注音随字族变形，星芒以正文为准。不可独立变形的字族跳过。
- 交叉测试可同时挂载 Flux 和 Corona，先把 Flux 染墨设为 0。观察行图对下层星芒和颜色的影响。额外的变形控制器可能改变最终位置。本次自动验证按包独立执行。
- 附加试样“口田一川回星”在 stress.json 中。看 2.25 秒的“口”上下两点，3.24 秒的“一”一个点，3.70 秒的“川”笔画空隙。参数极值和静态变体均提供普通与透明输出。

## 用 DevKit 复验

在含有 Classic、Corona 和 Flux 三个源码文件夹的目录运行。每个 package 子目录才是效果包本体，verify.json 与 stress.json 留在外层。

```sh
mkfx check Flux --compile --strict
mkfx verify Flux --backend vulkan --strict --focus-sheet
mkfx verify Flux --scenario Flux/stress.json --backend vulkan --strict --focus-sheet
mkfx verify Corona --backend vulkan --strict --workshop --no-images
mkfx preview Corona --format mp4 --size 1280x720 --fps 30 --background dark-stage
```
