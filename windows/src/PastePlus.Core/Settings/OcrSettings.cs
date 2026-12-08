namespace PastePlus.Core.Settings;

/// <summary>文字识别用哪个引擎。默认走 Windows 自带的。</summary>
public enum OcrEngineKind
{
    /// <summary>Windows.Media.Ocr：系统自带，随系统语言包。</summary>
    System = 0,
    /// <summary>离线 PP-OCRv6：要先下载运行时和模型，识别效果比系统 OCR 好得多。</summary>
    PpOcrV6 = 1,
}

/// <summary>
/// 离线模型的档位，与上游三档一一对应。三档都是多语种，区别在体积与精度。
/// </summary>
public enum OcrModelVariant
{
    /// <summary>轻量档：约 7 MB，最快，但小字识别明显不如后两档（默认不用）。</summary>
    Tiny = 0,
    /// <summary>标准档：约 31 MB，中英日都认，默认档位。</summary>
    Small = 1,
    /// <summary>高精度档：约 133 MB，模型更大、更准、也更慢。</summary>
    Medium = 2,
}

/// <summary>
/// 离线识别引擎的空闲释放窗口：最后一次识别之后再留多少秒，然后释放引擎内存。
/// </summary>
/// <remarks>
/// 标准档引擎常驻要 300 MB 以上、一次整屏识别还会再占 170 MB 工作内存；
/// 释放后下次识别重新建引擎，实测只多花 60–200 ms。时间设 0 表示不释放（识别最跟手，但要一直背着这几百 MB）。
/// </remarks>
public static class OcrEngineRelease
{
    /// <summary>默认 30 秒：连续识别不重建引擎，停下半分钟就把内存还回去。</summary>
    public const int DefaultSeconds = 30;

    /// <summary>上限一小时，再长等同于常驻，不如直接设 0。</summary>
    public const int MaxSeconds = 3600;

    /// <summary>设置页提供的几档（秒）；0 表示不释放，放在最后。</summary>
    public static int[] Presets { get; } = [10, 30, 60, 300, 0];

    /// <summary>越界或旧版本写入的脏值一律回落到默认；0 合法（等于常驻）。</summary>
    public static int Normalize(int? seconds) =>
        seconds is >= 0 and <= MaxSeconds ? seconds.Value : DefaultSeconds;
}
