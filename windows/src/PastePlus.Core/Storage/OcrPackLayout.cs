using PastePlus.Core.Settings;

namespace PastePlus.Core.Storage;

/// <summary>
/// 离线文字识别组件（原生运行时 + 模型）在数据目录里的摆放方式。
/// </summary>
/// <remarks>
/// 放在数据目录而不是程序目录：程序目录由 Velopack 管理，升级和卸载会整目录替换，
/// 下载来的模型放进去会丢。运行时与档位无关、两档共用一份；模型按档位分目录。
/// 两样都用「标记文件 + 文件清单」判断是否装好，下载中断不会显示成已安装。
/// </remarks>
public static class OcrPackLayout
{
    public const string RootFolder = "ocr";
    public const string RuntimeFolder = "ocr-runtime";
    public const string ModelsFolder = "ocr-models";

    /// <summary>运行时目录名，与档位无关。</summary>
    public const string RuntimeId = "ppocr-v6";

    /// <summary>与上游发布号绑定：换发布号就要整套重下，混用会初始化失败。</summary>
    public const string ReleaseVersion = "1.2.2";

    public const string RuntimeMarker = "runtime.id";
    public const string ModelMarker = "pack.id";

    /// <summary>主 DLL 装成就可用；其余是它依赖的 VC 运行库，系统里通常也有。</summary>
    public static readonly string[] RuntimeFiles = ["lw_ppocr_c.dll"];

    /// <summary>
    /// 与主 DLL 同目录的依赖库，有就一起拷。
    /// </summary>
    /// <remarks>
    /// 上游 zip 的 bin 目录里还有一百多个 api-ms-win-* 转发库和 ucrtbase.dll，
    /// 那些是系统组件，拷进程序目录反而会和系统那份冲突，所以按白名单只拿这几个。
    /// </remarks>
    public static readonly string[] RuntimeDependencies =
    [
        "msvcp140.dll", "msvcp140_1.dll", "msvcp140_2.dll",
        "msvcp140_atomic_wait.dll", "msvcp140_codecvt_ids.dll",
        "vcruntime140.dll", "vcruntime140_1.dll", "concrt140.dll",
    ];

    /// <summary>det 检测、cls 方向分类、rec 识别，加字典。</summary>
    public static readonly string[] ModelFiles = ["det.lwm", "cls.lwm", "rec.lwm", "ppocr_keys.txt"];

    public static string RuntimeDirectory(string dataRoot) =>
        Path.Combine(dataRoot, RootFolder, RuntimeFolder, RuntimeId);

    /// <summary>标准档沿用上游命名 ppocr-v6，轻量与高精度各自一个目录，三档互不覆盖。</summary>
    public static string ModelDirectory(string dataRoot, OcrModelVariant variant) =>
        Path.Combine(dataRoot, RootFolder, ModelsFolder, FolderName(variant));

    public static string FolderName(OcrModelVariant variant) => variant switch
    {
        OcrModelVariant.Medium => "ppocr-v6-medium",
        OcrModelVariant.Tiny => "ppocr-v6-tiny",
        _ => "ppocr-v6",
    };

    public static string RuntimeMarkerValue => $"ppocr-runtime-{ReleaseVersion}";

    public static string ModelMarkerValue(OcrModelVariant variant) =>
        $"ppocrv6-{FolderTier(variant)}-{ReleaseVersion}";

    private const string ReleaseBase = "https://github.com/lxw112190/lw.PPOCR.C/releases/download/v";

    public static string RuntimeUrl => $"{ReleaseBase}{ReleaseVersion}/lw.PPOCR.C-{ReleaseVersion}-windows-x64-msvc.zip";

    public static string ModelUrl(OcrModelVariant variant) =>
        $"{ReleaseBase}{ReleaseVersion}/lw.PPOCR.C-{ReleaseVersion}-ppocrv6-{FolderTier(variant)}-runtime.zip";

    private static string FolderTier(OcrModelVariant variant) => variant switch
    {
        OcrModelVariant.Medium => "medium",
        OcrModelVariant.Tiny => "tiny",
        _ => "small",
    };

    public static string Label(OcrModelVariant variant) => variant switch
    {
        OcrModelVariant.Medium => L("PP-OCRv6 高精度", "PP-OCRv6 Medium"),
        OcrModelVariant.Tiny => L("PP-OCRv6 轻量", "PP-OCRv6 Tiny"),
        _ => L("PP-OCRv6 标准", "PP-OCRv6 Small"),
    };

    /// <summary>文件齐全且标记匹配才算装好：只补缺文件会留下 A 档模型配 B 档字典，引擎会初始化失败。</summary>
    public static bool IsInstalled(string directory, IReadOnlyList<string> files, string markerName, string markerValue)
    {
        try
        {
            if (!Directory.Exists(directory)) return false;
            foreach (var name in files)
            {
                var path = Path.Combine(directory, name);
                if (!File.Exists(path)) return false;
                if (new FileInfo(path).Length == 0) return false;
            }
            var marker = Path.Combine(directory, markerName);
            if (!File.Exists(marker)) return false;
            return File.ReadAllText(marker).Trim() == markerValue;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void WriteMarker(string directory, string markerName, string markerValue)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, markerName), markerValue);
    }
}
