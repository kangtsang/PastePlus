namespace PastePlus.Core.Presentation;

/// <summary>单块预乘 BGRA8 阴影贴片，直接写入 WinUI WriteableBitmap。</summary>
public readonly record struct PinShadowTile(byte[] Pixels, int Width, int Height);

/// <summary>钉图 8 切片（3×3 网格，中心留空）阴影贴片与切片尺寸。</summary>
public readonly record struct PinShadowSlices(
    int PadPx,
    int TopSlicePx,
    int BottomSlicePx,
    int SideSlicePx,
    PinShadowTile TopLeft,
    PinShadowTile Top,
    PinShadowTile TopRight,
    PinShadowTile Left,
    PinShadowTile Right,
    PinShadowTile BottomLeft,
    PinShadowTile Bottom,
    PinShadowTile BottomRight);

/// <summary>
/// 纯 Core、AOT 安全的钉图主题色高斯阴影 8 切片生成器（形状与做法对齐 macOS ScreenshotPinBoard.swift）。
/// 中心区域（图片内部）严格为 A=0，避免透明圆角或透明 PNG 背后透出黑底或色块。
/// 阴影留白与高斯半径按维护者要求收窄到 2026-12 之前的一半（mac 仍是旧值），
/// 两者一起缩放保持衰减形状不变，只是整体带宽减半。
/// </summary>
public static class PinShadow
{
    public const int ShadowPad = 6;
    public const double DefaultCornerRadiusDip = 4.0;
    public const double NormalRadiusDip = 2.5;
    public const double NormalOpacity = 0.40;
    public const double NormalOffsetYDip = 1.0;
    public const double ElevatedRadiusDip = 3.5;
    public const double ElevatedOpacity = 0.55;
    public const double ElevatedOffsetYDip = 1.5;

    public static double ClampCornerRadius(double cornerRadiusDip, double widthDip, double heightDip)
    {
        if (!double.IsFinite(cornerRadiusDip) || cornerRadiusDip <= 0 || !double.IsFinite(widthDip) || !double.IsFinite(heightDip) || widthDip <= 0 || heightDip <= 0)
            return 0.0;
        return Math.Min(cornerRadiusDip, Math.Min(widthDip, heightDip) * 0.5);
    }

    public static PinShadowSlices RenderSlices(uint accentRgb, double cornerRadiusDip, double scale, bool elevated)
    {
        var tileScale = double.IsFinite(scale) ? Math.Clamp(scale, 1.0, 2.0) : 1.0;
        var corner = double.IsFinite(cornerRadiusDip) && cornerRadiusDip > 0
            ? Math.Min(cornerRadiusDip, 200.0)
            : DefaultCornerRadiusDip;
        var sigma = elevated ? ElevatedRadiusDip : NormalRadiusDip;
        var opacity = elevated ? ElevatedOpacity : NormalOpacity;
        var offsetY = elevated ? ElevatedOffsetYDip : NormalOffsetYDip;

        var sideSliceDip = ShadowPad + corner;
        var topSliceDip = ShadowPad + corner + Math.Ceiling(offsetY);
        var bottomSliceDip = ShadowPad + corner;

        var padPx = Math.Max(1, (int)Math.Round(ShadowPad * tileScale));
        var sideSlicePx = Math.Max(padPx + 1, (int)Math.Ceiling(sideSliceDip * tileScale));
        var topSlicePx = Math.Max(padPx + 1, (int)Math.Ceiling(topSliceDip * tileScale));
        var bottomSlicePx = Math.Max(padPx + 1, (int)Math.Ceiling(bottomSliceDip * tileScale));

        var padDip = padPx / tileScale;
        var sideCornerDip = (sideSlicePx - padPx) / tileScale;
        var topCornerDip = (topSlicePx - padPx) / tileScale;
        var bottomCornerDip = (bottomSlicePx - padPx) / tileScale;

        // 构造一个带平坦中段的虚拟图片尺寸，确保四个角与四条 1px 拉伸边无缝衔接。
        var imgW = sideCornerDip * 2.0 + 4.0;
        var imgH = topCornerDip + bottomCornerDip + 4.0;
        var midX = imgW * 0.5;
        var midY = topCornerDip + 2.0;

        var srcR = (byte)((accentRgb >> 16) & 0xFF);
        var srcG = (byte)((accentRgb >> 8) & 0xFF);
        var srcB = (byte)(accentRgb & 0xFF);
        var twoSigmaSq = 2.0 * sigma * sigma;
        var fadeBand = Math.Max(1.0, padDip * 0.5);
        var halfPixelDip = 0.5 / tileScale;

        PinShadowTile Render(int width, int height, Func<int, double> mapX, Func<int, double> mapY)
        {
            var pixels = new byte[checked(width * height * 4)];
            for (var py = 0; py < height; py++)
            {
                var y = mapY(py);
                var rowBase = py * width * 4;
                for (var px = 0; px < width; px++)
                {
                    var x = mapX(px);
                    var dImgPx = RoundedRectSdf(x, y, imgW, imgH, corner) * tileScale;
                    if (dImgPx <= -0.5) continue;

                    var outsideMask = Math.Clamp(dImgPx + 0.5, 0.0, 1.0);
                    var dShadow = RoundedRectSdf(x, y - offsetY, imgW, imgH, corner);
                    var dPos = Math.Max(0.0, dShadow);
                    var gaussian = opacity * Math.Exp(-(dPos * dPos) / twoSigmaSq);

                    var edgeDist = Math.Min(Math.Min(x + padDip, imgW + padDip - x), Math.Min(y + padDip, imgH + padDip - y));
                    var t = Math.Clamp((edgeDist - halfPixelDip) / fadeBand, 0.0, 1.0);
                    var fade = t * t * (3.0 - 2.0 * t);

                    var alpha = Math.Clamp(gaussian * outsideMask * fade, 0.0, 1.0);
                    var alphaByte = (byte)Math.Round(alpha * 255.0);
                    if (alphaByte == 0) continue;

                    var offset = rowBase + px * 4;
                    pixels[offset] = (byte)Math.Min(alphaByte, (int)Math.Round(srcB * alpha));
                    pixels[offset + 1] = (byte)Math.Min(alphaByte, (int)Math.Round(srcG * alpha));
                    pixels[offset + 2] = (byte)Math.Min(alphaByte, (int)Math.Round(srcR * alpha));
                    pixels[offset + 3] = alphaByte;
                }
            }
            return new PinShadowTile(pixels, width, height);
        }

        double LeftX(int px) => (px + 0.5) / tileScale - padDip;
        double RightX(int px) => imgW + padDip - (sideSlicePx - px - 0.5) / tileScale;
        double TopY(int py) => (py + 0.5) / tileScale - padDip;
        double BottomY(int py) => imgH + padDip - (bottomSlicePx - py - 0.5) / tileScale;

        return new PinShadowSlices(
            padPx,
            topSlicePx,
            bottomSlicePx,
            sideSlicePx,
            TopLeft: Render(sideSlicePx, topSlicePx, LeftX, TopY),
            Top: Render(1, topSlicePx, _ => midX, TopY),
            TopRight: Render(sideSlicePx, topSlicePx, RightX, TopY),
            Left: Render(sideSlicePx, 1, LeftX, _ => midY),
            Right: Render(sideSlicePx, 1, RightX, _ => midY),
            BottomLeft: Render(sideSlicePx, bottomSlicePx, LeftX, BottomY),
            Bottom: Render(1, bottomSlicePx, _ => midX, BottomY),
            BottomRight: Render(sideSlicePx, bottomSlicePx, RightX, BottomY));
    }

    private static double RoundedRectSdf(double x, double y, double width, double height, double radius)
    {
        var halfWidth = width * 0.5;
        var halfHeight = height * 0.5;
        var qx = Math.Abs(x - halfWidth) - halfWidth + radius;
        var qy = Math.Abs(y - halfHeight) - halfHeight + radius;
        var dx = Math.Max(0.0, qx);
        var dy = Math.Max(0.0, qy);
        return Math.Sqrt(dx * dx + dy * dy) + Math.Min(0.0, Math.Max(qx, qy)) - radius;
    }
}
