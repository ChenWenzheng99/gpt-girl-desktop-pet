# GPT 娘桌宠

[English](README.md) · [下载 Windows 版](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest)

一个带快捷菜单和实时举牌的 Windows 桌宠。白发龙娘可以跟随鼠标做动作，也可以举牌显示时间、网速、CPU 和内存信息。

![桌宠从悬停动作切换到快捷菜单，再举起实时数据牌](docs/media/demo.gif)

演示中的监控读数为示例。

## 安装与启动

1. 在 [Releases](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest) 下载 `GPT-Girl-Desktop-Pet-v1.0.0-win.zip`，并解压整个压缩包。
2. 双击 `GPT-Girl-Desktop-Pet.exe` 可直接运行。双击 `Install.cmd` 可安装到当前 Windows 用户目录，并创建 **GPT Girl Desktop Pet** 开始菜单入口。
3. 桌宠出现后，可以拖到你想放的位置。

需要 Windows 11 或 Windows 10 22H2，以及 [.NET Framework 4.8 或更高版本](https://learn.microsoft.com/zh-cn/dotnet/framework/install/on-windows-and-server)。升级时先从菜单退出桌宠，再解压新版并运行 `Install.cmd`。已有设置保存在 `%LOCALAPPDATA%\ChatGPTDesktopPet\GptGirl\Settings.xml`。

## 鼠标操作

| 操作 | 效果 |
| --- | --- |
| 单击 | 龙娘弹起并打开菜单，菜单打开时保持傻子龙表情。 |
| 双击 | 双手举牌过头顶，默认停留 3 秒，再平滑放下。 |
| 悬停在呆毛、翅膀、尾巴或腿脚 | 分别触发摆动呆毛、扇翅起飞、甩尾和原地弹跳。 |
| 悬停在头部两侧 | 看向鼠标所在的一侧，移开后回正。 |
| 水平拖拽 | 朝拖动方向跑动。 |

## 桌宠设置

- **界面语言**。进入**桌宠设置**，选择**简体中文**或 **English** 后保存。首次运行时，中文 Windows 使用中文，其他系统语言使用英文。
- **快捷项**。选择**添加网址**或**添加应用**。设置里的应用可以从 Windows 已安装应用列表选择，也可以浏览程序文件或快捷方式。应用会显示系统图标，网址和应用可混合上移、下移。Codex、Edge、微信和 WPS 安装后可自行添加到菜单。
- **外观**。桌宠大小和透明度可以实时预览。菜单还有置顶和悬停动画开关。
- **举牌**。进入**桌宠设置 → 举牌设置**，可把展示时长设为 1–60 秒，并为时间、日期、星期、上传、下载、CPU 和内存分别选择格式和是否显示。字体、字号、文字颜色和透明度，以及牌子的形状、颜色、花纹和透明度都可以调整。点**确定**后，在桌宠设置里点**保存**。

举牌显示当前 Windows 的本地系统计数。网速优先统计具有默认网关的活动网卡。展示系统信息无需账号，快捷项会打开所配置的网址或应用。

[举牌设置示例](docs/media/sign-settings-zh.png) · [举牌画面示例](docs/media/sign-zh.png)

## 从源码构建

在 Windows PowerShell 5.1 中进入仓库根目录，运行下面的命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

生成的文件为 `GPT-Girl-Desktop-Pet.exe`。`art/` 中的图像资源已包含在仓库里。只有重新生成派生图像时才需要使用 `Prepare*.py` 脚本。

## 素材来源

角色改编自 [weit0529/gpt-pet](https://github.com/weit0529/gpt-pet)。详见[素材和制作说明](ARTWORK.md)及随附的 [MIT 素材许可](LICENSE-Artwork.txt)。本桌宠为社区项目。
