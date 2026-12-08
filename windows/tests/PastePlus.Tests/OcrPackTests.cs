using System.Text;
using System.Text.Json.Nodes;
using PastePlus.Core.Settings;
using PastePlus.Core.Storage;

namespace PastePlus.Tests;

/// <summary>
/// 离线 OCR 是可选的：默认仍是系统识别，离线组件按档位下载。
/// 这里只覆盖不依赖 Windows 的部分——设置读写与「装好没有」的判定。
/// </summary>
public sealed class OcrPackTests
{
    [Fact]
    public void SystemOcrIsTheDefault()
    {
        var settings = new AppSettings();
        Assert.Equal(OcrEngineKind.System, settings.OcrEnginePreference);
        Assert.Equal(OcrModelVariant.Small, settings.OcrModelVariant);
    }

    [Fact]
    public void CodecRoundTripsEngineAndVariant()
    {
        var settings = new AppSettings
        {
            OcrEnginePreference = OcrEngineKind.PpOcrV6,
            OcrModelVariant = OcrModelVariant.Medium,
        };
        var root = SettingsCodec.Parse(SettingsCodec.Encode(settings, new JsonObject()));
        var decoded = SettingsCodec.Decode(root);
        Assert.Equal(OcrEngineKind.PpOcrV6, decoded.OcrEnginePreference);
        Assert.Equal(OcrModelVariant.Medium, decoded.OcrModelVariant);
        Assert.Equal("ppocrv6", root["ocrEngine"]!.GetValue<string>());
        Assert.Equal("medium", root["ocrModelVariant"]!.GetValue<string>());
    }

    [Fact]
    public void SettingsWithoutOcrKeysFallBackToSystemOcr()
    {
        var decoded = SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"historyHotKey": {"keyCode": 86, "modifiers": 3}}""")));
        Assert.Equal(OcrEngineKind.System, decoded.OcrEnginePreference);
        Assert.Equal(OcrModelVariant.Small, decoded.OcrModelVariant);
    }

    [Theory]
    [InlineData("ppocrv6")]
    [InlineData("PP-OCRv6")]
    [InlineData("ppocr6")]
    [InlineData("ppocr")]
    public void OfflineEngineAcceptsTheKnownSpellings(string value)
    {
        var decoded = SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes($$"""{"ocrEngine": "{{value}}"}""")));
        Assert.Equal(OcrEngineKind.PpOcrV6, decoded.OcrEnginePreference);
    }

    [Fact]
    public void UnknownEngineOrVariantFallsBackInsteadOfThrowing()
    {
        var decoded = SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrEngine": "tesseract", "ocrModelVariant": "huge"}""")));
        Assert.Equal(OcrEngineKind.System, decoded.OcrEnginePreference);
        Assert.Equal(OcrModelVariant.Small, decoded.OcrModelVariant);
    }

    [Fact]
    public void LegacyAndUnknownValuesFallBackToSmall()
    {
        // 三档都认；未知取值回落标准档（默认档），不会变成「未安装」。
        Assert.Equal(OcrModelVariant.Tiny, SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrModelVariant": "tiny"}"""))).OcrModelVariant);
        Assert.Equal(OcrModelVariant.Medium, SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrModelVariant": "medium"}"""))).OcrModelVariant);
        Assert.Equal(OcrModelVariant.Small, SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrModelVariant": "huge"}"""))).OcrModelVariant);
    }

    [Fact]
    public void IdleReleaseWindowDefaultsToThirtySeconds()
    {
        Assert.Equal(OcrEngineRelease.DefaultSeconds, new AppSettings().OcrIdleReleaseSeconds);
        Assert.Equal(0, SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrIdleReleaseSeconds": 0}"""))).OcrIdleReleaseSeconds);
        Assert.Equal(300, SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrIdleReleaseSeconds": 300}"""))).OcrIdleReleaseSeconds);
    }

    [Fact]
    public void IdleReleaseWindowRoundTripsAndRejectsOutOfRange()
    {
        var settings = new AppSettings { OcrIdleReleaseSeconds = 60 };
        var root = SettingsCodec.Parse(SettingsCodec.Encode(settings, new JsonObject()));
        Assert.Equal(60, root["ocrIdleReleaseSeconds"]!.GetValue<int>());
        Assert.Equal(60, SettingsCodec.Decode(root).OcrIdleReleaseSeconds);
        // 0 合法（不释放）；负数与超过一小时都视为脏值，回落默认 30 秒。
        Assert.Equal(OcrEngineRelease.DefaultSeconds, SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrIdleReleaseSeconds": -5}"""))).OcrIdleReleaseSeconds);
        Assert.Equal(OcrEngineRelease.DefaultSeconds, SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"ocrIdleReleaseSeconds": 99999}"""))).OcrIdleReleaseSeconds);
    }

    [Fact]
    public void InstalledNeedsEveryFileAndTheMarker()
    {
        var root = TempDirectory();
        try
        {
            var directory = Path.Combine(root, "models");
            Directory.CreateDirectory(directory);
            Directory.CreateDirectory(Path.Combine(directory, "nested"));
            Assert.False(OcrPackLayout.IsInstalled(directory, OcrPackLayout.ModelFiles, OcrPackLayout.ModelMarker, "m"));

            // 文件散落在子目录里也算（上游 zip 的目录结构不固定），但必须同名。
            foreach (var name in OcrPackLayout.ModelFiles) File.WriteAllText(Path.Combine(directory, "nested", name), "x");
            Assert.False(OcrPackLayout.IsInstalled(directory, OcrPackLayout.ModelFiles, OcrPackLayout.ModelMarker, "m"));

            File.WriteAllText(Path.Combine(directory, "det.lwm"), "   ");
            File.WriteAllText(Path.Combine(directory, "cls.lwm"), " ");
            File.WriteAllText(Path.Combine(directory, "rec.lwm"), " ");
            File.WriteAllText(Path.Combine(directory, "ppocr_keys.txt"), " ");
            OcrPackLayout.WriteMarker(directory, OcrPackLayout.ModelMarker, "m");
            Assert.True(OcrPackLayout.IsInstalled(directory, OcrPackLayout.ModelFiles, OcrPackLayout.ModelMarker, "m"));

            // 标记不匹配（装了别的档位 / 旧版本）按未安装处理，否则会 A 档模型配 B 档字典。
            OcrPackLayout.WriteMarker(directory, OcrPackLayout.ModelMarker, "other");
            Assert.False(OcrPackLayout.IsInstalled(directory, OcrPackLayout.ModelFiles, OcrPackLayout.ModelMarker, "m"));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void EmptyFileIsNotInstalled()
    {
        var root = TempDirectory();
        try
        {
            var directory = Path.Combine(root, "runtime");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "lw_ppocr_c.dll"), "");
            OcrPackLayout.WriteMarker(directory, OcrPackLayout.RuntimeMarker, "r");
            Assert.False(OcrPackLayout.IsInstalled(directory, OcrPackLayout.RuntimeFiles, OcrPackLayout.RuntimeMarker, "r"));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void ModelsAndRuntimeLiveInSeparateFoldersPerTier()
    {
        var root = Path.Combine("root");
        Assert.Equal(OcrPackLayout.RuntimeDirectory(root), OcrPackLayout.RuntimeDirectory(root));
        var tiny = OcrPackLayout.ModelDirectory(root, OcrModelVariant.Tiny);
        var small = OcrPackLayout.ModelDirectory(root, OcrModelVariant.Small);
        var medium = OcrPackLayout.ModelDirectory(root, OcrModelVariant.Medium);
        Assert.Equal(3, new[] { tiny, small, medium }.Distinct().Count());
        Assert.Equal(3, new[] { OcrPackLayout.ModelMarkerValue(OcrModelVariant.Tiny), OcrPackLayout.ModelMarkerValue(OcrModelVariant.Small), OcrPackLayout.ModelMarkerValue(OcrModelVariant.Medium) }.Distinct().Count());
        Assert.StartsWith("https://github.com/", OcrPackLayout.RuntimeUrl);
        Assert.Contains("tiny", OcrPackLayout.ModelUrl(OcrModelVariant.Tiny));
        Assert.Contains("small", OcrPackLayout.ModelUrl(OcrModelVariant.Small));
        Assert.Contains("medium", OcrPackLayout.ModelUrl(OcrModelVariant.Medium));
    }

    private static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "pasteplus-ocr-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void TryDelete(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
