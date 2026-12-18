# 雾脊高地 · 巨炮美术母版

本目录保存终章三座炮台共用的第二版模型及开火动画。保留原定 4 × 4 格地基，重绘上部轮廓，突出向前伸出的八角形前端、后掠的两侧护板和侧面圆形饰板。上部造型归在 `Crown` 节点下，切换展示方向时，台阶、栏杆与混凝土基座留在原位。第六关使用本目录的建造、开火和损毁画面。

## 动画审阅

[有声视频](review/motion.mp4)为 1440 × 900、30 帧/秒、9.6 秒。另有[静音循环预览](review/motion.webp)。前 4.2 秒展示单座转向、开火和复位，随后按默认缩放展示三座依次开火。预览场地沿用项目地表材质，三座间距仅供同屏审阅。预览中的间隔和声音不影响游戏参数。

- [动作曲线](motion.js)同时驱动三维预览和模型导出。`Fire` 为 2.6 秒的原地动作，`TurnAndFire` 为 3.8 秒的转向及开火动作。两段都已嵌入 [GLB](models/highland.glb) 及 [Three.js 模型](models/highland.json)。单独选中一段播放即可。
- `Slide`、`MantleL`、`MantleR` 和 `Crown` 分开运动，背面格栅跟随各自的护板。`FlashOrigin` 是特效定位点。模型重载后按每秒 60 次采样核对八个节点的变换。
- [预览场景](stage.js)和[烟火与扬尘](effects.js)负责灯光、屏幕震动与特效。[视频编码脚本](../../../scripts/encode-highland.cjs)合成临时音轨。上述演出效果保存在视频中，GLB 仅包含模型及动作。下方三个方向的分层图片仍为静态图。

## 审阅

- [主视图](review/highland.png)和[背面](review/back.png)使用 V09 固定相机与灯光。上色使用游戏里先遣队的 `#3e85be`。
- [默认缩放对照](review/scale.png)采用 24 × 0.87 × 1.55 像素的地格投影系数。旁边是项目现有的防御阵地与车厂。为便于同屏比较，只缩短了三座建筑中心之间的距离。地表是美术比对场地。
- [便携 GLB](models/highland.glb)内嵌贴图，供三维软件打开。通用材质无法完整复现游戏的边缘磨损着色器、环境光和阵营染色，最终颜色以分层渲染为准。

## 源文件与分层

[模型源文件](model.js)复用 `buildings-v09/kit.js` 和同目录原有材料。通过 V09 的 `bake.js` 烘焙，使用 `shimen-v01/shadows.js` 将两层投影落到地面。[Three.js 场景](models/highland.json)保存显式几何和 UV，使用项目相对材质路径。重新加载时通过 `THREE.ObjectLoader` 将资源目录指向 `models/`。

[图层清单](sprites/layout.json)记录三个场景方向。A、B、C 的地面方位依次为 250°、10°、130°，以俯视图向右为 0°。第二版加宽画布留出轮廓和投影的空间，逻辑画幅为 576 × 576，锚点 (288, 396)，地基总跨度仍为 224。每个方位的底图和涂装层均为 1152 × 1152，阴影层为 576 × 576。三者绘制到同一个目标矩形。先落地面阴影，再合成底图与阵营色。层间透明度约定与 `BattleArt.TintContribution` 一致。接入时需按清单定位，防止超出地基的外形或投影遮挡路面。

## 重新导出

使用项目的 Node.js、Playwright 和本机 Edge。以下命令在项目根目录的 PowerShell 中执行，图形任务经独立非活动桌面运行。工具缓存已有依赖时可跳过安装。

```powershell
npm.cmd --prefix .cache/highland-tools install --ignore-scripts --no-audit --no-fund --no-package-lock three@0.160.1 gltf-validator@2.0.0-dev.3.10
$env:NODE_PATH = "$PWD\.cache\art-tools\node_modules;$PWD\.cache\highland-tools\node_modules"
$env:HIGHLAND_REPORT = "$PWD\.cache\highland-tools\bake-report.json"
Add-Type -Path (Resolve-Path -LiteralPath 'scripts/GreyhavenTestDesktop.cs').Path
$entry = (Resolve-Path -LiteralPath 'scripts/export-highland.cjs').ProviderPath
$code = [GreyhavenTestDesktop]::Run((Get-Command node.exe).Source, ('"' + $entry + '"'), 290000)
Get-Content -LiteralPath $env:HIGHLAND_REPORT -Encoding UTF8
if ($code -ne 0) { throw "Export failed ($code)" }
```

[导出脚本](../../../scripts/export-highland.cjs)检查模型重新载入后的包围盒、动画、GLB 校验结果、成图边界和对照图取景。加 `--quick` 只渲染主视图与背面。

石门出站、平交口、登顶、侧卸和空车返程使用同一套[运输车母版](freight.js)，货箱和油桶沿用[石门堆场](../shimen-v01/model.js)的几何。用 `--fleet` 导出三种载货状态和空车的 32 个行驶方向，以及每种货物左右两侧各 80 帧的卸车动作。车身、支腿、货盘与两端吊臂同场渲染并投影。改货物、托盘或落点时需同时运行 `--yard`。

加 `--yard` 可从 [场坪模型](yard.js) 重建 [装卸与施工图集](packed/highland-yard.png)。加 `--construction` 可重建三个朝向的分层图集。每张从左到右依次是地基、悬吊件和落座后的完整模型。游戏在每帧按吊钩高度绘制悬吊件，落座后切回带投影的完整模型。

加 `--wreck` 可单独重建 [损毁图集](packed/highland-wreck.png)。32 个朝向共用开火图集的格宽、地基锚点和阴影投影。关卡按损毁前的最后朝向取图，避免切换到其他建筑的废墟。

用同一 PowerShell 会话运行以下命令可另行导出视频。设置 `GREYHAVEN_FFMPEG` 为支持 libx264、AAC 和 libwebp_anim 的 FFmpeg 路径，未设置时从 PATH 查找。中间帧写入 `.cache/highland-tools/preview`。把 `--motion` 换成 `--stills` 可抽取 12 帧检查构图。

```powershell
$code = [GreyhavenTestDesktop]::Run((Get-Command node.exe).Source, ('"' + $entry + '" --motion'), 820000)
Get-Content -LiteralPath $env:HIGHLAND_REPORT -Encoding UTF8
if ($code -ne 0) { throw "Motion export failed ($code)" }
```
