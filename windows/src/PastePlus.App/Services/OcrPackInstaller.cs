using System.IO.Compression;
using System.Net;
using System.Net.Http;
using PastePlus.Core.Diagnostics;
using PastePlus.Core.Settings;
using PastePlus.Core.Storage;

namespace PastePlus.App.Services;

/// <summary>
/// 离线识别组件的下载与安装。运行时与档位无关、两档共用；模型按档位各装一份。
/// </summary>
/// <remarks>
/// 安装顺序固定为「先解压到临时目录 → 逐个补齐所需文件 → 最后写标记文件」：
/// 中途失败不会留下一个看起来已装好、实际缺文件的目录。
/// GitHub 直连在国内经常断，所以先试几个代理前缀，都失败才回落原始地址。
/// </remarks>
public sealed class OcrPackInstaller
{
    private static readonly HttpClient Client = CreateClient();

    /// <summary>
    /// 显式接管代理：Windows 上 HttpClient 默认不读「系统代理」（IE 设置里的 127.0.0.1:7897），
    /// 实测直连 46 KB/s、走代理 168 KB/s，差三四倍。这里先看环境变量（Clash 一类的常见做法），
    /// 没有再用系统代理；两者都没有才直连。
    /// </summary>
    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler();
        try
        {
            var proxy = ResolveProxy();
            if (proxy is not null)
            {
                handler.Proxy = proxy;
                handler.UseProxy = true;
                Log.Info($"离线识别下载使用代理：{proxy.GetProxy(new Uri("https://github.com"))}");
            }
        }
        catch (Exception error)
        {
            // 代理探测失败不该让下载功能整个不可用，退回直连。
            Log.Info($"代理探测失败，改为直连：{error.Message}");
        }
        return new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(10) };
    }

    private static IWebProxy? ResolveProxy()
    {
        foreach (var name in new[] { "HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy", "ALL_PROXY", "all_proxy" })
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value)) return new WebProxy(value);
        }
        var system = WebRequest.GetSystemWebProxy();
        // 系统没开代理时这里返回的是「直连代理」，用 IsBypassed 区分开。
        return system is not null && !system.IsBypassed(new Uri("https://github.com")) ? system : null;
    }

    private static readonly string[] Mirrors =
    [
        "https://gh-proxy.com/",
        "https://ghfast.top/",
        "https://ghproxy.net/",
    ];

    private readonly AppPaths _paths;

    /// <summary>下载进度：完成比例与实测速度（设置页直接显示，用户据此判断是不是卡住了）。</summary>
    public readonly record struct OcrDownloadProgress(double Fraction, double BytesPerSecond);

    public OcrPackInstaller(AppPaths paths) => _paths = paths;

    public string DataRoot => _paths.Root;

    public bool RuntimeInstalled => OcrPackLayout.IsInstalled(
        OcrPackLayout.RuntimeDirectory(_paths.Root), OcrPackLayout.RuntimeFiles,
        OcrPackLayout.RuntimeMarker, OcrPackLayout.RuntimeMarkerValue);

    public bool ModelsInstalled(OcrModelVariant variant) => OcrPackLayout.IsInstalled(
        OcrPackLayout.ModelDirectory(_paths.Root, variant), OcrPackLayout.ModelFiles,
        OcrPackLayout.ModelMarker, OcrPackLayout.ModelMarkerValue(variant));

    public async Task InstallRuntimeAsync(IProgress<OcrDownloadProgress>? progress, CancellationToken token)
    {
        var target = OcrPackLayout.RuntimeDirectory(_paths.Root);
        // 运行时包里还有 VC 运行库，必须和主 DLL 同目录；api-ms-win-* 等系统组件按白名单排除。
        await InstallAsync(OcrPackLayout.RuntimeUrl, target, OcrPackLayout.RuntimeFiles, OcrPackLayout.RuntimeDependencies,
            OcrPackLayout.RuntimeMarker, OcrPackLayout.RuntimeMarkerValue, progress, token).ConfigureAwait(false);
    }

    public async Task InstallModelsAsync(OcrModelVariant variant, IProgress<OcrDownloadProgress>? progress, CancellationToken token)
    {
        var target = OcrPackLayout.ModelDirectory(_paths.Root, variant);
        await InstallAsync(OcrPackLayout.ModelUrl(variant), target, OcrPackLayout.ModelFiles, null,
            OcrPackLayout.ModelMarker, OcrPackLayout.ModelMarkerValue(variant), progress, token).ConfigureAwait(false);
    }

    public void RemoveModels(OcrModelVariant variant) =>
        DeleteDirectory(OcrPackLayout.ModelDirectory(_paths.Root, variant));

    public void RemoveRuntime() => DeleteDirectory(OcrPackLayout.RuntimeDirectory(_paths.Root));

    private static void DeleteDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // 引擎还占着文件时删不干净；下次启动会重新判定为未安装。
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static async Task InstallAsync(string url, string targetDirectory, IReadOnlyList<string> requiredFiles,
        IReadOnlyList<string>? optionalFiles, string markerName, string markerValue, IProgress<OcrDownloadProgress>? progress, CancellationToken token)
    {
        var workspace = Path.Combine(Path.GetTempPath(), "pasteplus-ocr", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workspace);
        try
        {
            var zip = Path.Combine(workspace, "pack.zip");
            await DownloadAsync(url, zip, progress, token).ConfigureAwait(false);
            var extract = Path.Combine(workspace, "extract");
            ZipFile.ExtractToDirectory(zip, extract, overwriteFiles: true);

            Directory.CreateDirectory(targetDirectory);
            foreach (var name in requiredFiles)
            {
                var source = FindFile(extract, name)
                    ?? throw new InvalidDataException($"下载的包里缺少 {name}，可能下载不完整或版本不对。");
                File.Copy(source, Path.Combine(targetDirectory, name), overwrite: true);
            }
            if (optionalFiles is not null)
            {
                // 同目录的依赖库（VC 运行库）一起带上，否则主 DLL 加载会失败；找不到就跳过，系统里多半也有。
                foreach (var name in optionalFiles)
                {
                    if (FindFile(extract, name) is not { } dependency) continue;
                    var destination = Path.Combine(targetDirectory, name);
                    if (!File.Exists(destination)) File.Copy(dependency, destination);
                }
            }
            OcrPackLayout.WriteMarker(targetDirectory, markerName, markerValue);
        }
        finally
        {
            DeleteDirectory(workspace);
        }
    }

    private static string? FindFile(string root, string name)
    {
        foreach (var path in Directory.EnumerateFiles(root, name, SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase)) return path;
        }
        return null;
    }

    private static async Task DownloadAsync(string url, string destination, IProgress<OcrDownloadProgress>? progress, CancellationToken token)
    {
        // 镜像之间速度能差四五倍（实测 gh-proxy 0.2 MB/s、ghproxy.net 0.05 MB/s、直连 0.04 MB/s），
        // 固定顺序"能通就用到死"会一直卡在最慢的那个，所以先各测一小段再按实测速度排序。
        var ranked = await RankAsync(url, token).ConfigureAwait(false);
        if (ranked.Count == 0) throw new InvalidOperationException("所有下载地址都不可用。");
        Exception? last = null;
        foreach (var candidate in ranked)
        {
            try
            {
                await DownloadOnceAsync(candidate, destination, progress, token).ConfigureAwait(false);
                if (LooksLikeZip(destination)) return;
                last = new InvalidDataException("下载到的不是 zip 包，可能被代理拦截或网络中断。");
            }
            catch (Exception error) when (error is HttpRequestException or IOException or TaskCanceledException && !token.IsCancellationRequested)
            {
                last = error;
            }
        }
        throw new InvalidOperationException($"下载失败：{last?.Message ?? "所有下载地址都不可用"}", last);
    }

    /// <summary>各下载一小段（最多两秒），按实测速度从快到慢排队。</summary>
    private static async Task<List<string>> RankAsync(string url, CancellationToken token)
    {
        var measured = new List<(string Url, double Speed)>();
        foreach (var candidate in Candidates(url))
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(2));
                using var response = await Client.GetAsync(candidate, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) continue;
                await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                var buffer = new byte[64 * 1024];
                long received = 0;
                var started = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    while (received < 512 * 1024 && started.Elapsed < TimeSpan.FromSeconds(2))
                    {
                        var read = await stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
                        if (read <= 0) break;
                        received += read;
                    }
                }
                catch (OperationCanceledException)
                {
                    // 测速阶段被截断是正常的，已读字节就是结果。
                }
                started.Stop();
                if (received > 0) measured.Add((candidate, received / Math.Max(started.Elapsed.TotalSeconds, 0.001)));
            }
            catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException && !token.IsCancellationRequested)
            {
            }
        }
        return measured.OrderByDescending(item => item.Speed).Select(item => item.Url).ToList();
    }

    private static IEnumerable<string> Candidates(string url)
    {
        foreach (var mirror in Mirrors) yield return mirror + url;
        yield return url;
    }

    private static async Task DownloadOnceAsync(string url, string destination, IProgress<OcrDownloadProgress>? progress, CancellationToken token)
    {
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? 0;
        await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        await using var target = File.Create(destination);
        var buffer = new byte[81920];
        long received = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var sinceReport = 0L;
        while (true)
        {
            var read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
            if (read <= 0) break;
            await target.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
            received += read;
            sinceReport += read;
            // 每 256 KB 报一次，够平滑也不至于每秒刷几百次界面。
            if (sinceReport >= 256 * 1024 || received == total)
            {
                sinceReport = 0;
                var seconds = Math.Max(clock.Elapsed.TotalSeconds, 0.001);
                progress?.Report(new OcrDownloadProgress(total > 0 ? (double)received / total : 0, received / seconds));
            }
        }
        progress?.Report(new OcrDownloadProgress(1, received / Math.Max(clock.Elapsed.TotalSeconds, 0.001)));
    }

    /// <summary>错误页、代理返回的 HTML 都很小；zip 头部两个位置都查一遍，避免把半截文件当成品。</summary>
    private static bool LooksLikeZip(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length < 1024 * 1024) return false;
        using var stream = File.OpenRead(path);
        Span<byte> head = stackalloc byte[4];
        if (stream.Read(head) != 4) return false;
        if (head[0] != (byte)'P' || head[1] != (byte)'K') return false;
        var tailLength = (int)Math.Min(info.Length, 66_000);
        stream.Seek(-tailLength, SeekOrigin.End);
        var tail = new byte[tailLength];
        var read = stream.Read(tail, 0, tailLength);
        for (var index = 0; index + 3 < read; index++)
        {
            if (tail[index] == 'P' && tail[index + 1] == 'K' && tail[index + 2] == 5 && tail[index + 3] == 6) return true;
        }
        return false;
    }
}
