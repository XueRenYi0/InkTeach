# 目录树（自动生成，勿手改）

> 生成：2026-12-31 ／ 脚本：`tools/gen-tree-map.ps1`
> 用途：目录 = 功能域、文件名 = 功能块；先看树定位目录，再看行数决定读哪一段。
> 语义导航（“某个需求该看哪 1–2 个文件”）看 `docs/module-map.md`；段落行号看 `docs/section-map.md`。


    **InkEngine/Ai/**
      - `AiApiSettings.cs` 37 行
      - `AiApiUi.cs` 189 行
      - `AiCard.cs` 2,652 行 — AI 题卡：题干/答案/图形/交互。
      - `AiHttpClient.cs` 321 行 — 统一 AI HTTP 客户端底座：手写 OpenAI 兼容请求体、自动关思考、超时重试、内容与 JSON 抽取。
      - `AiPlotClient.cs` 294 行
      - `AiPlotMapper.cs` 542 行 — AI 作图原生映射器：把 PlotSpec 直接转换为 v11.3 原生数学对象（CustomFunc / 圆锥曲线 / Solid2 / …
      - `AiQuestionClient.cs` 335 行
      - `AiRegistry.cs` 221 行 — AI 独立模块能力注册底座（动作元数据 / 菜单项 / 默认动作）与当前默认动作记忆状态。
      - `AiTeachingClient.cs` 228 行 — 教学高阶 AI 能力客户端：原图配图坐标提取与纯内存 BGRA 裁切、同类变式题生成、分步讲题/批改找错。
      - `OcrClient.cs` 543 行 — OCR 客户端：图片 → 逐行文字（OpenAI 兼容）。
      - `OcrProviders.cs` 417 行
      - `OcrText.cs` 148 行

    **InkEngine/Classroom/**
      - `Classroom.cs` 1,476 行 — 计时卡：几何、状态、指针；引擎侧的课堂接线也在这里。
      - `ClassroomDraw.cs` 721 行 — 课堂窗绘制：卡片/按钮/名牌/环/分段表。
      - `ClassroomTools.cs` 141 行 — 课堂工具的总成：计时卡 + 点名卡，两张卡共用的穿透开关、接输入小窗和对引擎的接口。
      - `NoiseAudioCapture.cs` 520 行 — 课堂实时分贝仪音频采集器：纯内存零落盘，WASAPI 共享模式主后端 + winmm 兜底，一阶 150Hz 高通 + 50ms RMS 能…
      - `NoiseClassProfileDialog.cs` 273 行 — 班级与大考原生轻量 Win32 模态设置对话框：班级名 / 大考倒计时开关 / 考试名称与四个一键预设 / 日期实时校验预览 / 破境小约定…
      - `NoiseCultivation.cs` 587 行 — V5 九境长线修仙成长：九境表、灵气换算、只进不退学年档案、考前冲刺与 9 成就勋章、5 秒二次防误触封存、一键恢复续修与 NativeAO…
      - `NoiseCultivationRender.cs` 434 行 — 九境境界年谱第 3 页签与流金破境铭牌渲染：修为名片/周期切换/历届年谱续修/执教汇总/5 秒防误触封存按钮（独立 Direct2D 资源）
      - `NoiseMeterEffects.cs` 552 行 — 课堂自习系统 2.0 全屏视觉特效：四边红光暗角、电影感玄金暗幕、真尖瓣三花聚顶史诗特效与五气朝元共享基础设施（零每帧堆分配）。
      - `NoiseMeterFiveVfx.cs` 384 行 — 课堂自习系统 2.0 史诗级「五气朝元」Direct2D 特效渲染器：五行双环星轨阵、木火土金水灵印、20 段霓虹彗星螺旋与太极冲击波。
      - `NoiseMeterLayout.cs` 564 行 — 课堂实时分贝仪纯几何排版与命中：统一尺寸徽章、352u 双档弹层（极简分贝无页签纯监测+纯励志壁纸 / 自习修仙完整 3 页签与三花五气二选…
      - `NoiseMeterLogic.cs` 789 行 — 课堂实时分贝仪纯逻辑状态机（V5）：三区滞回、5s 漏桶蓄能、一键校准、宽容改错分级能量、晚自习作息循环、末段冲刺、战报采样与结算文案
      - `NoiseMeterRender.cs` 661 行 — 课堂自习系统 Direct2D 徽章渲染器：宝石级呼吸灯珠徽章、宝石光晕卡片、微型三花/五气，并将弹层渲染委托给 NoisePopoverR…
      - `NoiseMeterSession.cs` 788 行 — 课堂实时分贝仪会话控制器：生命周期、偏好持久化、主循环调度、三接输入小窗、徽章/弹层/壁纸底栏指针交互（组合逻辑/渲染/特效/壁纸）。
      - `NoiseMeterWallpaper.cs` 779 行 — 自习修仙纯矢量 GPU 壁纸：28 条高中励志语录、4 套离屏位图缓存背景、动态大时钟/名言前景与 4 钮穿透底栏
      - `NoisePopoverRender.cs` 586 行 — 课堂自习系统 352u 高清晰分组卡片弹层 Direct2D 渲染器：分段页签栏、分组卡片、状态点开关胶囊、一体化步进条、× 仅收起与底栏退…
      - `NoiseSoundSynth.cs` 641 行 — 自习修仙 2.0 电影级 44.1kHz 立体声物理建模音效合成器与 winmm 异步播放：Karplus-Strong 古筝刮奏、气旋扫频…
      - `NoiseStudyExtras.cs` 476 行 — 自习修仙 V5 纯逻辑扩展：9 枚高中成就勋章目录、智能考前冲刺加速、全程分贝心电图采样器与本节静修战报（零 Win32/D2D 依赖）
      - `NoiseWallpaperVfx.cs` 590 行 — 自习修仙 V5 壁纸动态伴生特效（四主题星象/流萤/灵尘/极光）、顶部状态集群胶囊、破境约定、课间 90 点分贝心电图战报卡与穿透态关闭键接…
      - `RollCall.cs` 718 行 — 点名卡：几何、名单、不重复池、滚动动画、指针。

    **InkEngine/Core/**
      - `BackgroundSaver.cs` 221 行
      - `BoardHistory.cs` 189 行
      - `Engine.cs` 3,471 行 — 引擎核心状态、自动存档、板书历史、主循环字段（主文件）。
      - `Engine.Host.cs` 4,396 行 — 启动、消息循环、窗口过程（WndProc）。
      - `Engine.Selection.Beautify.cs` 163 行 — 选中图片的本地美化（应用/回退）。
      - `Engine.Selection.cs` 796 行 — 选择手势 / 统一上下文面板交互（开关、下拉、更多溢出、立体面板动作与撤销）。
      - `Engine.Selection.Gesture.cs` 1,906 行 — 框选/套索/拖动/对齐吸附/美化入口。
      - `Engine.Selection.Vertex.cs` 2,304 行 — 图形端点编辑：起手/拖动/吸附/读数/提交。
      - `Engine.SelectionBar.Actions.cs` 371 行 — 操作条按钮动作分发（RunBarAction / RunBarButton）。
      - `Engine.SelectionBar.cs` 776 行 — 选中操作条的状态与动作：颜色/粗细/线型/锁定/层级/取色器/菜单。
      - `FuncExprEditorHost.cs` 322 行 — 自定义函数一体化公式编辑器引擎交互宿主（非 partial）：打开/关闭/提交、浮层槽位点击、实体键盘直通（WM_KEYDOWN / WM_…
      - `InkFile.cs` 605 行 — .inkb 的保存 / 打开：异步读盘与解析（按代作废）、打开前备份与轮转、界面命令接线。
      - `InkHistory.cs` 132 行
      - `InkSerializer.cs` 1,204 行 — .inkb 序列化：笔画/图像/块格式。
      - `IOverlayHost.cs` 18 行 — 从引擎里拆出去的功能（回放、课堂卡片）共同要借的几样东西。
      - `Model.EditActions.cs` 1,630 行 — 撤销/重做动作（Add/Remove/Erase/Transform/SetProp 等）。
      - `Model.InkDocument.cs` 2,200 行 — 文档/页/槽/撤销栈/空间索引。
      - `Model.LaserTrail.cs` 185 行 — 激光笔轨迹（淡出、采样）。
      - `Model.Stroke.Axis2.cs` 306 行 — 独立平面坐标系 2.0 与智能数轴的模型辅助：字段复用映射、刻度/格距/区间几何、规范读数文案。
      - `Model.Stroke.cs` 1,255 行 — Stroke 核心：点、颜色、粗细、变换、几何入口（含 InkPiece 嵌套类）。
      - `Model.Stroke.Curves.cs` 1,831 行 — 坐标系/数轴/四种曲线的几何构建。
      - `Model.Stroke.ElemFunc.cs` 319 行 — 初等函数（反比例/指数/对数/幂函数）的持久字段同步、几何/熔墨分片与渲染入口。
      - `Model.Stroke.PlaneGeom2.cs` 561 行 — 平面几何 2.0（三角形 / 圆）：纯解析几何（三边 / 三心 / 四线 / 两圆、切线 / 垂径 / 圆周角）、规整动作、辅助开关与手柄参…
      - `Model.Stroke.Solid2.cs` 1,612 行 — 立体几何第二阶段：辅助几何（高线 / 对角线 / 外接球 / 轴截面 / 截面圆）、贴右母线展开与圆心角手柄、三棱锥高考 4 构型与自由四顶…
      - `Model.Stroke.Solids.cs` 1,025 行 — 立体图形（圆柱/圆锥/球/棱柱等）的几何构建；三棱锥自由四顶点与凸包实虚棱消隐。
      - `Model.Stroke.Tangent.cs` 3,325 行 — 正切曲线的几何构建。
      - `Model.Stroke.UnitCircle.cs` 385 行 — 高中「单位圆（三角函数线）」：终边角 / 特殊角吸附与根式读数、正弦线 / 余弦线 / 正切线解析几何、持久开关映射与辅助外接。
      - `Model.Types.cs` 995 行 — Tool / StrokeKind / CurveAxis / RectF / InkPoint 等基础类型。
      - `NoteSourceIdentity.cs` 320 行 — 笔记缓存的源文件身份：路径相同但文件被换掉时，拒绝继承旧笔记。
      - `NoteStore.cs` 216 行 — 笔记仓库：PPT 批注和文档批注共用的落盘规则（目录、认源文件、归档、读写删、没读进来的保护）。
      - `ProfileSwitch.cs` 77 行 — 单实例 Profile 交接协议（WM_COPYDATA magic/负载校验）与运行时切换安全门（纯逻辑）。
      - `Recovery.cs` 184 行
      - `Selection.cs` 4,439 行 — 选择框、手柄、变换矩阵、紧框与命中。
      - `Settings.cs` 372 行
      - `SpatialGrid.cs` 109 行
      - `StartupArgs.cs` 171 行 — 启动参数解析：把 `string[] args` 变成一组**纯值结论**（mode / 开关 / 语言 / Profile / 路径覆盖）…
      - `StartupTrace.cs` 144 行 — 启动分阶段计时：记录 Run() 各阶段的墙钟耗时，供 --report / 日志排查"启动慢在哪"。
      - `TempRoot.cs` 105 行 — 可写临时目录解析：%TEMP% 不可写时自动退到程序数据目录 / 工作目录。
      - `ToolNames.cs` 68 行
      - `UnreadableNotes.cs` 62 行 — 没读进来的笔记文件：登记、禁止覆盖和删除；要写新内容或老师清空时先把原文件挪到一边。
      - `UserDataPaths.cs` 109 行 — 统一用户数据根目录：系统盘兼容旧 AppData，非系统盘安装随程序保存，支持启动参数覆盖。

    **InkEngine/Doc/**
      - `BoardPanBounds.cs` 30 行 — 白板/文档拖页的纯数学夹紧判据：位移阈值、横向解锁倍率、惯性停轴判定。
      - `DocImageSource.cs` 292 行
      - `DocImport.cs` 1,006 行 — 文档导入与文档页空间：打开图片 / PDF / PPT、批注读回、关文档回收。
      - `DocImport.Pan.cs` 797 行 — 文档「手掌」拖页 + 双指捏合缩放 / 放大后平移 / 触控板捏合缩放（文档相机）。
      - `DocMemory.cs` 86 行
      - `DocPages.cs` 690 行 — 文档页底层：页配方、惰性生成、视口窗口回收；缩放只记相机倍率（页位图恒 1×）。
      - `DocPanFling.cs` 167 行 — PDF 手模式下拖动松手后的滑动惯性（12 槽采样 + 指数衰减，参数对齐 UiTouchFling）。
      - `DocPatch.cs` 796 行 — PDF 页的**视口高清补丁**：1× 整页底图之上，只为可见区域渲一块设备分辨率小图（单 worker、单在飞、落稳 120ms）。
      - `DocResume.cs` 342 行 — 文档「上次看到第 N 页」恢复提示：读写位置、卡片命中、继续/从头、落盘节流。
      - `DocResumeLayout.cs` 97 行 — 文档恢复提示卡的几何：卡片 / 两行字 / 两个按钮的矩形（画与命中同一份）。
      - `DocResumeStore.cs` 134 行 — 文档「上次看到第几页」的落盘：一文档一目录一小文本文件（跨会话恢复用）。
      - `DocStore.cs` 258 行
      - `Pdfium.cs` 563 行

    **InkEngine/DocCam/**
      - `CamControls.cs` 211 行 — UVC 相机属性控制（亮度/对比度/饱和度/曝光等）——能力探测 + 读写，全部经 IAMVideoProcAmp / IAMCameraC…
      - `DocCamCamera.cs` 985 行 — 内嵌视频展台的纯 Windows Media Foundation 采集器（NativeAOT 零反射 COM 封装，异步秒开与毫秒级强退释…
      - `DocCamFilters.cs` 587 行 — 内嵌视频展台的图像处理 / 滤镜增强 / 旋转镜像 / 多屏拼图合成与零依赖 PNG 编码。
      - `DocCamIconHook.cs` 26 行 — 让宿主界面（InkUi）把主图标表注入展台渲染器的挂钩。
      - `DocCamIcons.cs` 105 行 — 展台底栏的图标出口：优先走宿主统一图标表（IconAtlas），只补上游没有的几张。
      - `DocCamRender.cs` 1,434 行 — 内嵌视频展台的希沃大屏高对比 Direct2D 渲染器：实时多屏画面底图、贴底三段条（与主条间隔 20dp）、白色设置浮窗与右侧全高抽屉。
      - `DocCamSession.cs` 1,696 行 — 内嵌视频展台会话控制：与 InkEngine 页槽/输入/撤销/白板协同，管理异步摄像头、延时倒计时与相册状态。

    **InkEngine/Export/**
      - `ClipboardImage.cs` 239 行
      - `ClipboardInk.cs` 135 行
      - `ClipboardText.cs` 59 行
      - `Export.cs` 1,379 行 — 导出格式表：PNG/JPEG/BMP 与编码器选择。
      - `ImageData.cs` 264 行
      - `ImageFile.cs` 263 行
      - `PdfCleanBase.cs` 82 行 — 导出 PDF 的“干净底页”回读：解到临时文件，供回编时渲染（避免压平层与可编辑层叠加）。
      - `PdfExport.Bleed.cs` 84 行 — PDF 导出页外墨迹：把页面 MediaBox / CropBox 扩到能装下页边的圈画与批注。
      - `PdfExport.cs` 729 行 — 带批注 PDF 导出：原 PDF 矢量页 + 墨迹高清层 + 内嵌可回编笔记包。
      - `PdfExport.Flatten.cs` 118 行 — 图片模式（压平只读）PDF 导出：每页原页 + 墨迹合成 JPEG。
      - `PdfExport.Vector.cs` 233 行 — PDF 导出的矢量墨迹：等宽描边 / 变宽单条轮廓 + 半圆端帽。
      - `PdfExportRangeDialog.cs` 390 行 — 「导出批注 PDF」的范围/清晰度小对话框（原生模态框，不占主界面图标位）。
      - `PdfInkRuns.cs` 45 行 — PDF 矢量笔迹的“可见点段”：按像素橡皮擦区间切段（参数 = 点序号）。
      - `PdfNotePackage.cs` 162 行 — 导出 PDF 内嵌的“可回编笔记包”格式：manifest + notes 两个附件。
      - `PhotoBeautify.cs` 345 行
      - `ScreenCapture.cs` 106 行

    **InkEngine/Input/**
      - `CurveFit.cs` 88 行
      - `DwellAssist.cs` 137 行
      - `Engine.Capture.cs` 772 行 — 截图状态、确认/取消、手柄与读数 + 定格（钉住笔迹）状态。
      - `Engine.Clipboard.cs` 550 行
      - `Engine.Input.cs` 2,599 行 — 指针输入、停顿成型、动态橡皮。
      - `Engine.TouchGestures.cs` 1,221 行 — 触摸手势：单指/双指/三指/长按/惯性。
      - `GoogleInkSlidingWindow.cs` 670 行 — Google Ink 滑动窗口输入。
      - `InkModel.cs` 285 行
      - `InkModelProbe.cs` 278 行
      - `InkStrokeModeler.cs` 1,321 行 — ink-stroke-modeler 1:1 移植（笔迹模型）。
      - `InputBlackBox.cs` 76 行
      - `InputDeliveryStats.cs` 85 行 — 统计"喂进引擎的点"到底是怎么投递的：同一批里时标是否相同、连批有多长。
      - `InputPrecision.cs` 75 行
      - `MotionProbe.cs` 589 行
      - `PalmDetector.cs` 77 行 — 手掌尺寸判定：手指基线自适应 + "多宽算手掌"。主界面与视频展台共用同一套。
      - `PenInput.cs` 173 行
      - `PointerInput.cs` 338 行
      - `PressureSim.cs` 306 行
      - `SmoothProbe.cs` 313 行
      - `StrokeMotion.cs` 846 行 — 笔迹运动模型对照台（M0–M7）。
      - `StrokeSimplifier.cs` 215 行 — 抬笔时的三段式无损点抽稀：首段冻结 + 尾段绝对冻结（保笔锋）+ 中段超保守 RDP。
      - `StrokeSmoothing.cs` 538 行
      - `Touch.cs` 524 行
      - `TouchGesturePrefs.cs` 275 行 — Profile 手势 / 滚轮偏好（gestures.* / input.wheel.*）与旧 touch.* 键 → TouchGestu…
      - `TouchStats.cs` 135 行
      - `WpfInkFit.cs` 599 行

    **InkEngine/Platform/**
      - `AssistiveDot.cs` 306 行 — 常驻半透明悬浮呼出圆点（小白点）几何、停靠吸附、8 扇区配置持有与穿透输入小窗管理。
      - `AutoStart.cs` 196 行
      - `Backup.cs` 455 行
      - `ConfigTransfer.cs` 477 行 — 轻量配置的导出与导入（.inkconfig.json）：工具栏 Profile、快捷键、外观/书写/呼出盘偏好，不含板书、课件批注、名单与 …
      - `DesktopShortcuts.cs` 245 行 — NativeAOT 零反射创建/移除桌面快捷方式（主程序 / 白板 / 视频展台，纯 COM IShellLinkW + IPersistF…
      - `DiagLog.cs` 1,295 行 — 运行日志、设备卡、日志上传同意。
      - `Engine.Hotkey.cs` 744 行 — 热键处理：WM_HOTKEY → 动作。
      - `Engine.Keyboard.cs` 766 行 — 键盘模式与键盘手势：工具键、色带键、滚轮/↑↓ 视野平移。
      - `Engine.Radial.cs` 799 行 — 呼出盘：按住/划向扇区/松手（清屏格单击即清，可撤销）。
      - `Engine.Update.cs` 1,859 行 — 自动更新：检查/下载/换壳。
      - `EraserTelemetry.cs` 329 行
      - `FileOpenWith.cs` 139 行 — 把 InkTeach 注册到当前用户的“打开方式”和 PDF/PPT 右键菜单（不抢默认关联）。
      - `FramePressureValve.cs` 117 行 — 高压保险丝时间驱动状态机：连续慢帧 → 进入高压（收紧分块预算、暂停离屏预取），连续快帧/空闲 → 退出。
      - `GcLatency.cs` 123 行
      - `IdleMemoryTrimmer.cs` 168 行 — 空闲内存瘦身的时间驱动状态机（30s 轻度 / 穿透 5s / 90s 深度；任何活动重置）。
      - `KeyBindings.cs` 672 行 — 键位表、作用域、冲突检测、解析。
      - `Latency.cs` 216 行
      - `LogFeedback.cs` 92 行
      - `Native.cs` 1,842 行 — Win32 P/Invoke 集合。
      - `Privacy.cs` 62 行
      - `ProfileEditorLauncher.cs` 86 行 — 独立界面配置编辑器（InkTeachProfileEditor.exe）的路径解析、--profiles 参数拼装与 fail-soft 启…
      - `RadialCatalog.cs` 183 行 — 8 扇区呼出盘动作目录、自定义配置序列化、盘心防裁切夹取与动作分发。
      - `RadialIconHook.cs` 15 行 — 让界面层（InkUi）把主栏统一图标绘制器（IconAtlas）注入呼出盘，确保主栏与呼出盘同源不分裂。
      - `SelfTestCancel.cs` 140 行
      - `ShortcutRouting.cs` 43 行 — 键盘输入路由的裸翻页键表与系统热键注册组（成功状态、限频重试、注销）。
      - `TaskbarFullscreen.cs` 149 行 — NativeAOT 零反射任务栏全屏登记（ITaskbarList2：AddTab / ActivateTab / MarkFullscre…
      - `Toast.cs` 52 行
      - `Tooltip.cs` 386 行
      - `TrayIcon.cs` 186 行 — 系统托盘图标（非课件时工具栏设为「仅 PPT 显示」时的兜底入口：临时呼出/收起、恢复常驻、打开设置、退出）。
      - `UiScale.cs` 63 行
      - `Update.cs` 1,004 行 — 自动更新：版本比较、清单解析、下载/换壳。
      - `UpdateInstall.cs` 382 行 — 安全更新：发布文件所有权、下载隔离、逐文件事务与回滚脚本。
      - `UpdateProbe.cs` 460 行
      - `UpdateSafety.cs` 231 行 — 自动更新目录安全判定（系统高危目录/白名单文件识别）、旧 .old-* 备份个人文件抢救与资源管理器刷新。
      - `WindowOpacityPresets.cs` 50 行
      - `WindowZOrderPolicy.cs` 124 行 — 覆盖层窗口 Z 序策略（纯逻辑）：白板/PDF/展台跟着「白板/PDF 窗口置顶」偏好走（默认开 = 强制置顶；关 = 普通窗口层礼让腾讯会…

    **InkEngine/Plugins/**
      - `PluginHost.cs` 651 行 — 宿主侧插件协调中心：目录合并、异步下载安装/卸载/导入与进程生命周期调度。
      - `PluginPaths.cs` 238 行 — 插件双目录发现（便携目录优先 + 用户目录）与路径安全校验。
      - `PluginProcessManager.cs` 218 行 — 独立进程插件（Sidecar）懒启动、命名管道连接管理与闲置休眠回收。
      - `PluginRegistry.cs` 792 行 — 插件清单拉取、SHA-256 校验下载、离线 zip 导入与安全解压卸载。
      - `PluginVersioning.cs` 153 行 — 插件版本归一化、更新判断与宿主兼容校验（旧 pdfium 的 migrated 清单也在这里兜底）。

    **InkEngine/Ppt/**
      - `BarLayout.cs` 634 行 — 界面浮动条中性布局契约（纯数据）与锚点几何求解（不依赖 InkUi/Tokens）。
      - `PageBarFade.cs` 77 行 — 翻页/缩放条待机半透明的纯状态机（42% 待机、淡入 120ms、淡出 240ms、悬停停留 1.2s、点击停留 2.0s）。
      - `PageEdge.cs` 159 行 — 屏幕左右边缘的整页翻页条：三格几何（上翻 / 页码 / 下翻）。几何与命中共用一份。
      - `PageEdgeBar.cs` 343 行 — 边缘翻页条的运行期状态：悬停高亮 + 穿透下的"接输入小窗"（左右各一块）。
      - `Ppt.cs` 3,399 行 — PPT 批注：放映联动、按页落盘、翻页。
      - `PptBar.cs` 661 行 — 合并翻页与缩放条几何（横/竖排热区、菜单/页号/缩放浮层定位）。
      - `PptComLate.cs` 412 行
      - `PptComSource.cs` 1,417 行 — PPT 放映联动：真实 COM 源（ROT / GetActiveObject / ViewType + 放映窗交叉验证）。
      - `PptLaunch.cs` 347 行
      - `PptLink.cs` 291 行

    **InkEngine/Prediction/**
      - `InkPredictorLinear.cs` 452 行

    **InkEngine/Rendering/**
      - `CanvasTiles.cs` 737 行 — 内容层分块光栅缓存：画布空间分块、脏区/补画、分帧预算、预取与淘汰。
      - `ConicGlyphs.cs` 1,247 行 — 统一上下文面板数学区的自绘图标（坐标系 / 渐近线 / 焦点三角形 / 焦点 / 准线 / 方向箭头）：只用 D2D 线段、圆与折线，不依赖…
      - `Cursors.cs` 505 行
      - `Engine.Cursor.cs` 891 行 — 光标形状与滚动条交互。
      - `Engine.UiBridge.cs` 1,545 行 — 引擎 ↔ 界面边界：IOverlayUi 命令转发。
      - `FloatingLayers.cs` 636 行 — 浮动图元登记表：画在内容层之上、不进分块缓存的每样东西，这一帧占窗口里哪几块。
      - `FuncAnalysisRenderer.cs` 356 行 — M4 自定义函数教学装饰层（Direct2D 独立渲染器，非 partial）：导函数 y=f'(x) 虚线叠加 / 零点极值点标注 / 水…
      - `GlyphFill.cs` 280 行
      - `Icons.Conic.cs` 11 行 — 统一上下文面板自绘图标里需要"面填充"的那几枚（24×24 路径数据，交给 SvgPath 解析；线描的走 ConicGlyphs 直接用 …
      - `Icons.Paths.cs` 142 行
      - `Icons.Radial.cs` 42 行 — 呼出盘自定义动作补充图标路径（图形/截屏/重做/白板/鼠标/文本/定格/上下翻）。
      - `LegacyOverlayLayer.cs` 74 行
      - `MultiMonitorSkip.cs` 400 行 — 多屏按窗跳帧：这一帧某扇覆盖窗口要不要 RenderFrame+Present 的纯判定、帧级事实收集、每窗一帧记忆。
      - `Overlay.Axis2.cs` 563 行 — 独立平面坐标系 2.0 / 智能数轴 / 空间直角坐标系的刻度、标签与坐标面装饰渲染（Direct2D 原生，无反射）。
      - `Overlay.Capture.cs` 884 行 — 截图取景框绘制：遮罩/准线/读数/手柄。
      - `Overlay.Content.cs` 793 行 — 内容层合成：分块光栅、相机变换、缩放合成、滚动条。
      - `Overlay.cs` 1,435 行 — 覆盖层主文件：窗口/初始化/生命周期。
      - `Overlay.Frame.cs` 1,979 行 — 覆盖层帧渲染：内容/界面/装饰合成。
      - `Overlay.NormalDist.cs` 236 行 — 概率统计「正态分布曲线」装饰层（Direct2D 原生）：3σ 三层递进阴影与轴下三层水平跨度指示线（68.3% / 95.4% / 99.…
      - `Overlay.PlaneGeom2.cs` 333 行 — 平面几何 2.0 辅助装饰层（Direct2D 原生）：三角形高线 / 中线与重心 / 角平分线 / 外接圆 / 内切圆 / 边角标注；圆 …
      - `Overlay.PptBar.BoardBg.cs` 115 行 — 白板 ☰ →「白板背景…」的二级浮层绘制（6 个板色 3×2 + 4 档底纹）。
      - `Overlay.PptBar.cs` 799 行 — PPT 条/回放条/滚动条绘制。
      - `Overlay.Radial.cs` 800 行 — 呼出盘绘制。
      - `Overlay.Readout.cs` 1,998 行 — 读数、收藏面板、滚动条、回放/PPT 条绘制。
      - `Overlay.SelectionBar.cs` 2,355 行 — 选中操作条/色板/字体/图层/菜单的绘制。
      - `Overlay.Solid2.cs` 499 行 — 立体几何辅助装饰层（Direct2D 原生）：高线 / 底面中心对角线 / 外接球 / 体对角线 / 面对角线 / 棱中点 / 轴截面 / …
      - `Overlay.Toast.cs` 370 行
      - `Overlay.Ui.cs` 2,340 行 — 界面层合成与界面位图上传。
      - `Overlay.UnitCircle.cs` 222 行 — 高中「单位圆（三角函数线）」装饰层（Direct2D 原生）：坐标轴箭头、角度小弧与标注、白边高对比动点 P、正弦线 MP / 余弦线 OM…
      - `Overlay.VertexLabels.cs` 32 行 — 一键顶点字母装饰层（Direct2D 原生）：按 VertexLabels 纯几何生成字母，SolidLabelAtCanvas 轻白底加粗…
      - `OverlayCoords.cs` 65 行 — 覆盖窗口的坐标换算（画布 ↔ 窗口 ↔ 屏幕）与窗口裁剪：纯数学、无状态，OverlayWindow 与单测共用。
      - `OverlayLayerManager.cs` 192 行
      - `OverlayLayerRegistration.cs` 279 行
      - `StrokeTaper.cs` 281 行 — 收笔笔锋（速度尖尾）：抬笔前末段快 → 笔画末端渐尖；慢 → 等宽。
      - `SvgPath.cs` 271 行
      - `Ui.cs` 2,322 行 — 界面接入契约：IOverlayUi / IEngineCommands / UiState。
      - `UiHost.cs` 398 行
      - `UiImageBytes.cs` 40 行
      - `WindowOpacityFx.cs` 96 行 — 窗口整体透明度的 DirectComposition 合成期状态（每个覆盖窗口一份）。

    **InkEngine/Replay/**
      - `Replay.cs` 299 行
      - `ReplaySession.cs` 276 行 — 回放会话：时间轴推进、影子文档、控制条输入。自己持有状态，只通过 IReplayHost 用引擎。

    **InkEngine/Shapes/**
      - `CollectionFingerprint.cs` 99 行
      - `ConicAuxGeometry.cs` 798 行 — 三件圆锥曲线试点的辅助几何（局部坐标系/准线/开关换向的纯数学），供渲染、熔墨、包围盒、面板共用。
      - `ConicDemo.cs` 299 行 — 三件圆锥曲线试点的“定义演示”纯数学与运行时辅助（状态推进/动点/读数/第二行几何）。
      - `ConicFocalChord.cs` 333 行 — 圆锥曲线（焦点椭圆 / 双曲线 / 抛物线）「焦点弦 / 中点弦」纯解析几何：过焦点作倾角 θ 的直线、求两交点 A/B 与中点 M、倾角吸…
      - `ConicPanelState.cs` 212 行 — 三件圆锥曲线统一上下文面板的运行时状态（下拉/悬停/缓存/脏区记忆，不存档、不进撤销）。
      - `CustomFuncExprDialog.cs` 376 行 — 自定义函数「编辑公式」原生轻量 Win32 模态对话框（单行输入 + 实时语法校验 + 5 个高三导数母图一键填充）。
      - `ElemFuncAnalysis.cs` 608 行 — M4 高三导数教学可视化纯数学核心：有效函数/导数求值、导函数采样（按 Stroke 引用 + Revision 惰性缓存）、零点/极值点自…
      - `ElemFuncAnalysis.Scan.cs` 358 行 — M4 水平穿线 y=m 求解 / 拖动手柄 / 吸附映射 / 读数格式化，以及临界点标签格式化与 Liang-Barsky 裁剪几何工具。
      - `ElemFuncBatch2.cs` 613 行 — 初等函数第二批（一次函数 / 二次函数 / 对勾函数）纯数学采样、精确裁剪、辅助线、关键点、手柄反解与解析式格式化。
      - `ElemFuncCompare.cs` 186 行 — 指数 / 对数「经典四线对比」与幂函数人教版「经典五线对比」纯数学：经典曲线采样、参照线与交点/共点、解析式与标签防重叠排布。
      - `ElemFuncCubic.cs` 389 行 — 三次函数 y = a(x − h)³ + p(x − h) + k（StrokeKind.CubicFunc）纯数学：拐点中心参数化、可见区…
      - `ElemFuncCustom.cs` 622 行 — 高三导数「自定义函数 y = f(x)」（StrokeKind.CustomFunc）纯数学：PlotExpression 解析缓存 + 隐…
      - `ElemFuncCustom.Parse.cs` 527 行 — 自定义函数解析与求值（partial）：自然写法预处理、Unicode 符号、竖线绝对值配对、无括号初等函数容错、指数尾包装、隐式乘号、参数…
      - `ElemFuncDemo.cs` 262 行 — 初等函数与正弦/余弦教学演示态的运行控制与旧版动点辅助：支持判定、进出、推进；统一描点/五点作图的样本与连线见 ElemFuncDemo.P…
      - `ElemFuncDemo.Plot.cs` 440 行 — 统一「描点作图 / 五点作图法」演示的纯数学：样本点表、三阶段进度、多支/多周期平滑连线与读数文案。
      - `ElemFuncGeometry.cs` 623 行 — 初等函数（反比例/指数/对数/幂函数）纯数学几何采样、严格裁剪、辅助层与解析式格式化。
      - `ElemFuncGeometry.Window.cs` 424 行 — 初等函数四向独立视野窗口 [minU,maxU]×[minV,maxV] 的坐标换算与 7 类函数精确采样裁剪。
      - `ElemFuncHandles.cs` 510 行 — 初等函数（反比例/指数/对数/幂函数）专属手柄位置的纯数学：控制点位置、拖动反解、经典档位吸附与胶囊读数文案。
      - `ElemFuncInterval.cs` 464 行 — 初等函数通用定义域区间 [x₁, x₂]：默认区间、区间内曲线高亮与最值标尺的纯数学求值，以及左右端点手柄反解与读数。
      - `ElemFuncNormal.cs` 265 行 — 概率统计「正态分布曲线」N(μ, σ²)（StrokeKind.NormalDist）纯数学：密度 / 导数 / Erf 精确概率、视觉纵轴…
      - `ElemFuncTangent.cs` 597 行 — 初等 / 三角函数的通用「动切线 & 斜率」：12 类函数的纯解析求导、定义域防护、默认切点、四向窗口严格裁剪、吸附与读数。
      - `ElemFuncTransform.cs` 528 行 — 初等 / 三角 / 自定义函数通用图像变换：f(ω(x−h)) / f(ωx−h)、A·f+k、关于轴翻折、整体/横坐标绝对值、原图残影、锐…
      - `ElemFuncTransform.Format.cs` 311 行 — 函数图像变换展示层（ElemFuncTransform 的 format 半部）：平移/竖直步长档位、三角 π/12 分数约分、方向文案、数…
      - `ElemFuncTrig.cs` 429 行 — 正弦 / 余弦 / 正切（StrokeKind.Sine/Cosine/Tangent）纯数学：四向窗口参数有效值、周期 / 正切多支精确采…
      - `ElemFuncWave.cs` 485 行 — 正弦型函数 y = A sin(ωx + φ) + B（StrokeKind.Wave）纯数学：参数有效值、四向窗口加密采样与上下精确裁剪、…
      - `Engine.Library.cs` 1,139 行 — 收藏库：面板开合/页签/分类/选择/落盘。
      - `Engine.Library.Input.cs` 1,054 行 — 收藏库指针输入：拖拽/整理/排序/页签拖动。
      - `Engine.Library.Layout.cs` 600 行 — 收藏面板插入/几何/尺寸/拖拽落位。
      - `Engine.Library.Menu.cs` 431 行 — 收藏库 ⋯ 菜单、过滤、滚动。
      - `Engine.Library.Pair.cs` 642 行 — 收藏库杂项：双支配对/隐藏配对/结束笔画。
      - `Engine.ShapeTools.cs` 2,176 行 — 图形工具：直线/矩形/椭圆/箭头/曲线绘制。
      - `FavoriteTransfer.cs` 149 行
      - `FigureParamBar.cs` 126 行
      - `FigureRenderer.cs` 188 行
      - `FuncExprEditorState.cs` 555 行 — 自定义函数一体化公式编辑器纯状态与编辑逻辑（零 UI / Win32 依赖）：选区/光标编辑、实时校验预览、4 组母图模板、最近使用历史（手…
      - `LibraryLayout.cs` 554 行
      - `MathTemplates.cs` 266 行 — 收藏库一键导入「初高中数学常用模板」：6 组课堂高价值原生 Stroke 组合，写入「数学模板」分类（自动指纹去重、不覆盖用户收藏）。
      - `PlotExpression.cs` 273 行
      - `PlotRenderer.cs` 59 行 — AI 作图数据模型（PlotSpec / PlotSeries / PlotConic）与无 Skia 渲染桩（ADR-006）。
      - `PlotSampling.cs` 335 行
      - `PlotSpecJson.cs` 465 行
      - `PointCloudRecognizer.cs` 403 行
      - `ShapeAnchorSnap.cs` 668 行 — 图形绘制期的几何吸附锚点：已有图形的顶点 / 圆心 / 中点 / 原点。
      - `ShapeAspectLock.cs` 30 行 — 图形绘制期的正比例约束：Shift 把矩形夹成正方形、椭圆夹成正圆。
      - `ShapeCatalog.cs` 142 行
      - `ShapeDefaultPrefs.cs` 272 行 — 图形默认样式偏好：按 StrokeKind 记住面板开关组合，落盘 shape-defaults.json（NativeAOT 零反射手写读…
      - `ShapeLibrary.cs` 826 行 — 收藏条目存储：.ink/.meta、分类、回收站、指纹去重。
      - `ShapePreview.cs` 247 行
      - `ShapeRecognize.cs` 4,325 行 — 一笔墨迹 → 图形识别（$P 点云 + 拟合 + 贴合判据）。
      - `ShapeRelationSnap.cs` 639 行 — 图形绘制 / 直线箭头端点拖动期的几何关系吸附：垂直垂足 / 垂线 / 相切 / 共线延长 / 平行。
      - `UnifiedShapePanel.Axis2.cs` 201 行 — 统一上下文面板的独立坐标系 2.0 / 智能数轴 / 空间直角坐标系扩展：条目目录、溢出项、标签与悬停提示。
      - `UnifiedShapePanel.cs` 1,055 行 — 三件圆锥曲线试点选中后的统一上下文面板：条目目录、数学区图标化 + 不常用项溢出收纳、布局/折行/定位/弹层几何与命中（绘制/命中/脏区同源…
      - `UnifiedShapePanel.CustomFunc.cs` 233 行 — 统一上下文面板的收官增强 2 扩展（自定义函数表达式）：主行 [坐标系][编辑公式][图像变换][更多] + 溢出 [切线/解析式/网格/区…
      - `UnifiedShapePanel.ElemFunc.cs` 412 行 — 统一上下文面板的初等函数扩展（条目目录、溢出项、下拉档位与最近档位索引），与主文件同属 UnifiedShapePanel。
      - `UnifiedShapePanel.FuncExprEditor.cs` 293 行 — 自定义函数一体化公式编辑器浮层：51 槽位枚举、布局与命中同源（384 逻辑宽、按钮 ≥36dp、8 列键盘每键 43×36dp）、键盘键帽…
      - `UnifiedShapePanel.FuncTransform.cs` 485 行 — 统一上下文面板「图像变换」单卡浮层：控件枚举、布局与命中同源（288 逻辑宽、槽位高 36）、当前状态与下一步值计算、步长档位。
      - `UnifiedShapePanel.PlaneGeom2.cs` 111 行 — 统一上下文面板的平面几何 2.0 扩展（三角形 / 圆）：条目目录、溢出项、标签、开关映射。
      - `UnifiedShapePanel.Solid.cs` 202 行 — 统一上下文面板的立体几何扩展（棱柱/棱锥/棱台、长方体、圆柱/圆锥/圆台、球）：条目目录、溢出项（三棱锥 4 高考构型动作）与 3 档视角。
      - `UnifiedShapePanel.UnitCircleNormal.cs` 73 行 — 统一上下文面板的 P2 阶段 2 扩展（单位圆·三角函数线 / 正态分布曲线）：条目目录、溢出项、标签、开关映射。
      - `VectorCompose.cs` 285 行 — 平面向量法则纯几何与生成：共起点（平行四边形合成 / 差向量 a-b / 投影向量）与首尾相连（三角形法则合成 AC = AB + BC）的…
      - `VertexLabels.cs` 259 行 — 一键顶点字母：三角形 / 长方体 / 棱锥 / 棱柱 / 棱台 / 圆 / 球的教材标准字母序、外扩定位与局部包围（纯几何 + 零堆分配，随…

    **InkEngine/Text/**
      - `D2dMathEngine.cs` 576 行 — 纯 Direct2D / DirectWrite 矢量数学公式引擎：LaTeX AST 解析、基线精确测量与矢量直绘（零 SkiaSharp…
      - `D2dMathRenderer.cs` 384 行 — 纯 Direct2D / DirectWrite 矢量数学公式排版与渲染器（配合 D2dMathEngine.cs，零 SkiaSharp …
      - `GlyphInk.cs` 19 行 — 字库描边桩：主程序剥离 SkiaSharp 后手写优化转轮廓能力归 InkPlugin.Ai（ADR-006）。
      - `GlyphText.cs` 88 行 — 矢量文字轮廓排版桩：主程序剥离 SkiaSharp 后由 InkPlugin.Ai 承担（ADR-006）。
      - `HandwritingOptimize.cs` 669 行 — AI 手写优化：选中文字 → 识别 → 字形重排。
      - `LatexCompat.cs` 387 行
      - `MathRenderer.cs` 15 行 — 数学公式渲染入口：直接委派纯 Direct2D 矢量公式引擎 D2dMathEngine（已彻底移除 SkiaSharp / CSharpM…
      - `TextBoxBackground.cs` 82 行
      - `TextBoxEditing.cs` 2,648 行 — 普通文本框插入/编辑/结束/富文本只读卡。
      - `TextBoxSelection.cs` 462 行
      - `TextInputService.cs` 568 行
      - `TextStyles.cs` 438 行
      - `WindowlessTextControl.cs` 1,098 行 — 无窗口 RichEdit（ITextServices）宿主。

  **InkLocalization/**
    - `Loc.cs` 344 行

    **InkTeach/DevTools/**
      - `App.Dev.AiShow.cs` 389 行 — AI 题卡/作图展示工具（开发期）。
      - `App.Dev.Bench.cs` 661 行 — 延时与吞吐基准：合成输入注入的分场景延迟统计（--latbench）、上屏延迟探针
      - `App.Dev.ClickTarget.cs` 79 行
      - `App.Dev.DocCamShow.cs` 433 行 — 视频展台界面离屏出图（--doccamshow）：把展台渲染成 png/bmp，用来检查排版，不需要真相机。
      - `App.Dev.Erase.cs` 81 行
      - `App.Dev.Geometry.cs` 709 行 — 图形离屏出图：四种曲线、立体、正多边形、折线预览。
      - `App.Dev.Input.cs` 76 行
      - `App.Dev.Metrics.cs` 621 行 — 开发期性能 / 延迟探针（帧耗时、内存、书写延迟基准）。
      - `App.Dev.PageShow.Cards.cs` 75 行 — 界面出图的"属性卡片"专用开关（--card / --hlcard / --lasercard / --textcard / --erase…
      - `App.Dev.PageShow.cs` 862 行 — 界面出图 / 状态探针：--panelshow 离屏截图、--pageshow 画布截图。
      - `App.Dev.Render.cs` 484 行
      - `App.Dev.Sheets.cs` 387 行
      - `App.Dev.Showcase.cs` 559 行
      - `App.Dev.Smooth.cs` 765 行 — 平滑/运动模型展示工具（开发期）。
      - `App.Dev.TextShow.cs` 467 行
      - `AppIconUi.cs` 199 行
      - `CaptureIconSheet.cs` 152 行
      - `DwellProbe.cs` 817 行 — 停顿成型自检（--dwelltest）。
      - `HeadlessUi.cs` 31 行
      - `InputReplay.cs` 146 行
      - `LaserIconSheet.cs` 130 行
      - `PanelShowProfileHelper.cs` 159 行 — --panelshow 出图的 Profile 隔离辅助：隔离数据目录、副栏/快捷圆盘表面开关。
      - `PdMetrics.cs` 425 行
      - `PenIcons.g.cs` 97 行
      - `PenSheet.cs` 163 行
      - `RecoProbe.cs` 2,188 行 — 笔迹识别自检（--inktest）。
      - `ShapeIconSheet.cs` 144 行
      - `ToolIconSheet.cs` 263 行
      - `UiProbe.cs` 120 行

    **InkTeach/Host/**
      - `App.cs` 520 行 — 宿主启动、参数分发、模式路由、用法帮助。
      - `App.Dev.Cursor.cs` 539 行
      - `App.Dev.Ppt.cs` 458 行
      - `App.Dev.Scroll.cs` 147 行
      - `App.Dev.ShapeShow.cs` 597 行
      - `App.Dev.Show.cs` 429 行
      - `App.Modes.Catalog.cs` 46 行 — 自检模式注册表：总表与查找（ADR-005 D2）。
      - `App.Modes.Dev.cs` 218 行 — 自检模式注册表：Dev 域（ADR-005 D2）。新增模式只改本文件。
      - `App.Modes.Doc.cs` 168 行 — 自检模式注册表：Doc 域（ADR-005 D2）。新增模式只改本文件。
      - `App.Modes.Ink.cs` 590 行 — 自检模式注册表：Ink 域（ADR-005 D2）。新增模式只改本文件。
      - `App.Modes.Shape.cs` 308 行 — 自检模式注册表：Shape 域（ADR-005 D2）。新增模式只改本文件。
      - `App.Modes.Sys.cs` 608 行 — 自检模式注册表：Sys 域（ADR-005 D2）。新增模式只改本文件。
      - `App.Modes.Ui.cs` 523 行 — 自检模式注册表：Ui 域（ADR-005 D2）。新增模式只改本文件。
      - `Program.cs` 669 行 — 进程入口：解析启动参数、单实例保护（第二个实例把 --doc 转交给已运行实例）、崩溃兜底。

      **InkTeach/SelfTests/E2E/**
        - `AiApiShow.cs` 44 行
        - `ApiConfigTest.cs` 103 行
        - `AppClassroomTests.cs` 813 行 — 课堂窗 E2E（计时/点名）。
        - `ArrowClearTest.cs` 155 行
        - `AutoStart.cs` 106 行
        - `Backup.cs` 217 行
        - `BandAction.cs` 80 行
        - `BoardAndLaser.cs` 1,453 行 — 白板底纹/激光/光标 E2E。
        - `DataPathProbe.cs` 251 行 — 非系统盘数据目录探针 --datapathprobe：真进程里走 UserDataPaths.Configure 的自动选择，写设置 / P…
        - `Diagnostics.cs` 3,312 行 — 诊断/环境/性能 E2E。
        - `DocMem.cs` 792 行 — PDF 缩放内存归因诊断（--docmem）：WS/私有/托管/LOH/GPU/页位图/分块，含 100ms 峰值与回收后快照。
        - `DocResume.cs` 194 行 — 文档「上次看到第 N 页」恢复提示 E2E（挂在 --doctest 末尾的 F 组）。
        - `Documents.cs` 1,587 行 — 文档导入 E2E。
        - `Erasers.cs` 1,004 行 — 橡皮擦 E2E（整笔/像素/动态）。
        - `FacesProbe.cs` 282 行
        - `FreezeTest.cs` 555 行 — 定格（钉住笔迹）自检：桌面进入/退出不换工具、锁死画布并转发滚轮/翻页键、非桌面拒绝、模式切换自动退出、非定格桌面导航。
        - `GestureWheelAudit.cs` 308 行 — 「设置 → 手势与滚轮」后台自检测试块：新分类导航 / 13 行命中 / 胶囊循环 / 灰显联动 / 恢复默认与出图。
        - `GlyphEraseTest.cs` 59 行
        - `GlyphInkTest.cs` 213 行
        - `GlyphLineTest.cs` 88 行
        - `HandOcrTest.cs` 174 行
        - `HandTextBoxTest.cs` 92 行
        - `Helpers.cs` 190 行
        - `History.cs` 289 行
        - `ImageCardTest.cs` 418 行
        - `InkBeautify.cs` 82 行
        - `InkGap.cs` 296 行 — 墨尾落后·截图版：注入线程按速度发点，抓屏线程独立盯屏幕上的墨末端，
        - `InkMotion.cs` 2,584 行 — 笔迹运动/平滑 E2E。
        - `InkOpenAsync.cs` 213 行 — 「异步打开墨迹 / 打开提示」E2E：大 .inkb 不卡界面、提示可见、按代作废、失败不动板书。
        - `InkPng.cs` 45 行
        - `InkShape.cs` 1,562 行 — 笔迹形状 E2E（墨量/端点/折角/自交）。
        - `LibraryShow.cs` 211 行
        - `MemReclaimTest.cs` 283 行 — 内存回收周期自检（--memreclaimtest）：空桌面→白板→展台→文档→回收前后 MB 对比。
        - `Navigation.cs` 1,154 行 — 滚动/翻页/相机 E2E。
        - `NoiseMeterTest.cs` 796 行 — 课堂自习系统 L2 E2E 自检（--noisetest：入口/穿透小窗/声学能量/三名自选/交互持久化/讲题免检/自习壁纸/作息课间/境界…
        - `NoiseStudyV5Test.cs` 373 行 — 自习修仙 V5 L2 验收（班级与大考弹窗 AutoConfirm 链路 / 课间战报卡显隐与 × 关闭 / 9 成就条与 Tab3 布局无…
        - `NoteIsolation.cs` 406 行 — 笔记隔离专项 E2E：PDF / 白板 / PPT / 展台互不串槽（--notetest）。
        - `OverlayAudit.cs` 222 行
        - `PageAudit.cs` 153 行
        - `PanelAndKeys.cs` 6,617 行 — 产品界面/键位/穿透 E2E。
        - `PdfExportTest.cs` 794 行 — PDF 批注导出专项 E2E：矢量页 + 墨迹层 + 内嵌可回编笔记（--pdftest）。
        - `PdfExportTest.Extra.cs` 336 行 — PDF 导出专项 E2E（2026-12-15 回归）：荧光笔缺墨、无批注误报、旋转页、页外墨迹回编/再导出。
        - `PdfExportTest.Flat.cs` 89 行 — 图片模式导出探针（--pdfflat）：真实文件或现造 N 页，打印用时/大小。
        - `PhotoBeautifyShow.cs` 80 行
        - `PlotFromCard.cs` 174 行
        - `PlotSuiteTest.cs` 195 行
        - `PptStorage.cs` 2,981 行 — PPT 批注落盘 E2E。
        - `PredictLinear.cs` 167 行
        - `ProfileEditorProbe.cs` 174 行 — L2 自检 --profileeditorprobe：验证编辑器 exe/profiles 解析，并拉起 InkTeachProfileEd…
        - `ProfileLayoutChecks.cs` 426 行 — L2 布局 E2E 校验：横/竖条尺寸、主栏文字、副栏纯图标紧凑、拖动后切档回锚点、mode override 还原、统一退出尾按钮。
        - `ProfileTest.cs` 870 行 — L2 数据层自检 --profiletest：Profile 存储/active/原子写盘/旧 settings 迁移/备份/坏文件容错，以…
        - `Qr.cs` 98 行
        - `RadialMasterTest.cs` 128 行 — 呼出盘总开关自检 --radialmastertest：默认开；关 = 小白点隐藏 + 快捷键 / 小白点 / 两指手势入口都不呼出 + 落…
        - `SelAiShow.cs` 149 行
        - `SelBarShow.cs` 40 行
        - `Selection.cs` 3,245 行 — 选择/套索/变换 E2E。
        - `SelfTestTemp.cs` 43 行 — 自检专用临时目录：转调 InkEngine.TempRoot（%TEMP% 不可写时自动退到可写目录）。
        - `SelMenuTest.cs` 341 行
        - `SettingsAudit.cs` 773 行 — 设置页后台自检：分类/行/宫格/重置顺序的几何与命中（不建窗口、不抢前台）。
        - `SettingsPaginationAudit.cs` 115 行 — 设置页「方案 B」分页自检块：8 分类收敛 / 切换分页 scroll 归零 / 短页无滚动条 / 跨分类不误命中 / AI 行始终可见。
        - `ShapeAudit.cs` 561 行
        - `ShapeConicVerify.cs` 755 行 — 2026-12-23 第二轮实机复测：圆锥曲线拖动回归（双曲线 a/b 手柄配套、椭圆演示拖 P 本体可见）+ 逐帧录屏验证。
        - `ShapeConicVerify.HighSchool.cs` 323 行 — 2026-12-23 第五轮：抛物线 M 控开口 / 常驻 P、双曲线焦点 c / 渐近线 θ 与辅助线配套的 E2E。
        - `ShapeContextPanel.cs` 3,116 行 — 统一上下文面板专项 E2E（三件圆锥曲线试点 / 轴与数轴 / 全系立体几何与三棱锥高考构型 / 空间坐标系：开关、下拉、撤销、锁回退、几何…
        - `ShapeElemFuncVerify.Batch2.cs` 643 行 — 初等函数第二批（一次函数 / 二次函数 / 对勾函数 / 区间最值标尺 / 三角函数统一面板）专项 E2E 回归（--elemfunctes…
        - `ShapeElemFuncVerify.Batch3.cs` 187 行 — 初等函数第三批（描点作图演示 / 指数对数四线对比 / 三角函数多周期与轴延展 / 曲线页 14 卡小样）离屏出图（--elemfuncsh…
        - `ShapeElemFuncVerify.cs` 800 行 — 初等函数第一批（反比例/指数/对数/幂函数）阶段 3：专项 E2E 回归（--elemfunctest）与离屏出图（--elemfuncsh…
        - `ShapeElemFuncVerify.Range.cs` 167 行 — 初等函数第二批·子阶段 1：X/Y 视野范围独立延展手柄的 E2E 回归（--elemfunctest）。
        - `ShapeElemFuncVerify.StageA.cs` 354 行 — 统一架构收口·阶段 A E2E：四向独立视野延展、正弦轴范围完整、圆锥曲线/初等函数/正弦四角等比缩放。
        - `ShapeElemFuncVerify.StageB.cs` 157 行 — 统一架构收口·阶段 B E2E：7 类初等函数 + 正弦/余弦统一描点/五点演示、幂函数五线对比面板开关与一步撤销。
        - `ShapeElemFuncVerify.StageD.cs` 595 行 — 统一架构收口·阶段 D E2E：正弦型 y = A sin(ωx + φ) + B 默认绘制 / 双参数手柄 / 溢出开关 / 五点作图演示…
        - `ShapeLibrary.cs` 4,541 行 — 图形面板/收藏 E2E。
        - `ShapeMelt.cs` 320 行 — 图形面积擦除"零变形"像素级 E2E：熔墨前后未擦区域逐像素对比。
        - `ShapePanel.cs` 846 行 — 图形面板专项 E2E。
        - `ShellForwardTest.cs` 220 行 — 右键打开方式 + 单实例文件转交自检（--shellforwardtest）。
        - `SnapTest.cs` 235 行
        - `Startup.cs` 48 行
        - `TaperTest.cs` 354 行 — 收笔笔锋（速度尖尾）E2E：速度门控 / 尾长 / 上屏宽窄 / 开关往返。
        - `TextBoxSim.cs` 423 行
        - `TextColorTest.cs` 96 行
        - `TextInputAudit.cs` 100 行
        - `TextStyleShow.cs` 171 行
        - `TimerDocTest.cs` 263 行 — 计时器 / 点名 × 文档 E2E（PDF 不被穿透吞掉 / 关文档补穿透）。
        - `ToastTest.cs` 43 行
        - `Topmost.cs` 92 行 — 白板 / PDF 窗口置顶层级自检 --topmosttest：默认开、关 = 普通窗口层、弹框借还焦点不残留置顶、桌面批注不受这个开关影响…
        - `Touch.cs` 2,745 行 — 触摸手势 E2E。
        - `UiDragGhost.cs` 221 行
        - `Zoom.cs` 792 行 — 文档缩放 E2E（阶段 2：渲染核心 + 引擎缩放 API）。
        - `ZoomSelection.cs` 301 行 — 文档缩放 E2E（选中家具：手柄 / 操作条 / 面板 / 旋转柄在缩放下的屏幕恒定性）。
        - `ZoomShots.cs` 776 行 — 文档缩放 E2E：出图（50/100/200/300 + 黑墨清晰度）+ 分块倍率 / 防抖 / 预取环字节上限。

    **InkTeach/SelfTests/**
      - `TrayTest.cs` 355 行 — 「退出 PPT 后」工具栏状态机自检：三档落盘兼容、收球贴边两阶段、隐藏到托盘桌面零痕迹与托盘单击呼出/收起。

      **InkTeach/SelfTests/Unit/**
        - `DocCamDiag.cs` 140 行 — 摄像头后端兼容性诊断（--doccamdiag）：对比 MF 与系统能看到哪些设备，定位"拿不到摄像头"。
        - `DocCamPerf.cs` 73 行 — 视频展台性能基准（--doccamperf）：量化每帧各环节耗时，用于优化前后对比。
        - `DocCamProbe.cs` 62 行 — 视频展台实机探针（--doccamprobe）：验证采集路径与相机属性探测没被改坏。
        - `UnitTestRunner.cs` 785 行 — L1 单元测试框架与注册表：零依赖断言、显式测试列表（AOT 安全）、临时目录隔离。
        - `UnitTests.AiCore.cs` 369 行 — AI 独立模块底座单测：AiHttpClient 请求体/关思考/JSON 抽取、AiRegistry 与记忆状态持久化、选中条 Class…
        - `UnitTests.Algo.cs` 161 行 — L1 纯逻辑测试：空闲瘦身状态机（IdleMemoryTrimmer）。
        - `UnitTests.AreaEraserAudit.cs` 268 行 — 面积擦全量 StrokeKind 审计辅助：保护 / 熔墨 / 轮廓断点 / 扇形精确采样。
        - `UnitTests.Args.cs` 288 行 — 启动参数解析的零窗口单测：mode 判定 / 开关白名单 / --lang / --startup / --nosettings。
        - `UnitTests.Axis2.cs` 409 行
        - `UnitTests.BarLayout.cs` 251 行 — 浮动条中性布局契约（锚点/items 映射/旧默认等价/缓存）L1 纯逻辑单测。
        - `UnitTests.Camera.cs` 414 行
        - `UnitTests.CaptureHotkeys.cs` 170 行 — L1 单测：截图贴当前白板页避让布局 + 全局热键默认/清空/落盘 + 两层冲突检测。
        - `UnitTests.Classroom.cs` 130 行 — L1 纯逻辑测试：课堂工具（计时卡 / 点名卡 / 自动穿透），不建窗口，用假的 IClassroomHost。
        - `UnitTests.ConfigTransfer.cs` 204 行 — 轻量配置导出/导入（.inkconfig.json）与历史清理默认 1 年的单元测试。
        - `UnitTests.ConicProperties.cs` 685 行 — 圆锥曲线试点（焦点椭圆 / 双曲线 / 抛物线）阶段 3 扩展回归：默认焦点隐藏、函数隐藏坐标系四向裁剪手柄拖动与撤销。
        - `UnitTests.ConicProperties.FuncClip.cs` 137 行 — 圆锥曲线试点阶段 3 扩展回归（拆分）：全部函数隐藏坐标系四向裁剪手柄、拖动局部裁剪与一步撤销。
        - `UnitTests.Core.cs` 718 行 — L1 纯逻辑单元测试：序列化 / 编辑动作 / 几何包围盒 / 原子写盘。
        - `UnitTests.CustomFuncAnalysis.cs` 630 行 — M3 含参函数参数滑块与 M4 导数教学三件套纯逻辑回归：a 检测 / 量程 / 滑块几何吸附反解、导函数采样缓存、零点极值扫描、水平穿线 …
        - `UnitTests.CustomFuncAndTemplates.cs` 607 行 — 自定义函数与收藏库 6 组数学模板纯逻辑回归：表达式解析 / 隐式乘号 / 四向采样断枝 / 中心差分求导 / 区间最值 / 对话框预设 /…
        - `UnitTests.CustomFuncEditor.cs` 495 行 — M2 自定义函数公式编辑器回归：自然写法容错（竖线绝对值 / Unicode / 无括号函数 / 参数 a 词法）、一体化浮层状态编辑 / …
        - `UnitTests.DocCam.cs` 483 行 — 视频展台交互的零窗口逻辑自检：工具/移动互斥、浮层不吞第一笔、橡皮两态与档位路由、
        - `UnitTests.ElemFunc.cs` 605 行 — 初等函数（反比例 / 指数 / 对数 / 幂函数）阶段 1 纯逻辑回归：默认参数与采样数学精度、严格框内裁剪、解析式文案、v41 存档往返与…
        - `UnitTests.ElemFuncBatch2.cs` 567 行
        - `UnitTests.ElemFuncInterval.cs` 363 行 — 初等函数通用定义域区间 [x₁, x₂] 与三角函数统一上下文面板的 L1 回归：最值精度、端点手柄反解与一步撤销、布局/开关、v44 序列…
        - `UnitTests.ElemFuncPanel.cs` 777 行 — 初等函数第一批 阶段 2 纯逻辑回归：专属手柄位置/反解/经典吸附、统一面板布局与下拉、演示读数与强制项常驻、同坐标系原点吸附、FuncPa…
        - `UnitTests.ElemFuncStageA.cs` 346 行 — 统一架构收口·阶段 A 单元测试：四向独立视野窗口、v46 序列化往返与 v45 回退。
        - `UnitTests.ElemFuncStageB.cs` 289 行 — 统一架构收口·阶段 B 单元测试：7 类初等函数 + 正弦/余弦统一演示口径、幂函数五线对比采样/共点/面板撤销。
        - `UnitTests.ElemFuncWave.cs` 382 行 — 统一架构收口·阶段 C 单元测试：正弦型函数 y = A sin(ωx + φ) + B 的参数有效值、四向窗口采样精确裁剪、原图 y = …
        - `UnitTests.FocalChordAndVector.cs` 565 行 — P2 阶段 3 纯逻辑回归：圆锥曲线焦点弦（椭圆 / 双曲线 / 抛物线解析求交、通径、中点、吸附、存档与撤销）＋ 平面向量（共起点识别、平…
        - `UnitTests.FreezeHotkeys.cs` 157 行 — 定格临时全局热键表纯逻辑回归：默认批注快捷键纳入、改键实时反映、排除导航/裸键/全局冲突。
        - `UnitTests.FuncTransform.cs` 739 行 — 阶段 2 通用函数图像变换纯逻辑回归：13 类支持范围、7 大变换求值顺序与精度、-|f(x)| / -f(-x)、f(ω(x-h)) vs…
        - `UnitTests.FuncTransform.Placement.cs` 96 行 — 图像变换单卡的防挡图智能避让定位 / 拖拽偏移夹取 / 关闭归零纯逻辑回归。
        - `UnitTests.NoiseCultivation.cs` 726 行 — V4/V5 九境长修仙成长 L1 单测：境界比例与破境、只进不退、封存/恢复、AOT JSON 容错、第 3 页签几何与 V5 冲刺/战报/…
        - `UnitTests.NoiseMeter.cs` 799 行 — 课堂实时分贝仪 L1 单元测试：高通滤波、阈值滞回、5s 漏桶与 1.5s 恢复、预设/校准、宽容扣能降阶、几何排版命中
        - `UnitTests.Overlay.cs` 202 行
        - `UnitTests.PageZoomBar.cs` 402 行 — 阶段 3A：合并翻页+缩放条纯几何、8 档位置、拆分独立缩放条、PPT 聚焦阶梯与对侧精简条契约单测。
        - `UnitTests.PenFine.cs` 100 行 — 画笔不透明度 / 笔槽 5-6 字段兼容 / 属性卡精调区几何的 L1 纯逻辑单测。
        - `UnitTests.Perf.cs` 656 行 — L1 纯逻辑测试：多屏跳帧判定 / 高压保险丝 / 三段式点抽稀 / 熔墨精确折线 / 顶点圆心吸附 + Shift 正比例。
        - `UnitTests.PlaneGeom2.cs` 503 行 — P2 阶段 1 平面几何 2.0 纯逻辑回归：三角形规整 / 三心四线两圆 / 直角判定、圆切线垂直性 / 垂径定理 / 圆周角定理、手柄位…
        - `UnitTests.Plugins.cs` 664 行 — L1 纯逻辑测试：插件 JSON 源生成、双目录优先级、离线包导入与 Zip-Slip 防护、命名管道 IPC、闲置休眠判定。
        - `UnitTests.Ppt.cs` 466 行
        - `UnitTests.R12.cs` 203 行 — R12 单元测试：笔锋追赶段 / 空闲内存回收节奏 / 展台相册压实 / 翻页条待机淡出。
        - `UnitTests.RadialDot.cs` 192 行 — 阶段 4-1 呼出盘目录 / 小白点纯逻辑单测。
        - `UnitTests.RelationSnap.cs` 357 行 — L1 纯逻辑测试：几何关系吸附 2.0（垂直 / 相切 / 平行 / 共线 / 优先级）。
        - `UnitTests.ShapeRecognize.cs` 443 行 — L1 纯逻辑测试：多边形手绘识别优化（未闭合容错 + 正方形/三角形自动规整）。
        - `UnitTests.Solid2.cs` 1,618 行 — P1 立体几何纯逻辑回归：阶段 1（9 张卡目录 / 棱数 3..6 / 3 档视角消隐 / 长方体锚点与规整 / 旋转体与球辅助几何）+ …
        - `UnitTests.SpaceCoord2.cs` 396 行 — P1 阶段 2 空间直角坐标系纯逻辑回归：建系吸附 / 立体锚点 / 装饰开关 / 标准斜二测 135° / 撤销与存档往返。
        - `UnitTests.TangentAndCubic.cs` 797 行 — P0-3 通用切线 + 三次函数纯逻辑回归：12 类函数解析求导与定义域防护、四向窗口裁剪/默认切点/读数、三次函数采样/极值/拐点/手柄反…
        - `UnitTests.TangentAndCubic.Panel.cs` 110 行 — P0-3 通用切线 + 三次函数面板/卡片/切换闭环纯逻辑回归（12 类溢出含切线、卡片顺序、开关撤销）。
        - `UnitTests.ToolbarSettings.cs` 527 行 — 原生「设置 → 工具栏」纯逻辑单测：三区分组、锁定项、横竖位置联动、几何高度/越界/重叠。
        - `UnitTests.TrigOptimization.cs` 576 行 — 第三批优化·阶段 1（重构后）：正弦 / 余弦 / 正切统一四向窗口架构的 L1 回归：默认视野、左右独立拉轴、奇偶性、波峰 / 波谷手柄 …
        - `UnitTests.UiLayoutS1.cs` 188 行 — S1 布局精修单测：竖条尺寸/文字默认、副栏纯图标紧凑与条目收紧、竖条跟随贴边。
        - `UnitTests.UiProfile.cs` 1,144 行 — 界面强自定义 P1 纯逻辑单测：ActionRegistry / Profile JSON / Validator / 迁移 / 布局求解。
        - `UnitTests.UiProfilePrefs.cs` 338 行 — P4a 界面 Profile 偏好映射 L1 单测：ui.* 键名、旧 prefs 回退/默认、优先级与写回保留。
        - `UnitTests.UnitCircleAndNormal.cs` 565 行 — P2 阶段 2 纯逻辑回归：单位圆（特殊角吸附 / 根式读数 / 正余弦正切线解析坐标 / 渐近线防护 / 存档与面板）与正态分布（密度 /…
        - `UnitTests.VertexLabelsAndPrefs.cs` 457 行 — 收官增强 1 回归：一键顶点字母（各图形字母序 / 内容 / 外扩偏移 / 内部点 / PaddedBounds / 面板）与 ShapeD…

    **InkUi/Ai/**
      - `FullUi.ApiSettings.cs` 757 行 — 设置页「AI 服务」内嵌页面。

    **InkUi/Design/**
      - `IconAtlas.cs` 2,368 行 — 图标绘制：路径解析/缓存/尺寸缩放。
      - `Icons.g.cs` 538 行
      - `Tokens.cs` 537 行
      - `Widgets.cs` 175 行

    **InkUi/Framework/**
      - `FocusRing.cs` 121 行
      - `GestureWheelSettingsLayout.cs` 119 行 — 「设置 → 手势与滚轮」纯几何布局：鼠标滚轮 3 行 + 触控手势总开关 / 提示 / 两个子组 9 行、分组卡片与「恢复默认」按钮。
      - `HitTarget.cs` 35 行
      - `IPage.cs` 38 行
      - `LegacyPage.cs` 52 行
      - `PageFrame.cs` 76 行
      - `PageHost.cs` 351 行
      - `PopupStack.cs` 134 行
      - `QuickRadialSettingsLayout.cs` 238 行 — 「设置 → 快捷呼出 / 课件与白板」纯几何布局：小白点卡、双区 8 扇区 + 19 项功能池、翻页缩放条 8 档位置卡。
      - `ToolbarSettingsLayout.cs` 514 行 — 原生「设置 → 工具栏」纯布局/分组计算：三区分配、控制卡、单/双条高度、横竖位置联动归一化。
      - `UiAction.cs` 59 行
      - `UiActions.cs` 230 行 — 界面动作注册表（ActionId 稳定身份/标签/类型/作用域）—— 界面强自定义 P1 纯逻辑原型。
      - `UiActionTable.cs` 45 行
      - `UiLayoutSolver.cs` 564 行 — 界面布局求解（锚点/跟随/夹取/副栏容量）与命中区——界面强自定义 P1 纯逻辑原型（无 D2D/无窗口）。
      - `UiProfilePreferences.cs` 321 行 — 界面 Profile 偏好映射：ui.* 稳定键、旧 settings 偏好回退解析、Profile/旧 prefs 双写格式化。
      - `UiProfiles.cs` 579 行 — 界面 Profile / Layout Schema v0 模型、JSON 读写、内置默认模板——界面强自定义 P1 纯逻辑原型。
      - `UiProfileStore.cs` 451 行 — Profile v2 文件存储：每 Profile 一个 .inkprofile.json、active.txt、原子写盘、旧 settin…
      - `UiProfileValidation.cs` 304 行 — Profile 校验（保底入口/容量/未知动作/无书写工具/触控下限）与老配置迁移——界面强自定义 P1 纯逻辑原型。

    **InkUi/Panels/**
      - `BandCardState.cs` 38 行 — 属性卡片独立状态：每张卡自己的开/锁/绝对位置/Z；位置只记本次进程。
      - `FullUi.BandCard.Capture.cs` 61 行 — 截屏属性卡片：无标题栏，一行「截图 / 隐窗截图 / 全屏截图」。
      - `FullUi.BandCard.cs` 950 行 — 属性卡片（2026-12-09）：从主条工具格第二次点击弹出的独立浮层，
      - `FullUi.BandCard.Eraser.cs` 109 行 — 橡皮属性卡片：标题栏的实时落点样本 ＋ 一行「类型 2 段 + 5 档大小」。
      - `FullUi.BandCard.Highlighter.cs` 109 行 — 荧光笔属性卡片：8 色 × 5 档粗细 × 5 档浓度的绘制 / 布局。
      - `FullUi.BandCard.Hit.cs` 606 行 — 属性卡片的命中分区 + 每张卡独立状态（开/锁/位置/Z）+ 画笔三态/ⓘ 帮助/主条 ✦ 角标。
      - `FullUi.BandCard.Laser.cs` 37 行 — 激光属性卡片：标题栏的实时激光线样本（颜色 / 粗细）。
      - `FullUi.BandCard.Select.cs` 92 行 — 选择属性卡片：一行模式「矩形 / 套索」＋ 一行动作「全选 / 复制 / 粘贴」。
      - `FullUi.BandCard.Test.cs` 800 行 — 属性卡片的零输入自检（--cardtest / --cardstacktest）。
      - `FullUi.BandCard.Text.cs` 81 行 — 文本属性卡片：标题栏的实时文字样本（颜色 / 字号）＋ 5 档字号行。
      - `FullUi.Hide.Test.cs` 185 行 — 贴边隐藏四边自检（--hidetest）：底/顶/左/右四边露头把手与未锁定属性卡防误收。
      - `FullUi.MorePanel.cs` 3,767 行 — 更多面板：首页/设置/说明/日志/AI 服务入口。
      - `FullUi.Pages.cs` 664 行 — 更多面板的各页（启动器 / 设置 / 说明 / 日志 / AI 服务 / 最近文档）：绘制与命中。
      - `FullUi.PenShelf.cs` 680 行 — 属性卡片的 4 支"笔槽"（UI 侧预设）：每支笔独立记颜色 / 粗细 / 线型，
      - `FullUi.Settings.cs` 4,860 行 — 设置页：工具条/通用/书写/墨迹/AI/数据与隐私。
      - `FullUi.Settings.PenPicker.cs` 700 行 — 设置页的「色位取色板」：HSV 面板 + 吸管 + 常用色/最近色网格 + 荧光笔浓度 + Hex 输入。
      - `HelpUi.cs` 361 行
      - `PluginsPage.cs` 266 行 — 「更多 → 组件」独立页面：只读展示预装组件状态（10.5.3 起全量发布，取消下载/导入/卸载）。

    **InkUi/Shell/**
      - `Anim.cs` 89 行
      - `FullUi.cs` 3,224 行 — 工具条/球/上带/色带的主体布局与绘制。
      - `FullUi.Interaction.cs` 3,216 行 — 界面命中、开合、换页、贴边隐藏。

    **Plugins/InkPlugin.Sdk/**
      - `PluginJsonContext.cs` 31 行 — NativeAOT 零反射 JSON 源生成上下文。
      - `PluginModels.cs` 126 行 — 插件清单、IPC 消息信封与能力常量契约（NativeAOT 安全）。
      - `PluginPipeTransport.cs` 243 行 — 本地命名管道（NamedPipe）按行 JSON 帧通信封装（宿主与插件通用）。
