# 仅用于 CI：截一块已知大小的选区并钉到屏幕，读出钉图窗口区域（就是图片实际显示的矩形），
# 确认截图钉图按 100% 原始像素显示（0.10.1 修过，用户在 0.11.0 反馈又变小）。
# 同时记录从历史面板钉同一张截图的尺寸：图片记录也按 100% 显示，应与截图钉图相同。
param(
    [Parameter(Mandatory)] [string] $Exe,
    [Parameter(Mandatory)] [string] $Data
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class PinCheck {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string windowClass, string title);
    [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr window, out RECT rect);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
    public static void Chord(params byte[] keys) {
        foreach (var key in keys) keybd_event(key, 0, 0, UIntPtr.Zero);
        Array.Reverse(keys);
        foreach (var key in keys) keybd_event(key, 0, 2, UIntPtr.Zero);
    }
    public static void Drag(int x1, int y1, int x2, int y2) {
        SetCursorPos(x1, y1); System.Threading.Thread.Sleep(100);
        mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(100);
        for (var step = 1; step <= 20; step++) { SetCursorPos(x1 + (x2 - x1) * step / 20, y1 + (y2 - y1) * step / 20); mouse_event(1, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(15); }
        mouse_event(4, 0, 0, 0, UIntPtr.Zero);
    }
    // 钉图窗口区域的外接矩形（窗口坐标，物理像素）；没有钉图返回 null。
    public static string Pin() {
        var window = FindWindow(null, "PastePlus 钉图");
        if (window == IntPtr.Zero) window = FindWindow(null, "PastePlus Pin");
        if (window == IntPtr.Zero) return null;
        RECT rect;
        if (GetWindowRgnBox(window, out rect) == 0) return "no-region";
        return (rect.Right - rect.Left) + "x" + (rect.Bottom - rect.Top) + " dpi " + GetDpiForWindow(window);
    }
}
'@
$ctrl = 0x11; $alt = 0x12; $esc = 0x1B; $enter = 0x0D

Get-Process PastePlus -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
$app = Start-Process $Exe -PassThru
Start-Sleep -Seconds 8
try {
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen
    Write-Host "屏幕 $($screen.Bounds.Width)x$($screen.Bounds.Height)，工作区 $($screen.WorkingArea.Width)x$($screen.WorkingArea.Height)"

    # 1. 截图工具条「钉到屏幕」（Ctrl+P）：选区 700×400，宽过旧的历史钉图上限 520，才看得出历史钉图有没有被缩小。
    [PinCheck]::Chord($ctrl, $alt, 0x53); Start-Sleep -Seconds 3
    [PinCheck]::Drag(150, 150, 850, 550); Start-Sleep -Seconds 2
    [PinCheck]::Chord($ctrl, 0x50); Start-Sleep -Seconds 2
    $toolbarPin = [PinCheck]::Pin()
    Write-Host "截图钉图（选区 700x400，不含外边距，含 6epx 主题色阴影）：$toolbarPin"
    [PinCheck]::Chord($esc); Start-Sleep -Seconds 1

    # 2. 同样的选区先复制进历史（含默认 24epx 外边距），再从历史面板钉图（Ctrl+P 是面板内钉图快捷键）。
    [PinCheck]::Chord($ctrl, $alt, 0x53); Start-Sleep -Seconds 3
    [PinCheck]::Drag(150, 150, 850, 550); Start-Sleep -Seconds 2
    [PinCheck]::Chord($enter); Start-Sleep -Seconds 2
    Start-Process $Exe; Start-Sleep -Seconds 3
    [PinCheck]::Chord($ctrl, 0x50); Start-Sleep -Seconds 2
    $historyPin = [PinCheck]::Pin()
    Write-Host "历史面板钉图（同一张截图，含 24epx 外边距 + 6epx 阴影）：$historyPin"
    [PinCheck]::Chord($esc); Start-Sleep -Seconds 1

    if ($null -eq $toolbarPin) { throw '截图后没有出现钉图窗口' }
    if ($null -eq $historyPin) { throw '历史面板钉图后没有出现钉图窗口' }
    if ($toolbarPin -notmatch '^(\d+)x(\d+)\s+dpi\s+(\d+)$') { throw "无法解析截图钉图尺寸：$toolbarPin" }
    $toolbarWidth = [int]$Matches[1]
    $dpi = [int]$Matches[3]
    if ($historyPin -notmatch '^(\d+)x(\d+)\s+dpi\s+(\d+)$') { throw "无法解析历史钉图尺寸：$historyPin" }
    $historyWidth = [int]$Matches[1]
    $scale = $dpi / 96.0
    $shadowPad = [int][Math]::Ceiling(6 * $scale)
    $expectedToolbarMin = 700 + 2 * $shadowPad - 2
    $expectedToolbarMax = 700 + 2 * $shadowPad + 2
    if ($toolbarWidth -lt $expectedToolbarMin -or $toolbarWidth -gt $expectedToolbarMax) {
        throw "截图钉图宽度不在预期范围 [$expectedToolbarMin, $expectedToolbarMax] 内（不含 24px 外边距）：$toolbarPin"
    }
    $delta = $historyWidth - $toolbarWidth
    $expectedDeltaMin = [int][Math]::Floor(48 * $scale) - 2
    $expectedDeltaMax = [int][Math]::Ceiling(48 * $scale) + 2
    if ($delta -lt $expectedDeltaMin -or $delta -gt $expectedDeltaMax) {
        throw "历史面板钉图与截图钉图宽差不在预期范围 [$expectedDeltaMin, $expectedDeltaMax] 内：截图 $toolbarPin，历史 $historyPin"
    }
    Write-Host "截图钉图无外边距且含 6epx 主题色阴影（$toolbarPin），历史面板钉图按 100% 显示（$historyPin）"
}
finally {
    $app.Refresh()
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force }
}
