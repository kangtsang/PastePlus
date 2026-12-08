using Windows.Win32;
using Windows.Win32.System.Threading;

namespace PastePlus.Native.Processes;

/// <summary>
/// 把进程的空闲物理页还给系统。
/// </summary>
/// <remarks>
/// 离线识别引擎释放后，私有提交量当场就降下来，但任务管理器里的“内存”是专用工作集：
/// 已经归还的页不会自己从工作集里消失，要主动裁剪一次才看得到数字回落（实测同一进程裁剪前后差几百 MB）。
/// 只影响可回收的页，正在用的页不会被动；代价是这些页下次访问要从页文件读回，
/// 因此只在“大块内存刚释放、接下来大概率空闲”的时刻调用。
/// </remarks>
public static class WorkingSet
{
    public static void Trim() =>
        // -1 / -1 表示由系统决定上下限：把能回收的页全部移出工作集。
        PInvoke.SetProcessWorkingSetSize(PInvoke.GetCurrentProcess(), unchecked((nuint)(-1)), unchecked((nuint)(-1)));
}
