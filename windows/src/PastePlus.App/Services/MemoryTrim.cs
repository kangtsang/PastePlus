using System.Runtime;
using Microsoft.UI.Dispatching;
using PastePlus.Core.Diagnostics;
using PastePlus.Native.Processes;

namespace PastePlus.App.Services;

/// <summary>
/// 截图、录屏、长截图、钉图这类窗口关闭后，把释放出来的大块内存还给系统。
/// 整屏画面是大对象堆上的几十 MB 数组，.NET 默认不压缩大对象堆、也不急着把空闲内存交还，
/// 任务管理器里看就是“截几次图就一直涨”。窗口关闭 1.5 秒后（让 WinUI 先拆掉可视树）做一次压缩回收。
/// </summary>
internal static class MemoryTrim
{
    private static DispatcherQueueTimer? _timer;
    private static int _running;

    public static void Schedule()
    {
        if (DispatcherQueue.GetForCurrentThread() is not { } queue) return;
        if (_timer is null)
        {
            _timer = queue.CreateTimer();
            _timer.Interval = TimeSpan.FromSeconds(1.5);
            _timer.IsRepeating = false;
            _timer.Tick += (_, _) => StartBackgroundRun();
        }
        _timer.Stop();
        _timer.Start();
    }

    private static void StartBackgroundRun()
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0) return;
        _ = Task.Run(() =>
        {
            try { Run(); }
            finally { Interlocked.Exchange(ref _running, 0); }
        });
    }

    private static void Run()
    {
        try
        {
            var before = GC.GetTotalMemory(forceFullCollection: false);
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            // 终结器放掉的原生位图（WinRT 包装对象）要再收一次。
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            // 托管堆还回去了，任务管理器里的“内存”是专用工作集：不裁剪的话这些页还挂在进程上。
            WorkingSet.Trim();
            var live = LiveObjects.Describe();
            Log.Info($"释放内存：托管堆 {before / 1048576.0:F1} MB → {GC.GetTotalMemory(false) / 1048576.0:F1} MB" + (live.Length > 0 ? $"；仍在内存中的窗口：{live}" : ""));
        }
        catch (Exception error) { Log.Error("释放内存失败", error); }
    }
}
