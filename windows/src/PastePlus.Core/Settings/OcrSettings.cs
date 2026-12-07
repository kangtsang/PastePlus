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
