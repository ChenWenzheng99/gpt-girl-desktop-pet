using System;
using System.Collections.Generic;
using System.Globalization;

internal static class UiText
{
    internal const string Chinese = "zh-CN";
    internal const string English = "en";
    internal static string Language = Normalize(null);
    internal static bool IsEnglish { get { return Language == English; } }
    internal static CultureInfo Culture { get { return CultureInfo.GetCultureInfo(IsEnglish ? "en-US" : Chinese); } }

    internal static string Normalize(string language)
    {
        if (language == Chinese || language == English)
            return language;
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? Chinese : English;
    }

    internal static string T(string text)
    {
        string result;
        return IsEnglish && EnglishText.TryGetValue(text, out result) ? result : text;
    }

    private static readonly Dictionary<string, string> EnglishText = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        { "GPT 娘桌宠", "GPT Girl Desktop Pet" },
        { "GPT 娘", "GPT Girl" },
        { "GPT 娘功能菜单", "GPT Girl menu" },
        { "打开 ChatGPT", "Open ChatGPT" },
        { "临时聊天", "Temporary Chat" },
        { "图像创作", "Create images" },
        { "桌宠设置", "Pet settings" },
        { "暂停悬停动画", "Pause hover animations" },
        { "启用悬停动画", "Enable hover animations" },
        { "取消置顶", "Turn off always on top" },
        { "保持置顶", "Keep always on top" },
        { "退出桌宠", "Exit desktop pet" },
        { "举牌设置", "Sign settings" },
        { "保存", "Save" }, { "取消", "Cancel" }, { "确定", "OK" }, { "选择", "Select" },
        { "界面语言", "Language" }, { "外观", "Appearance" },
        { "桌宠大小", "Pet size" }, { "透明度", "Transparency" },
        { "自定义快捷项", "Custom shortcuts" }, { "添加网址", "Add website" }, { "添加应用", "Add app" },
        { "编辑", "Edit" }, { "删除", "Remove" }, { "上移", "Move up" }, { "下移", "Move down" },
        { "通过上方按钮添加网址或 Windows 应用", "Add a website or a Windows app using the buttons above" },
        { "保存设置失败。\n", "Could not save the settings.\n" },
        { "网址快捷项", "Website shortcut" }, { "Windows 应用快捷项", "Windows app shortcut" },
        { "添加 Windows 应用", "Add Windows app" }, { "编辑快捷项", "Edit shortcut" },
        { "菜单名称", "Name in menu" }, { "网址", "Website" }, { "应用", "App" },
        { "应用路径或已安装应用", "App path or installed app" },
        { "选择已安装应用", "Choose installed app" }, { "浏览文件", "Browse files" },
        { "请输入菜单上显示的名称。", "Enter a name to display in the menu." },
        { "请输入有效的网页地址，例如 https://example.com。", "Enter a valid web address, such as https://example.com." },
        { "请选择已安装的应用，或现有的程序文件和快捷方式。", "Select an installed app or an existing program file or shortcut." },
        { "应用列表暂时不可用。你可以从文件选择应用。", "The app list is unavailable. You can browse for an app file instead." },
        { "选择 Windows 应用", "Select Windows app" }, { "Windows 程序和快捷方式", "Windows programs and shortcuts" },
        { "搜索名称", "Search by name" }, { "Windows 已安装应用", "Installed Windows apps" },
        { "Codex 桌面版", "Codex desktop app" }, { "微信", "WeChat" },
        { "找不到此应用文件。可以在桌宠设置中更新路径。", "The app file could not be found. You can update the path in Pet settings." },
        { "请选择一个 Windows 应用。", "Select a Windows app." },
        { "Windows 找不到此应用。可以在桌宠设置中重新选择。", "Windows could not find this app. Select it again in Pet settings." },
        { "无法读取 Windows 已安装应用列表。", "Could not read the list of installed Windows apps." },
        { "网址格式无效。请在桌宠设置中修改。", "The web address is invalid. Edit it in Pet settings." },
        { "展示时长", "Hold time" }, { " 秒", " sec" }, { "显示内容与格式", "Fields and formats" },
        { "时间", "Time" }, { "日期", "Date" }, { "星期", "Weekday" },
        { "上传", "Upload" }, { "下载", "Download" }, { "内存", "Memory" },
        { "时间格式", "Time format" }, { "日期格式", "Date format" }, { "星期格式", "Weekday format" },
        { "上传格式", "Upload format" }, { "下载格式", "Download format" },
        { "CPU格式", "CPU format" }, { "内存格式", "Memory format" },
        { "字体与牌面", "Text and sign" }, { "字体", "Font" }, { "字号", "Font size" },
        { "文字颜色", "Text color" }, { "文字不透明度", "Text opacity" },
        { "牌子形状", "Sign shape" }, { "牌面花样", "Pattern" },
        { "牌面颜色", "Sign color" }, { "牌面不透明度", "Sign opacity" },
        { "牌面预览", "Sign preview" }, { "选色", "Pick color" },
        { "颜色请输入 #RRGGBB 格式，例如 #E8D5FF。", "Enter a color in #RRGGBB format, such as #E8D5FF." },
        { "24 小时 · 14:05:09", "24-hour · 14:05:09" }, { "24 小时 · 14:05", "24-hour · 14:05" },
        { "12 小时 · 下午 2:05:09", "12-hour · 2:05:09 PM" }, { "12 小时 · 下午 2:05", "12-hour · 2:05 PM" },
        { "2026年12月9日", "Chinese · 2026年12月9日" },
        { "星期三", "Chinese · 星期三" }, { "周三", "Chinese short · 周三" },
        { "跟随界面语言", "Match interface language" },
        { "自动 B/s、KiB/s、MiB/s", "Automatic B/s, KiB/s, MiB/s" },
        { "固定 KiB/s", "Fixed KiB/s" }, { "固定 MiB/s", "Fixed MiB/s" },
        { "自动 bit/s、Mbit/s", "Automatic bit/s, Mbit/s" },
        { "整数百分比 · 23%", "Whole percent · 23%" }, { "一位小数 · 23.5%", "One decimal · 23.5%" },
        { "百分比", "Percent" }, { "已用 / 总量（GiB）", "Used / total (GiB)" },
        { "百分比 + 已用 / 总量", "Percent + used / total" },
        { "圆角", "Rounded" }, { "方角", "Square" }, { "描边牌匾", "Framed" },
        { "纯色", "Solid" }, { "圆点", "Dots" }, { "斜纹", "Diagonal lines" }, { "星光", "Stars" }
    };
}
