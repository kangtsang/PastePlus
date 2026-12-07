namespace PastePlus.Core.Settings;

/// <summary>
/// 全局快捷键。字段名与 mac 版相同，但取值是 Win32 语义：
/// <see cref="KeyCode"/> 为虚拟键码（VK_*），<see cref="Modifiers"/> 为 MOD_* 组合。
/// </summary>
/// <remarks>readonly record struct：不可变的小值类型，按值比较，适合频繁传递的小对象。</remarks>
public readonly record struct HotKey(uint KeyCode, uint Modifiers)
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;

    /// <summary>未分配，与 mac 版 HotKey.unset 一样用 UInt32.MaxValue 表示。</summary>
    public static readonly HotKey Unset = new(uint.MaxValue, 0);

    /// <summary>Ctrl+Alt+V（0x56 是 V 的虚拟键码）。</summary>
    public static readonly HotKey HistoryDefault = new(0x56, ModControl | ModAlt);
    /// <summary>Ctrl+Alt+S，框选屏幕并复制或保存 PNG。</summary>
    public static readonly HotKey ScreenshotDefault = new(0x53, ModControl | ModAlt);
    /// <summary>Ctrl+Alt+Shift+P，切换全部屏幕贴图的鼠标点击穿透。</summary>
    public static readonly HotKey PinClickThroughToggleDefault = new(0x50, ModControl | ModAlt | ModShift);
    /// <summary>Ctrl+Alt+X，快速粘贴：连按换下一条，松开即粘贴。与上面几个默认键位都不重复。</summary>
    public static readonly HotKey QuickPasteDefault = new(0x58, ModControl | ModAlt);

    // 面板内快捷键（mac pinHotKey / copyHotKey / favoriteHotKey / previous·nextScreenshotRegionHotKey），只在历史面板或截图标注里生效。
    public static readonly HotKey PinDefault = new(0x50, ModControl);
    public static readonly HotKey CopyDefault = new(0x43, ModControl);
    public static readonly HotKey FavoriteDefault = new(0x44, ModControl);
    public static readonly HotKey PreviousRegionDefault = new(0xBC, 0); // ,
    public static readonly HotKey NextRegionDefault = new(0xBE, 0);     // .

    public bool IsAssigned => KeyCode != uint.MaxValue;

    /// <summary>按下的键和修饰键是否就是这个快捷键（面板内快捷键用）。</summary>
    public bool Matches(uint keyCode, uint modifiers) => IsAssigned && KeyCode == keyCode && Modifiers == modifiers;

    public override string ToString()
    {
        if (!IsAssigned) return L("未设置", "Not Set");
        var parts = new List<string>();
        if ((Modifiers & ModControl) != 0) parts.Add("Ctrl");
        if ((Modifiers & ModAlt) != 0) parts.Add("Alt");
        if ((Modifiers & ModShift) != 0) parts.Add("Shift");
        if ((Modifiers & ModWin) != 0) parts.Add("Win");
        parts.Add(KeyName(KeyCode));
        return string.Join("+", parts);
    }

    private static string KeyName(uint vk) => vk switch
    {
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        >= 0x60 and <= 0x69 => $"Num{vk - 0x60}",
        0x20 => "Space",
        0x0D => "Enter",
        0x09 => "Tab",
        0x08 => "Backspace",
        0x2E => "Delete",
        0x2D => "Insert",
        0x24 => "Home",
        0x23 => "End",
        0x21 => "PgUp",
        0x22 => "PgDn",
        0x25 => "←",
        0x26 => "↑",
        0x27 => "→",
        0x28 => "↓",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"0x{vk:X2}",
    };
}
