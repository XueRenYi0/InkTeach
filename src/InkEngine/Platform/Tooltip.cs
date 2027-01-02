using System.Numerics;
using InkLocalization;

namespace InkEngine;

/// <summary>
/// 引擎侧的悬停提示（Tooltip；2026-10-02）。
///
/// 界面层（InkUi）有自己的那一套（主条/上带/更多面板）；这一份服务**引擎自己画的浮层**：
///   · 选中操作条十格（图标-only，最需要说明）；
///   · PPT 控件条（页码格"长按出菜单"、◀▶）与长按菜单四项。
///
/// 规矩和界面层完全一致（规格见《调研-悬停提示-Tooltip.md》）：
///   · 停留 <see cref="TipDelayMs"/> 才出；**出过提示后的 <see cref="TipBetweenWindowMs"/> 窗口内
///     下一个提示只等 <see cref="TipFastDelayMs"/>**（WPF 的 InitialShowDelay/BetweenShowDelay，
///     2026-10-16 加）；换块重新计时；移开 / 按下 / 拖动 / 穿透立刻收；
///   · 内容 = 名称 + 键位 + 一句说明；**键位从 <see cref="KeyMap"/> 查**，引擎里不抄第二份；
///   · 画在锚点（物理像素、和浮层同一套屏幕坐标）的上方，顶到屏幕就翻到下方。
///   · **常开**（原「功能提示」设置 2026-10-16 撤除）。
///
/// 谁在什么时机调：
///   · 指针移动的悬停路径里，各浮层的 hover 状态更新完之后调 <see cref="UpdateEngineTooltip"/>；
///   · 主循环每帧调 <see cref="StepEngineTooltip"/> 推延迟（两档）；
///   · 指针按下/离开、穿透、写字中 → <see cref="ClearEngineTooltip"/>。
/// 绘制与脏区在 Overlay.cs（那里才有 DirectWrite 量文字）。
/// </summary>
public partial class InkEngine
{
    /// <summary>停留多久才出提示（毫秒）——**第一次 / 隔久了**走它。**1500ms**（2026-10-16 用户定：
    /// "很明显应该是他停顿住了在想这个功能"）。出处参考：WPF `ToolTipService.InitialShowDelay`
    /// （默认 400）与 macOS 帮助标签（≈1–2s）之间取 1.5；2s 偏钝。</summary>
    private const double TipDelayMs = 1500;

    /// <summary>"刚出过提示"之后，下一个提示的**快延迟**：**400ms**（2026-10-16 用户定）。
    /// 出处：WPF `ToolTipService.BetweenShowDelay` 的语义——**出现过提示之后的一段时间内，
    /// 下一个提示不再等首次延迟**（WPF 窗口内是零延迟；400ms 是密集格子上的折中，太快会连闪）。</summary>
    private const double TipFastDelayMs = 400;

    /// <summary>"刚出过提示"的窗口：**5 秒**（2026-10-16 用户定："提示消失以后 5 秒，
    /// 再出现又是 1.5s"）。亮着期间持续刷新（"刚收起"也算"刚看过"）。</summary>
    private const double TipBetweenWindowMs = 5000;

    private int _tipId;                         // 0 = 没有；其余由各浮层给（只需唯一）
    private string _tipTitle, _tipKey, _tipNote;
    private RectF _tipAnchor;                    // 物理像素、和浮层同一套屏幕坐标
    private double _tipSinceMs;
    private bool _tipShown;
    /// <summary>上次**真的出过提示**的时刻（"刚看过提示"窗口用，见 <see cref="TipFastDelayMs"/>）。
    /// 亮着期间由 <see cref="StepEngineTooltip"/> 持续刷新——"刚收起"也算"刚看过"。</summary>
    private double _lastTipShownAtMs = double.NegativeInfinity;

    /// <summary>这一刻提示真的亮着（Overlay 用来画卡 + 算脏区）。</summary>
    internal bool TooltipShown => _tipId != 0 && _tipShown;

    /// <summary>还在等延迟（主循环据此要帧，否则"到点了"没人去点亮它）。</summary>
    internal bool TooltipPending => _tipId != 0 && !_tipShown;

    internal string TooltipTitle => _tipTitle;
    internal string TooltipKey => _tipKey;
    internal string TooltipNote => _tipNote;
    internal RectF TooltipAnchorNow => _tipAnchor;

    /// <summary>虚拟屏幕矩形（物理像素）——给 Overlay 把提示卡夹在屏幕里用。</summary>
    internal RectF TipScreenNow => ScreenRectPhysical();

    /// <summary>某一刻指针停在哪一块（由各浮层的 hover 状态算出来）。</summary>
    internal void UpdateEngineTooltip()
    {
        if (PassThrough || CaptureActive
            || _drawing || PptBarDragging)
        {
            ClearEngineTooltip();
            return;
        }

        // ---- ① 页码条 / 长按菜单 / 页号面板（白板和 PPT/文档共用同一块）----
        if ((PptMode || BoardOn || DocView.IsOpen) && PptBarHover >= 0)
        {
            if (PptBarHover >= 100 && PptBarHover < 100 + PptMenuItemCount)
            {
                int i = PptBarHover - 100;
                var (t, n) = PptMenuTip(i);
                PptMenuItemRectAt(i, out var item);
                EngineTooltipHover(100 + i, t, null, n, item);
                return;
            }
            if (PptBarHover >= 200)
            {
                // 页号面板里的格子：数字本身就是说明，不出提示
                ClearEngineTooltip();
                return;
            }
            var bar = PptBarRect();
            bool vert = PptBarVertical;
            bool hasZoom = PageBarHasInlineZoom;
            bool zoomSplit = DocZoomBar;
            bool zoomVert = DocZoomBarVertical;
            var zoomBar = zoomSplit ? DocZoomBarRect() : bar;
            var mid = PptBar.MergedPageCell(bar, PageUnit, vert);
            // ◀ ▶ 不配提示：箭头一看就知道，而且放映时它们**按下即翻页**（收窄后的判据：
            // 点一下就知道结果、没有代价 → 不配）。页码格和 ☰ 需要（它们各开一层浮层）。
            if ((PptBarZone)PptBarHover == PptBarZone.Page)
            {
                // 2026-11-15 第五轮：页码格回归"点一下 = 页号面板"。
                EngineTooltipHover(12, "页码", null,
                    BoardOn ? "点 = 白板页号格子（点哪一屏跳哪一屏）"
                            : "点 = 页号格子（点哪页跳哪页）", mid);
                return;
            }
            if ((PptBarZone)PptBarHover == PptBarZone.Focus)
            {
                EngineTooltipHover(17, "聚焦放大", "Esc",
                    FocusActive ? "退出聚焦（回到实时放映）" : "冻结当前画面放大批注；滚轮 / 双指缩放",
                    PptBar.FocusCell(bar, PageUnit));
                return;
            }
            if ((PptBarZone)PptBarHover == PptBarZone.Menu)
            {
                EngineTooltipHover(13, "菜单", null,
                    BoardOn ? "播放本屏 / 清空白板 / 历史板书 / 退出白板"
                            : (!PptMode && DocView.IsOpen
                                ? "自动保存 / 深色护眼 / 回放 / 清空 / 退出"
                                : "自动保存 / 回放 / 历史 / 另存为 / 清空 / 退出"),
                    PptBar.MergedMenuCell(bar, PageUnit, hasZoom, vert));
                return;
            }
            if ((PptBarZone)PptBarHover == PptBarZone.ZoomOut)
            {
                EngineTooltipHover(14, "缩小", "Ctrl+滚轮", "上一档（最小 50%）",
                    zoomSplit ? PptBar.ZoomOutCell(zoomBar, ZoomUnit, zoomVert)
                              : PptBar.MergedZoomOutCell(bar, PageUnit, vert));
                return;
            }
            if ((PptBarZone)PptBarHover == PptBarZone.ZoomIn)
            {
                EngineTooltipHover(15, "放大", "Ctrl+滚轮", "下一档（最大 300%）",
                    zoomSplit ? PptBar.ZoomInCell(zoomBar, ZoomUnit, zoomVert)
                              : PptBar.MergedZoomInCell(bar, PageUnit, vert));
                return;
            }
            if ((PptBarZone)PptBarHover == PptBarZone.ZoomPct)
            {
                EngineTooltipHover(16, "缩放", null,
                    "点 = 档位表（适合宽度 / 适合整页 / 50%~300%）",
                    zoomSplit ? PptBar.ZoomPctCell(zoomBar, ZoomUnit, zoomVert)
                              : PptBar.MergedZoomPctCell(bar, PageUnit, vert));
                return;
            }
        }

        // ---- ② 选中操作条 ----
        if (SelectionBarShown && SelBarHover >= 0)
        {
            var btnKind = SelectionHandles.BarButtonOf(SelBarHover, BarSurfaceNow);
            var btn = BarDrawnCollapsed
                ? SelectionDotCanvasRect
                : SelectionHandles.BarButtonRectIn(SelectionBarCanvasRect, SelBarHover, FurnitureDpi, BarSurfaceNow);
            if (!BarDrawnCollapsed && btnKind == SelBarButton.Ai)
            {
                SelectionHandles.AiSplitParts(btn, FurnitureDpi, out var mainPart, out var arrowPart);
                if (AiState.HoverPart == 2)
                {
                    EngineTooltipHover(200 + SelBarHover * 4 + 2, "切换 AI 功能", null,
                        "打开 AI 功能菜单并切换默认动作", arrowPart);
                    return;
                }
                var spec = AiState.GetActiveSpec(AiMenuKindNow);
                string title = $"AI · {spec.ShortName}（点击直接执行）";
                EngineTooltipHover(200 + SelBarHover * 4 + 1, title, null, null, mainPart);
                return;
            }
            var (t, k, n) = BarButtonTip(btnKind);
            if (t != null)
            {
                EngineTooltipHover(200 + SelBarHover, t, k, n, btn);
                return;
            }
        }

        // ---- ②b 统一上下文面板（坐标系 2.0 / 数轴 / 空间坐标系 / 曲线 / 立体几何 / 平面几何 2.0 三角形与圆）：主行图标与弹层行的悬停提示 ----
        if (UnifiedPanelActive && Doc.Selected.Count == 1)
        {
            var sel = Doc.Selected[0];
            var L = UnifiedPanelLayoutNow();
            if (L != null && sel != null)
            {
                if (ConicPanel.HoverFuncTransform >= 0
                    && ConicPanel.HoverFuncTransform < UnifiedShapePanel.FuncTransformSlotCount)
                {
                    int fslot = ConicPanel.HoverFuncTransform;
                    string fTitle = UnifiedShapePanel.FuncTransformTooltipTitle(fslot);
                    if (fTitle.Length > 0)
                    {
                        EngineTooltipHover(320 + fslot, fTitle, null, null, L.FuncTransformRects[fslot]);
                        return;
                    }
                }
                if (ConicPanel.HoverMoreRow == UnifiedShapePanel.MoreFooterHoverRow
                    && L.MoreFooterId != ContextItemId.None && !L.MoreFooterRect.IsEmpty)
                {
                    var fid = L.MoreFooterId;
                    EngineTooltipHover(300 + (int)fid, UnifiedShapePanel.TooltipTitle(fid),
                        null, UnifiedShapePanel.TooltipNote(fid), L.MoreFooterRect);
                    return;
                }
                if (ConicPanel.HoverMoreRow >= 0 && ConicPanel.HoverMoreRow < L.MoreCount)
                {
                    var id = L.MoreIds[ConicPanel.HoverMoreRow];
                    EngineTooltipHover(300 + (int)id, UnifiedShapePanel.ToggleLabel(sel, id),
                        null, UnifiedShapePanel.TooltipNote(id), L.MoreRows[ConicPanel.HoverMoreRow]);
                    return;
                }
                if (ConicPanel.HoverDropdownRow >= 0 && ConicPanel.HoverDropdownRow < L.DropdownCount)
                {
                    var kind = UnifiedShapePanel.KindOf(sel);
                    string t = UnifiedShapePanel.DropdownOptionLabel(kind, ConicPanel.HoverDropdownRow);
                    if (t.Length > 0)
                    {
                        EngineTooltipHover(360 + ConicPanel.HoverDropdownRow, t, null, null,
                            L.DropdownRows[ConicPanel.HoverDropdownRow]);
                        return;
                    }
                }
                if (ConicPanel.HoverItem != ContextItemId.None)
                {
                    int idx = UnifiedShapePanel.FindItem(L, ConicPanel.HoverItem);
                    if (idx >= 0)
                    {
                        var id = ConicPanel.HoverItem;
                        string title = UnifiedShapePanel.TooltipTitle(id);
                        if (title.Length > 0)
                        {
                            EngineTooltipHover(420 + (int)id, title, null,
                                UnifiedShapePanel.TooltipNote(id), L.Rects[idx]);
                            return;
                        }
                    }
                }
            }
        }

        ClearEngineTooltip();
    }

    /// <summary>记录"指针停在这块上"。同一块不重新计时；换块清掉旧的显示状态。</summary>
    internal void EngineTooltipHover(int id, string title, string key, string note, in RectF anchor)
    {
        _tipAnchor = anchor;
        if (id == _tipId && title == _tipTitle) return;   // 同一块：不重新计时
        _tipId = id;
        _tipTitle = title; _tipKey = key; _tipNote = note;
        _tipSinceMs = NowMs;
        _tipShown = false;
        _dirty = true;
    }

    internal void ClearEngineTooltip()
    {
        if (_tipId == 0 && !_tipShown) return;
        _tipId = 0;
        _tipShown = false;
        _tipTitle = _tipKey = _tipNote = null;
        _dirty = true;
    }

    /// <summary>每帧推进：到点就点亮（主循环里紧跟 StepPptBar 调一次）。
    /// 延迟分两档（2026-10-16）：**刚出过提示**（<see cref="TipBetweenWindowMs"/> 窗口内）
    /// 走 <see cref="TipFastDelayMs"/>，否则走完整的 <see cref="TipDelayMs"/>。</summary>
    internal void StepEngineTooltip()
    {
        if (_tipId == 0) return;
        if (_tipShown) { _lastTipShownAtMs = NowMs; return; }   // 亮着：持续刷新"刚看过"
        double delay = (NowMs - _lastTipShownAtMs) <= TipBetweenWindowMs ? TipFastDelayMs : TipDelayMs;
        if (NowMs - _tipSinceMs < delay) return;
        _tipShown = true;
        _lastTipShownAtMs = NowMs;
        _dirty = true;
    }

    /// <summary>菜单每一项的说明（六字标题之外，把"到底动了什么"说清）。
    /// 2026-11-15 起菜单的第一项不再是「指定页码跳转」（页码格自己做那件事了）。</summary>
    private (string Title, string Note) PptMenuTip(int i)
    {
        if (BoardOn)
        {
            return i switch
            {
                0 => ("白板背景…", "板色 6 个 / 底纹 3 档（空白 / 点阵 / 网格）"),
                1 => ("播放本屏墨迹", "只重演当前白板屏，不移动相机、不跨页"),
                2 => ("清空白板全部墨迹", "清空整个白板槽，点两次才清（可撤销；不碰文档/PPT）"),
                3 => ("历史板书", "打开白板墨迹的历史存档"),
                _ => ("退出白板", "只回到打开白板前的页面，不关文档、不结束放映"),
            };
        }

        // 文档菜单（2026-11-23 起五项：多了「深色护眼」）。**整张单独说**——
        // 和 PPT 的下标从前三项就不一样（回放是第 3 项、清空第 4 项），
        // 混在一个 switch 里写 ""i == 2 按模式说"迟早错位。
        if (!PptMode && DocView.IsOpen)
        {
            if (i == DocMenuClearIndex)
                return ("清除全部墨迹", "整份文档的全部页面，点两次才清（可撤销）");
            if (i == DocMenuExitIndex)
                return ("退出文档", "关掉文档页层，批注留在画布上");
            if (i == DocMenuImageExportIndex)
                return ("导出带板书图片", "把当前页或全部页导出为图片，可选是否合并板书与历史场次");
            return i switch
            {
                0 => ("自动保存墨迹", "翻页 / 退出时自动把这一份的批注存到本机"),
                1 => ("深色护眼", "白底试卷换成柔和深灰黑底（文字反白、彩色插图不偏色）"),
                2 => ("文档概览", "打开页面缩略图侧栏，支持主屏停靠或放到扩展屏预览与跳页"),
                3 => ("回放这一屏墨迹", "把这一屏的板书重演一遍"),
                4 => ("历史墨迹…", "按时间列出以前的批注场次，点一条手动调取"),
                5 => ("导出批注 PDF", "保留原 PDF 矢量页并压入板书（可选合并全部历史场次）"),
                _ => ("退出文档", "关掉文档页层，批注留在画布上"),
            };
        }

        // PPT 菜单（2026-12-31 起六项：多了「历史墨迹…」与「另存为带板书 PPT」）。
        if (PptMode)
        {
            return i switch
            {
                0 => ("自动保存墨迹", "这次放映翻页 / 退出时自动存到本机"),
                1 => ("回放本页墨迹", "把这一页的板书重演一遍"),
                2 => ("历史墨迹…", "按时间列出以前的板书场次，点一条手动调取"),
                3 => ("另存为带板书 PPT", "把全部历史板书合并写入新 PPT（原文件不动）"),
                4 => ("另存为带板书图片", "导出当前 PPT 画面为图片，可选是否合并板书与历史场次"),
                5 => ("清除全部墨迹", "这份演示文稿的全部页面，点两次才清（可撤销）"),
                _ => ("结束本次放映", "退出放映，PPT 本身不动"),
            };
        }
        if (i == 2)
            return ("清除全部墨迹", "整份文档的全部页面，点两次才清（可撤销）");
        return i switch
        {
            0 => ("自动保存墨迹", "这次放映翻页 / 退出时自动存到本机"),
            1 => ("回放这一屏墨迹", "把这一屏的板书重演一遍"),
            _ => ("退出文档", "关掉文档页层，批注留在画布上"),
        };
    }

    /// <summary>选中操作条每一格的说明（图标-only，这里是唯一的文字出口）。</summary>
    private (string Title, string Key, string Note) BarButtonTip(SelBarButton b)
    {
        bool textBox = SingleTextBoxSelection;
        if (textBox && Doc.Selected[0].TextBox?.Role == TextBoxRole.AiQuestion
            && b == SelBarButton.Color)
            return ("颜色固定", null, "题卡题干黑、答案红，不跟笔色走");
        if (textBox && b == SelBarButton.Color)
            return ("颜色", null, "改字色；公式图会跟着一起重烘");
        if (b == SelBarButton.FontSize)
            return ("字号", null, "改选中文字的字号（10/14/18/24/48/64）");
        return b switch
        {
            SelBarButton.Collapse => ("收起操作条", null, "之后只剩一颗圆钮，点它再展开"),
            SelBarButton.Color => ("颜色与粗细", null, "改选中对象的颜色 / 粗细 / 线型"),
            SelBarButton.Lock => ("锁定", null, "锁定后不参与框选和全选；直接点击可单独选中解锁"),
            SelBarButton.Layer => ("层级", null, "置顶 / 置底"),
            SelBarButton.Export => ("导出", null, "存成图片文件（png / jpg）"),
            SelBarButton.Library => ("收藏", null, "把选中的内容存进「收藏」；已收过不会重复存"),
            SelBarButton.Copy => ("复制一份", null,
                                  "原件原位保留，新副本错位选中"),
            SelBarButton.FlipH => ("左右翻转", null, null),
            SelBarButton.FlipV => ("上下翻转", null, null),
            SelBarButton.Delete => ("删除", Keys.KeyText(KeyAction.DeleteSelected), null),
            SelBarButton.Beautify => ("美化 / 恢复原图", null,
                                      "点一次去黄、提亮、白纸；再点一次恢复原图；不改字，不转图"),
            SelBarButton.Ai => ("AI 识别", null, "把手写内容识别成文本（公式保留）"),
            SelBarButton.More => ("更多", null, "锁定 / 层级 / 保存 / 翻转 / 收藏"),
            SelBarButton.VectorSum => ("合成 a+b", null,
                "平行四边形法则：以两条箭头为邻边补虚线辅助边，并生成合成向量 OC（一步撤销）"),
            SelBarButton.VectorDiff => ("差 a-b", null,
                "三角形减法法则：共起点两条箭头 OA、OB，从 B 指向 A 生成差向量 BA = a - b（一步撤销）"),
            SelBarButton.VectorProjection => ("投影向量", null,
                "第一条箭头在第二条箭头方向上的投影：生成垂线 AH 与投影向量 OH（一步撤销）"),
            SelBarButton.VectorTriangleSum => ("三角形合成 a+b", null,
                "三角形法则：首尾相连箭头 AB、BC 从首起点 A 指向尾终点 C 生成合成向量 AC（一步撤销）"),
            _ => default,
        };
    }

    /// <summary>语言审计用：把引擎侧提示过一遍 `Loc.Tr`（配合 INKTEACH_LOC_AUDIT）。</summary>
    internal void AuditEngineTips()
    {
        void Probe(string s)
        {
            if (!string.IsNullOrEmpty(s)) Loc.Tr(s);
        }
        for (int i = 0; i < 9; i++)
        {
            var (title, note) = PptMenuTip(i);
            Probe(title); Probe(note);
        }
        foreach (SelBarButton b in Enum.GetValues<SelBarButton>())
        {
            var (title, key, note) = BarButtonTip(b);
            Probe(title); Probe(key); Probe(note);
        }
    }
}
