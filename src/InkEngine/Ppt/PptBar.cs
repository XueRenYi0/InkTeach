// [职责] 合并翻页与缩放条几何（横/竖排热区、菜单/页号/缩放浮层定位）。
// [测试] --unittest PageZoomBar / --ppttest / --zoomtest

// [职责] 翻页/缩放合并条纯几何（水平/竖排、热区、浮层、兼容旧版几何）。
// [入口] Ppt.cs / Overlay.PptBar.cs；单测 --unittest PageZoomBar
using System.Numerics;

namespace InkEngine;

/// <summary>PPT 控件条上"点到了哪一块"。</summary>
internal enum PptBarZone
{
    None = 0,
    LeftArrow,      // ◀ 上一页
    RightArrow,     // ▶ 下一页
    Page,           // 页码格：**点它直接开页号面板**；按下后移动 = 拖条
    Focus,          // PPT 专用：放大镜（聚焦进入 / 退出）
    Menu,           // 最右 ☰：**点它开 / 收菜单**
    // ---- 下面三档只在文档模式（PDF / 图片）那条**独立的缩放条**里有 ----
    ZoomOut,        // −：缩小一档
    ZoomPct,        // 百分比：**点它开缩放档位浮层**；按住拖 = 挪缩放条
    ZoomIn,         // ＋：放大一档
}

/// <summary>
/// 屏幕上那**一条**翻页控件：`[◀] [页码] [▶] │ [☰]`（PPT / 白板 / 文档共用）。
/// 文档模式（PDF / 图片）另有一条**独立的缩放条**：`[−] [100% ▾] [+]`（见下面 ZoomBar 段）。
///
/// 沿革（用户 2026-09-26 / 09-27 / 10-02 / 11-15 五次拍板，设计过程见 计划-PPT条-单条与拖动.md）：
///   · 第一版参考 Inkeys：底部左、右**各一条** ＋ 可拖的进度条 ＋ 长按菜单；
///   · 第二版收成现在这样：**只留一条**、**删掉进度条**（改成"点页码弹面板跳页"）、
///     **加拖动位置**（默认左下角，重启还记得），长按仍然是菜单；
///   · 第三版（2026-09-27 晚）**删掉「⋮」**：它本来夹在页码和 ▶ 之间，把一对箭头
///     从中间劈开了（`◀ 3/12` 和 `▶` 看着不像一套），而且它是从页码格里**抠**出来的
///     ——页码数字按整格居中，悬停高亮只画在被抠小的那块上，两者差 14 逻辑像素。
///     删掉之后页码格恢复**黄金矩形**、数字与高亮对齐，三个热区各 ≈50~78 宽；
///   · 第四版（2026-10-02 第五轮）**取消长按入口**：单击页码 = 打开菜单，
///     原页号面板降为菜单第一项「指定页码跳转」——"跳页"和"退出"点一下都看得见，
///     长按整段空出来给"功能提示"的触摸长按（见 调研-悬停提示-Tooltip.md 10.3）。
///   · 第五版（2026-11-15）**菜单从页码格里拆出来**：页码格回归"点一下 = 页号面板"
///     （跳页是最高频动作，不该再借道菜单）；菜单有了自己的**三横线「☰」**按钮，长在
///     最右，三种模式（PPT / 白板 / 文档）共用。菜单**不再跟条同宽**（固定 180）：它是
///     一个独立浮层，和条同宽反而把四字条目撑得很空。条**不镜像**——不管拖到屏幕哪边，
///     永远是"页码在左、☰ 在最右"，老师的手感才固定。
///   · 第六版（2026-11-16，本轮）**文档模式的缩放组离开翻页条**：原来 366 宽的条在窄窗口
///     会撞上底部居中的主工具条，而"翻页"和"缩放"本来就是两件事。参考浏览器 PDF 阅读器
///     （Edge / Chrome）把缩放做成右下角独立小控件：文档模式 = **左下翻页条（206，和 PPT /
///     白板逐像素相同）＋ 右下缩放条（152）**，两条各自可拖、各自记位置；窄窗口时缩放条
///     往左让，绝不重叠。
///
/// 三条硬约束（改尺寸时别碰）：
///   · **高 = 主界面那条的高**（`InkUi.Tokens.BarHeight`）。引擎看不见界面工程的令牌
///     （分层纪律：依赖只能从上往下），所以这个数只能写两遍——靠 `--ppttest` 里
///     "两个数相等"那条断言兜住，不然改一个忘另一个；
///   · **页码格是黄金矩形**（`BarH × 1.618` = 90.6）——它是视觉主体，两端箭头是配角；
///   · 热区高度 ≥48（教室里是手指/笔，不是鼠标）。
///
/// 这个类**只有几何**：位置怎么算、点到了哪一块、面板摆在哪。
/// 状态（悬停 / 拖动 / 菜单与面板开合）在 `InkEngine`（见 Ppt.cs），绘制在 `Overlay`。
/// 尺度和命中都乘 DPI（物理像素）——浮层和选中操作条同一套规矩。
/// </summary>
internal static class PptBar
{
    // ---- 尺度（逻辑像素）----
    public const float BarH = 60f;
    public const float ArrowW = 40f;
    public const float PageCellW = BarH * 1.618f;            // ≈ 90.6（黄金矩形）
    public const float MenuBtnW = 40f;                       // 最右 ☰ 的点击格
    /// <summary>PPT 专用放大镜格（只在 PPT 放映时出现，放在 ☰ 左边）。</summary>
    public const float FocusBtnW = 40f;
    /// <summary>页码组与右侧按钮之间的分隔带：**1px 竖线画在正中间**，两边各留 3.5 的呼吸。
    /// 这一带不算热区（见 <see cref="ZoneAt"/>）——点在线上不动作，也不会漏成画布笔画。</summary>
    public const float MenuGapW = 8f;
    /// <summary>普通条宽：`[◀] [页码] [▶] │ [☰]` = 219（PDF / 白板 / 无聚焦按钮时）。</summary>
    public const float BarW = ArrowW * 2f + PageCellW + MenuGapW + MenuBtnW;   // ≈ 219
    /// <summary>PPT 放映时多一格放大镜：`[◀] [页码] [▶] │ [🔍] [☰]`。</summary>
    public static float BarWFor(bool focus)
        => BarW + (focus ? FocusBtnW : 0f);
    public const float EdgeMargin = 16f;                     // 默认位置离屏幕左/右/下边

    // ---- 文档模式的缩放条（2026-11-16）：`[−] [100% ▾] [+]`，独立一条 ----
    // 参考 Edge / Chrome 的 PDF 缩放控件：右下角一颗独立小胶囊，不跟翻页条拴在一起。
    public const float ZoomBtnW = 40f;                       // − / ＋ 的点击格
    public const float ZoomPctW = 72f;                       // 百分比格（含 ▾）
    /// <summary>缩放条宽 = 40 + 72 + 40 = 152（≈150）。**不缩**：窄窗口靠挪位置让开。</summary>
    public const float ZoomBarW = ZoomBtnW * 2f + ZoomPctW;

    /// <summary>拖动的判定阈值（逻辑像素）：移动超过它 = 拖条；
    /// 没动过再松手 = 单击（开面板）。8 比界面的 `DragThreshold`(4) 松一点：
    /// 手指按住不动时多少会抖，卡太紧会把"想点页码"拖成"挪条"。</summary>
    public const float DragSlop = 8f;

    // ---- 页号面板（点页码格直接进来）----
    public const int GridCols = 10;          // 每行 10 个页号
    public const float GridCell = 44f;       // 格子 44×44（触摸点得中）
    public const float GridGap = 6f;
    public const float PanelPad = 8f;
    public const float PanelGap = 8f;        // 面板与条之间的缝

    // ---- 菜单（**点最右 ☰** 弹出来的那张）----
    // **宽度固定 180**（2026-11-15 用户定）：菜单是独立浮层，不跟条宽走。
    // 跟条同宽时条目左右各空一大截，"小巧精致"就没了；固定宽之后三种模式（PPT /
    // 白板 / 文档）的菜单是同一个盒子，换模式不跳尺寸。
    public const float MenuW = 180f;
    public const float MenuItemH = 40f;
    public const float MenuGap = 8f;
    public const float MenuPad = 6f;
    /// <summary>菜单离屏幕边至少留这么多（夹紧用；比条的 <see cref="EdgeMargin"/> 小一档，
    /// 因为菜单是"临时摊开的一张纸"，贴边一点无妨）。</summary>
    public const float MenuMargin = 12f;

    // ---- 缩放档位浮层（点百分比弹出来的那张）----
    /// <summary>浮层宽（**独立浮层**，不跟条同宽；和菜单同一套哲学）。</summary>
    public const float ZoomMenuW = 140f;
    public const float ZoomMenuItemH = 32f;
    public const float ZoomMenuGap = 8f;
    public const float ZoomMenuPad = 6f;
    /// <summary>锚在百分比格上：横向以它为中心，纵向**优先开在条上方**（和菜单 / 页号面板同方向）。</summary>
    /// <remarks>
    /// 2026-11-16 档位表扩到 **9 行**（适合×2 + 50/75/100/125/150/200/300）：
    /// 高度 = 9×32 + 12 = 300 逻辑像素。1366×768 屏上条顶约在 704，
    /// 上方还有 396 ≥ 300，仍然开得下；下方只在"上方真放不下"时才翻下去，
    /// 两边都放不下就贴顶——`maxY` 已经夹过 `h`，所以整块永远落在屏内、行不裁。
    /// </remarks>
    public static RectF ZoomMenuRect(in RectF bar, int itemCount, float dpi, in RectF screen)
    {
        float w = ZoomMenuW * dpi;
        float h = (itemCount * ZoomMenuItemH + ZoomMenuPad * 2f) * dpi;
        float gap = ZoomMenuGap * dpi;
        float m = MenuMargin * dpi;

        float minX = screen.MinX + m, maxX = screen.MaxX - m - w;
        if (maxX < minX) maxX = minX;
        float minY = screen.MinY + m, maxY = screen.MaxY - m - h;
        if (maxY < minY) maxY = minY;

        if (IsVerticalBar(bar))
        {
            // 竖排：贴条内侧展开（左半屏向右开，右半屏向左开），纵向跟随百分比格居中并夹紧。
            // 独立竖排缩放条高度 = 3 格，锚自己的百分比格；合并是竖条时仍锚合并条内的缩放组。
            var pctV = (bar.MaxY - bar.MinY) <= (MergedZoomCellH * 3f + 4f) * dpi
                ? ZoomPctCell(bar, dpi, true)
                : MergedZoomPctCell(bar, dpi, true);
            bool barLeftHalf = (bar.MinX + bar.MaxX) * 0.5f <= (screen.MinX + screen.MaxX) * 0.5f;
            float vx = barLeftHalf ? bar.MaxX + gap : bar.MinX - gap - w;
            vx = Math.Clamp(vx, minX, maxX);
            float anchorCy = (pctV.MinY + pctV.MaxY) * 0.5f;
            float vy = Math.Clamp(anchorCy - h * 0.5f, minY, maxY);
            return new RectF { MinX = vx, MinY = vy, MaxX = vx + w, MaxY = vy + h };
        }

        RectF pct = IsLegacyZoomBar(bar, dpi) ? ZoomPctCell(bar, dpi) : MergedZoomPctCell(bar, dpi, false);
        float cx = (pct.MinX + pct.MaxX) * 0.5f;
        float x = cx - w * 0.5f;
        x = Math.Clamp(x, minX, maxX);

        float top = bar.MinY - gap - h;
        if (top < minY)
        {
            // 上方放不下：**只有下面真的装得下**才翻下去；两边都紧就贴顶（不裁行）。
            float below = bar.MaxY + gap;
            top = below + h <= maxY ? below : minY;
        }
        top = Math.Clamp(top, minY, maxY);
        return new RectF { MinX = x, MinY = top, MaxX = x + w, MaxY = top + h };
    }

    private static bool IsVerticalBar(in RectF bar)
        => (bar.MaxY - bar.MinY) > (bar.MaxX - bar.MinX);

    private static bool IsLegacyZoomBar(in RectF bar, float dpi)
        => !IsVerticalBar(bar)
        && MathF.Abs((bar.MaxX - bar.MinX) - ZoomBarW * dpi) < 0.5f * dpi;

    public static RectF ZoomMenuItemRect(in RectF menu, int index, float dpi)
    {
        float pad = ZoomMenuPad * dpi, h = ZoomMenuItemH * dpi;
        return new RectF
        {
            MinX = menu.MinX + pad, MinY = menu.MinY + pad + index * h,
            MaxX = menu.MaxX - pad, MaxY = menu.MinY + pad + (index + 1) * h,
        };
    }

    /// <summary>由左上角位置算矩形（位置是物理像素）。PPT 聚焦时多一格放大镜。</summary>
    public static RectF RectAt(float x, float y, float dpi, bool focus = false) => new()
    {
        MinX = x, MinY = y,
        MaxX = x + BarWFor(focus) * dpi, MaxY = y + BarH * dpi,
    };

    /// <summary>默认位置：**屏幕左下角**（用户 2026-09-26 定的："因为 PPT 本来的工具
    /// 就在这里"——PPT 放映时自己的控制条也在左下角，老师的视线本来就在那儿）。</summary>
    public static Vector2 DefaultTopLeft(in RectF screen, float dpi)
        => new(screen.MinX + EdgeMargin * dpi, screen.MaxY - EdgeMargin * dpi - BarH * dpi);

    /// <summary>把位置夹进屏幕（离边至少 <see cref="EdgeMargin"/>）——
    /// **拖出去找不回来**是这个功能最坏的失败模式。</summary>
    public static Vector2 ClampTopLeft(float x, float y, in RectF screen, float dpi, bool focus = false)
    {
        float w = BarWFor(focus) * dpi, h = BarH * dpi, m = EdgeMargin * dpi;
        float minX = screen.MinX + m, maxX = screen.MaxX - m - w;
        if (maxX < minX) maxX = minX;                  // 屏幕比条还窄：钉在左边
        float minY = screen.MinY + m, maxY = screen.MaxY - m - h;
        if (maxY < minY) maxY = minY;
        return new Vector2(Math.Clamp(x, minX, maxX), Math.Clamp(y, minY, maxY));
    }

    /// <summary>◀ / ▶ 格（40 宽）。**从左边数**：翻页组永远在最左、不镜像；
    /// 右边那格落在页码格右边界。</summary>
    public static RectF ArrowCell(in RectF bar, bool left, float dpi)
    {
        float a = ArrowW * dpi;
        float x = left ? bar.MinX : bar.MinX + (ArrowW + PageCellW) * dpi;
        return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + a, MaxY = bar.MaxY };
    }

    /// <summary>页码格（中格，黄金矩形）——**点它开页号面板**，页码文字也在这块里居中。</summary>
    public static RectF MidCell(in RectF bar, float dpi)
    {
        float a = ArrowW * dpi;
        return new RectF
        {
            MinX = bar.MinX + a, MinY = bar.MinY,
            MaxX = bar.MinX + a + PageCellW * dpi, MaxY = bar.MaxY,
        };
    }

    /// <summary>最右的 ☰ 格（40 宽，热区整高）。</summary>
    public static RectF MenuCell(in RectF bar, float dpi)
    {
        float m = MenuBtnW * dpi;
        return new RectF { MinX = bar.MaxX - m, MinY = bar.MinY, MaxX = bar.MaxX, MaxY = bar.MaxY };
    }

    /// <summary>PPT 聚焦格：在 ☰ 左边，40 宽。</summary>
    public static RectF FocusCell(in RectF bar, float dpi)
    {
        float m = MenuBtnW * dpi;
        return new RectF
        {
            MinX = bar.MaxX - m - FocusBtnW * dpi, MinY = bar.MinY,
            MaxX = bar.MaxX - m, MaxY = bar.MaxY,
        };
    }

    /// <summary>页码组与右侧按钮之间那条 1px 竖线的中心 x（绘制用；命中把整条分隔带留空）。</summary>
    public static float DividerX(in RectF bar, float dpi, bool focus = false)
        => bar.MaxX - (MenuBtnW + (focus ? FocusBtnW : 0f) + MenuGapW * 0.5f) * dpi;

    // ---- 文档模式的缩放条（`bar` 参数一律是**它自己的矩形**，不是翻页条）----

    /// <summary>默认位置：**屏幕右下角**，右边距 / 下边距和翻页条**镜像对称**。</summary>
    public static Vector2 ZoomBarDefaultTopLeft(in RectF screen, float dpi)
        => new(screen.MaxX - EdgeMargin * dpi - ZoomBarW * dpi,
               screen.MaxY - EdgeMargin * dpi - BarH * dpi);

    /// <summary>独立缩放条逻辑尺寸（横向 152×56；竖向 56×108，3 个高 36 的格子）。</summary>
    public static (float W, float H) ZoomBarSize(bool vertical)
        => vertical ? (BarH, MergedZoomCellH * 3f) : (ZoomBarW, BarH);

    /// <summary>由缩放条的左上角算矩形（物理像素）。</summary>
    public static RectF ZoomBarRectAt(float x, float y, float dpi, bool vertical = false)
    {
        var (w, h) = ZoomBarSize(vertical);
        return new RectF { MinX = x, MinY = y, MaxX = x + w * dpi, MaxY = y + h * dpi };
    }

    /// <summary>把缩放条的位置夹进屏幕（同 <see cref="ClampTopLeft"/>，宽度用自己的）。</summary>
    public static Vector2 ClampZoomBarTopLeft(float x, float y, in RectF screen, float dpi, bool vertical = false,
        float margin = EdgeMargin)
    {
        var (sw, sh) = ZoomBarSize(vertical);
        float w = sw * dpi, h = sh * dpi, m = margin * dpi;
        float minX = screen.MinX + m, maxX = screen.MaxX - m - w;
        if (maxX < minX) maxX = minX;
        float minY = screen.MinY + m, maxY = screen.MaxY - m - h;
        if (maxY < minY) maxY = minY;
        return new Vector2(Math.Clamp(x, minX, maxX), Math.Clamp(y, minY, maxY));
    }

    /// <summary>
    /// 让缩放条避开翻页条：**先往左让**（贴在翻页条左边，留 8 的缝），
    /// 左边放不下就贴到翻页条右边，再不行就叠到它上方——**永远不缩条**。
    /// 屏幕窄到两条都摆不下时，最后一档交给调用方夹紧（极端情况优先"看得见"）。
    /// </summary>
    public static Vector2 SeparateFromLeftBar(in RectF left, float zx, float zy, in RectF screen, float dpi)
    {
        var z = ZoomBarRectAt(zx, zy, dpi);
        bool overlap = left.MinX < z.MaxX && z.MinX < left.MaxX
                    && left.MinY < z.MaxY && z.MinY < left.MaxY;
        if (!overlap) return new Vector2(zx, zy);

        float gap = MenuGapW * dpi, m = EdgeMargin * dpi;
        float minX = screen.MinX + m, maxX = screen.MaxX - m - ZoomBarW * dpi;
        float w = ZoomBarW * dpi;

        float x = left.MinX - gap - w;                   // ① 贴在翻页条左边
        if (x >= minX) return ClampZoomBarTopLeft(x, zy, screen, dpi);
        x = left.MaxX + gap;                             // ② 左边没地方 → 贴右边
        if (x + w <= screen.MaxX - m) return ClampZoomBarTopLeft(x, zy, screen, dpi);
        float y = left.MinY - gap - BarH * dpi;          // ③ 横向真的摆不下 → 叠在上方
        return ClampZoomBarTopLeft(Math.Clamp(zx, minX, Math.Max(minX, maxX)), y, screen, dpi);
    }

    /// <summary>
    /// <paramref name="box"/> 压到 <paramref name="fixedBox"/> 时，往挪得最少的那一边让开（留 8 的缝）；
    /// 四边都让不开就原地不动。没压到原样返回。
    /// </summary>
    public static RectF KeepClear(in RectF box, in RectF fixedBox, in RectF screen, float dpi)
    {
        bool overlap = !box.IsEmpty && !fixedBox.IsEmpty
                    && box.MinX < fixedBox.MaxX && fixedBox.MinX < box.MaxX
                    && box.MinY < fixedBox.MaxY && fixedBox.MinY < box.MaxY;
        if (!overlap) return box;
        float gap = MenuGapW * dpi, m = EdgeMargin * dpi;
        float w = box.MaxX - box.MinX, h = box.MaxY - box.MinY;
        Span<Vector2> spots =
        [
            new(fixedBox.MinX - gap - w, box.MinY), new(fixedBox.MaxX + gap, box.MinY),
            new(box.MinX, fixedBox.MinY - gap - h), new(box.MinX, fixedBox.MaxY + gap),
        ];
        var best = box;
        float least = float.MaxValue;
        foreach (var s in spots)
        {
            if (s.X < screen.MinX + m - 0.5f || s.X + w > screen.MaxX - m + 0.5f
                || s.Y < screen.MinY + m - 0.5f || s.Y + h > screen.MaxY - m + 0.5f) continue;
            float move = MathF.Abs(s.X - box.MinX) + MathF.Abs(s.Y - box.MinY);
            if (move >= least) continue;
            least = move;
            best = new RectF { MinX = s.X, MinY = s.Y, MaxX = s.X + w, MaxY = s.Y + h };
        }
        return best;
    }

    /// <summary>− 格（横排最左 40；竖排最下 1/3 高 36）。</summary>
    public static RectF ZoomOutCell(in RectF bar, float dpi, bool vertical = false)
    {
        if (!vertical)
            return new() { MinX = bar.MinX, MinY = bar.MinY, MaxX = bar.MinX + ZoomBtnW * dpi, MaxY = bar.MaxY };
        float ch = MergedZoomCellH * dpi;
        float y = bar.MinY + ch * 2f;
        return new() { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + ch };
    }

    /// <summary>百分比格（横排中间 72；竖排中间 1/3 高 36）。</summary>
    public static RectF ZoomPctCell(in RectF bar, float dpi, bool vertical = false)
    {
        if (!vertical)
        {
            float x = bar.MinX + ZoomBtnW * dpi;
            return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + ZoomPctW * dpi, MaxY = bar.MaxY };
        }
        float ch = MergedZoomCellH * dpi;
        float y = bar.MinY + ch;
        return new RectF { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + ch };
    }

    /// <summary>＋ 格（横排最右 40；竖排最上 1/3 高 36）。</summary>
    public static RectF ZoomInCell(in RectF bar, float dpi, bool vertical = false)
    {
        if (!vertical)
        {
            float x = bar.MinX + (ZoomBtnW + ZoomPctW) * dpi;
            return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + ZoomBtnW * dpi, MaxY = bar.MaxY };
        }
        float ch = MergedZoomCellH * dpi;
        return new RectF { MinX = bar.MinX, MinY = bar.MinY, MaxX = bar.MaxX, MaxY = bar.MinY + ch };
    }

    /// <summary>
    /// 翻页条点到了哪一块（不重叠也不留缝）。
    /// 页码组与 ☰ 之间的分隔带（8 宽）**不是热区**——调用方仍然要把它吃掉。
    /// </summary>
    public static PptBarZone ZoneAt(in RectF bar, float x, float y, float dpi, bool focus = false)
    {
        if (!bar.Contains(x, y)) return PptBarZone.None;

        float mb = MenuBtnW * dpi;
        if (x >= bar.MaxX - mb) return PptBarZone.Menu;      // 最右 ☰
        if (focus && x >= bar.MaxX - (MenuBtnW + FocusBtnW) * dpi)
            return PptBarZone.Focus;

        // 分隔带（8 宽）不是热区：它只是两个组之间的呼吸。指针落在这儿什么也不做
        // （调用方仍然把它吃掉，绝不能让这一下漏成画布上的笔画）。
        float groupEnd = bar.MaxX - (MenuBtnW + (focus ? FocusBtnW : 0f) + MenuGapW) * dpi;
        if (x >= groupEnd) return PptBarZone.None;

        float a = ArrowW * dpi;
        if (x < bar.MinX + a) return PptBarZone.LeftArrow;

        float pageEnd = bar.MinX + (ArrowW * 2f + PageCellW) * dpi;
        if (x >= pageEnd - a) return PptBarZone.RightArrow;
        return PptBarZone.Page;
    }

    // ---- 合并翻页 + 缩放条（阶段 3A）：☰ 在翻页组与缩放组正中间，两端各 1px 分隔线 ----
    public const float MergedZoomBtnW = 36f;
    public const float MergedZoomPctW = 66f;
    public const float MergedVertPageH = 44f;
    public const float MergedZoomCellH = 36f;

    /// <summary>合并条逻辑尺寸（横向：364.6×56 / 218.6×56；竖排：56×288 / 56×172）。</summary>
    public static (float W, float H) MergedSize(bool hasZoom, bool vertical)
    {
        if (!vertical)
        {
            float w = ArrowW * 2f + PageCellW + MenuGapW + MenuBtnW;
            if (hasZoom) w += MenuGapW + MergedZoomBtnW * 2f + MergedZoomPctW;
            return (w, BarH);
        }
        float h = ArrowW + MergedVertPageH + ArrowW + MenuGapW + MenuBtnW;
        if (hasZoom) h += MenuGapW + MergedZoomCellH * 3f;
        return (BarH, h);
    }

    public static RectF MergedRectAt(float x, float y, float dpi, bool hasZoom, bool vertical)
    {
        var (w, h) = MergedSize(hasZoom, vertical);
        return new RectF { MinX = x, MinY = y, MaxX = x + w * dpi, MaxY = y + h * dpi };
    }

    public static Vector2 ClampMergedTopLeft(float x, float y, in RectF screen, float dpi,
        bool hasZoom, bool vertical, float margin = EdgeMargin)
    {
        var (mw, mh) = MergedSize(hasZoom, vertical);
        float w = mw * dpi, h = mh * dpi, m = margin * dpi;
        float minX = screen.MinX + m, maxX = screen.MaxX - m - w;
        if (maxX < minX) maxX = minX;
        float minY = screen.MinY + m, maxY = screen.MaxY - m - h;
        if (maxY < minY) maxY = minY;
        return new Vector2(Math.Clamp(x, minX, maxX), Math.Clamp(y, minY, maxY));
    }

    public static RectF MergedArrowCell(in RectF bar, bool prev, float dpi, bool vertical)
    {
        if (!vertical)
        {
            float a = ArrowW * dpi;
            float x = prev ? bar.MinX : bar.MinX + (ArrowW + PageCellW) * dpi;
            return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + a, MaxY = bar.MaxY };
        }
        float v = ArrowW * dpi;
        float y = prev ? bar.MinY : bar.MinY + (ArrowW + MergedVertPageH) * dpi;
        return new RectF { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + v };
    }

    public static RectF MergedPageCell(in RectF bar, float dpi, bool vertical)
    {
        if (!vertical)
        {
            float x = bar.MinX + ArrowW * dpi;
            return new RectF
            {
                MinX = x, MinY = bar.MinY,
                MaxX = x + PageCellW * dpi, MaxY = bar.MaxY,
            };
        }
        float y = bar.MinY + ArrowW * dpi;
        return new RectF
        {
            MinX = bar.MinX, MinY = y,
            MaxX = bar.MaxX, MaxY = y + MergedVertPageH * dpi,
        };
    }

    public static RectF MergedMenuCell(in RectF bar, float dpi, bool hasZoom, bool vertical)
    {
        _ = hasZoom; // 菜单位置只由翻页组一侧决定；缩放组接在它后面
        if (!vertical)
        {
            float x = bar.MinX + (ArrowW * 2f + PageCellW + MenuGapW) * dpi;
            return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + MenuBtnW * dpi, MaxY = bar.MaxY };
        }
        float y = bar.MinY + (ArrowW + MergedVertPageH + ArrowW + MenuGapW) * dpi;
        return new RectF { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + MenuBtnW * dpi };
    }

    private static float HorizontalZoomStart(bool vertical, bool hasZoom)
        => ArrowW * 2f + PageCellW + MenuGapW + MenuBtnW + MenuGapW;

    private static float VerticalZoomStart()
        => ArrowW + MergedVertPageH + ArrowW + MenuGapW + MenuBtnW + MenuGapW;

    public static RectF MergedZoomOutCell(in RectF bar, float dpi, bool vertical)
    {
        if (!vertical)
        {
            float x = bar.MinX + HorizontalZoomStart(false, true) * dpi;
            return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + MergedZoomBtnW * dpi, MaxY = bar.MaxY };
        }
        float y = bar.MinY + (VerticalZoomStart() + MergedZoomCellH * 2f) * dpi;
        return new RectF { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + MergedZoomCellH * dpi };
    }

    public static RectF MergedZoomPctCell(in RectF bar, float dpi, bool vertical)
    {
        if (!vertical)
        {
            float x = bar.MinX + (HorizontalZoomStart(false, true) + MergedZoomBtnW) * dpi;
            return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + MergedZoomPctW * dpi, MaxY = bar.MaxY };
        }
        float y = bar.MinY + (VerticalZoomStart() + MergedZoomCellH) * dpi;
        return new RectF { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + MergedZoomCellH * dpi };
    }

    public static RectF MergedZoomInCell(in RectF bar, float dpi, bool vertical)
    {
        if (!vertical)
        {
            float x = bar.MinX + (HorizontalZoomStart(false, true)
                + MergedZoomBtnW + MergedZoomPctW) * dpi;
            return new RectF { MinX = x, MinY = bar.MinY, MaxX = x + MergedZoomBtnW * dpi, MaxY = bar.MaxY };
        }
        float y = bar.MinY + VerticalZoomStart() * dpi;
        return new RectF { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + MergedZoomCellH * dpi };
    }

    /// <summary>分隔线 1 中心坐标（翻页组与 ☰ 之间）：横排返回 X，竖排返回 Y。</summary>
    public static float MergedDivider1Pos(in RectF bar, float dpi, bool vertical)
    {
        if (!vertical) return bar.MinX + (ArrowW * 2f + PageCellW + MenuGapW * 0.5f) * dpi;
        return bar.MinY + (ArrowW + MergedVertPageH + ArrowW + MenuGapW * 0.5f) * dpi;
    }

    /// <summary>分隔线 2 中心坐标（☰ 与缩放组之间）：横排返回 X，竖排返回 Y。</summary>
    public static float MergedDivider2Pos(in RectF bar, float dpi, bool vertical)
    {
        if (!vertical)
            return bar.MinX + (ArrowW * 2f + PageCellW + MenuGapW + MenuBtnW + MenuGapW * 0.5f) * dpi;
        return bar.MinY + (ArrowW + MergedVertPageH + ArrowW + MenuGapW + MenuBtnW + MenuGapW * 0.5f) * dpi;
    }

    /// <summary>合并条命中（分隔带返回 None，调用方仍吃掉点击）。</summary>
    public static PptBarZone MergedZoneAt(in RectF bar, float x, float y, float dpi,
        bool hasZoom, bool vertical)
    {
        if (!bar.Contains(x, y)) return PptBarZone.None;
        if (MergedArrowCell(bar, prev: true, dpi, vertical).Contains(x, y)) return PptBarZone.LeftArrow;
        if (MergedPageCell(bar, dpi, vertical).Contains(x, y)) return PptBarZone.Page;
        if (MergedArrowCell(bar, prev: false, dpi, vertical).Contains(x, y)) return PptBarZone.RightArrow;
        if (MergedMenuCell(bar, dpi, hasZoom, vertical).Contains(x, y)) return PptBarZone.Menu;
        if (hasZoom)
        {
            if (MergedZoomOutCell(bar, dpi, vertical).Contains(x, y)) return PptBarZone.ZoomOut;
            if (MergedZoomPctCell(bar, dpi, vertical).Contains(x, y)) return PptBarZone.ZoomPct;
            if (MergedZoomInCell(bar, dpi, vertical).Contains(x, y)) return PptBarZone.ZoomIn;
        }
        return PptBarZone.None;
    }

    /// <summary>缩放条点到了哪一块（三格首尾相接，没有分隔带、没有 ☰；支持横排 [−][%][+] / 竖排上到下 [+][%][−]）。</summary>
    public static PptBarZone ZoomBarZoneAt(in RectF bar, float x, float y, float dpi, bool vertical = false)
    {
        if (!bar.Contains(x, y)) return PptBarZone.None;
        if (!vertical)
        {
            if (x < bar.MinX + ZoomBtnW * dpi) return PptBarZone.ZoomOut;
            if (x >= bar.MaxX - ZoomBtnW * dpi) return PptBarZone.ZoomIn;
            return PptBarZone.ZoomPct;
        }
        if (ZoomInCell(bar, dpi, true).Contains(x, y)) return PptBarZone.ZoomIn;
        if (ZoomPctCell(bar, dpi, true).Contains(x, y)) return PptBarZone.ZoomPct;
        if (ZoomOutCell(bar, dpi, true).Contains(x, y)) return PptBarZone.ZoomOut;
        return PptBarZone.None;
    }

    // ---- 菜单（**点 ☰** 弹出来的那张）----

    /// <summary>
    /// 菜单矩形（2026-11-15 定的锚法：**外缘对齐**，条本身不镜像）。
    ///   · 条在屏幕左半边 → 菜单**左缘**贴条左缘（往右摊开）；
    ///   · 条在屏幕右半边 → 菜单**右缘**贴条右缘（往左摊开）；
    ///   · 两边都夹进屏幕（离边 <see cref="MenuMargin"/>）；
    ///   · 优先开在条的上方；上方放不下（条贴着屏幕顶）才改开在下方。
    /// 为什么按"条中心在哪半边"而不是"右边放不放得下"：后者的判定会随菜单宽度漂，
    /// 条拖到某条线上菜单就突然换边；按屏幕中线分，拖到哪儿都是同一个手感。
    /// </summary>
    public static RectF MenuRect(in RectF bar, int itemCount, float dpi, in RectF screen)
    {
        float w = MenuW * dpi;
        float h = (itemCount * MenuItemH + MenuPad * 2f) * dpi;
        float gap = MenuGap * dpi;
        float m = MenuMargin * dpi;

        float barCx = (bar.MinX + bar.MaxX) * 0.5f;
        float scrCx = (screen.MinX + screen.MaxX) * 0.5f;

        float minX = screen.MinX + m, maxX = screen.MaxX - m - w;
        if (maxX < minX) maxX = minX;                            // 屏幕比菜单还窄：钉在左边
        float minY = screen.MinY + m, maxY = screen.MaxY - m - h;
        if (maxY < minY) maxY = minY;

        if (IsVerticalBar(bar))
        {
            bool barLeftHalf = barCx <= scrCx;
            float vx = barLeftHalf ? bar.MaxX + gap : bar.MinX - gap - w;
            vx = Math.Clamp(vx, minX, maxX);
            float vy = Math.Clamp((bar.MinY + bar.MaxY) * 0.5f - h * 0.5f, minY, maxY);
            return new RectF { MinX = vx, MinY = vy, MaxX = vx + w, MaxY = vy + h };
        }

        float x = barCx <= scrCx ? bar.MinX : bar.MaxX - w;      // 外缘对齐
        x = Math.Clamp(x, minX, maxX);

        float top = bar.MinY - gap - h;                          // 先试上方
        if (top < minY) top = bar.MaxY + gap;                    // 上方没地方 → 开在下方
        top = Math.Clamp(top, minY, maxY);
        return new RectF { MinX = x, MinY = top, MaxX = x + w, MaxY = top + h };
    }

    public static RectF MenuItemRect(in RectF menu, int index, float dpi)
    {
        float pad = MenuPad * dpi, h = MenuItemH * dpi;
        return new RectF
        {
            MinX = menu.MinX + pad, MinY = menu.MinY + pad + index * h,
            MaxX = menu.MaxX - pad, MaxY = menu.MinY + pad + (index + 1) * h,
        };
    }

    // ---- 页号面板 ---------------------------------------------------------------

    /// <summary>面板几行（每行 <see cref="GridCols"/> 个页号）。</summary>
    public static int PanelRows(int pageCount) => Math.Max(1, (pageCount + GridCols - 1) / GridCols);

    /// <summary>面板实际用几列（页数不够一行时不留空列）。</summary>
    public static int PanelCols(int pageCount) => Math.Min(GridCols, Math.Max(1, pageCount));

    /// <summary>
    /// 页号面板的位置：**从条的上方往上长**（和"更多"抽屉、图库面板同一套方向）。
    /// 页数多时面板会很高，顶到屏幕顶就贴住（不再往上）；
    /// 横向夹在屏幕内（条在右下角时面板会往左让）。
    /// </summary>
    public static RectF PanelRect(in RectF bar, int pageCount, float dpi, in RectF screen)
    {
        int rows = PanelRows(pageCount), cols = PanelCols(pageCount);
        float w = (cols * GridCell + (cols - 1) * GridGap + PanelPad * 2f) * dpi;
        float h = (rows * GridCell + (rows - 1) * GridGap + PanelPad * 2f) * dpi;
        float gap = PanelGap * dpi;
        float slack = 4f * dpi;
        float minX = screen.MinX + slack;
        float maxX = Math.Max(minX, screen.MaxX - slack - w);
        float minTop = screen.MinY + slack;
        float maxTop = Math.Max(minTop, screen.MaxY - slack - h);

        if (IsVerticalBar(bar))
        {
            // 竖排：贴条内侧展开（左半屏向右、右半屏向左），整块夹在屏幕内不裁切。
            bool barLeftHalf = (bar.MinX + bar.MaxX) * 0.5f <= (screen.MinX + screen.MaxX) * 0.5f;
            float vx = Math.Clamp(barLeftHalf ? bar.MaxX + gap : bar.MinX - gap - w, minX, maxX);
            float vy = Math.Clamp((bar.MinY + bar.MaxY) * 0.5f - h * 0.5f, minTop, maxTop);
            return new RectF { MinX = vx, MinY = vy, MaxX = vx + w, MaxY = vy + h };
        }

        float x = Math.Clamp(bar.MinX, minX, maxX);
        float top = bar.MinY - gap - h;
        if (top < minTop) top = minTop;
        return new RectF { MinX = x, MinY = top, MaxX = x + w, MaxY = top + h };
    }

    /// <summary>面板里第 <paramref name="index"/> 个格子（0 起，对应页号 index+1）。
    /// **绘制和命中读同一个**——各算一遍迟早差几个像素，那表现就是"看得见却点不中"。</summary>
    public static RectF CellRect(in RectF panel, int index, float dpi)
    {
        int row = index / GridCols, col = index % GridCols;
        float pad = PanelPad * dpi, c = GridCell * dpi, gap = GridGap * dpi;
        float x = panel.MinX + pad + col * (c + gap);
        float y = panel.MinY + pad + row * (c + gap);
        return new RectF { MinX = x, MinY = y, MaxX = x + c, MaxY = y + c };
    }

    /// <summary>面板里有没有第 <paramref name="index"/> 个格子（页数不是 <see cref="GridCols"/>
    /// 的整数倍时，最后一行是缺的——不判的话会画出一排空格子）。</summary>
    public static bool HasCell(int index, int pageCount) => index >= 0 && index < pageCount;

    /// <summary>
    /// 缩放条自己的那点状态（位置 ＋ "按下后是单击还是拖动"）。
    ///
    /// 为什么裹成一个对象：ADR-005 D1 要求新状态用组合对象、别往 `Engine` 撒私有字段。
    /// 位置是**物理像素**，NaN = 还没定过（→ 右下角默认位置）。
    /// `Pct` 格和翻页条的页码格同一套手势：没动过 = 单击开浮层，移动超阈值 = 拖条。
    /// </summary>
    internal sealed class ZoomBarState
    {
        public float X = float.NaN, Y = float.NaN;
        public bool Pressed;
        public bool Dragging;
        public float PressX, PressY;       // 按下的屏幕位置（判拖动阈值）
        public float GrabDX, GrabDY;       // 拿起那一刻指针相对条左上角的偏移
    }
}
