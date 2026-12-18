# 《断线前沿》战斗音效

## 原始素材

六个来源页均标注 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)。原作者、链接和取用的文件列在下表。原始文件地址与 SHA-256 校验值保存在 [制作脚本](../../../scripts/build-combat-audio.py) 中。

| 作者与来源 | 使用的文件 | 用途 |
| --- | --- | --- |
| kurt · [Gunshots](https://opengameart.org/content/gunshots) | `22 Magnum.wav`、`Black Powder.wav` | 步枪、机枪与炮口的起音 |
| BMacZero（Brian MacIntosh）· [Metal Impact Sounds](https://opengameart.org/content/metal-impact-sounds) | `clink2.wav`、`bong1.wav`、`thud2.wav` | 机械动作、金属命中和履带节奏 |
| qubodup · [Driving Tank Engine](https://freesound.org/people/qubodup/sounds/187676/) | Freesound 高质量预听版 `187676_71257-hq.mp3` | 履带式车辆引擎、起步与发射车机械声 |
| domasx2 · [Racing car engine sound loops](https://opengameart.org/content/racing-car-engine-sound-loops) | `loop_0.wav` | 轮式车辆引擎 |
| Spring Spring · [Mechanical Explosion](https://opengameart.org/content/mechanical-explosion) | `mechanical_explosion.wav` | 爆炸、金属碎片与机械损毁 |
| Thimras · [Cannon hit](https://opengameart.org/content/cannon-hit) | `cannon_hit_0.ogg` | 炮弹命中、瓦砾坍塌 |

## 加工与运行

从素材中截取起音、运转和碎片声，做变速、滤波、包络、回声与循环交叉淡化。另用程序合成低频冲击、气流、火焰、下落啸声和碎屑，分别混制坦克炮、自行火炮、巨炮和重型导弹。步枪、连射与炮弹爆炸各有三种变化。

`packed/` 下共 71 个 32 kHz、16 位单声道 WAV，含第一批的 41 个、第五批的 28 个和第六批的 2 个，编译时直接嵌入游戏。游戏运行时无需联网或安装音频工具。[BattleAudio.cs](../../../game/scripts/BattleAudio.cs) 按镜头位置计算声像与距离，合并同一瞬间的密集火力，分开混合轮式与履带车队的引擎声。音量可在主菜单的「设置」中调整。

## 重新制作与试听

在仓库根目录运行 `python scripts/build-combat-audio.py`。需要 Python、NumPy、SciPy 和 FFmpeg。可用环境变量 `GREYHAVEN_FFMPEG` 指定 FFmpeg 的路径。首次制作需要网络，后续复用 `.cache/first-audio/` 的原始文件。若原文件的校验值发生变化，脚本会停止，需复核来源及音频内容。

同时生成 [32 秒立体声试听](../../../game/exports/review/combat-audio.wav)。这是按时间编排的演示，实战响度和左右声道随镜头、兵力和玩家设置变化。

| 时间 | 听点 |
| --- | --- |
| 0–4 秒 | 步枪、弹着、连射、驻守火力、狙击 |
| 4–9 秒 | 履带车起步、炮塔、坦克炮、装填、自行火炮和刹车 |
| 9–15 秒 | 单发火箭、喷火装甲车、多管火箭车、车辆损毁 |
| 15–19 秒 | 巨炮发射、重弹命中、建筑坍塌 |
| 19–32 秒 | 轮式车队、导弹竖起、点火、俯冲、爆炸及巨炮损毁 |

## 第五批 · 战场细节

第一批素材就位后，在仓库根目录运行 `python scripts/build-field-audio.py`。脚本依赖 NumPy 和 SciPy，使用上述已有片段、滤波噪声、共振和短脉冲离线混制，无需另外下载录音。固定的随机种子用于再现不同鞋底、碎石和机械接触声。输出 28 段战场音效和 10 段[操作音效](../command-audio/README.md)，沿用各自的音量设置。

[42 秒立体声试听](../../../game/exports/review/field-audio.wav) 用编排演示各层声音。游戏里实际触发时间由动作和镜头决定。

| 时间 | 听点 |
| --- | --- |
| 0–5.8 秒 | 草地、土路、硬路面脚步，装备轻响和多人行军 |
| 5.8–11 秒 | 沙袋展开和收起、进出房屋、登车和下车 |
| 11–14.7 秒 | 工程车液压支撑、钢架锁定和收拢 |
| 14.7–21.5 秒 | 怠速、路面变化、履带转向和轮胎摩擦 |
| 21.5–29.8 秒 | 步兵战车机枪与反装甲弹、巨炮转动、开火、炮弹掠过、命中、复进与装填 |
| 29.8–36 秒 | 结构断裂、电气故障、持续燃烧、装甲车殉爆和碎片 |
| 36–42 秒 | 焊接、工具碰撞、步兵与战车同行 |

步兵及车辆按镜头附近的单位合并声源。脚步取附近队员脚下的地表，每类地表有三段变化。伤损燃烧声沿用画面低于四分之一耐久的条件。巨炮按画面的 0.12 个模拟秒触发命中，自行火炮按 0.14 个模拟秒的弹道显示时长触发。伤害仍由原有战斗逻辑即时结算。

## 第六批 · 空间音效与混音

运行 `python scripts/build-spatial-audio.py`，需要 NumPy、SciPy 和前几批的 `tracks`、`wheels`、`idle`。脚本离线混制两层装甲纵队声，另生成[无线电与树林音效](../scene-audio/README.md)。射击远近、山谷反射与对白期间的音量变化由游戏实时计算。

| [约 24 秒立体声试听](../../../game/exports/review/spatial-audio.wav) | 录制内容 |
| --- | --- |
| 0–5 秒 | 同一坦克炮从左方远处向镜头靠近，三次射击对比 |
| 5–8 秒 | 山顶巨炮开火，左右山壁先后传来回声 |
| 8–20 秒 | 15 辆装甲车辆由右向左经过，先听见低频，靠近后履带细节变清楚 |
| 12–16 秒 | 无线电接通、换人、断开，战斗音量先降低再恢复 |
| 21 秒至结束 | 巨炮再次开火，余响消退 |

试听由无窗口音频测试在雾脊高地用预设事件录制。使用静音驱动、隔离的用户目录和 `GREYHAVEN_CAPTURE_DIR`，在 `--verify --audio-only` 后加 `--mix-preview` 可重新录制。录音取自 Godot 的主输出，不含音乐及人声。

- 枪炮在中、远距离分别经过 3.2 kHz 和 1.08 kHz 低通滤波。远近射击分开限频，为近处交火保留播放通道。第四关山口的两次反射间隔较短，第六关分别为 178 和 327 毫秒。暂停、读档和切镜时清空延迟。
- 每次采样只统计实际移动、在当前视野规则下允许听到的装甲单位。在重叠的 10 格见方区域里分别统计友军和敌军，同一区域满 4 辆才叠加纵队声，15 辆时达到最大强度。只播放最响的一组。
- 主音量每档 10%，初始为 100%。四个分项的音量单独保存。无线电通话时，战斗音量平滑降到玩家设定的 57%，结束后恢复。重型导弹点火至命中后的短时间内保留冲击声，指令和报警音量独立。
