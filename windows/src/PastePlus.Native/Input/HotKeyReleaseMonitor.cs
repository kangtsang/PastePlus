using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PastePlus.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace PastePlus.Native.Input;

/// <summary>
/// 快速粘贴：判断快捷键的所有按键是否已经松开。
/// </summary>
/// <remarks>
/// RegisterHotKey 只报「按下」，拿不到「松开」，所以这里挂低级键盘钩子自己跟踪。
/// 钩子装在选择第一下按下之后，此时组合键正按着，因此安装时用 GetAsyncKeyState
/// 记下左右具体是哪几个键，之后只有它们全部抬起才算松开。
/// 回调里只做状态更新，不做任何耗时操作（系统对低级钩子有超时限制，超时会悄悄卸载钩子）。
/// </remarks>
public sealed unsafe class HotKeyReleaseMonitor : IDisposable
{
    private static volatile HotKeyReleaseMonitor? _current;

    private HHOOK _hook;
    private bool _armed;
    private bool _fired;

    private uint _keyCode;
    private bool _keyDown;
    private bool _leftControl, _rightControl;
    private bool _leftAlt, _rightAlt;
    private bool _leftShift, _rightShift;
    private bool _leftWin, _rightWin;
    private bool _controlRequired, _altRequired, _shiftRequired, _winRequired;

    /// <summary>全部按键已松开。在安装钩子的线程上触发。</summary>
    public event Action? Released;

    public bool IsArmed => _armed;

    /// <summary>开始跟踪一个快捷键的松开；重复调用会按新的快捷键重来。</summary>
    public void Arm(HotKey hotKey)
    {
        if (!hotKey.IsAssigned) return;
        _keyCode = hotKey.KeyCode;
        _keyDown = true; // 快捷键刚触发，主键一定按着
        _controlRequired = (hotKey.Modifiers & HotKey.ModControl) != 0;
        _altRequired = (hotKey.Modifiers & HotKey.ModAlt) != 0;
        _shiftRequired = (hotKey.Modifiers & HotKey.ModShift) != 0;
        _winRequired = (hotKey.Modifiers & HotKey.ModWin) != 0;
        // 按下瞬间查询左右具体是哪几个键；查不到（少见）就按「该侧按着」处理，宁可晚一点粘贴。
        _leftControl = _controlRequired && IsDown(0xA2);
        _rightControl = _controlRequired && IsDown(0xA3);
        if (_controlRequired && !_leftControl && !_rightControl) _leftControl = true;
        _leftAlt = _altRequired && IsDown(0xA4);
        _rightAlt = _altRequired && IsDown(0xA5);
        if (_altRequired && !_leftAlt && !_rightAlt) _leftAlt = true;
        _leftShift = _shiftRequired && IsDown(0xA0);
        _rightShift = _shiftRequired && IsDown(0xA1);
        if (_shiftRequired && !_leftShift && !_rightShift) _leftShift = true;
        _leftWin = _winRequired && IsDown(0x5B);
        _rightWin = _winRequired && IsDown(0x5C);
        if (_winRequired && !_leftWin && !_rightWin) _leftWin = true;

        _armed = true;
        _fired = false;
        EnsureHook();
    }

    /// <summary>停止跟踪（粘贴完成、面板被关掉、快捷键改变时调用）。</summary>
    public void Disarm()
    {
        _armed = false;
        _fired = false;
        _keyDown = false;
        _controlRequired = _altRequired = _shiftRequired = _winRequired = false;
        _leftControl = _rightControl = _leftAlt = _rightAlt = false;
        _leftShift = _rightShift = _leftWin = _rightWin = false;
        RemoveHook();
    }

    private static bool IsDown(uint virtualKey) => (PInvoke.GetAsyncKeyState((int)virtualKey) & 0x8000) != 0;

    // CsWin32 只为 NativeMethods.txt 里用到的常量生成定义，KEYUP 不在其中，这里直接用字面量。
    private const uint WmKeyUp = 0x0101;
    private const uint WmSysKeyUp = 0x0105;

    private void EnsureHook()
    {
        if (!_hook.IsNull) return;
        _current = this;
        _hook = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, &OnKeyboard, default(HINSTANCE), 0);
        if (_hook.IsNull)
        {
            if (ReferenceEquals(_current, this)) _current = null;
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private void RemoveHook()
    {
        if (_hook.IsNull) return;
        PInvoke.UnhookWindowsHookEx(_hook);
        _hook = default;
        if (ReferenceEquals(_current, this)) _current = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT OnKeyboard(int code, WPARAM message, LPARAM data)
    {
        try
        {
            if (code >= 0 && data.Value != 0 && _current is { _armed: true, _fired: false } monitor)
            {
                var isDown = message.Value is PInvoke.WM_KEYDOWN or PInvoke.WM_SYSKEYDOWN;
                var isUp = message.Value is WmKeyUp or WmSysKeyUp;
                if (isDown || isUp)
                {
                    var virtualKey = ((KBDLLHOOKSTRUCT*)data.Value)->vkCode;
                    if (monitor.Track(virtualKey, isDown) && monitor.AllReleased())
                    {
                        monitor._fired = true;
                        monitor.Released?.Invoke();
                    }
                }
            }
        }
        catch
        {
            // 异常不能穿过原生回调边界。
        }
        return PInvoke.CallNextHookEx(default, code, message, data);
    }

    /// <summary>记录这次按键事件是否和我们的组合键有关。</summary>
    /// <remarks>只跟着组合键里的键走：用户事后再按一下 Shift 之类，不能挡住「已全部松开」的判断。</remarks>
    private bool Track(uint virtualKey, bool down)
    {
        if (virtualKey == _keyCode)
        {
            _keyDown = down;
            return true;
        }
        if (_shiftRequired && virtualKey is 0xA0 or 0x10) { _leftShift = down; return true; }
        if (_shiftRequired && virtualKey is 0xA1) { _rightShift = down; return true; }
        if (_controlRequired && virtualKey is 0xA2 or 0x11) { _leftControl = down; return true; }
        if (_controlRequired && virtualKey is 0xA3) { _rightControl = down; return true; }
        if (_altRequired && virtualKey is 0xA4 or 0x12) { _leftAlt = down; return true; }
        if (_altRequired && virtualKey is 0xA5) { _rightAlt = down; return true; }
        if (_winRequired && virtualKey is 0x5B) { _leftWin = down; return true; }
        if (_winRequired && virtualKey is 0x5C) { _rightWin = down; return true; }
        return false;
    }

    private bool AllReleased() =>
        !_keyDown
        && !_leftControl && !_rightControl
        && !_leftAlt && !_rightAlt
        && !_leftShift && !_rightShift
        && !_leftWin && !_rightWin;

    public void Dispose() => Disarm();
}
