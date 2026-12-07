namespace PastePlus.Core.Presentation;

/// <summary>按下快速粘贴快捷键后这一步该做什么。</summary>
public enum QuickPasteStep
{
    /// <summary>第一下：呼出历史面板并选中最新一条。</summary>
    Start,
    /// <summary>判定窗口内的再按一下：取消待粘贴，改选下一条。</summary>
    Advance,
}

/// <summary>
/// 快速粘贴的按键节奏（Windows 独有，mac 没有对应实现）。
/// </summary>
/// <remarks>
/// 「松手立即粘贴」和「连按切换」在物理上冲突：连按是「按下-松开-再按下」，
/// 如果第一次松开就粘贴，第二下就没有切换的机会。所以松开后先进判定窗口，
/// 窗口内再按一次就作废这次粘贴、序号加一；窗口走完才真正粘贴。
/// 窗口长度来自设置项 <c>QuickPasteWindowMilliseconds</c>（默认 250 ms）。
/// </remarks>
public sealed class QuickPasteSession
{
    private int _presses;

    /// <summary>正在一次快速粘贴会话里（从第一下按下到粘贴或取消）。</summary>
    public bool IsActive => _presses > 0;

    public int Presses => _presses;

    /// <summary>已经松开，正在等判定窗口走完。</summary>
    public bool AwaitingCommit { get; private set; }

    /// <summary>应当选中的序号（0 = 最新一条）。</summary>
    public int Index => _presses > 0 ? _presses - 1 : 0;

    /// <summary>按下快捷键。返回第一下要新呼出面板，还是这一下只是往后切换。</summary>
    public QuickPasteStep Press()
    {
        var first = _presses == 0;
        _presses++;
        // 判定窗口里又按了一下：这次待粘贴作废，改为切换。
        AwaitingCommit = false;
        return first ? QuickPasteStep.Start : QuickPasteStep.Advance;
    }

    /// <summary>全部按键松开。返回 true 表示要开始判定窗口的计时。</summary>
    public bool Release()
    {
        if (_presses == 0) return false;
        AwaitingCommit = true;
        return true;
    }

    /// <summary>判定窗口走完：取走要粘贴的序号并复位。</summary>
    public int Commit()
    {
        var index = Index;
        Reset();
        return index;
    }

    /// <summary>放弃本次会话（面板被关掉、快捷键被改动或清空等）。</summary>
    public void Cancel() => Reset();

    private void Reset()
    {
        _presses = 0;
        AwaitingCommit = false;
    }
}
