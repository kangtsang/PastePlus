using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using PastePlus.Core.Diagnostics;
using PastePlus.Core.Records;
using PastePlus.Core.Settings;
using PastePlus.Native.Capture;
using PastePlus.Native.Clipboard;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace PastePlus.App.Views;

/// <summary>预览与导出共用 WinUI 视觉树；按指定像素渲染，保留中文排版与透明度。</summary>
internal static class ImageRendering
{
    public static async Task<byte[]> PngAsync(FrameworkElement element, int width, int height)
    {
        var pixels = await PixelsAsync(element, width, height);
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)width, (uint)height, 96, 96, pixels);
        await encoder.FlushAsync();
        using var encoded = new DataReader(stream.GetInputStreamAt(0));
        await encoded.LoadAsync((uint)stream.Size);
        var png = new byte[stream.Size];
        encoded.ReadBytes(png);
        return png;
    }

    /// <summary>
    /// 把标注图层叠到截图底图上，输出 width × height 的 PNG。
    /// </summary>
    /// <remarks>
    /// 不能直接渲染「底图 + 标注」那个场景元素（<c>_scene</c>）：它里面放的是整屏冻结画面（按选区偏移摆放，
    /// 视觉范围远大于元素本身），RenderTargetBitmap 在 175% 缩放下会把**内容范围**按请求尺寸缩放，
    /// 结果是整屏被缩进选区（用户反馈的「图片占用区域自动变小」）。
    /// 底图本来就已经按选区从冻结画面裁好（<see cref="ScreenFrame.PngAsync"/>），所以这里只渲染「标注那一个
    /// 与选区同尺寸的 Canvas」，再按预乘 alpha 叠到底图上，既不会缩放底图，也省掉一次整屏渲染。
    /// 标注图层同样有内容范围问题：只画了中间一小块时，RenderTargetBitmap 会把那一小块放大铺满输出
    /// （用户反馈的「画笔笔画被放大」）。渲染前临时塞一块透明全尺寸矩形把内容范围撑到画布大小，渲染后立刻移除。
    /// </remarks>
    public static async Task<byte[]> CompositeAsync(byte[] basePng, Canvas annotationLayer, int width, int height)
    {
        var baseImage = await PixelImages.DecodeAsync(basePng);
        var targetWidth = Math.Min(width, baseImage.Width);
        var targetHeight = Math.Min(height, baseImage.Height);
        if (targetWidth <= 0 || targetHeight <= 0) return basePng;
        var padding = new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Width = annotationLayer.Width,
            Height = annotationLayer.Height,
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        annotationLayer.Children.Insert(0, padding);
        byte[] overlay;
        try
        {
            annotationLayer.UpdateLayout();
            overlay = await PixelsAsync(annotationLayer, targetWidth, targetHeight);
        }
        finally
        {
            annotationLayer.Children.Remove(padding);
        }
        var output = baseImage.Pixels;
        for (var offset = 0; offset < output.Length; offset += 4)
        {
            var alpha = overlay[offset + 3];
            if (alpha == 0) continue;
            if (alpha == 255)
            {
                output[offset] = overlay[offset];
                output[offset + 1] = overlay[offset + 1];
                output[offset + 2] = overlay[offset + 2];
                continue;
            }
            // 叠加层是预乘 alpha，底图是直通 alpha：按「预乘叠加 + 底图 × (1 - α)」合成即可。
            var inverse = 255 - alpha;
            output[offset] = (byte)Math.Min(255, overlay[offset] + output[offset] * inverse / 255);
            output[offset + 1] = (byte)Math.Min(255, overlay[offset + 1] + output[offset + 1] * inverse / 255);
            output[offset + 2] = (byte)Math.Min(255, overlay[offset + 2] + output[offset + 2] * inverse / 255);
        }
        return await PixelImages.EncodeAsync(output, targetWidth, targetHeight);
    }

    /// <summary>
    /// 把元素渲染成 width × height 的 BGRA 像素（左上角原点，已预乘 alpha）。
    /// </summary>
    /// <remarks>
    /// RenderTargetBitmap 有两处尺寸陷阱，实测（175% 缩放，WinAppSDK 2.6.4）：
    /// ① <c>RenderAsync(element)</c> 不给尺寸时，渲染的是**整个窗口的合成画面**（嵌套的 Canvas 也是 3840×2160），
    ///    不是元素自己的大小 —— 所以不能靠「自然渲染」拿到选区；
    /// ② <c>RenderAsync(element, w, h)</c> 的 w/h 按 **DIP** 解释、内部再乘当前 DPI，另有 4096 的单张上限
    ///    （请求 3840×2160 会得到 4096×2305）。旧代码直接把选区物理像素传进去，于是带标注的导出要么
    ///    尺寸翻倍、要么被截断，再被当成「超出可渲染尺寸」抛错。
    /// 因此统一把目标像素换算成 DIP 再渲染（1708×854 像素 → 976×488 DIP → 正好 1708×854），
    /// 剩余 ±1 取整或 4096 上限带来的误差最后按目标尺寸重采样。
    /// </remarks>
    internal static async Task<byte[]> PixelsAsync(FrameworkElement element, int width, int height)
    {
        element.UpdateLayout();
        var scale = element.XamlRoot?.RasterizationScale ?? 1;
        if (scale <= 0) scale = 1;
        var dipWidth = Math.Max(1, (int)Math.Round(width / scale));
        var dipHeight = Math.Max(1, (int)Math.Round(height / scale));
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(element, dipWidth, dipHeight);
        if (bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0)
            throw new InvalidOperationException(L("截图渲染失败：渲染结果为空", "Failed to render the screenshot: the result was empty."));
        var buffer = await bitmap.GetPixelsAsync();
        using var reader = DataReader.FromBuffer(buffer);
        var pixels = new byte[buffer.Length];
        reader.ReadBytes(pixels);
        var renderedWidth = bitmap.PixelWidth;
        var renderedHeight = bitmap.PixelHeight;
        Log.Info($"渲染截图：{element.GetType().Name} 布局 {element.Width:F1}x{element.Height:F1} 缩放 {scale:F2} 目标 {width}x{height} 结果 {renderedWidth}x{renderedHeight}");
        if (renderedWidth == width && renderedHeight == height) return pixels;
        // 取整误差（±1）与 4096 上限都会落到这里；按目标尺寸重采样，至少不会让整个操作失败。
        Log.Warn($"截图渲染尺寸 {renderedWidth}x{renderedHeight} 与目标 {width}x{height} 不一致，按目标尺寸重采样");
        return Rescale(pixels, renderedWidth, renderedHeight, width, height);
    }

    /// <summary>双线性重采样 BGRA（预乘 alpha，直接按通道插值即可）。</summary>
    private static byte[] Rescale(byte[] source, int sourceWidth, int sourceHeight, int width, int height)
    {
        var target = new byte[checked(width * height * 4)];
        var xRatio = (double)sourceWidth / width;
        var yRatio = (double)sourceHeight / height;
        for (var y = 0; y < height; y++)
        {
            var sourceY = Math.Clamp((y + 0.5) * yRatio - 0.5, 0, sourceHeight - 1);
            var y0 = (int)Math.Floor(sourceY);
            var y1 = Math.Min(y0 + 1, sourceHeight - 1);
            var fy = sourceY - y0;
            for (var x = 0; x < width; x++)
            {
                var sourceX = Math.Clamp((x + 0.5) * xRatio - 0.5, 0, sourceWidth - 1);
                var x0 = (int)Math.Floor(sourceX);
                var x1 = Math.Min(x0 + 1, sourceWidth - 1);
                var fx = sourceX - x0;
                var topLeft = (y0 * sourceWidth + x0) * 4;
                var topRight = (y0 * sourceWidth + x1) * 4;
                var bottomLeft = (y1 * sourceWidth + x0) * 4;
                var bottomRight = (y1 * sourceWidth + x1) * 4;
                var targetOffset = (y * width + x) * 4;
                for (var channel = 0; channel < 4; channel++)
                {
                    var top = source[topLeft + channel] * (1 - fx) + source[topRight + channel] * fx;
                    var bottom = source[bottomLeft + channel] * (1 - fx) + source[bottomRight + channel] * fx;
                    target[targetOffset + channel] = (byte)Math.Clamp(Math.Round(top * (1 - fy) + bottom * fy), 0, 255);
                }
            }
        }
        return target;
    }

    /// <summary>
    /// 直接把 BGRA 像素交给界面显示，不经过 PNG 编码再解码（4K 整屏来回一趟要几百毫秒）。
    /// 截图的冻结画面没有透明度，按不透明处理。
    /// </summary>
    public static async Task<SoftwareBitmapSource> FromPixelsAsync(byte[] pixels, int width, int height, bool premultipliedAlpha = false)
    {
        using var writer = new DataWriter();
        writer.WriteBytes(pixels);
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), BitmapPixelFormat.Bgra8, width, height,
            premultipliedAlpha ? BitmapAlphaMode.Premultiplied : BitmapAlphaMode.Ignore);
        var source = new SoftwareBitmapSource();
        await source.SetBitmapAsync(bitmap);
        return source;
    }

    /// <summary>元素当前的光栅化缩放（没有 XamlRoot 时按 1 处理）。</summary>
    internal static double RasterizationScale(FrameworkElement element) =>
        element.XamlRoot?.RasterizationScale is { } scale && scale > 0 ? scale : 1;

    public static async Task<BitmapImage> LoadAsync(byte[] png)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(png);
            await writer.StoreAsync();
            writer.DetachStream();
        }
        stream.Seek(0);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    public static async Task<bool> SaveAsAsync(byte[] png, nint owner, string? initialDirectory = null, ImageExportFormat format = ImageExportFormat.Png)
    {
        var extension = ImageExport.FileExtension(format);
        var path = Native.Windowing.SaveFileDialog.Choose(owner, extension, L("保存图片", "Save Image"), initialDirectory);
        if (path is null) return false;
        var data = await ImageCodec.EncodeImageAsync(png, format);
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory)) directory = Path.GetTempPath();
        var temporary = Path.Combine(directory, ".PastePlus-" + Guid.NewGuid().ToString("N"));
        try { await File.WriteAllBytesAsync(temporary, data); File.Move(temporary, path, overwrite: true); }
        finally { try { File.Delete(temporary); } catch { } }
        return true;
    }
}
