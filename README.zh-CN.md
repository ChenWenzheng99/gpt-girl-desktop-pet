# GPT 娘桌宠

[English](README.md) · [下载 Windows 版](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest)

一个带快捷菜单和实时举牌的 Windows 桌宠。白发龙娘会对鼠标做动作，也能举牌问 ChatGPT、显示系统状态，或提醒你收信、开会和处理待办。

![桌宠从悬停动作切换到快捷菜单，再举起实时数据牌](docs/media/demo.gif)

演示中的监控读数为示例。

## 安装与启动

1. 在 [Releases](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest) 下载 `GPT-Girl-Desktop-Pet-v1.1.0-win.zip`，并解压整个压缩包。
2. 双击 `GPT-Girl-Desktop-Pet.exe` 可直接运行。双击 `Install.cmd` 可安装到当前 Windows 用户目录，并创建 **GPT Girl Desktop Pet** 开始菜单入口。
3. 桌宠出现后，可以拖到你想放的位置。

需要 Windows 11 或 Windows 10 22H2，以及 [.NET Framework 4.8 或更高版本](https://learn.microsoft.com/zh-cn/dotnet/framework/install/on-windows-and-server)。升级时先从菜单退出桌宠，再解压新版并运行 `Install.cmd`。设置和提醒保存在 `%LOCALAPPDATA%\ChatGPTDesktopPet\GptGirl`。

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

## 牌内 ChatGPT 问答

单击桌宠，选**临时聊天**，GPT 娘会举起可直接输入和阅读回答的官方 ChatGPT 窗口。首次使用时，先选**登录 ChatGPT**，在牌内按官网提示登录，再打开**临时聊天**。问答牌使用 Chrome 或 Microsoft Edge，浏览器配置保存在本机。

| 入口 | 用法 |
| --- | --- |
| **截图问 GPT**（`Ctrl+Alt+S`） | 拖动框选桌面区域，预览后确认。 |
| **文字问 GPT**（`Ctrl+Alt+G`） | 先复制文字，再选**提问**、**翻译**、**解释**或**润色**，检查预览后确认。 |

确认后，在临时聊天牌的输入框按 `Ctrl+V`，再按需要编辑和发送。只有在你调用文字问答时，桌宠才读取剪贴板文字。

## 闹钟、待办和倒计时

单击桌宠进入**闹钟与待办**。添加闹钟或待办时可选择日期、时间，以及单次、每天、工作日或每周提醒。待办可填写会议链接，到点后可直接在提醒牌上打开。

倒计时可设时长、循环、暂停、继续或延长五分钟，也可以举牌查看剩余时间。到点时 GPT 娘会响铃，举起闹钟和看板，显示事项及时间。正在牌内问答时会先弹出提示。

[提醒举牌示例](docs/media/reminder-zh.png)

## 邮件提醒

1. 在 [Thunderbird](https://www.thunderbird.net/zh-CN/desktop/) 添加账号。Gmail 通过 Google 登录授权。高能所邮箱选 IMAP 和 SSL/TLS，收件服务器用 `mail.ihep.ac.cn`，端口 `993`，认证方式以账号开通的配置为准。[Gmail 设置](https://support.google.com/mail/answer/7126229?hl=zh-Hans) · [高能所邮箱配置](https://ihep.cas.cn/jg/yjbm/jszx/yhfw/lfry/202105/t20210520_6035395.html)
2. 在解压包或安装目录的 `Mail` 文件夹里运行 `Enable-MailReminders.cmd`。在 Thunderbird 打开**附加组件和主题 → 齿轮 → 从文件安装附加组件**，选择同一文件夹中的 `GPT-Girl-Mail-Reminders.xpi`。[Thunderbird 扩展安装说明](https://support.mozilla.org/en-US/kb/installing-addon-thunderbird)
3. 保持两款程序运行。服务器支持 IMAP 即时通知时，可以在 Thunderbird 的账户服务器设置中打开这一选项。[Thunderbird 服务器设置](https://support.mozilla.org/en-US/kb/configuration-options-accounts)

Gmail 或高能所收件箱出现新未读邮件时，桌宠会单手举信。点信封再选择**打开邮件**，会在 Thunderbird 打开对应邮件。扩展在本机传递邮件编号和邮箱来源，邮件正文和登录由 Thunderbird 处理。

[举信示例](docs/media/mail-zh.png) · [邮件链接菜单](docs/media/mail-menu-zh.png)

## 从源码构建

在 Windows PowerShell 5.1 中进入仓库根目录，运行下面的命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

构建会生成 `GPT-Girl-Desktop-Pet.exe` 和 `mail/GPT-Girl-Mail-Reminders.xpi`。`art/` 中的图像资源已包含在仓库里。只有重新生成派生图像时才需要使用 `Prepare*.py` 脚本。

## 素材来源

角色改编自 [weit0529/gpt-pet](https://github.com/weit0529/gpt-pet)。详见[素材和制作说明](ARTWORK.md)及随附的 [MIT 素材许可](LICENSE-Artwork.txt)。本桌宠为社区项目。
