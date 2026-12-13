# GPT 娘桌宠

[English](README.md) · [下载 Windows 版](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest)

一个带快捷菜单和实时举牌的 Windows 桌宠。白发龙娘会对鼠标做动作，也能举牌问 ChatGPT、显示系统状态，或提醒你收信、开会和处理待办。

![桌宠从悬停动作切换到快捷菜单，再举起实时数据牌](docs/media/demo.gif)

演示中的监控读数为示例。

## 安装与启动

1. 在 [Releases](https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/latest) 下载 `GPT-Girl-Desktop-Pet-vX.Y.Z-win.zip`，并解压整个压缩包。
2. 双击 `GPT-Girl-Desktop-Pet.exe` 可直接运行。双击 `Install.cmd` 可安装到当前 Windows 用户目录，并创建 **GPT Girl Desktop Pet** 开始菜单入口。
3. 桌宠出现后，可以拖到你想放的位置。

需要 Windows 11 或 Windows 10 22H2，以及 [.NET Framework 4.8 或更高版本](https://learn.microsoft.com/zh-cn/dotnet/framework/install/on-windows-and-server)。设置和提醒保存在 `%LOCALAPPDATA%\ChatGPTDesktopPet\GptGirl`。

## 在软件内更新

1. 打开 **桌宠设置 → 软件更新 → 检查更新**。
2. 发现新版本时，点击 **一键更新**。桌宠会下载 Windows 发布包，核对 SHA-256 校验值，替换程序文件并自行重启。原有设置、快捷项和提醒都会保留。

软件内更新从 v1.5.0 开始支持。如果电脑上安装的是 v1.4.0 或更早版本，请先解压 v1.5.0 的 Windows 安装包并运行一次 `Install.cmd`。便携版可直接运行 v1.5.0 解压包里的程序。

## 托盘与后台运行

在桌宠菜单选**隐藏到托盘**即可在后台继续运行。托盘图标位于 Windows 任务栏右下角时钟旁。如果图标收折起来，点 **↑** 查看隐藏的图标。左键单击托盘图标可显示或隐藏桌宠，右键可显示、隐藏或退出。从开始菜单再次打开桌宠也可恢复已运行的实例。

隐藏后，闹钟、待办、邮件和 ChatGPT 定时任务仍可提醒。单击 Windows 通知可打开对应提醒、邮件菜单或任务对话。通知横幅的显示由 Windows 通知设置控制。

## 鼠标操作

| 操作 | 效果 |
| --- | --- |
| 单击 | 龙娘弹起并打开菜单，菜单打开时保持所选表情。 |
| 双击 | 双手举牌过头顶，默认停留 3 秒，再平滑放下。 |
| 悬停在呆毛、翅膀、尾巴或腿脚 | 分别触发摆动呆毛、扇翅起飞、甩尾和原地弹跳。 |
| 悬停在头部两侧 | 看向鼠标所在的一侧，移开后回正。 |
| 水平拖拽 | 朝拖动方向跑动。 |
| 拖到角色至少一半越过屏幕边缘后松手 | 可藏到上、下、左、右边缘，只露出朝向屏幕内侧的脑袋和扒边的双手。下边缘蹲下，左右边缘单手撑边跨过去，上边缘双手抓住边缘翻上去。悬停可暂时叫出桌宠。移开鼠标或结束菜单、看板等操作后，她会回到原来的藏身点。拖动桌宠可重新选位置。 |

## 桌宠设置

- **界面语言**。进入**桌宠设置**，选择**简体中文**或 **English** 后保存。首次运行时，中文 Windows 使用中文，其他系统语言使用英文。
- **快捷项**。选择**添加网址**或**添加应用**。设置里的应用可以从 Windows 已安装应用列表选择，也可以浏览程序文件或快捷方式。应用会显示系统图标，网址和应用可混合上移、下移。Codex、Edge、微信和 WPS 安装后可自行添加到菜单。
- **外观**。桌宠大小和透明度可以实时预览。**单击表情**可选傻子龙或呆呆流口水，菜单还有置顶和悬停动画开关。
- **菜单风格**。进入**桌宠设置 → 菜单风格**，可选紧凑列表、扇形、双列卡片及五套配色。侧向扇形可设置方向和按钮大小，所有项目同页显示，每项可用圆球或扇叶。[侧向扇形示例](docs/media/menu-side-fan.png) · [配色示例](docs/media/menu-styles.png)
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

倒计时可设时长、循环、暂停、继续或延长五分钟，也可以举牌查看剩余时间。到点时 GPT 娘会响铃，微笑着一手拿闹钟，另一手指向表盘。看板显示事项及时间。正在牌内问答时会先弹出提示。

[提醒举牌示例](docs/media/reminder-zh.png)

## 邮件提醒

1. 在 [Thunderbird](https://www.thunderbird.net/zh-CN/desktop/) 添加账号。Gmail 通过 Google 登录授权。高能所邮箱选 IMAP 和 SSL/TLS，按邮件系统生成客户端专用密码时显示的参数配置。使用 `imap.ihep.ac.cn:993` 和 `smtp.ihep.ac.cn:465` 时，两端均选 SSL/TLS。[Gmail 设置](https://support.google.com/mail/answer/7126229?hl=zh-Hans) · [高能所邮箱配置](https://ihep.cas.cn/jg/yjbm/jszx/yhfw/lfry/202105/t20210520_6035395.html)
2. 在解压包或安装目录的 `Mail` 文件夹里运行 `Enable-MailReminders.cmd`。在 Thunderbird 打开**附加组件和主题 → 齿轮 → 从文件安装附加组件**，选择同一文件夹中的 `GPT-Girl-Mail-Reminders.xpi`。[Thunderbird 扩展安装说明](https://support.mozilla.org/en-US/kb/installing-addon-thunderbird)
3. 保持两款程序运行。服务器支持 IMAP 即时通知时，可以在 Thunderbird 的账户服务器设置中打开这一选项。[Thunderbird 服务器设置](https://support.mozilla.org/en-US/kb/configuration-options-accounts)

Gmail 或高能所收件箱出现新未读邮件时，桌宠会单手举起信封挥舞三下，然后保留可点击的小信封。点信封再选择**打开邮件**，会在 Thunderbird 打开对应邮件。扩展在本机传递邮件编号和邮箱来源，邮件正文和登录由 Thunderbird 处理。

[举信示例](docs/media/mail-zh.png) · [邮件链接菜单](docs/media/mail-menu-zh.png)

## ChatGPT 定时任务提醒

任务有新结果时，GPT 娘会单手举起并摇晃对话框。点对话框会在接收推送的浏览器中打开对应的 ChatGPT 对话。推送未附带可识别的对话地址时，会打开任务列表。

1. 运行 `Install.cmd` 后，打开 `%LOCALAPPDATA%\ChatGPTDesktopPet\GptGirl\Browser`，双击 `Enable-ChatGPT-Tasks.cmd` 注册本机桥接。直接运行解压包中的桌宠时，使用解压包内的 `browser` 文件夹。
2. 在用于登录 ChatGPT 的 Edge 或 Chrome 浏览器配置文件中打开 `edge://extensions` 或 `chrome://extensions`。开启**开发人员模式**，选择**加载解压缩的扩展**，选中同一文件夹内的 `chatgpt-tasks`。
3. 登录 ChatGPT 网页。在**设置 → 通知 → 任务**开启推送，允许浏览器发送站点通知。保留一个 ChatGPT 标签页并让桌宠在后台运行。点扩展图标可查看连接状态。[OpenAI 任务通知说明](https://help.openai.com/en/articles/10291617-scheduled-tasks-in-chatgpt)

扩展在本机筛选 ChatGPT 网页推送，只向桌宠传递通知编号和打开用的链接。若浏览器休眠了 ChatGPT 标签页，重新打开该页即可恢复监听。

[定时任务提醒动画截图](docs/media/chatgpt-tasks.png)

## Windows 设备间同步

安装 Windows 版 [GitHub CLI](https://cli.github.com/)，在桌宠的 **GitHub 同步** 中，用同一个 GitHub 账号连接各台设备。程序使用该账号下的私有仓库 `gpt-girl-desktop-pet-sync` 保存共享外观、网址快捷项和提醒。Windows 应用快捷项及路径保存在各自设备。可开启自动同步，也可点**立即同步**。

## 从源码构建

在 Windows PowerShell 5.1 中进入仓库根目录，运行下面的命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

构建会生成 `GPT-Girl-Desktop-Pet.exe` 和 `mail/GPT-Girl-Mail-Reminders.xpi`。`art/` 中的图像资源已包含在仓库里。只有重新生成派生图像时才需要使用 `Prepare*.py` 脚本。

## 素材来源

角色改编自 [weit0529/gpt-pet](https://github.com/weit0529/gpt-pet)。详见[素材和制作说明](ARTWORK.md)及随附的 [MIT 素材许可](LICENSE-Artwork.txt)。本桌宠为社区项目。
