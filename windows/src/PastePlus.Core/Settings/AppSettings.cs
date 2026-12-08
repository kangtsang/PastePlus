namespace PastePlus.Core.Settings;

public sealed record RecordingPreferences
{
    public int Duration { get; init; } = Recording.RecordingQuality.DefaultDurationSeconds;
    public int Fps { get; init; } = 15;
    public bool Gif { get; init; }
    public bool Cursor { get; init; } = true;
    public bool Clicks { get; init; } = true;
    public bool Keys { get; init; } = true;
    public bool Countdown { get; init; } = true;
    public bool AutoZoom { get; init; }
    public int Intensity { get; init; } = 1;
    public int Sensitivity { get; init; } = 1;
    public bool HighQuality { get; init; } = true;
    public bool Microphone { get; init; }
    /// <summary>录制系统声音（电脑正在播放的声音），只录进 MP4（mac recordSystemAudio）。</summary>
    public bool SystemAudio { get; init; }
    public bool AskOutputPath { get; init; } = true;
    public string Directory { get; init; } = "";
}

/// <summary>主题。ink / paper / blueprint / glass / pixel / brutalism 沿用 mac 版的取值，system 是 Windows 独有的“跟随系统”。</summary>
public enum AppTheme
{
    System,
    Ink,
    Paper,
    Blueprint,
    Glass,
    Pixel,
    Brutalism,
}

/// <summary>历史面板的呈现形态，取值与 mac 版 HistoryPanelStyle 一致。</summary>
public enum HistoryPanelStyle
{
    /// <summary>标准卡片栏：底部抽屉 + 横向滚动卡片。</summary>
    Cards,
    /// <summary>晾衣架：透明背景，卡片夹在横杆上，可以拖到其他应用里粘贴。</summary>
    Clothesline,
    /// <summary>跟随光标：在鼠标指针旁弹出托盘同款的紧凑面板（mac 0.18.11）。</summary>
    Cursor,
}

/// <summary>历史面板贴靠位置，横向面板支持顶部和底部。</summary>
public enum HistoryPanelPlacement { Bottom, Top }

/// <summary>图片导出/保存的默认文件格式（仅用于保存与下载，不影响剪贴板复制）。</summary>
public enum ImageExportFormat
{
    Png,
    Jpeg,
}

/// <summary>截图选区完成后的默认动作（按住 Alt 松开鼠标可临时进入完整标注）。</summary>
public enum ScreenshotPostSelectionAction
{
    Annotate,
    Copy,
    Pin,
    Save,
    Ocr,
}

/// <summary>带有独立全局快捷键与输出偏好的快速截图预设。</summary>
public sealed record ScreenshotQuickPreset
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public ScreenshotPostSelectionAction Action { get; init; } = ScreenshotPostSelectionAction.Copy;
    public bool ApplyStyle { get; init; } = true;
    public string? SaveDirectoryPath { get; init; }
    public HotKey? HotKey { get; init; }

    public HotKey EffectiveHotKey => HotKey is { IsAssigned: true } key ? key : Settings.HotKey.Unset;

    public string DisplayTitle => string.IsNullOrWhiteSpace(Name)
        ? Action switch
        {
            ScreenshotPostSelectionAction.Pin => L("快速钉图", "Quick Pin"),
            ScreenshotPostSelectionAction.Save => L("快速保存", "Quick Save"),
            ScreenshotPostSelectionAction.Ocr => L("快速识字", "Quick OCR"),
            _ => L("快速复制", "Quick Copy"),
        }
        : Name.Trim();
}

/// <summary>
/// 0.1.0 用到的设置。后续版本新增功能时只往这里加属性，并在 <see cref="SettingsCodec"/> 里读写，
/// 旧数据缺字段就取默认值，不需要数据迁移。
/// </summary>
public sealed record AppSettings
{
    public RecordingPreferences Recording { get; init; } = new();
    /// <summary>图片与下载的自定义保存位置（空字符串表示系统「下载」文件夹；与 mac exportDirectoryPath 键一致）。</summary>
    public string ExportDirectoryPath { get; init; } = "";
    /// <summary>图片导出/保存的默认文件格式（顶层 JSON 键 imageExportFormat）。</summary>
    public ImageExportFormat ImageExportFormat { get; init; } = ImageExportFormat.Png;
    /// <summary>每小时自动检查更新（mac 自动检查更新，默认开）。</summary>
    public bool AutoCheckUpdates { get; init; } = true;
    /// <summary>
    /// 后台下载、空闲时自动安装并重新打开（mac 自动下载并安装）。mac 默认关；Windows 之前一直是后台下载、退出时安装，
    /// 默认开着最接近原来的行为，也最省心。
    /// </summary>
    public bool AutoInstallUpdates { get; init; } = true;
    public int CollageLayout { get; init; } = 7;
    public int CollageAspect { get; init; }
    public int CollageScale { get; init; } = 1;
    public int CollageGap { get; init; }
    public int CollageRadius { get; init; }
    public int CollagePadding { get; init; }
    public int CollageBackground { get; init; }
    public int CollageBorder { get; init; }
    public int CollageCanvasRadius { get; init; }
    public uint CollageBackgroundColor { get; init; }
    public uint CollageBorderColor { get; init; } = 0xFFFFFFFF;
    public string CollageBackgroundImage { get; init; } = "";
    public string CollageFavorites { get; init; } = "";
    public string ScreenshotSizesByDisplay { get; init; } = "{}";
    public ClipboardHistoryLimits HistoryLimits { get; init; } = ClipboardHistoryLimits.Default;
    public bool IsMonitoringPaused { get; init; }
    public bool AutoHidePanels { get; init; } = true;
    public bool RestorePinsOnLaunch { get; init; } = true;
    public HotKey PinClickThroughToggleHotKey { get; init; } = HotKey.PinClickThroughToggleDefault;
    public HotKey HistoryHotKey { get; init; } = HotKey.HistoryDefault;
    public HotKey ScreenshotHotKey { get; init; } = HotKey.ScreenshotDefault;
    public bool ScreenshotNumberedAnnotations { get; init; }
    /// <summary>上次使用的标注颜色（0xRRGGBB），下次截图沿用。</summary>
    public uint ScreenshotAnnotationColor { get; init; } = Presentation.AnnotationColors.Default;
    /// <summary>最近一次在色盘里选的颜色，作为色板最后一格保留。</summary>
    public uint? ScreenshotCustomColor { get; init; }
    public double ScreenshotRectangleCornerRadius { get; init; }
    public double ScreenshotOutputRadius { get; init; }
    public int ScreenshotPadding { get; init; } = 24;
    public bool ScreenshotShadow { get; init; }
    public bool ScreenshotMemory { get; init; } = true;
    public bool ScreenshotRenumber { get; init; } = true;
    public bool ScreenshotHdrToneMapping { get; init; } = true;
    public int ScreenshotElementSnapDelayMs { get; init; } = Presentation.CaptureElementPolicy.DefaultSnapDelayMs;
    public ScreenshotPostSelectionAction ScreenshotPostSelectionAction { get; init; } = ScreenshotPostSelectionAction.Annotate;
    public IReadOnlyList<ScreenshotQuickPreset> ScreenshotQuickPresets { get; init; } = Array.Empty<ScreenshotQuickPreset>();
    public Presentation.CaptureTool ScreenshotLastAnnotationTool { get; init; } = Presentation.CaptureTool.Rectangle;
    public bool ScreenshotRememberLastAnnotationTool { get; init; } = true;
    public Presentation.CaptureTool ScreenshotDefaultAnnotationTool { get; init; } = Presentation.CaptureTool.Rectangle;
    public Presentation.HighlighterStyle ScreenshotHighlighterStyle { get; init; } = Presentation.HighlighterStyle.Freehand;
    public double ScreenshotHighlighterOpacity { get; init; } = Presentation.CaptureAnnotation.DefaultHighlighterOpacity;
    public Presentation.EraserMode ScreenshotEraserMode { get; init; } = Presentation.EraserMode.Vector;
    public uint ScreenshotBackground { get; init; }
    public double ScreenshotStrokeSize { get; init; } = 4.8;
    public double ScreenshotTextSize { get; init; } = 18;
    public string TranslationEndpoint { get; init; } = "https://api.openai.com/v1/chat/completions";
    public string TranslationModel { get; init; } = "gpt-4.1-mini";
    public HotKey OcrHotKey { get; init; } = new(0x4F, HotKey.ModControl | HotKey.ModAlt);
    /// <summary>
    /// 文字识别用哪个引擎。默认系统自带；选离线 PP-OCRv6 但运行时/模型没下载时，
    /// 识别会静默落回系统 OCR，而不是把「未安装」当成识别结果抛出来。
    /// </summary>
    public OcrEngineKind OcrEnginePreference { get; init; } = OcrEngineKind.System;
    /// <summary>离线模型档位（标准 / 高精度）。两档是各自独立的下载，切换不会自动下载。</summary>
    public OcrModelVariant OcrModelVariant { get; init; } = OcrModelVariant.Small;
    /// <summary>
    /// 离线识别引擎的空闲释放窗口（秒）：最后一次识别后保留这么久，然后释放引擎内存。
    /// 0 表示一直保留（识别最跟手，但标准档要常驻 300 MB 以上）。
    /// </summary>
    public int OcrIdleReleaseSeconds { get; init; } = OcrEngineRelease.DefaultSeconds;
    /// <summary>
    /// 快速粘贴：按一次呼出历史并选中最新一条，连按切换到下一条，全部松开后立即粘贴。
    /// </summary>
    public HotKey QuickPasteHotKey { get; init; } = HotKey.QuickPasteDefault;
    /// <summary>
    /// 快速粘贴：全部按键松开后等多久再粘贴。这段窗口里再按一次就取消这次粘贴、改选中下一条，
    /// 所以「松手立即粘贴」和「连按切换」靠它区分；窗口越短越跟手，越长越容易连按成功。
    /// </summary>
    public int QuickPasteWindowMilliseconds { get; init; } = 250;
    public HotKey CollageHotKey { get; init; } = new(0x50, HotKey.ModControl | HotKey.ModAlt);
    public HotKey TodoHotKey { get; init; } = new(0x54, HotKey.ModControl | HotKey.ModAlt);
    /// <summary>待办面板贴在屏幕右侧（默认）还是左侧（mac todoPanelPlacement）。</summary>
    public bool TodoPanelOnLeft { get; init; }
    /// <summary>面板内：钉到屏幕（历史面板与截图标注）。</summary>
    public HotKey PinHotKey { get; init; } = HotKey.PinDefault;
    /// <summary>面板内：复制（历史面板与截图标注）。</summary>
    public HotKey CopyHotKey { get; init; } = HotKey.CopyDefault;
    /// <summary>面板内：收藏 / 取消收藏。</summary>
    public HotKey FavoriteHotKey { get; init; } = HotKey.FavoriteDefault;
    /// <summary>截图标注：上一个 / 下一个记住的截图区域。</summary>
    public HotKey PreviousRegionHotKey { get; init; } = HotKey.PreviousRegionDefault;
    public HotKey NextRegionHotKey { get; init; } = HotKey.NextRegionDefault;
    public AppTheme Theme { get; init; } = AppTheme.System;
    public ThemeSurfaceSolidityMap ThemeSurfaceSolidity { get; init; } = ThemeSurfaceSolidityMap.Empty;
    public double SurfaceSolidityFor(AppTheme theme) => ThemeSurfaceSolidity.Get(theme);
    public double CurrentSurfaceSolidity => ThemeSurfaceSolidity.Get(Theme);
    public Localization.AppLanguage Language { get; init; } = Localization.AppLanguage.System;
    public HistoryPanelStyle HistoryPanelStyle { get; init; } = HistoryPanelStyle.Cards;
    public HistoryPanelPlacement HistoryPanelPlacement { get; init; } = HistoryPanelPlacement.Bottom;
    public HistoryTabSettings HistoryTabs { get; init; } = HistoryTabSettings.Default;
    public bool OpenTodoInHistoryPanel { get; init; }
    public HistoryTab? LastHistoryTab { get; init; }
    public IReadOnlyList<QuickActionBinding> QuickActions { get; init; } = Array.Empty<QuickActionBinding>();
    public SettingsGuidance Guidance { get; init; } = new();

    public AppSettings NormalizeHistoryTabs()
    {
        var normalized = (HistoryTabs ?? HistoryTabSettings.Default).Normalize();
        var openTodo = normalized.ContainsTodos && OpenTodoInHistoryPanel;
        if (ReferenceEquals(normalized, HistoryTabs) && openTodo == OpenTodoInHistoryPanel)
            return this;
        return this with
        {
            HistoryTabs = normalized,
            OpenTodoInHistoryPanel = openTodo,
        };
    }
}
