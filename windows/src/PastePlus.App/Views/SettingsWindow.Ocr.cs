using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PastePlus.App.Services;
using PastePlus.Core.Diagnostics;
using PastePlus.Core.Settings;
using PastePlus.Core.Storage;

namespace PastePlus.App.Views;

public sealed partial class SettingsWindow
{
    /// <summary>当前这一分区；换引擎/档位或装完模型后就地替换它，不必整页重建。</summary>
    private StackPanel? _ocrGroup;

    /// <summary>
    /// 「文字识别」分区：默认仍是 Windows 自带 OCR，离线 PP-OCRv6 属于可选下载。
    /// </summary>
    /// <remarks>
    /// 模型不随安装包分发：运行时和两档模型都是在这里按需下载到数据目录。
    /// 选了离线但没下载时，识别会静默走系统 OCR，所以这里把「当前实际用哪个」写清楚。
    /// </remarks>
    private FrameworkElement BuildOcrGroup()
    {
        var current = _settings.Current;
        var installer = new OcrPackInstaller(_paths);
        var engineOffline = current.OcrEnginePreference == OcrEngineKind.PpOcrV6;

        var rows = new List<FrameworkElement>
        {
            Row(L("识别引擎", "Engine"),
                L("截图里的「识别文字」用它。离线模型更准，尤其截图小字；未下载时自动用 Windows 自带识别。",
                  "Used by Recognize Text in screenshots. The offline model is more accurate on small text; when it is not installed, the built-in Windows OCR is used."),
                Segmented([L("Windows 自带", "Windows"), L("PP-OCRv6", "PP-OCRv6")],
                    engineOffline ? 1 : 0,
                    index =>
                    {
                        _settings.Update(settings => settings with
                        {
                            OcrEnginePreference = index == 1 ? OcrEngineKind.PpOcrV6 : OcrEngineKind.System,
                        });
                        RefreshOcrGroup();
                    })),
            Row(L("离线档位", "Offline Tier"),
                L("轻量约 7 MB 最快但小字差；标准约 31 MB，中英日都认；高精度约 133 MB，更准也更慢。三档各自下载。",
                  "Tiny is about 7 MB and fastest but weak on small text; Small is about 31 MB and covers Chinese, English, and Japanese; Medium is about 133 MB, more accurate and slower. Each tier downloads on its own."),
                Segmented([L("轻量", "Tiny"), L("标准", "Small"), L("高精度", "Medium")],
                    (int)current.OcrModelVariant,
                    index =>
                    {
                        _settings.Update(settings => settings with
                        {
                            OcrModelVariant = (OcrModelVariant)index,
                        });
                        RefreshOcrGroup();
                    })),
            BuildOcrPackRow(installer, current.OcrModelVariant),
            Row(L("引擎释放", "Engine Release"),
                L("离线识别引擎用完后在内存里再留多久；时间到就释放（标准档约 500 MB），下次识别重新加载。选「不释放」识别最跟手。",
                  "How long the offline engine stays in memory after recognition; when the time is up the memory is released (about 500 MB for Small) and the next recognition reloads it. Choosing Never keeps it resident for the fastest repeat use."),
                OcrReleaseChoice(current.OcrIdleReleaseSeconds)),
        };

        var effective = OcrService.EffectiveEngine;
        rows.Add(Footnote(engineOffline && effective == OcrEngineKind.System
            ? L("离线组件尚未安装，当前仍使用 Windows 自带识别。下载完成后会自动切换。",
                "The offline components are not installed yet, so the built-in Windows OCR is in use. It switches over once the download finishes.")
            : L($"当前实际使用：{(effective == OcrEngineKind.PpOcrV6 ? OcrPackLayout.Label(current.OcrModelVariant) : L("Windows 自带识别", "Windows OCR"))}。",
                $"Currently in use: {(effective == OcrEngineKind.PpOcrV6 ? OcrPackLayout.Label(current.OcrModelVariant) : "Windows OCR")}.")));

        var group = Group(L("文字识别", "Text Recognition"), null, rows.ToArray());
        _ocrGroup = group;
        return group;
    }

    /// <summary>就地把这一分区换成按当前设置重新生成的版本，保留页面滚动位置。</summary>
    private void RefreshOcrGroup()
    {
        if (_ocrGroup?.Parent is not StackPanel host) return;
        var index = host.Children.IndexOf(_ocrGroup);
        if (index < 0) return;
        host.Children.RemoveAt(index);
        host.Children.Insert(index, BuildOcrGroup());
    }

    /// <summary>引擎空闲释放时间；不在预设里的旧值按默认档显示。</summary>
    private Button OcrReleaseChoice(int seconds)
    {
        var options = OcrEngineRelease.Presets;
        var index = Array.IndexOf(options, OcrEngineRelease.Normalize(seconds));
        if (index < 0) index = Array.IndexOf(options, OcrEngineRelease.DefaultSeconds);
        return Choice(
            [L("10 秒", "10 s"), L("30 秒", "30 s"), L("1 分钟", "1 min"), L("5 分钟", "5 min"), L("不释放", "Never")],
            index,
            selected =>
            {
                _settings.Update(settings => settings with { OcrIdleReleaseSeconds = options[selected] });
                // 已经建好的引擎按新策略立刻归位：改成「不释放」后就不该再被计时器收走。
                OcrService.Reset();
            });
    }

    private FrameworkElement BuildOcrPackRow(OcrPackInstaller installer, OcrModelVariant variant)
    {
        var installed = installer.ModelsInstalled(variant);
        var button = new Button { VerticalAlignment = VerticalAlignment.Center };
        PanelControls.SetButtonText(button, installed ? L("删除", "Remove") : L("下载", "Download"));
        button.Click += (_, _) => ToggleOcrPack(installer, variant, button);

        var description = installed
            ? L($"已安装，占用 {FormatMegabytes(DirectorySize(OcrPackLayout.ModelDirectory(installer.DataRoot, variant)))}。",
                $"Installed, using {FormatMegabytes(DirectorySize(OcrPackLayout.ModelDirectory(installer.DataRoot, variant)))}.")
            : L($"{ApproximateSize(variant)}，尚未下载。首次下载会先安装识别运行时（约 16 MB），再装这一档模型。",
                $"{ApproximateSize(variant)}, not downloaded yet. The first download installs the OCR runtime (about 16 MB) and then this tier's models.");

        return Row($"{OcrPackLayout.Label(variant)}", description, button);
    }

    private async void ToggleOcrPack(OcrPackInstaller installer, OcrModelVariant variant, Button button)
    {
        if (installer.ModelsInstalled(variant))
        {
            installer.RemoveModels(variant);
            OcrService.Reset();
            RefreshOcrGroup();
            return;
        }

        button.IsEnabled = false;
        try
        {
            var progress = new Progress<OcrPackInstaller.OcrDownloadProgress>(value =>
                PanelControls.SetButtonText(button, $"{value.Fraction * 100:0}% · {value.BytesPerSecond / 1024d / 1024d:0.0} MB/s"));
            PanelControls.SetButtonText(button, "0%");
            if (!installer.RuntimeInstalled) await installer.InstallRuntimeAsync(progress, CancellationToken.None);
            await installer.InstallModelsAsync(variant, progress, CancellationToken.None);
            OcrService.Reset();
            RefreshOcrGroup();
        }
        catch (Exception error)
        {
            Log.Error("下载离线识别组件失败", error);
            PanelControls.SetButtonText(button, L("重试", "Retry"));
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private static long DirectorySize(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return 0;
            return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Sum(file => new FileInfo(file).Length);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static string ApproximateSize(OcrModelVariant variant) => variant switch
    {
        OcrModelVariant.Medium => L("约 133 MB", "about 133 MB"),
        OcrModelVariant.Tiny => L("约 7 MB", "about 7 MB"),
        _ => L("约 31 MB", "about 31 MB"),
    };

    private static string FormatMegabytes(long bytes) => bytes >= 1024 * 1024
        ? $"{bytes / 1024d / 1024d:0.#} MB"
        : $"{Math.Max(bytes / 1024d, 0):0} KB";
}
