using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PastePlus.App.Services;
using PastePlus.Core.Diagnostics;
using PastePlus.Core.Presentation;
using PastePlus.Core.Records;
using PastePlus.Core.Services;
using PastePlus.Core.Settings;
using PastePlus.Core.Storage;
using PastePlus.Native.Capture;
using PastePlus.Native.Clipboard;

namespace PastePlus.App.Views;

/// <summary>
/// 多显示器截图协调器：管理同一场截图会话中的多个复用 <see cref="CaptureHost"/> / <see cref="ScreenshotWindow"/>，
/// 支持跨屏拖拽选区、按显示器独立 DPI 映射遮罩与边框、单屏零合成快路径以及跨屏切片后台合成。
/// </summary>
internal sealed class MultiMonitorCaptureSession
{
    private readonly DispatcherQueue _dispatcher;
    private readonly IReadOnlyList<MonitorSurface> _monitors;
    private readonly IReadOnlyList<ScreenFrame> _frames;
    private readonly List<ScreenshotWindow> _windows = [];
    private readonly Palette _palette;
    private readonly SettingsService _settings;
    private readonly Func<byte[], Task> _copy;
    private readonly Func<string, Task> _copyText;
    private readonly Func<PinCreationData, Task> _pin;
    private readonly Action _finish;
    private readonly Action<string> _notice;
    private readonly Action<Window> _trackMediaWindow;

    private bool _dragging;
    private int _ownerIndex;
    private (int X, int Y) _dragStartScreen;
    private CaptureRegion _currentVirtualSelection;

    public MultiMonitorCaptureSession(
        DispatcherQueue dispatcher,
        IReadOnlyList<MonitorSurface> monitors,
        IReadOnlyList<ScreenFrame> frames,
        Palette palette,
        SettingsService settings,
        Func<byte[], Task> copy,
        Func<string, Task> copyText,
        Func<PinCreationData, Task> pin,
        Action finish,
        Action<string> notice,
        Action<Window> trackMediaWindow)
    {
        _dispatcher = dispatcher;
        _monitors = monitors;
        _frames = frames;
        _palette = palette;
        _settings = settings;
        _copy = copy;
        _copyText = copyText;
        _pin = pin;
        _finish = finish;
        _notice = notice;
        _trackMediaWindow = trackMediaWindow;
    }

    public bool HasMultipleMonitors => _monitors.Count > 1;

    public void RegisterWindow(ScreenshotWindow window) => _windows.Add(window);

    public MonitorSurface MonitorAt(int index) => _monitors[index];

    public void NotifyHoverEntered(int monitorIndex)
    {
        if (_dragging || _windows.Count <= 1) return;
        for (var i = 0; i < _windows.Count; i++)
        {
            if (i != monitorIndex) _windows[i].ClearHoverFromSession();
        }
    }

    public void BeginDrag(int monitorIndex, int screenX, int screenY)
    {
        _dragging = true;
        _ownerIndex = monitorIndex;
        _dragStartScreen = (screenX, screenY);
        _currentVirtualSelection = default;
        for (var i = 0; i < _windows.Count; i++)
        {
            if (i != monitorIndex) _windows[i].ClearHoverFromSession();
        }
    }

    public void UpdateDrag(int screenX, int screenY)
    {
        if (!_dragging) return;
        var selection = MultiMonitorRegion.FromDrag(_dragStartScreen.X, _dragStartScreen.Y, screenX, screenY, _monitors);
        _currentVirtualSelection = selection;
        var sizeOwner = MultiMonitorRegion.FindSizeOwnerMonitorIndex(_monitors, selection, _ownerIndex);
        for (var i = 0; i < _windows.Count; i++)
        {
            _windows[i].ApplySharedSelection(selection, isSizeOwner: i == sizeOwner);
        }
    }

    public void CancelDrag()
    {
        if (!_dragging) return;
        _dragging = false;
        _currentVirtualSelection = default;
        foreach (var window in _windows)
        {
            window.ApplySharedSelection(null, isSizeOwner: false);
        }
    }

    /// <summary>
    /// 结束拖拽选区：若选区仅命中单块显示器，清除其余屏幕临时遮罩并返回 false，交由单屏快路径零分配处理；
    /// 若跨越两块及以上显示器，则立即释放复用宿主并在后台合成切片，随后继续直接输出或进入标注器。
    /// </summary>
    public bool TryCompleteCrossMonitorDrag(
        int screenX,
        int screenY,
        bool altHeld,
        ScreenshotPostSelectionAction effectiveAction,
        bool applyStyle,
        string? saveDirectoryPath,
        bool ocrOnSelection,
        double outputRadius,
        int outputPadding,
        bool outputShadow)
    {
        if (!_dragging) return false;
        _dragging = false;
        var selection = MultiMonitorRegion.FromDrag(_dragStartScreen.X, _dragStartScreen.Y, screenX, screenY, _monitors);
        _currentVirtualSelection = default;

        var plan = MultiMonitorRegion.Plan(_monitors, selection, _ownerIndex);
        if (!plan.IsValid || plan.IsSingleMonitor)
        {
            for (var i = 0; i < _windows.Count; i++)
            {
                if (!plan.IsValid || i != plan.PrimaryMonitorIndex)
                    _windows[i].ApplySharedSelection(null, isSizeOwner: false);
            }
            return false;
        }

        // 在 Dismiss() 清空各窗口帧数组前保留帧切片引用，随后立即释放所有复用的 CaptureHost。
        var capturedFrames = _frames.ToArray();
        var primaryScale = _monitors[plan.PrimaryMonitorIndex].EffectiveScale;
        var settingsSnapshot = _settings.Current;
        var defaultExportDir = ExportPaths.ResolveExportDirectory(settingsSnapshot);
        _finish();

        _ = CompleteCrossMonitorAsync(
            plan,
            capturedFrames,
            primaryScale,
            altHeld,
            effectiveAction,
            applyStyle,
            saveDirectoryPath,
            ocrOnSelection,
            outputRadius,
            outputPadding,
            outputShadow,
            settingsSnapshot,
            defaultExportDir);

        return true;
    }

    private async Task CompleteCrossMonitorAsync(
        MultiMonitorSelectionPlan plan,
        ScreenFrame[] capturedFrames,
        double primaryScale,
        bool altHeld,
        ScreenshotPostSelectionAction effectiveAction,
        bool applyStyle,
        string? saveDirectoryPath,
        bool ocrOnSelection,
        double outputRadius,
        int outputPadding,
        bool outputShadow,
        AppSettings settingsSnapshot,
        string defaultExportDir)
    {
        try
        {
            var unifiedFrame = await Task.Run(() =>
            {
                var pixels = MultiMonitorRegion.Composite(
                    plan,
                    index => capturedFrames[index].Pixels,
                    index => capturedFrames[index].Width,
                    index => capturedFrames[index].Height);
                return new ScreenFrame(
                    plan.VirtualSelection.X,
                    plan.VirtualSelection.Y,
                    plan.CompositeWidth,
                    plan.CompositeHeight,
                    pixels);
            }).ConfigureAwait(false);

            // 释放整屏原始像素引用，避免长期驻留大对象堆。
            Array.Clear(capturedFrames);

            if (!altHeld && effectiveAction != ScreenshotPostSelectionAction.Annotate)
            {
                await ExecuteDirectCompositeActionAsync(
                    unifiedFrame,
                    primaryScale,
                    effectiveAction,
                    applyStyle,
                    saveDirectoryPath,
                    outputRadius,
                    outputPadding,
                    outputShadow,
                    settingsSnapshot,
                    defaultExportDir).ConfigureAwait(false);
                return;
            }

            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!_dispatcher.TryEnqueue(async () =>
            {
                ScreenshotWindow? editor = null;
                try
                {
                    editor = new ScreenshotWindow(
                        new CaptureHost(reusable: false),
                        unifiedFrame,
                        _palette,
                        [],
                        _settings,
                        _copy,
                        _copyText,
                        _pin,
                        () => editor?.Dismiss(),
                        _notice,
                        imageMode: true,
                        customTitle: L("PastePlus 跨屏截图标注", "PastePlus Multi-Monitor Screenshot"))
                    {
                        OcrOnSelection = ocrOnSelection,
                    };
                    _trackMediaWindow(editor.Host);
                    await editor.PrepareAsync();
                    editor.Present(focus: true);
                    opened.TrySetResult();
                }
                catch (Exception error)
                {
                    editor?.Dismiss();
                    opened.TrySetException(error);
                }
            }))
            {
                opened.TrySetCanceled();
            }
            await opened.Task.ConfigureAwait(false);
        }
        catch (Exception error)
        {
            Log.Error("跨屏截图合成失败", error);
            _notice(error is InvalidOperationException
                ? error.Message
                : L("无法完成跨屏截图，请重试。", "Unable to complete cross-monitor screenshot. Please try again."));
        }
    }

    private async Task ExecuteDirectCompositeActionAsync(
        ScreenFrame unifiedFrame,
        double scale,
        ScreenshotPostSelectionAction action,
        bool applyStyle,
        string? saveDirectoryPath,
        double outputRadius,
        int outputPadding,
        bool outputShadow,
        AppSettings settingsSnapshot,
        string defaultExportDir)
    {
        var basePng = await unifiedFrame.PngAsync(new CaptureRegion(0, 0, unifiedFrame.Width, unifiedFrame.Height)).ConfigureAwait(false);
        if (action == ScreenshotPostSelectionAction.Ocr)
        {
            var recognized = (await OcrService.RecognizeAsync(basePng).ConfigureAwait(false)).Trim();
            if (recognized.Length == 0)
            {
                _notice(L("未识别到文字。", "No text recognized."));
                return;
            }
            await _copyText(recognized).ConfigureAwait(false);
            _notice(L("已识别并复制文字。", "Text recognized and copied."));
            return;
        }

        var displayPng = basePng;
        var effectiveRadius = applyStyle ? outputRadius : 0;
        if (applyStyle)
        {
            var forPin = action == ScreenshotPostSelectionAction.Pin;
            var padding = forPin ? 0 : outputPadding;
            var shadow = !forPin && outputShadow;
            var background = forPin ? 0u : settingsSnapshot.ScreenshotBackground;
            if ((forPin && outputRadius > 0) || (!forPin && (outputRadius > 0 || padding > 0 || shadow || (background >> 24) > 0)))
            {
                var decoded = await PixelImages.DecodeAsync(basePng).ConfigureAwait(false);
                var styled = new ScreenshotOutput(outputRadius, padding, shadow, background).Apply(decoded.Pixels, decoded.Width, decoded.Height, scale);
                displayPng = await PixelImages.EncodeAsync(styled.Pixels, styled.Width, styled.Height).ConfigureAwait(false);
            }
        }

        if (action == ScreenshotPostSelectionAction.Pin)
        {
            var style = new PinStyleMetadata(effectiveRadius, outputPadding, outputShadow, settingsSnapshot.ScreenshotBackground, scale);
            await _pin(new PinCreationData(basePng, displayPng, Array.Empty<CaptureAnnotation>(), style)).ConfigureAwait(false);
            return;
        }

        if (action == ScreenshotPostSelectionAction.Save)
        {
            var format = settingsSnapshot.ImageExportFormat;
            var targetDir = string.IsNullOrWhiteSpace(saveDirectoryPath)
                ? defaultExportDir
                : ExportDirectory.Resolve(saveDirectoryPath, defaultExportDir);
            var encoded = await ImageCodec.EncodeImageAsync(displayPng, format).ConfigureAwait(false);
            ClipboardRecordExport.SaveImage(encoded, targetDir, format);
            _notice(ExportPaths.SavedNotice(targetDir) + L("。", "."));
            return;
        }

        await _copy(displayPng).ConfigureAwait(false);
        _notice(L("截图已复制到剪贴板。", "Screenshot copied to clipboard."));
    }
}
