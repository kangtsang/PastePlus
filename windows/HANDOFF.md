# Windows 版开发交接

给接手 Windows 版开发的人（或 agent）看：与 mac 的差异、接下来做什么、在 Windows 上踩过的坑。
环境安装、编译发布、验证清单见 [README.md](README.md)；界面设计规范见 [DESIGN.md](DESIGN.md)；与 mac 的对齐情况见 [PARITY.md](PARITY.md)。

**完成一个阶段就更新“后续计划”；踩到新坑就补进“踩过的坑”。**

---

## 1. 与 mac 的差异

- 删除确认框按用户要求放在面板内（与 mac 0.18.12 一致），未使用 DESIGN 第 8 节原先的 `ContentDialog`；确认按钮写「删除」，条数显示在说明里。设置里的「清空历史」也用同一确认框，mac 用系统 NSAlert。
- 「发送反馈」不能像 mac 用 Mail 自动附带日志：mailto 不支持附件，改为同时打开日志文件夹，由用户拖入。
- 托盘面板 360×440，比 mac 菜单栏面板宽；左右键在文本 / 收藏 / 待办 / 二维码标签里仍切换标签（Windows 已有习惯），图片网格里移动选择。
- 钉图反馈提示：mac 在钉图窗口内显示轻量自动消失 HUD 胶囊，Windows 沿用系统通知（`Notifier`），同时钉图菜单额外保留与 Windows 历史卡片一致的「加入拼图」入口，且新建收藏夹浮层通过临时放开 `SetWindowRgn` 客户区并包一层纯色半透明底板显示（不在 `TransparentBackdrop` 上使用 `RoundedShadow`）。
- 快速粘贴快捷键（连按切换 + 松手即粘贴）是 Windows 独有功能，mac 没有对应实现，因此不参与对齐测试；行为与默认值以 `QuickPasteSession` 和 `quickPasteWindowMilliseconds` 为准。
- 晾衣架重开与收藏夹拖拽：重新呼出晾衣架且搜索框非空时，Windows 会自动展开悬浮工具条（因 Windows 收起胶囊不含搜索框，与 `CanCollapseToolbar` 一致，区别于 macOS 始终展示 `PanelSearchField`）；从晾衣架收藏夹弹窗（`FolderGridWindow`）拖出卡片时，弹窗通过 `WS_EX_LAYERED | WS_EX_TRANSPARENT`（`LWA_ALPHA = 64`）变淡并点击穿透。


## 2. 后续计划

用户最新顺序（2026-11-10）：移除详细信息 → x64 支持 → 0.3.0 只做托盘多标签 → 截图及后续版本 → 最后待办与二维码。

后续各阶段按 2026-11-14 的 x64 打包标准验收，不再依赖本机虚拟机；下列已完成阶段的运行验证是历史记录。

本次优先项：晾衣架连续 Tab 闪退修复已随 0.10.2 发布（x64 打包、安装启动与连续 Tab 回归均通过），等待用户在原机器上确认不再退出；见“当前进度”。

1. **风险验证（已完成）**：晾衣架需要的两项能力已在 WinUI 3 上验证——
   - 透明窗口背景（卡片直接悬在桌面上）；
   - 点击穿透（横杆区和工具条以外的区域，点击落到下层应用；使用 `SetWindowRgn`，拖动期间才临时开启整窗点穿）。
   结论：真透明与跨进程点穿可用，无需半透明深色条退路；实现和边界见“当前进度”。
2. **晾衣架形态（已完成，待本人验收）**：对照 mac `Sources/PastePlus/Clothesline*.swift`——横杆、木夹子、按记录 ID 固定的随机倾角、悬停摆正放大、
   选中夹子变强调色、入场弹簧摆动、收起式工具条胶囊；点穿后以用户最后点进的应用为粘贴目标；
   拖拽卡片到其他应用（接收拖放就直接放入，不接收则切到落点应用模拟粘贴）；设置 → 通用 → “历史面板形态”切换（卡片栏 / 晾衣架）。
3. **其余历史增强与更新机制（已完成）**：收藏、快速操作、上下贴靠、右侧信息、分架构打包与签名更新的本地完整升级。
4. **0.9.0 本轮交付已完成**：截图进阶、长截图、拼图、录屏、点击运镜、待办与二维码，以及 macOS 对齐自检和补充轮均已完成当前 x64 打包验收。平台跳过项、简化项和未验证项见 `PARITY.md`。后续由本人试用后处理反馈，不把 1.0 稳定性、ARM64 包或正式发布当成本次已完成；发布仍待本人授权（main 已于 2026-11-16 合并）。
5. **0.10.0 对齐与性能（已发布，2026-11-19）**：见“当前进度”第一段；剩余差距（设计软件私有剪贴板格式、晾衣架拖出文件载荷、跨屏选区、拼图 / 钉图实时换主题、HDR）在 PARITY.md。
6. **截图贴图清晰度（已合并 main，2026-11-20）**：`fix/windows-pin-image-clarity` 已补原始像素显示与定向检查；待做 x64 打包、Windows PNG 编解码检查与 Win11 1080p 实机对比，尚未发布。
7. **截图复制入历史（已合并 main，2026-11-20）**：`fix/windows-screenshot-history` 待完成 x64 打包；Windows 上分别检查普通截图 / 标注截图 / 长截图复制后进入晾衣架，重复复制不产生多条记录。打包与运行验证完成后再决定合并和发布。
8. **文件保存位置、截图钉图入历史与钉图动态右键菜单（分支 `feat/pin-history-and-save-dir`）**：
   - 新增共享设置键 `exportDirectoryPath`（空值回落系统「下载」文件夹，不可写或无效路径自动回落），在「设置 › 通用 › 文件保存」统一管理「图片与下载位置」「录屏保存位置」「录屏每次询问保存位置」，从「录屏」分区迁出「保存」分组；接入截图/长截图保存、钉图下载/另存、历史下载、快速操作下载、拼图/二维码导出、OCR 保存 TXT 以及录屏「每次询问」默认目录。
   - 截图与长截图钉图直接调用 `HistoryService.IngestImageAsync` 写入历史（不覆盖系统剪贴板、暂停监听仍入库、遵循收集模式、超预算降级为未关联钉图），`HistoryStore.Upsert` 返回规范记录、`FindById` 按主键实时查询，并将 `recordId` 关联到所有钉图入口（截图钉图 + 历史/托盘/收藏夹/快速操作钉图）。
   - `PinWindow` 改为动态 `ContextRequested` + `ShouldConstrainToRootBounds = false` 菜单（避免 `SetWindowRgn` 裁切），支持复制原记录、下载、另存为 PNG、一键 OCR 识别并复制、加入拼图、打开链接、实时收藏/取消收藏、收藏到（含免裁切的新建收藏夹浮层）、恢复原始尺寸、从历史中删除并关闭与关闭钉图。
   - **验证状态**：macOS 上 `dotnet test windows/tests/PastePlus.Tests` 与 `bash windows/scripts/check-on-mac.sh`（解决方案 + MediaChecks 编译）通过；Windows x64 打包及实机交互（含 `SetWindowRgn` 下菜单弹出、新建收藏夹遮罩与 OCR）记为待验收。
9. **晾衣架收藏夹拖拽与重开状态保留（macOS `v0.20.7` 同步，分支 `fix/windows-clothesline-sync`）**：
   - 新增 `ClotheslineDropPolicy.SessionTracker` 校验拖拽会话，为晾衣架内的 `FolderGridWindow` 接入卡片拖出、点击穿透/半透明（`LWA_ALPHA = 64`），并在隐藏、销毁、主题/语言重建及延迟回调时统一复位拖拽视觉、指针状态与点击穿透；拖放落点窗口查询排在恢复点击穿透与关闭收藏夹之前。
   - 晾衣架重开保留上次筛选标签、搜索词、选中项与横向滚动位置，收起态胶囊新增当前激活筛选标签胶囊；隐藏/粘贴导致历史重排后在后台刷新晾衣架并延迟恢复滚动位置；修复 `ResetToLatest` 与 `Escape` 清空搜索防抖竞态。
   - **验证状态**：macOS 上 `bash windows/scripts/check-on-mac.sh` 通过（`PastePlus.Tests` 385/385，`PastePlus.Windows.sln` + `PastePlus.MediaChecks` 0 错误、0 代码告警）；Windows x64 打包与实机验收（含 `glass` 主题 `DesktopAcrylicBackdrop` 下拖拽半透明、脱离窗口 `DropCompleted`、不接收拖放时的模拟粘贴回退以及重开滚动位置恢复）待完成。
10. **Windows 11 23H2（22631）启动崩溃修复（GitHub Issue #1，已合并 `main` 并发布 `windows-v0.14.4` / build 26）**：
    - `AppWindow.IsShownInSwitchers = false` 在 Windows 11 23H2（22631）等系统上抛出 `NotImplementedException`（`E_NOTIMPL` / `SetShownInSwitchers failed.`），导致启动或打开浮窗直接崩溃退出。
    - 在 `WindowHelper.HideFromSwitchers` 新增 Win32 降级实现（加上 `WS_EX_TOOLWINDOW`、移除 `WS_EX_APPWINDOW` 并调用 `SetWindowPos(..., SWP_FRAMECHANGED)`），在 `WindowChrome.HideFromSwitchers` 统一捕获异常并缓存降级状态，替换 `HistoryWindow` / `TrayWindow` / `FolderGridWindow` / `CaptureHost` / `PinWindow` / `RecordingWindow`（含倒计时窗）/ `ScrollingCaptureWindow`（含预览窗）共 9 处调用。
    - **验证状态**：macOS 上 `bash windows/scripts/check-on-mac.sh` 通过，已触发 GitHub Actions Windows x64 打包与冒烟测试；Windows 11 23H2（22631）实机启动/切窗验收待用户复测确认。
11. **自定义历史面板 7 标签栏与待办快捷键路由（分支 `feat/custom-history-tabs`，已合并 `main` 并发布 `windows-v0.15.0` / build 27）**：
    - 统一 7 项标签枚举 `HistoryTab`（`All` / `Favorites` / `Text` / `Link` / `Image` / `Todos` / `QrCodes`）与不可变配置 `HistoryTabSettings`（顺序、隐藏、至少保留一项、快捷键位映射与 `lastHistoryTab` 持久化）；卡片栏、晾衣架、跟随光标与托盘面板共用配置并跨窗同步 `lastHistoryTab`（750ms 防抖落盘 + 退出 flush）。
    - `HistoryWindow` 补齐 `TodoCard` / `QrCard` 与 macOS 统一（二维码卡片图片存在性检查移至后台线程预计算），移除旧版硬编码「文件」标签（文件记录仍可在「全部」「收藏」中查看）；`TrayWindow` 补齐「全部」「链接」标签、静默清空搜索防重复刷新，并支持 `Ctrl+1–7` / `Tab` 按可见顺序切换。
    - 「设置 › 通用 › 历史面板标签栏」提供实时胶囊预览、拖拽与上下按钮排序、显隐开关（最后一项禁关）、隐藏「待办」自动关闭提示与「在历史面板中打开待办」（`openTodoInHistoryPanel`）联动开关，「快捷键」页同步展示该开关与 `Tab / Ctrl+1–7` 提示。
    - **验证状态**：macOS 上 `bash windows/scripts/check-on-mac.sh` 通过（`PastePlus.Tests` 396/396，`PastePlus.Windows.sln` + `PastePlus.MediaChecks` 0 错误）；Windows x64 打包及实机验收（含设置页拖拽排序、卡片栏/晾衣架内待办与二维码卡片交互及 `openTodoInHistoryPanel` 快捷键路由）待完成。
12. **图片导出格式（PNG / JPEG）与录屏默认 30 秒 / MP4 不限时长（已合并 `main` 并发布 `windows-v0.15.1` / build 28）**：
    - 新增顶层设置 `imageExportFormat`（`Png` 默认 / `Jpeg`，兼容解析 `jpg`/`jpeg` 并在未知值如 `heic` 时回落 `Png`）；「设置 › 通用 › 文件保存」在「图片与下载位置」下方新增 `PNG / JPEG` 分段选择及双语说明。
    - `ImageCodec` 扩展支持原生 WIC 编码（JPEG 设 `ImageQuality = 0.9f`，导出前经 `ImageExport` 将透明像素合成到白色背景防止圆角/阴影变黑）；接入截图/长截图、拼图、钉图另存为与快速下载、历史下载与快速操作下载（历史文件格式已匹配时直接拷贝不重编码；剪贴板复制、历史原图存储与二维码 PNG 保持不变）。
    - `RecordingPreferences.Duration` 与 `durationSeconds` 默认值由 `5` 调整为 `30`；MP4 允许 `0`（不限时长、手动停止），GIF 始终保持有界（`0` 自动回落 `30` 且界面禁用不限选项）；`ScreenRecorder` 支持 `double? MaxDuration` 与每 ~2 秒检查临时/输出卷可用空间（低于 500 MB 自动安全停止保存并通知）；`RecordingWindow` 在不限时长下隐藏进度环、仅显示已录计时；录屏面板与「设置 › 录屏」补齐不限时长与每分钟占用估算。
    - **验证状态**：macOS 上 `bash windows/scripts/check-on-mac.sh` 通过（`PastePlus.Tests` 401/401，`PastePlus.Windows.sln` + `PastePlus.MediaChecks` 0 错误、0 代码告警）；Windows x64 打包与实机编码/录屏交互验收待完成。
13. **设置窗口重设计、渐进式折叠与新手/版本引导（已合并 `main` 并发布 `windows-v0.15.2` / build 29）**：
    - 窗口默认尺寸调整为 `760 × 560`（**已由下文第 15 项改为 `937 × 768`**；保留 `PreferredMinimumWidth = 660 * scale`、`PreferredMinimumHeight = 420 * scale` 以兼容 CI `theme-switch-regression.ps1` 的 `MoveWindow 680×440`）；侧栏改为 3 组 7 分区（「偏好」：通用、外观、快捷键；「功能」：历史与存储、截图、录屏；「系统」：诊断），独立「快速操作」并入「快捷键 › 高级设置」，页脚补充 `使用指南 ↗` 与 `更新日志 ↗`，并保留 `theme`/`主题`/`appearance`/`外观` 与 `quick-actions`/`快速操作` 路由兼容（后者自动展开高级设置）。
    - 新增跨平台 `SettingsGuidance` 与 `FeatureBadgeCatalog`（`history_tabs` / `image_export_format` / `recording_unlimited_mp4`），以 JSON 键 `settingsGuidance` 持久化（`schemaVersion = 1` 不变）；启动时在 `App.cs` 调用 `SettingsService.ReconcileGuidanceOnLaunch` 区分全新安装（显示快速上手卡片、抑制更新横幅与所有 NEW 红点）与老用户升级（跳过快速上手、激活对应版本 NEW 红点与单行更新微横幅），并实现“看过即消”自动清理侧栏 6pt 强调圆点与行内 NEW 徽章。
    - 新增 `SettingsWindow.Guidance.cs`，为通用、历史与存储、截图、录屏、快捷键接入统一可折叠「高级设置」抽屉（含 `含新功能 · NEW` / `已自定义 X 项` 状态胶囊）、快速上手卡片、更新微横幅与行内引导链接（包含 80% 磁盘占用提示、跟随光标隐藏面板位置、晾衣架提示、关闭自动运镜隐藏参数、快捷键页移除重复待办开关并改为深链跳转）。
    - **验证状态**：macOS 上 `bash windows/scripts/check-on-mac.sh` 通过（`PastePlus.Tests` 409/409，`PastePlus.Windows.sln` + `PastePlus.MediaChecks` 0 错误、0 代码告警）；Windows x64 打包与实机交互验收（快速上手、微横幅、各页高级抽屉展开与深链滚动）待完成。
14. **M1–M4 全量能力落地：截图直出预设、标注工具箱、HDR 校正与多屏跨界框选、钉图穿透/再编辑/持久化（准备发布 `windows-v0.16.0` / build 30）**：
    - **M1**：新增 `ScreenshotPostSelectionAction` 与 `ScreenshotQuickPreset`（`screenshotQuickPresets` 全局快捷键），松手直出（`Alt` 临时回退标注态）且后台异步执行。
    - **M2**：`CaptureDocument` 与工具栏新增 `StepStamp`、`Ellipse`、`Highlighter`（自由/直线/矩形）与 `Eraser`（矢量单步撤销批量擦除 + `restoreMask` 局部还原）。
    - **M3**：`DisplayColorInfo` + `HdrScreenCapture` + `HdrToneMapper` 支持 HDR 显示器原生高位深抓屏与感知膝点色调映射（SDR 零额外开销）；`MultiMonitorRegion` + `MultiMonitorCaptureSession` 支持跨多屏混合 DPI 连续框选与拼接导出（复用 `CaptureHost` 池）。
    - **M4**：`PinWindow` + `PinBoardManager` + `PinPersistence` 支持 `Alt+滚轮`/快捷键/右键透明度、`WS_EX_TRANSPARENT` 鼠标穿透（默认 `Ctrl+Alt+Shift+P` 全局切换 + 托盘恢复，重启重置穿透态）、`imageMode` 原地矢量再编辑及 `Pins\manifest.json` 异步持久化与重启恢复。
    - **验证状态**：macOS 上 `bash windows/scripts/check-on-mac.sh` 通过（`PastePlus.Tests` 443/443，`PastePlus.Windows.sln` + `PastePlus.MediaChecks` 0 错误、0 代码告警）；Windows x64 实机 HDR/跨屏/穿透渲染待 CI 打包后实测验收。

15. **快速粘贴快捷键：连按切换 + 松手即粘贴（Windows 独有，mac 没有对应功能）**：
    - 新增全局快捷键位「快速粘贴」（`HotKeySlotKind.QuickPaste`，默认 **Ctrl+Alt+X**，与其它默认键位不重复）：按一次呼出历史面板并选中最新一条，判定窗口内再按一次就切换到下一条，所有按键全部松开后立即粘贴。
    - **「松手立即粘贴」和「连按切换」在物理上冲突**：连按是「按下-松开-再按下」，第一次松开若立刻粘贴，第二下就没有切换机会。因此松开后先进判定窗口，窗口内再按一次即取消本次粘贴、序号加一；窗口走完才真正粘贴。窗口长度是设置项 `quickPasteWindowMilliseconds`（默认 250 ms，设置 › 快捷键里可选 150 / 250 / 350 / 500 毫秒）。
    - 节奏判定抽成 `Core.Presentation.QuickPasteSession`（不依赖 Windows，可单测）；`RegisterHotKey` 只报按下、拿不到松开，故新增 `Native.Input.HotKeyReleaseMonitor`（`WH_KEYBOARD_LL`）跟踪：装钩子时用 `GetAsyncKeyState` 记下左右具体是哪几个修饰键，只有它们全部抬起才算松开（只看通用 VK 会在松开单侧时误判）。
    - 视图侧 `HistoryWindow` 增加 `ShowQuickPaste` / `SelectQuickPaste` / `PasteQuickPasteAsync` / `CancelQuickPaste`：列表异步加载时先记序号、加载完再选，面板收起即作废本次会话。
    - **呼出时焦点落在卡片区，不进搜索框**：`OnPreviewKeyDown` 用 `typing = modifiers == 0 && _search.FocusState != Unfocused` 判断，搜索框一旦有焦点，方向键 / 回车 / 单键快捷键都会被当成输入法行为吃掉，连按时还会被误判成在搜索框里打字。因此快速粘贴走 `FocusCards()`（卡片区 `ScrollViewer` 设 `IsTabStop = true`、`UseSystemFocusVisuals = false`），`Show` / `ApplyTheme` / `ApplyLanguage` 三处都按 `_quickPasteActive` 分支，普通呼出仍然是原来的「焦点进搜索框直接打字」。
    - **验证状态**：`dotnet test` 定向用例 10 个通过；x64 打包与实机连按 / 松手粘贴待验收（运行时手感、判定窗口是否合适需实机确认）。
    - 顺带按用户要求把**设置窗口默认尺寸**从 `760 × 560` 调整为 `937 × 768`（本机 100% 缩放，与用户给的截图逐像素一致）；`PreferredMinimumWidth/Height` 仍保留 660/420，CI 的 `MoveWindow 680×440` 不受影响。

16. **可选离线 OCR 模型（PP-OCRv6 轻量 / 标准 / 高精度）**：
    - **默认仍是 Windows 自带 OCR**；离线 PP-OCRv6 属于安装后的可选下载，不随安装包分发，安装包体积不变。
    - 档位提供**三档**：轻量（约 7 MB）、标准（约 31 MB，默认）、高精度（约 133 MB）。切换只改偏好，不会自动下载；三档各自独立目录与标记，互不覆盖。
    - **注意一个容易误判的历史**：早期觉得「轻量档识别很差」其实是送图通道写错（BGRA 当 BGR）造成的，不是模型问题。修好通道后，用同一张 395×305 样图实测**轻量档**相似度 97.9%（62 ms），与官方绑定一致；2× 放大 98.5%（78 ms）。所以三档按体积/精度取舍即可，轻量档并不是"不能用"。
    - `Core.Settings` 新增两个键：`ocrEngine`（`system` / `ppocrv6`）、`ocrModelVariant`（`tiny` / `small`），未知取值一律回落到系统 OCR + 轻量档。`Core.Storage.OcrPackLayout` 统一管安装位置与「装好没有」：运行时在 `<数据目录>\ocr\ocr-runtime\ppocr-v6\`（两档共用），模型在 `<数据目录>\ocr\ocr-models\ppocr-v6-tiny|ppocr-v6\`；两样都用「文件清单 + 标记文件（runtime.id / pack.id）」校验，半截下载不会显示成已安装，换档也不会出现 A 档模型配 B 档字典。
    - `Native.Ocr.PpOcrEngine` 用 `NativeLibrary.Load` 按绝对路径加载 `lw_ppocr_c.dll`（上游 [lw.PPOCR.C](https://github.com/lxw112190/lw.PPOCR.C) v1.2.2，MIT），结构体逐字段对齐 `lw_infer.h`；引擎 create 一次常驻复用、识别串行化，释放时调 `lw_ocr_free` 真正归还内存（上游文档要求）。
    - `App.Services.OcrService` 实现「偏好 vs 可用性」：选了离线但运行时/模型没装时**直接走系统 OCR**，不先失败一次；只有引擎自己起不来（文件损坏、初始化失败、推理报错）才回落系统 OCR，跑通但没认出字属于正常结论、不回落。`App.Services.OcrPackInstaller` 负责下载：先试 `gh-proxy.com` / `ghfast.top` / `ghproxy.net` 三个代理前缀，都失败才回落 GitHub 原始地址；解压到临时目录 → 补齐所需文件 → **最后**写标记。
    - 设置 › 截图 新增「文字识别」分区：识别引擎（Windows 自带 / PP-OCRv6）、离线档位（轻量 / 标准）、当前档位模型的下载 / 删除（带百分比进度与 MB/s），并显示当前实际使用的引擎。**换引擎、换档位、下载完成、删除模型都就地重建这一分区**（不整页重建，保留滚动位置）——这些文字是构建页面时算好的，不重建就会出现「切了档位但「当前实际使用」还是旧的」。
    - **验证状态**：`dotnet test` 定向用例 11 个通过；用真实运行时（16.3 MB）+ 真实轻量模型（6.9 MB）跑通端到端识别，确认 interop 结构与上游 DLL 一致（临时校验程序在 `.tools/ocrcheck`，不进仓库）；x64 打包、设置页下载流程与实机识别效果待验收。

17. **离线识别内存占用：识别后 30 秒释放引擎，并按需裁剪工作集**：
    - 现象：选了离线识别（标准档）并识别过整屏之后，任务管理器里 PastePlus 常驻 540–720 MB，看起来像泄漏，退出程序才回落。
    - 实测（独立进程调用同一运行时 + 同一张 3840×2160 图）：标准档 create 197 ms / 私有内存 +335 MB，一次识别再 +170 MB，`Dispose` 后回到 46 MB；轻量档 create 58 ms / +138 MB，识别 +124 MB。也就是「常驻引擎 + 一次宽幅推理的工作区」就是那几百兆，不是引用没断开。
    - 改法：`App.Services.OcrService` 在识别结束后按设置项 `ocrIdleReleaseSeconds`（默认 30 秒，0 = 常驻；「设置 › 截图 › 文字识别 › 引擎释放」可选 10 秒 / 30 秒 / 1 分钟 / 5 分钟 / 不释放）起空闲计时，期间再识别把计时往后推，到点 `Dispose` 引擎并 `Native.Processes.WorkingSet.Trim()`（`SetProcessWorkingSetSize(-1, -1)`）；`MemoryTrim`（截图窗口关闭后的回收）也在 GC 之后裁剪工作集——任务管理器里的“内存”是专用工作集，不裁剪的话已归还的页还挂在进程上。重新建引擎只多花 60–200 ms。
    - **验证状态**：编译 0 警告 0 错误，`PastePlus.Tests` 466 通过（符号链接那个用例仍因本机无创建权限跳过）；独立进程实测「释放引擎 + 裁剪工作集」后从 351 MB 工作集 / 550 MB 私有内存降到 1.4 MB / 46 MB。应用内运行时验收（真机做一次 OCR，看日志出现「离线识别引擎闲置，已释放内存」且任务管理器回落、以及设置页「引擎释放」切换生效）待用户确认。

18. **0.17.0 版本号与发布准备**（2026-12-08）：
    - `windows/VERSION` 0.16.0 → 0.17.0、`windows/BUILD_NUMBER` 30 → 37（跳过 31：官方更新源上已经有 `v0.16.1 (31)`，本机日志实测自动更新到该版本，重复的 build 号会让「设置页显示的版本」和更新判断混淆；32→37 是高 DPI 修复的迭代号）；补 `docs/release-notes/windows/0.17.0.html`（快速粘贴、可选离线 OCR、引擎释放可配置、高 DPI 标注导出修复），README 的版本号与功能清单同步。
    - **验证状态**：本机 x64（Native AOT 自包含）发布 + `vpk pack 0.17.0`（带 release notes）+ 内嵌安装器全流程通过；`PastePlus.Tests` 466 通过（符号链接用例因本机无创建权限被过滤）；build 33 做过静默安装 → 启动日志（`PastePlus v0.17.0 (33)`）→ 卸载冒烟，之后 34–37 只重打产物、未再跑安装冒烟（代码改动仅渲染与日志）。产物未签名（本机无签名证书），未推送、未发布。

19. **高 DPI 下带标注的截图无法复制 / 保存（2026-12-08 修复，真实用户反馈）**：
    - 现象：4K 屏 175% 缩放下，截图后画了任何标注（画笔、矩形等）再复制，面板提示「无法完成截图，请重试或按 Esc 取消」；日志是 `完成截图失败 ... InvalidOperationException: 截图超出当前图形设备可渲染的尺寸`，抛在 `ImageRendering.PngAsync`。无标注时走 `_frame.PngAsync`（纯像素合成），所以只有带标注才触发。
    - 根因（用独立 WinUI 探针复现同样的嵌套结构，175% 缩放实测，WinAppSDK 2.6.4）：① `RenderAsync(element)` 不给尺寸时渲染的是**整个窗口的合成画面**（嵌套 Canvas 也是 3840×2160），不是元素大小；② `RenderAsync(element, w, h)` 的 w/h 按 **DIP** 解释、内部再乘当前 DPI，另有 4096 单张上限（请求 3840×2160 得 4096×2305）。旧代码把选区物理像素直接传进去，必然尺寸不符；我第一版修补误用了「元素自然尺寸一致就走无参渲染」，于是拿到整窗画面再缩成选区，表现为图片内容自动缩小。
    - 修复（三次迭代，前两次都不对，记下来避免再踩）：① build 33 误以为「元素自然尺寸 == 目标就可无参渲染」→ 无参渲染得到的是**整窗** 3840×2160，被缩成选区，用户看到「图片占用区域变小」；② build 35 改成显式 DIP（852×421 DIP → 1491×737 像素，尺寸对了），但**内容仍整体缩小**——`_scene` 里放的是整屏冻结画面（按选区偏移摆放，视觉范围 2194 DIP 远大于元素 852 DIP），RenderTargetBitmap 会把**内容范围**按请求尺寸缩放，于是整屏被缩进选区；③ build 36 起不再让 RenderTargetBitmap 处理底图：底图已经由 `ScreenFrame.PngAsync(_region)` 按选区裁好，标注单独渲染「与选区同尺寸的 `_annotations` Canvas」，再按预乘 alpha 叠到底图上（`ImageRendering.CompositeAsync`）；④ 但标注层同样会被「内容范围缩放」——只画中间一小块时，那一小块会被放大铺满输出（用户反馈「画笔笔画被放大」）。渲染前临时插入一块透明全尺寸矩形把内容范围撑到画布大小、渲染后立刻移除；探针验证：100×100 标注在 852×421 画布上，无垫片 → 放大铺满 1492×737，加垫片 → 1491×737 且位置与尺寸正确。
    - 已知限制：标注层若超出选区边界（例如序号章压边）可能让标注层的内容范围略大于画布；目标宽或高超过 4096 物理像素时单张渲染仍会被截到 4096、只能重采样放大。要精确需分块渲染再拼接（未做）。
    - **验证状态**：探针实测（本机 175% 缩放）确认：① 无参 `RenderAsync(element)` 渲染的是整窗（3840×2160），与元素大小无关；② 显式 DIP 尺寸 `RenderAsync(element, round(w/scale), round(h/scale))` 得到目标像素尺寸；③ 把「与选区同尺寸的标注 Canvas」单独渲染（嵌套、带父级偏移）输出 1491×737、红色标记在左上、绿色在右下，即 1:1 且不带父级位移；④ 内容只占中间一小块时必须加透明全尺寸垫片，否则会被放大铺满。用户已在 build 37 真机确认：带标注截图复制正常，画笔笔画粗细与位置都与编辑时一致。

20. **钉图阴影带宽收窄到一半（2026-12-08，用户要求）**：
    - 现象：钉图四周的主题色高斯阴影看起来太宽，像一圈厚边。
    - 改法：`Core.Presentation.PinShadow` 的留白与高斯半径一起减半 —— `ShadowPad` 12 → 6 DIP、`NormalRadiusDip` 5 → 2.5、`ElevatedRadiusDip` 7 → 3.5；两者同比例缩放保持衰减形状不变，只是带宽减半（窗口外框相应每边少 6 DIP）。不透明度与 Y 偏移未动。
    - `scripts/ci/pin-size-check.ps1` 里按 12 DIP 阴影算的期望窗口宽度同步改成 6（否则 CI 的钉图尺寸回归会失败）。
    - **与 mac 的差异**：mac 的 `shadowPad` 仍是 10，本次只按用户要求改 Windows；两侧阴影带宽不再一致。
    - **验证状态**：`PastePlus.Tests` 466 通过（含 `PinShadowTests` 的预乘/内圈透明/最外圈归零断言）；视觉宽度待用户确认（需要重启应用，已钉住的图重建阴影后才生效）。

界面规格（字号、间距、圆角、配色、动效、交互、文案和取舍原则）整理在 [DESIGN.md](DESIGN.md)，数值来自 mac Swift 源码；
两者不一致时以 mac 源码为准并修正 DESIGN.md。文末有 Swift ↔ C# 文件对照。

### UI 待打磨

做功能时注意到、但这次没处理的界面细节记在这里（哪个界面、哪里不满意、可能的做法），留给 UI 审查统一处理。处理完就删掉。

- 全部 6 套主题（`ink` / `paper` / `blueprint` / `glass` / `pixel` / `brutalism`，含流光玻璃 `DesktopAcrylicBackdrop` + 不透明度滑块、像素硬偏移阴影与直角、粗野主义无阴影高对比）及收藏夹界面（`FolderGridWindow`、`GroupCard`、`GroupEditorView`、`TrayWindow` 收藏夹网格）：当前仅完成 macOS 上单测与编译检查，尚未在 Windows 真机或 CI 截图（`ui-snapshots.ps1`）中核对各主题的视觉层次、字体行高、网格内边距、晾衣架错开纸片层次及 `FolderGridWindow` 弹出定位。
- 晾衣架收起胶囊中的当前筛选标签胶囊对齐，以及 `glass` 主题（`DesktopAcrylicBackdrop`）下 `FolderGridWindow` 拖拽半透明（`LWA_ALPHA = 64`）效果：需在 Windows 真机或 CI 截图中核对视觉表现。

---

## 3. 踩过的坑

### WinUI 3（纯代码、无 XAML、unpackaged）

| 现象 | 原因与做法 |
| :--- | :--- |
| 一启动就崩，事件查看器：`Microsoft.UI.Xaml.dll`，`0xc000027b` | 没有 App.xaml 时 XAML 编译器不生成类型元数据。`App` 必须实现 `IXamlMetadataProvider`，转给 `XamlControlsXamlMetaDataProvider`（见 `App.cs`） |
| 发布版一启动就崩：`Cannot locate resource from 'ms-appx:///Microsoft.UI.Xaml/Themes/themeresources.xaml'` | 没有 .xaml 文件时 `dotnet publish` 不复制本项目的 `PastePlus.pri`。csproj 里的 `PublishProjectPri` 目标负责补上 |
| Native AOT 下 `(Style)Application.Current.Resources[...]` 抛 `InvalidCastException` | 原生创建的对象在 AOT 下只投影成 `DependencyObject`。用 `.As<T>()`（`WindowChrome.Style`）；托管代码自己 `new` 出来的对象强转没问题 |
| WinAppSDK 2.6.4 里没有 `TitleBarTheme` | 标题栏深浅色用 DWM `DWMWA_USE_IMMERSIVE_DARK_MODE`（`WindowHelper.UseDarkTitleBar`），并在 `ActualThemeChanged` 时同步 |
| 设定的窗口高度放不下内容，底边被裁 | 系统边框会占客户区。按 `AppWindow.Size - AppWindow.ClientSize` 补足（`HistoryWindow.PlaceOnCursorDisplay`） |
| 发布目录 195 MB | 元包 `Microsoft.WindowsAppSDK` 会带进 AI / ML / Search / Widgets。只引用 `Microsoft.WindowsAppSDK.WinUI`；`CopyOutputSymbolsToPublishDirectory=false` 去掉 PDB |
| macOS 上编译检查报“需要引用 Microsoft.WindowsAppSDK.Runtime” | 非 Windows 上 `WindowsAppSDKSelfContained=false`，csproj 里只在非 Windows 条件下引用 Runtime 包，不影响 Windows 发布 |
| 透明背景画成黑色、创建系统 Compositor 失败 | WinUI 的队列是 `Microsoft.UI.Dispatching`，还需创建并保留 `Windows.System.DispatcherQueue`；透明画刷配合屏幕外空区域的 DWM blur-behind 才能逐像素合成 |
| 图片拖放在 `SetStorageItems` 抛 `Failed to create a CCW` | 集合表达式、显式数组和 `List<IStorageItem>` 在当前配置下都无法封送；本阶段直接用 `SetBitmap(RandomAccessStreamReference.CreateFromFile(file))` 提供位图，不附带文件列表 |
| `DisplayArea.FindAll().Select(...)` 枚举抛 `InvalidCastException` | 当前 WinRT 集合枚举投影不可用，用 `Count` 和索引读取显示器，不经 LINQ 枚举原生集合 |
| `FileSavePicker.FileTypeChoices.Add` 在 AOT 下无法为 `List<string>` 创建 CCW | 截图第一阶段直接写系统下载目录，文件名包含时间和 UUID，并用 `CreateNew` 防止覆盖 |
| 从隐藏托盘打开后粘贴目标变成系统托盘 | Windows 11 隐藏图标窗口类名为 `TopLevelWindowForOverflowXamlIsland`，与旧 `NotifyIconOverflowWindow` 一起排除，沿用之前激活的外部应用 |
| 按 Esc 取消拖放后反而模拟粘贴 | 系统拖放循环会消费 `GetAsyncKeyState` 的低位；只在拖拽期间装低级键盘钩子记录 Esc，结束即卸载；面板的 Esc 快捷键在拖拽期间也不执行关闭 |
| 0.9.2 双击即弹「启动失败：Index was outside the bounds of the array」 | 筛选列表加了一项，平行的颜色数组没跟着加（`HistoryWindow.BuildFilters`）。这类只在界面创建时才会触发的错误，macOS 上编译和单元测试都发现不了；x64 workflow 的冒烟测试会安装并启动一次，看 20 秒后进程是否还在、日志有无 `[ERROR]` |
| Velopack `Setup.exe --installto` 指向非空目录时，把整个目录改名后替换 | 安装程序只交出空目录、不存在的目录或已有的 PastePlus 安装目录；选中整个盘或有其他文件的文件夹时在里面建 `PastePlus` 子文件夹（`FolderLocations.Resolve`） |
| 晾衣架等透明窗口底色不透明（白 / 黑），阴影在窗口区域边缘被截断 | 只用 DWM blur-behind 在部分机器上无效。第一次显示前加 `WS_EX_LAYERED`、**不要**调用 `SetLayeredWindowAttributes`，再配透明 SystemBackdrop（`FloatingWindow.Prepare`） |
| 阴影在元素边缘被生硬切断 / 出现深色矩形 | 把 `RoundedShadow` 的 LayerVisual 放大到元素外会把整块范围画成深色矩形，不要这样做；透明分层窗口里合成阴影也会画成深色块，那类窗口（晾衣架）不加阴影 |
| 晾衣架格子被移除后仍可能收到入场 / 指针回调 | 入场计时器用 `UiTimer` 并退订，移除前停止 Composition 动画，后续指针回调不再启动动画；筛选刷新重建格子，同查询重开才复用整排。连续 Tab 的用户闪退仍待 Windows 回归确认 |
| 无边框 WinUI 窗口客户区比窗口小 6px，全屏遮罩里的冻结画面错位、边缘一圈白框 | OverlappedPresenter 保留 3px `WS_DLGFRAME`，改样式会被改回。全屏遮罩把窗口外扩让客户区盖住屏幕；小浮窗用窗口区域裁掉细框 |
| 1080p 截图贴图后文字比屏幕略糊，PNG 尺寸却正确 | 原始尺寸贴图仍按工作区缩小；全屏选区 + 默认留白 + 任务栏会让 100% 变成约 91.49%。截图贴图初始始终保留原始像素，超出的部分允许拖动；历史预览才自动适配工作区。图片直接用 `Image` 填充目标像素矩形，避免在原始像素与有效像素之间再套 `Viewbox` |
| 录出的 MP4 上下颠倒 | Media Foundation 把未压缩 RGB 帧当作自下而上。输入类型设正的 `MF_MT_DEFAULT_STRIDE`（宽 × 4）声明自上而下，不用再翻转像素（`MediaWriter`），MediaChecks 有方向检查 |
| 连续截图后私有内存一直涨（每次约 1.5 MB，闲置不回落） | WinUI 每新建、关闭一个窗口都会留下一些原生内存。截图遮罩改成每块屏幕一个隐藏复用的宿主窗口（`CaptureHost`），截图状态仍每次新建；宿主按屏幕位置和 DPI 配对复用，不让隐藏窗口换到缩放不同的屏幕 |
| CI 截图里看不到录屏浮条、倒计时和选区框 | 它们设置了 `WDA_EXCLUDEFROMCAPTURE`，截屏同样截不到；CI 设置 `PASTEPLUS_CAPTURE_VISIBLE=1` 跳过排除 |
| PowerShell 7 的 `Start-Process -Wait` 一直不返回 | 它会等整个进程树，Velopack 装完启动的 PastePlus 不会退出。用 `-PassThru` 再 `WaitForExit(毫秒)` |
| Windows 11 23H2（22631）等系统启动即崩：`AppWindow.IsShownInSwitchers` 抛 `NotImplementedException`（`SetShownInSwitchers failed.`） | WinAppSDK 2.6.4 的 `AppWindow.IsShownInSwitchers` 在旧版 Windows 上可能返回 `E_NOTIMPL`。统一收口到 `WindowChrome.HideFromSwitchers`：首次失败捕获异常并缓存降级标记，回退到 Win32 `WindowHelper.HideFromSwitchers`（加 `WS_EX_TOOLWINDOW`、去 `WS_EX_APPWINDOW` 并 `SWP_FRAMECHANGED`） |

### Win32 / 系统行为

| 现象 | 原因与做法 |
| :--- | :--- |
| 截图遮罩盖住全屏时，UIA `ElementFromPoint` 只能取到遮罩自己 | 按坐标找元素的 API 都先走 `WindowFromPoint`。改为用截图前的窗口快照找目标 HWND，再 `ElementFromHandleBuildCache` + `FindAllBuildCache`（CacheRequest 批量取 BoundingRectangle / ControlType / IsOffscreen，一个容器一次往返），结果写进会话空间缓存 `CaptureSpatialIndex`；UIA 拿不到树时退回 `AccessibleObjectFromWindow` + `accHitTest`（`CaptureElementDetector`）。跨进程调用放在 3 条按进程分派的 MTA 后台线程，UIA 连接 / 事务超时 150ms，MSAA 单次调用超 150ms 用 `CoCancelCall`，整次超 1.2s 丢弃线程并临时跳过该进程。CsWin32 `allowMarshaling:false` 生成的 UIA 结构体指针不经封送，AOT 安全；用到的方法要写进 `NativeMethods.json` 的 `preserveSigMethods` |
| 开机自启后、或设置窗口开着时，快捷键呼出的面板拿不到键盘焦点，输入落在原窗口 | 前台锁拒绝激活。`WindowHelper.BringToForeground`：失败时临时 `AttachThreadInput` 到前台线程再 `SetForegroundWindow` |
| 托盘气泡通知完全看不到 | 勿扰 / 专注模式下旧式 `NIF_INFO` 气泡直接被丢弃。改用 `AppNotificationManager`：**必须先订阅 `NotificationInvoked` 再 `Register`**；卸载钩子里 `UnregisterAll` |
| 全新系统上更新签名校验失败（`libsodium` 加载不了） | NSec 的 libsodium.dll 依赖 VC++ 运行库。已换成纯托管的 BouncyCastle（密钥格式不变，有 RFC 8032 测试向量） |
| 开机自启开关在 Debug 版和发布版显示不一致 | 判断依据是 Run 项里的 exe 路径。测试时两个 exe 混用会残留 Run 项，注意清理 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\PastePlus` |
| CsWin32 生成的 `IDXGIOutputDuplication.AcquireNextFrame` 一超时就抛异常 | `allowMarshaling:false` 下返回 HRESULT 的方法默认失败即抛。需要自己判断返回值的方法写进 `NativeMethods.json` 的 `comInterop.preserveSigMethods` |
| 桌面复制在 CI runner、远程桌面、UAC 安全桌面或显卡重置时不可用 / 中途失效（`ACCESS_LOST`） | 先用 GDI 抓第一帧（桌面复制在画面变化前拿不到帧）；创建失败或连续失败几次，本次录屏整段改用 GDI（`ScreenGrabber`），录制不中断 |
| 硬件 H.264 编码器能创建，写第一帧时失败 | 部分显卡驱动 / 没有显卡的机器上会这样。第一帧失败就关掉写入器，改用软件编码器重建（`ScreenRecorder`） |
| 录屏声音比画面早 / 晚几百毫秒 | 音频时间轴的起点要和画面时钟同一刻定下：打开声卡、编码器都要时间，起点早于画面时钟就会整段错位。`_audioOrigin` 在画面时钟启动时才设，之前到达的音频包丢掉 |
| 低级键盘 / 鼠标钩子线程偶发 `ObjectDisposedException` | 钩子线程启动慢时会晚于 `Dispose` 才 `Set` 就绪信号。`ManualResetEventSlim` 不释放（`InputMonitor`、`AudioCapture`） |
| 读 GIF 像素颜色通道错位 | `BitmapDecoder.GetPixelDataAsync()` 不指定格式时 GIF 返回 RGBA。读像素时显式要 `BitmapPixelFormat.Bgra8`（MediaChecks） |

### 离线 OCR（lw.PPOCR.C）

| 现象 | 原因与做法 |
| :--- | :--- |
| 建完引擎后一调用就 `0xC0000005` 访问冲突 | 缓冲容量没问引擎：`lw_ocr_info_init` **只填 `struct_size`**，`max_line_capacity` / `max_text_capacity` 必须再调 `lw_ocr_get_info` 取；拿 0 当容量去分配，引擎会直接越界写。现在 `TryCreate` 里取不到有效容量就判失败，不硬跑 |
| 同上，另一种踩法 | `lw_ocr_info_init` 的签名只有 `lw_ocr_info*` 一个参数。C# 委托多写一个 `nint ocr` 会让后续参数整体错位，同样表现为访问冲突。核对签名以发布包里的 `examples/csharp-common/NativeOcr.cs` 为准 |
| 程序目录里塞了一百多个 `api-ms-win-*.dll` 和 `ucrtbase.dll` | 上游 zip 的 `bin` 目录是整套 MSVC 运行库，这些是系统组件，拷进程序目录会和系统那份冲突。只按白名单拷 `lw_ppocr_c.dll` + `msvcp140*` / `vcruntime140*` / `concrt140` |
| GitHub 直连下载断流 | 依次试 `gh-proxy.com` / `ghfast.top` / `ghproxy.net` 前缀，最后才回落原始地址；下载完校验 zip 头（`PK\x03\x04`）与尾部 `PK\x05\x06`，1 MB 以下的当作错误页丢弃 |
| 下载很慢，卡在个位数百分比 | 镜像之间速度能差四五倍（实测同一时刻 gh-proxy 0.20 MB/s、ghproxy.net 0.05 MB/s、GitHub 直连 0.04 MB/s），固定顺序「能通就用到底」会一直卡在最慢的那个。现在先让每个候选各下最多 512 KB / 2 秒做测速，按实测速度排序再下；按钮上同时显示百分比与 MB/s，便于判断是真慢还是卡死。并行多连接实测反而更差（0.09 vs 0.20 MB/s），不要加 |
| 下载速度只有几十 KB/s，但浏览器/命令行很快 | .NET 的 `HttpClient` **默认不读 Windows 系统代理**（IE 设置里 ProxyEnable=1 也照样直连）。现在显式解析：先环境变量 `HTTPS_PROXY`/`HTTP_PROXY`/`ALL_PROXY`，没有再用 `WebRequest.GetSystemWebProxy()`，两者都没有才直连。实测同一时刻走代理 168 KB/s、直连 46 KB/s |
| 识别出 9 行，结果对话框只显示第一行 | `TextBox` 的 `AcceptsReturn` 与 `Text` **赋值顺序敏感**：先赋带换行的 `Text`、后开 `AcceptsReturn`，第一个换行之后的内容会被丢掉（[microsoft-ui-xaml#10956](https://github.com/microsoft/microsoft-ui-xaml/issues/10956)）。对象初始化器里必须把 `AcceptsReturn` 写在 `Text` 前面。`UtilitiesWindow` 的待办详情输入框有同样的写法，一并改了 |
| 识别结果"能认出来但错得很多"（`A.bout`、`推理里运行时`、`Tinw/Small`） | 上游是 `lw_ocr_run_bgr_u8`，只吃 **3 通道 BGR**；直接送 4 通道 BGRA 不报错、但引擎按 3 字节步进读像素，整幅图错位。同一张图（395×305）实测相似度 73.8% → 转成 BGR 后 **97.9%（轻量档，62 ms）**。`PpOcrEngine.Recognize` 现在统一在内部把 BGRA 转 BGR（`stride = width * 3`），调用方仍传 BGRA。另测 2× 放大只得 98.5%，却把耗时从 62 ms 拉到 78 ms、内存翻倍，暂不默认开启 |

### 工程约定

- 部分 .cs 文件带 UTF-8 BOM，部分不带：用脚本改文件时保持原样，不要统一加或去。
- ARM64 机器上编译运行加 `-p:Platform=ARM64`（csproj 会据此选 `win-arm64`）。
- Native AOT 需要 VS Build Tools 的 C++ 工具（ARM64 要勾 ARM64 生成工具）。

---
