using System.Text;
using System.Text.Json.Nodes;
using PastePlus.Core.Presentation;
using PastePlus.Core.Settings;

namespace PastePlus.Tests;

/// <summary>
/// 快速粘贴（Windows 独有）：连按决定选中第几条，松开后进判定窗口，窗口走完才粘贴。
/// mac 没有对应功能，这里只保证节奏与设置项本身自洽。
/// </summary>
public sealed class QuickPasteTests
{
    [Fact]
    public void FirstPressStartsAndLaterPressesAdvance()
    {
        var session = new QuickPasteSession();
        Assert.False(session.IsActive);

        Assert.Equal(QuickPasteStep.Start, session.Press());
        Assert.True(session.IsActive);
        Assert.Equal(0, session.Index);

        Assert.Equal(QuickPasteStep.Advance, session.Press());
        Assert.Equal(1, session.Index);
        Assert.Equal(QuickPasteStep.Advance, session.Press());
        Assert.Equal(2, session.Index);
        Assert.Equal(3, session.Presses);
    }

    [Fact]
    public void ReleaseOnlyCountsInsideASession()
    {
        var session = new QuickPasteSession();
        Assert.False(session.Release());

        session.Press();
        Assert.True(session.Release());
        Assert.True(session.AwaitingCommit);
    }

    [Fact]
    public void PressWithinTheWindowCancelsThePendingCommit()
    {
        var session = new QuickPasteSession();
        session.Press();
        session.Release();
        Assert.True(session.AwaitingCommit);

        Assert.Equal(QuickPasteStep.Advance, session.Press());
        Assert.False(session.AwaitingCommit);
        Assert.Equal(1, session.Commit());
    }

    [Fact]
    public void CommitReturnsThePendingIndexAndResets()
    {
        var session = new QuickPasteSession();
        session.Press();
        session.Press();
        session.Release();

        Assert.Equal(1, session.Commit());
        Assert.False(session.IsActive);
        Assert.False(session.AwaitingCommit);
        Assert.Equal(0, session.Index);
        Assert.Equal(QuickPasteStep.Start, session.Press());
    }

    [Fact]
    public void CancelDropsTheWholeSession()
    {
        var session = new QuickPasteSession();
        session.Press();
        session.Press();
        session.Release();
        session.Cancel();

        Assert.False(session.IsActive);
        Assert.False(session.AwaitingCommit);
        Assert.Equal(QuickPasteStep.Start, session.Press());
    }

    [Fact]
    public void QuickPasteDefaultsToCtrlAltXWithoutClashingWithOtherSlots()
    {
        var settings = new AppSettings();
        var expected = new HotKey(0x58, HotKey.ModControl | HotKey.ModAlt);
        Assert.Equal(expected, settings.QuickPasteHotKey);
        Assert.Equal(250, settings.QuickPasteWindowMilliseconds);

        // 默认值不能和任何其它位置重复：载入时会被 Sanitize 清掉一个，用户看到的就成了「没设置」。
        var others = HotKeyAssignment.Slots(settings)
            .Where(slot => slot.Kind != HotKeySlotKind.QuickPaste)
            .Select(slot => HotKeyAssignment.Get(settings, slot));
        Assert.DoesNotContain(expected, others);
        Assert.Contains(HotKeyAssignment.Slots(settings), slot => slot.Kind == HotKeySlotKind.QuickPaste);
    }

    [Fact]
    public void AssigningQuickPasteTakesTheKeyFromTheOtherSlot()
    {
        var altX = new HotKey(0x58, HotKey.ModAlt);
        var settings = new AppSettings();
        var result = HotKeyAssignment.Assign(settings, HotKeySlot.PinClickThroughToggle, altX);
        Assert.Equal(altX, result.Settings.PinClickThroughToggleHotKey);

        var quickPaste = HotKeyAssignment.Assign(result.Settings, HotKeySlot.QuickPaste, altX);
        Assert.Null(quickPaste.BlockedBy);
        Assert.Equal(altX, quickPaste.Settings.QuickPasteHotKey);
        Assert.False(quickPaste.Settings.PinClickThroughToggleHotKey.IsAssigned);
        Assert.Equal([HotKeySlot.PinClickThroughToggle], quickPaste.Cleared);
    }

    [Fact]
    public void QuickPasteCannotTakeTheScreenshotHotKey()
    {
        var settings = new AppSettings();
        var result = HotKeyAssignment.Assign(settings, HotKeySlot.QuickPaste, settings.ScreenshotHotKey);
        Assert.Equal(HotKeySlotKind.Screenshot, result.BlockedBy?.Kind);
        // 被挡住时保持原值（默认 Ctrl+Alt+X），不会变成未分配。
        Assert.Equal(settings.QuickPasteHotKey, result.Settings.QuickPasteHotKey);
    }

    [Fact]
    public void CodecRoundTripsTheQuickPasteSettings()
    {
        var altX = new HotKey(0x58, HotKey.ModAlt);
        var settings = new AppSettings { QuickPasteHotKey = altX, QuickPasteWindowMilliseconds = 350 };
        var root = SettingsCodec.Parse(SettingsCodec.Encode(settings, new JsonObject()));
        Assert.Equal(altX, SettingsCodec.Decode(root).QuickPasteHotKey);
        Assert.Equal(350, SettingsCodec.Decode(root).QuickPasteWindowMilliseconds);
    }

    [Fact]
    public void OlderSettingsWithoutTheQuickPasteKeysFallBackToDefaults()
    {
        // 旧设置文件里没有这两个键：快捷键取默认的 Ctrl+Alt+X，窗口用 250 ms，不会因为缺键把值读成 0。
        var decoded = SettingsCodec.Decode(SettingsCodec.Parse(Encoding.UTF8.GetBytes("""{"historyHotKey": {"keyCode": 86, "modifiers": 3}}""")));
        Assert.Equal(new HotKey(0x58, HotKey.ModControl | HotKey.ModAlt), decoded.QuickPasteHotKey);
        Assert.Equal(250, decoded.QuickPasteWindowMilliseconds);
    }
}
