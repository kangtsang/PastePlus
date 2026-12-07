using PastePlus.Core.Diagnostics;
using PastePlus.Core.Services;
using PastePlus.Core.Settings;
using PastePlus.Core.Storage;
using PastePlus.Native.Capture;
using PastePlus.Native.Ocr;

namespace PastePlus.App.Services;

/// <summary>
/// 文字识别的唯一入口：按「偏好 + 是否已下载」挑引擎。
/// </summary>
/// <remarks>
/// 系统 OCR 始终在候选里；离线引擎只有当运行时与当前档位模型都装好时才进候选。
/// 这样「偏好离线但没下载」会直接走系统识别，而不是先失败一次再回落，用户看不到多余的错误。
/// 只有引擎自己起不来（文件损坏、初始化失败、推理报错）才回落系统 OCR；
/// 跑通但没认出字属于正常结论，不回落——否则同一张图的结果会时好时坏。
/// </remarks>
public static class OcrService
{
    private static readonly Lock Gate = new();
    private static SettingsService? _settings;
    private static AppPaths? _paths;
    private static PpOcrEngine? _engine;
    private static string? _engineKey;

    public static void Initialize(SettingsService settings, AppPaths paths)
    {
        lock (Gate)
        {
            _settings = settings;
            _paths = paths;
            DisposeEngine();
        }
    }

    /// <summary>设置变了（换档位、卸载模型）后丢掉已建引擎，下次识别重新加载。</summary>
    public static void Reset()
    {
        lock (Gate) DisposeEngine();
    }

    public static void Shutdown()
    {
        lock (Gate)
        {
            DisposeEngine();
            _settings = null;
            _paths = null;
        }
    }

    /// <summary>离线引擎是否可用（运行时 + 指定档位模型都在）。</summary>
    public static bool IsOfflineReady(OcrModelVariant variant)
    {
        if (_paths is not { } paths) return false;
        var root = paths.Root;
        return OcrPackLayout.IsInstalled(
                   OcrPackLayout.RuntimeDirectory(root), OcrPackLayout.RuntimeFiles,
                   OcrPackLayout.RuntimeMarker, OcrPackLayout.RuntimeMarkerValue)
               && OcrPackLayout.IsInstalled(
                   OcrPackLayout.ModelDirectory(root, variant), OcrPackLayout.ModelFiles,
                   OcrPackLayout.ModelMarker, OcrPackLayout.ModelMarkerValue(variant));
    }

    /// <summary>当前实际会用的引擎（设置里选离线但没装好时是系统 OCR）。</summary>
    public static OcrEngineKind EffectiveEngine
    {
        get
        {
            var settings = _settings?.Current;
            if (settings is null) return OcrEngineKind.System;
            return settings.OcrEnginePreference == OcrEngineKind.PpOcrV6 && IsOfflineReady(settings.OcrModelVariant)
                ? OcrEngineKind.PpOcrV6
                : OcrEngineKind.System;
        }
    }

    public static async Task<string> RecognizeAsync(byte[] png)
    {
        var settings = _settings?.Current;
        if (settings is { OcrEnginePreference: OcrEngineKind.PpOcrV6 })
        {
            var variant = settings.OcrModelVariant;
            if (IsOfflineReady(variant))
            {
                try
                {
                    Log.Info($"离线识别：{OcrPackLayout.Label(variant)}");
                    return await Task.Run(() => RecognizeOffline(png, variant)).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    Log.Info($"离线识别不可用，改用系统 OCR：{error.Message}");
                }
            }
            else
            {
                Log.Info("离线识别组件未安装，改用系统 OCR");
            }
        }
        return await PixelImages.RecognizeAsync(png).ConfigureAwait(false);
    }

    private static string RecognizeOffline(byte[] png, OcrModelVariant variant)
    {
        var engine = EnsureEngine(variant);
        var decoded = PixelImages.DecodeAsync(png).GetAwaiter().GetResult();
        if (decoded.Width <= 0 || decoded.Height <= 0) return "";
        return engine.Recognize(decoded.Pixels, decoded.Width, decoded.Height, decoded.Width * 4);
    }

    private static PpOcrEngine EnsureEngine(OcrModelVariant variant)
    {
        var paths = _paths ?? throw new InvalidOperationException("文字识别服务尚未初始化。");
        var key = $"{OcrPackLayout.FolderName(variant)}@{OcrPackLayout.ReleaseVersion}";
        lock (Gate)
        {
            if (_engine is not null && _engineKey == key) return _engine;
            DisposeEngine();
            _engine = PpOcrEngine.TryCreate(
                OcrPackLayout.RuntimeDirectory(paths.Root),
                OcrPackLayout.ModelDirectory(paths.Root, variant),
                out var error) ?? throw new InvalidOperationException(error ?? "离线识别引擎初始化失败。");
            _engineKey = key;
            return _engine;
        }
    }

    private static void DisposeEngine()
    {
        _engine?.Dispose();
        _engine = null;
        _engineKey = null;
    }
}
