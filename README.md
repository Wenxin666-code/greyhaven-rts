# 断线前沿 · Greyhaven RTS

《断线前沿》是一款等距视角的单人即时战略游戏。你是沿岸联合保障司令部的先遣指挥官。停火协议破裂后，你带队夺回旧码头，再从河湾西岸突破大桥，恢复通往内陆的补给线。

六关战役「重连灰港」现已开放。从旧码头到河湾大桥，再到盆地铁路、雾脊中继站和石门货场，最后登上雾脊高地，把封路的真相传回沿岸各站。

**简体中文 / English**　主菜单选择「设置 → 语言」即可切换。For English, open **设置** on the main menu and select **English** under **Language**. The game saves your choice.

## 下载与运行

当前发布版为 **v1.2.1**。从 [v1.2.1 发布页](https://github.com/Wenxin666-code/greyhaven-rts/releases/tag/v1.2.1) 的 Assets 区域下载对应系统的游戏包。游戏包附带运行时，解压后可离线游玩，无需安装 Godot 或 .NET SDK。

| 系统 | 下载文件 | 启动方式 |
| --- | --- | --- |
| Windows x64（Intel / AMD） | [Greyhaven-v1.2.1-windows-x64.zip](https://github.com/Wenxin666-code/greyhaven-rts/releases/download/v1.2.1/Greyhaven-v1.2.1-windows-x64.zip) | 完整解压，双击 `Greyhaven.exe`。启动程序、`.pck` 和数据文件夹请放在一起。 |
| Linux x64（Intel / AMD） | [Greyhaven-v1.2.1-linux-x64.tar.gz](https://github.com/Wenxin666-code/greyhaven-rts/releases/download/v1.2.1/Greyhaven-v1.2.1-linux-x64.tar.gz) | 解压后在 `Greyhaven` 文件夹打开终端，运行 `./start-greyhaven.sh`。 |
| macOS（Apple 芯片 / Intel） | [Greyhaven-v1.2.1-macos-universal.zip](https://github.com/Wenxin666-code/greyhaven-rts/releases/download/v1.2.1/Greyhaven-v1.2.1-macos-universal.zip) | 在 Finder 解压后打开 `断线前沿.app`。包使用临时签名，尚未做 Apple 公证和 Mac 实机验证。 |

macOS 若只提示无法验证开发者，请先核对下载来源和发布页的 SHA-256，再按 Apple 指南在「系统设置 → 隐私与安全性」为该应用单独选择「仍要打开」。若显示文件损坏或恶意软件提示，请停止并反馈完整提示。[Apple 指南](https://support.apple.com/en-us/102445)

### 下载与分享

仓库和发布页均已公开，无需登录 GitHub 即可下载。游玩请下载上表的成品包，完整解压并保留全部配套文件。发布页自动生成的源码压缩包供开发使用。

后续版本可在[全部发布记录](https://github.com/Wenxin666-code/greyhaven-rts/releases)查看。[SHA256SUMS.txt](https://github.com/Wenxin666-code/greyhaven-rts/releases/download/v1.2.1/SHA256SUMS.txt) 用于核对下载完整性。

## 游戏版本

- **Godot 主线**包含「断线之夜」「河湾镇」「盆地岔口」「雾脊中继站」「石门货场」「雾脊高地」。前五关通关后均可从结算界面直接进入下一关。
- **Windows 旧版**可从 [v0.22.0 发布页](https://github.com/Wenxin666-code/greyhaven-rts/releases/tag/v0.22.0) 下载，可玩四关。WinForms 源码和旧测试保留在 [legacy/windows](legacy/windows/)。
- 完整改动见[版本记录](CHANGELOG.md)，剧情见[战役主线与关卡规划](docs/design/战役主线与关卡规划.md)。

## 源码与开发

1. 克隆整个仓库；构建时需要同仓库的 `art/source`，不能仅下载 `game/`。

   ```bash
   git clone https://github.com/Wenxin666-code/greyhaven-rts.git
   cd greyhaven-rts
   ```
2. 安装 Godot 4.7.2 **.NET** 版和 .NET 10 SDK。
3. 用 Godot 导入 [game/project.godot](game/project.godot)，按 F5 运行。导出、测试与目录说明见 [Godot 工程说明](game/README.md)。

| 目录 | 内容 |
| --- | --- |
| [game/](game/) | Godot 主工程、战役界面、渲染与模拟代码 |
| [art/](art/) | 正式美术资源、模型、动画与评审资料 |
| [maps/](maps/) | 地图策划与编辑数据 |
| [docs/](docs/) | 战役设计、调研和历史评审资料 |
| [scripts/](scripts/) | 美术导出、打包及旧工具兼容入口 |

## 开发状态与使用说明

v1.2.1 包含完整的六关战役。早期设计稿和旧 Windows 版本保留了部分不同的关卡与机制。主分支可能已有后续修改，游玩时以对应发布版本说明为准。

仓库包含源码、美术和第三方资源，尚未指定覆盖整个项目的统一开源许可证。字体等附带资源遵循各自的许可文件，例如 [Noto 字体许可](game/assets/fonts/OFL.txt)。
