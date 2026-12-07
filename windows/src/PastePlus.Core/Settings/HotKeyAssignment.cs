namespace PastePlus.Core.Settings;

public enum HotKeySlotKind { History, Todo, Collage, Screenshot, Ocr, QuickPaste, PinClickThroughToggle, Pin, Copy, PreviousRegion, NextRegion, QuickAction, Favorite, ScreenshotQuickPreset }

/// <summary>一个快捷键位置（mac HotKeySlot）；快速操作与快速截图预设按规则 ID 区分。</summary>
public readonly record struct HotKeySlot(HotKeySlotKind Kind, Guid QuickAction = default)
{
    public static readonly HotKeySlot History = new(HotKeySlotKind.History);
    public static readonly HotKeySlot Todo = new(HotKeySlotKind.Todo);
    public static readonly HotKeySlot Collage = new(HotKeySlotKind.Collage);
    public static readonly HotKeySlot Screenshot = new(HotKeySlotKind.Screenshot);
    public static readonly HotKeySlot Ocr = new(HotKeySlotKind.Ocr);
    public static readonly HotKeySlot QuickPaste = new(HotKeySlotKind.QuickPaste);
    public static readonly HotKeySlot PinClickThroughToggle = new(HotKeySlotKind.PinClickThroughToggle);
    public static readonly HotKeySlot Pin = new(HotKeySlotKind.Pin);
    public static readonly HotKeySlot Copy = new(HotKeySlotKind.Copy);
    public static readonly HotKeySlot PreviousRegion = new(HotKeySlotKind.PreviousRegion);
    public static readonly HotKeySlot NextRegion = new(HotKeySlotKind.NextRegion);
    public static readonly HotKeySlot Favorite = new(HotKeySlotKind.Favorite);

    /// <summary>截图快捷键不会被别的位置抢走（mac isProtected）。</summary>
    public bool IsProtected => Kind == HotKeySlotKind.Screenshot;

    public string Title => Kind switch
    {
        HotKeySlotKind.History => L("历史", "History"),
        HotKeySlotKind.Todo => L("待办", "Todos"),
        HotKeySlotKind.Collage => L("拼图", "Collage"),
        HotKeySlotKind.Screenshot => L("截图", "Screenshot"),
        HotKeySlotKind.Ocr => L("识别文字", "OCR"),
        HotKeySlotKind.QuickPaste => L("快速粘贴", "Quick Paste"),
        HotKeySlotKind.PinClickThroughToggle => L("切换贴图穿透", "Toggle Pin Click-Through"),
        HotKeySlotKind.Pin => L("钉到屏幕", "Pin"),
        HotKeySlotKind.Copy => L("复制", "Copy"),
        HotKeySlotKind.PreviousRegion => L("上一截图区域", "Prev Region"),
        HotKeySlotKind.NextRegion => L("下一截图区域", "Next Region"),
        HotKeySlotKind.QuickAction => L("快速操作", "Quick Action"),
        HotKeySlotKind.ScreenshotQuickPreset => L("截图预设", "Quick Preset"),
        _ => L("收藏／取消收藏", "Star"),
    };
}

/// <summary>设置一个快捷键的结果：新的设置、被清除的其他位置、或者被哪个位置挡住了。</summary>
public sealed record HotKeyAssignResult(AppSettings Settings, IReadOnlyList<HotKeySlot> Cleared, HotKeySlot? BlockedBy);

/// <summary>
/// 快捷键分配规则（mac HotKeyAssignmentPolicy）：后设置的生效，同一组合键原来所在的位置自动清空；
/// 截图快捷键例外，不能被别的位置占用。载入设置时也按这个顺序清掉重复的。
/// </summary>
public static class HotKeyAssignment
{
    public static IEnumerable<HotKeySlot> Slots(AppSettings settings) =>
        [HotKeySlot.Screenshot, HotKeySlot.Ocr, HotKeySlot.History, HotKeySlot.Todo, HotKeySlot.Collage,
         HotKeySlot.QuickPaste,
         HotKeySlot.Pin, HotKeySlot.Copy, HotKeySlot.PreviousRegion, HotKeySlot.NextRegion,
         .. settings.QuickActions.Select(binding => new HotKeySlot(HotKeySlotKind.QuickAction, binding.Id)),
         .. settings.ScreenshotQuickPresets.Select(preset => new HotKeySlot(HotKeySlotKind.ScreenshotQuickPreset, preset.Id)),
         HotKeySlot.Favorite, HotKeySlot.PinClickThroughToggle];

    public static HotKey Get(AppSettings settings, HotKeySlot slot) => slot.Kind switch
    {
        HotKeySlotKind.History => settings.HistoryHotKey,
        HotKeySlotKind.Todo => settings.TodoHotKey,
        HotKeySlotKind.Collage => settings.CollageHotKey,
        HotKeySlotKind.Screenshot => settings.ScreenshotHotKey,
        HotKeySlotKind.Ocr => settings.OcrHotKey,
        HotKeySlotKind.QuickPaste => settings.QuickPasteHotKey,
        HotKeySlotKind.PinClickThroughToggle => settings.PinClickThroughToggleHotKey,
        HotKeySlotKind.Pin => settings.PinHotKey,
        HotKeySlotKind.Copy => settings.CopyHotKey,
        HotKeySlotKind.PreviousRegion => settings.PreviousRegionHotKey,
        HotKeySlotKind.NextRegion => settings.NextRegionHotKey,
        HotKeySlotKind.QuickAction => settings.QuickActions.FirstOrDefault(binding => binding.Id == slot.QuickAction)?.HotKey ?? HotKey.Unset,
        HotKeySlotKind.ScreenshotQuickPreset => settings.ScreenshotQuickPresets.FirstOrDefault(preset => preset.Id == slot.QuickAction)?.EffectiveHotKey ?? HotKey.Unset,
        _ => settings.FavoriteHotKey,
    };

    public static AppSettings Set(AppSettings settings, HotKeySlot slot, HotKey hotKey) => slot.Kind switch
    {
        HotKeySlotKind.History => settings with { HistoryHotKey = hotKey },
        HotKeySlotKind.Todo => settings with { TodoHotKey = hotKey },
        HotKeySlotKind.Collage => settings with { CollageHotKey = hotKey },
        HotKeySlotKind.Screenshot => settings with { ScreenshotHotKey = hotKey },
        HotKeySlotKind.Ocr => settings with { OcrHotKey = hotKey },
        HotKeySlotKind.QuickPaste => settings with { QuickPasteHotKey = hotKey },
        HotKeySlotKind.PinClickThroughToggle => settings with { PinClickThroughToggleHotKey = hotKey },
        HotKeySlotKind.Pin => settings with { PinHotKey = hotKey },
        HotKeySlotKind.Copy => settings with { CopyHotKey = hotKey },
        HotKeySlotKind.PreviousRegion => settings with { PreviousRegionHotKey = hotKey },
        HotKeySlotKind.NextRegion => settings with { NextRegionHotKey = hotKey },
        HotKeySlotKind.QuickAction => settings with
        {
            QuickActions = [.. settings.QuickActions.Select(binding => binding.Id == slot.QuickAction ? binding with { HotKey = hotKey } : binding)],
        },
        HotKeySlotKind.ScreenshotQuickPreset => settings with
        {
            ScreenshotQuickPresets = [.. settings.ScreenshotQuickPresets.Select(preset => preset.Id == slot.QuickAction ? preset with { HotKey = hotKey.IsAssigned ? hotKey : null } : preset)],
        },
        _ => settings with { FavoriteHotKey = hotKey },
    };

    /// <summary>位置标题；快速操作与截图预设用规则本身的说明。</summary>
    public static string Title(AppSettings settings, HotKeySlot slot) => slot.Kind switch
    {
        HotKeySlotKind.QuickAction => settings.QuickActions.FirstOrDefault(binding => binding.Id == slot.QuickAction)?.Title ?? slot.Title,
        HotKeySlotKind.ScreenshotQuickPreset => settings.ScreenshotQuickPresets.FirstOrDefault(preset => preset.Id == slot.QuickAction)?.DisplayTitle ?? slot.Title,
        _ => slot.Title,
    };

    public static HotKeyAssignResult Assign(AppSettings settings, HotKeySlot slot, HotKey hotKey)
    {
        if (!hotKey.IsAssigned) return new(Set(settings, slot, HotKey.Unset), [], null);
        var occupants = Slots(settings).Where(other => other != slot && Get(settings, other) == hotKey).ToList();
        if (!slot.IsProtected && occupants.FirstOrDefault(other => other.IsProtected) is { Kind: HotKeySlotKind.Screenshot } blocker)
            return new(settings, [], blocker);
        var next = Set(settings, slot, hotKey);
        var cleared = new List<HotKeySlot>();
        foreach (var occupant in occupants.Where(other => !other.IsProtected))
        {
            next = Set(next, occupant, HotKey.Unset);
            cleared.Add(occupant);
        }
        return new(next, cleared, null);
    }

    /// <summary>载入时的保险：按位置顺序，后出现的重复快捷键清空（截图排第一，永远保留）。</summary>
    public static (AppSettings Settings, IReadOnlyList<HotKeySlot> Cleared) Sanitize(AppSettings settings)
    {
        var used = new HashSet<HotKey>();
        var cleared = new List<HotKeySlot>();
        var next = settings;
        foreach (var slot in Slots(settings))
        {
            var hotKey = Get(next, slot);
            if (!hotKey.IsAssigned) continue;
            if (used.Add(hotKey)) continue;
            next = Set(next, slot, HotKey.Unset);
            cleared.Add(slot);
        }
        return (next, cleared);
    }
}
