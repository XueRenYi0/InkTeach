using System.Numerics;
using InkEngine;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkUi;

/// <summary>
/// 更新说明页（原「使用说明」页位，2026-12-31 切换）。
///
/// 复用「更多」面板（MorePage.Help / id "more.help" / HelpTileCode = 8 / F1），
/// 单列卡片时间线展示本版与近期版本的简要更新内容；若检测到待装新版本，
/// 顶部额外高亮展示其更新摘要。
/// </summary>
public sealed partial class FullUi
{
    private const int HelpTileCode = 8;       // 不占 3..7，保持既有墨迹格编号不变
    private const float NotesVerFont = 14f;
    private const float NotesDateFont = 11.5f;
    private const float NotesBadgeFont = 11f;
    private const float NotesBodyFont = 12.5f;
    private const float NotesCardGap = 12f;
    private const float NotesCardPadX = 16f;
    private const float NotesCardPadY = 12f;
    private const float NotesHeadH = 26f;
    private const float NotesItemGap = 6f;

    private readonly record struct ReleaseNoteEntry(string Version, string Date, string[] Items);

    private static readonly ReleaseNoteEntry[] ReleaseNotesEntries =
    {
        new("11.4.10", "2027-01-02", new[]
        {
            "PDF 无锁读取与变更热同步：64MB 以内 PDF 打开不再锁死原文件，外部修改保存后切回自动弹出顶部「同步更新」卡片，一键同步最新页面；同时防止导出 PDF 的干净底页被外部修改后误覆盖",
            "PDF 页级指纹对齐与孤儿页保护：基于去页眉页脚视觉指纹与保序 / 调序算法，PDF 插页、删页、调序或跨分辨率缩放时原板书自动精准对齐；被删旧页的板书收进「历史墨迹…」，可一键贴到当前页",
            "跨路径改名 / 复制识别与 WPS 稳定页键：PDF / PPT 改名或移动目录自动关联原板书；复制副本默认空白，防止分班串板书并支持一键独立导入；WPS 放映缺失 SlideID 时自动读取 pptx 稳定页键，增删页不再串页",
            "文档多场次历史墨迹与导出带板书图片：文档模式接入多场次历史墨迹归档与手动调取；文档与 PPT 新增「导出 / 另存为带板书图片」；导出批注 PDF 支持合并全部历史场次",
            "文档概览与多语言修复：修复文档概览缩略图外观切换竞态，补齐 9 种语言翻译",
        }),
        new("11.4.9", "2027-01-02", new[]
        {
            "三角函数新建与手写识别升级：正弦 / 余弦 / 正弦型新建默认 1 个周期 [0, 2π] 并防横拉削顶，轴端支持归零、π/2 轻吸附与 π 制读数；手写识别正余弦 / 波浪线精准贴合原墨迹",
            "文档概览侧栏：文档模式新增「文档概览」页面缩略图侧栏，支持滚轮 / 滚动条浏览与点击跳页",
            "双屏文档副屏穿透：双屏文档模式副屏自动透明并鼠标穿透，不再遮挡副屏内容",
            "导出批注 PDF 目录与文件名优化：默认优先保存到原 PDF 所在目录，默认文件名改为「原名-InkTeach 批注.pdf」",
            "PPT 墨迹自动保存与另存为带板书 PPT：拆分「自动保存」与「自动恢复」，支持多场次历史墨迹归档 / 调取及「另存为带板书 PPT」原生矢量 InkML 导出",
            "自动更新修复：修复加速站前缀、多源截断与清单缓存问题",
        }),
        new("11.4.8", "2027-01-02", new[]
        {
            "5 套独立教学方案：设置 → 工具栏新增「通用 / 数学 / 理科 / 文科 / 极简」5 套独立方案，工具栏按钮、四个浮动条与快捷呼出各自独立保存、互不干扰，支持一键恢复本方案默认；「按钮数量（精简 / 自定义 / 全部）」收进控制卡更清晰",
            "四个浮动条独立设置与位置记忆：侧边翻页条、底部翻页条、放大条、批注栏拆为独立卡片（并入「工具栏 → 浮动条布局」），各管各的开关、大小、外框不透明度、横 / 竖排与拖动位置，重开 PPT / 重启软件严格留在原位；新增「上课时锁定条位置」开关（默认关闭）",
            "竖排 / 顶排工具条图形与收藏面板修复：修复工具条放在屏幕左右两侧或顶部时，图形 / 收藏面板被压扁只剩页签及选中操作条跑到屏幕顶部的问题，且不再把临时挤小的高度写入设置",
            "快捷键与多语言细节修复：修复快捷键「全局生效」勾选框点击响应，补齐 9 种语言翻译并明确区分外框不透明度与待机半透明说明",
        }),
        new("11.4.7", "2027-01-01", new[]
        {
            "手绘多边形识别优化：放宽手绘三角形、矩形、平行四边形、菱形、梯形的收口缺口、边直度与多边形专用拟合容差，减少略歪手绘不成型的问题（手画矩形识别率提升至 100%）",
            "防止略弯三角形误判成扇形：收严扇形弧径向圆度并新增同张角圆弧鼓度校验（≥ 70% 真圆弧鼓度），边画略弯的三角形不再被误识别成扇形；同时修复 InkNearOutline 提前跳出导致最大偏离失真的问题",
        }),
        new("11.4.6", "2027-01-01", new[]
        {
            "修复一体机多指触摸卡死：边缘翻页条与小白点按指针 ID 精确跟踪抬手，新增触点存活校验（PointerLiveness），消除多指按压翻页键与画布后残留幽灵触点导致整屏点不动的问题",
            "修复 WPS 与 PowerPoint 混用错乱：新增多级宿主识别（窗口进程 → COM 代理 → 安装目录）与无页码盲翻兜底，彻底解决混用时页码停滞、批注串页或翻页条消失的问题",
            "翻页条/缩放条独立开关、共享外框透明度与全局键提示：设置 → 课件与白板将「显示翻页条」「显示缩放条」拆分为两个独立开关；批注栏、翻页条与缩放条共用「工具条外框透明度」（0% 低透明自动加可读光晕）；快捷键页「全局生效」不可勾选时原地显示原因与改键建议",
        }),
        new("11.4.5", "2026-12-31", new[]
        {
            "分贝仪缩放与全屏壁纸体验升级：修复右下角拖拽缩放方向反转与锚点漂移，改为 1:1 跟手缩放并补齐缩放/移动光标；极简分贝与自习修仙统一徽章右上角常驻 ⛶ 全屏按钮（一键展开全屏壁纸、底栏「退出全屏」缩回徽章），去掉冗余的独立壁纸开关",
            "输入路由与快捷键全局作用域：统一裸翻页键与 Esc 路由（消除更多面板/穿透下的重复翻页与误触发）；所有可编辑批注快捷键支持在设置页单独勾选「全局生效」并自动冲突检测、失败回滚与限频重试",
            "WPS 放映识别、多屏脏区与配置落盘优化：优先按真实窗口进程识别 WPS/PowerPoint 宿主；右缘滚动条并入浮动图元登记表、多屏必画窗口免重复预扫、参数拖动按新旧包围盒双标脏；设置保存按到期排期与失败退避自动落盘",
        }),
        new("11.4.4", "2026-12-31", new[]
        {
            "放映快捷键立即生效：修复桌面批注直接进入 PPT 放映时部分放映快捷键未挂上的问题，模式切换统一先摘旧键再挂新键",
            "翻页不串笔与函数滑块实时重画：修复书写/擦除中途翻页把半截笔迹或撤销记录带到新页的问题，以及拖动含参函数滑块或播放参数动画时曲线延迟刷新的问题",
            "底层解耦与多屏稳定性提升：统一浮动图元脏区与多屏跳帧登记表（消除多屏残影与漏刷），PPT 与文档批注收口到统一笔记仓库，回放会话与计时/点名卡片独立解耦，主循环与输入捕获收口",
        }),
        new("11.4.3", "2026-12-31", new[]
        {
            "面积擦保护补齐全部图形：修复矩形与折线默认被面积擦误擦的问题，现在全部 43 种图形与折线均默认受保护（按住 Alt 可临时局部擦断），交互矢量图不再被误熔；同步统一矩形选中条为图形条",
            "图形轮廓细节修复：修复坐标系轮廓在第一象限多出虚假连线，以及大扇形按 Alt 熔墨时未走高精度圆弧采样的问题",
        }),
        new("11.4.2", "2026-12-31", new[]
        {
            "未闭合多边形容错升级：正方形与三角形收口缺口自动补全，支持单边覆盖率放宽至 45%（同时严格守住 V/U 形防误触）",
            "正方形与三角形自动规整：接近 1:1 的矩形自动吸附成标准正方形；三角形支持等边、等腰直角、直角、等腰与底边拉平自动规整",
        }),
        new("11.4.1", "2026-12-31", new[]
        {
            "WPS 与 PowerPoint 切换放映时自动校准宿主与页码，修复卡翻页与换页残留批注",
            "批注栏透明度改为仅调外框（新增 20% / 0% 无框），笔迹与图标文字始终清晰并配对比度光晕；提高拖动门槛防误拖",
            "极简分贝支持黄区 / 红区独立阈值调节，打开自动开始自习正计时",
            "批注态快捷键优先于底层软件；新增「切换颜色」独立绑定（默认跟随画笔键，可拆分或清空）",
            "原「使用说明」升级为「更新说明」，随时查看各版本简要更新内容",
        }),
        new("11.4.0", "2026-12-30", new[]
        {
            "AI 教学引擎全面重构：纯 D2D 矢量公式减重 13.4 MB，新增拆分按钮、AI 作图直出原生图形、自动裁图与变式题/分步讲题",
        }),
        new("11.3.3", "2026-12-30", new[]
        {
            "自习修仙升级 2.0 立体声音效；分贝面板升级分组排版并新增退出悬浮窗；4K 与低配机全自动省电",
        }),
        new("11.3.2", "2026-12-30", new[]
        {
            "自习修仙新增古风五声音阶音效，警戒音与特效音双开关独立记忆",
        }),
        new("11.3.1", "2026-12-30", new[]
        {
            "课件改字保存保留旧批注，损坏或被占用批注文件自动保护；修复 -x² 作图、PPT 定时保存与关机前落盘",
        }),
        new("11.3.0", "2026-12-30", new[]
        {
            "新增分贝监测 / 自习修仙系统，以及自定义函数公式编辑器与导数可视化三件套",
        }),
    };

    private float _helpScroll;

    // =====================================================================
    //  入口 / 键盘 / 滚动
    // =====================================================================

    /// <summary>F1 与「更多 → 更新说明」共用同一个动作。</summary>
    public void ToggleHelp()
    {
        if (_moreOpen && _morePage == MorePage.Help)
        {
            CloseMore();
            return;
        }

        if (!_moreOpen) OpenMore();
        SetMorePage(MorePage.Help, push: true);
        _moreHover = MoreHitNone;
        _morePress = -1;
        _helpScroll = 0f;
        _moreH.To(MoreHelpH(), Tokens.MoreOpenMs);
        Invalidate();
    }

    /// <summary>更新说明页打开时吃掉键盘：Esc/F1 关闭，↑/↓/PageUp/PageDown 滚动。</summary>
    public bool HandleHelpKey(int vk)
    {
        if (!_moreOpen || _morePage != MorePage.Help) return false;
        switch (vk)
        {
            case 0x1B:                         // Esc
            case 0x70:                         // F1
                CloseMore();
                return true;
            case 0x26:                         // ↑
                ScrollHelp(-36f);
                return true;
            case 0x28:                         // ↓
                ScrollHelp(+36f);
                return true;
            case 0x21:                         // PageUp
                ScrollHelp(-(HelpViewportRect().MaxY - HelpViewportRect().MinY) * 0.8f);
                return true;
            case 0x22:                         // PageDown
                ScrollHelp(+(HelpViewportRect().MaxY - HelpViewportRect().MinY) * 0.8f);
                return true;
            default:
                return true;
        }
    }

    private static float HelpShellH => MorePad * 2 + MoreHeaderH + 12f;

    private float HelpLayoutW()
    {
        float w = MathF.Min(MoreWidth(), MathF.Max(240f, (PanelWork.MaxX - PanelWork.MinX) - 16f));
        return MathF.Max(120f, w - MorePad * 2f);
    }

    private bool HasAvailableUpdateBanner()
        => _host != null && _host.State.UpdateStage == UpdateStage.Available;

    private float UpdateBannerHeight(float cardW)
    {
        if (!HasAvailableUpdateBanner()) return 0f;
        float textW = MathF.Max(60f, cardW - NotesCardPadX * 2f);
        string notes = _host?.State.UpdateNotes ?? "";
        float bodyH = notes.Length > 0
            ? MathF.Max(20f, _widgets.MeasureWrappedHeight(notes, textW, NotesBodyFont) + 2f)
            : 0f;
        return NotesCardPadY * 2f + NotesHeadH + (bodyH > 0f ? NotesItemGap + bodyH : 0f);
    }

    private float NoteEntryHeight(in ReleaseNoteEntry entry, float cardW)
    {
        float itemW = MathF.Max(60f, cardW - NotesCardPadX * 2f - 16f);
        float h = NotesCardPadY * 2f + NotesHeadH + NotesItemGap;
        for (int i = 0; i < entry.Items.Length; i++)
        {
            float lineH = MathF.Max(20f, _widgets.MeasureWrappedHeight(entry.Items[i], itemW, NotesBodyFont) + 2f);
            h += lineH + (i + 1 < entry.Items.Length ? NotesItemGap : 0f);
        }
        return h;
    }

    /// <summary>全部版本卡片在当前宽度下的真实总高度。</summary>
    private float HelpDesiredH()
    {
        float w = HelpLayoutW();
        float total = 0f;
        float bannerH = UpdateBannerHeight(w);
        if (bannerH > 0f) total += bannerH + NotesCardGap;
        for (int i = 0; i < ReleaseNotesEntries.Length; i++)
            total += NoteEntryHeight(ReleaseNotesEntries[i], w) + (i + 1 < ReleaseNotesEntries.Length ? NotesCardGap : 0f);
        return total + 6f;
    }

    private float MoreHelpH()
    {
        float workH = PanelWork.MaxY - PanelWork.MinY;
        float maxPanel = MathF.Max(260f, MathF.Min(workH - 16f, MathF.Min(workH * 0.80f, 520f)));
        return MathF.Min(HelpShellH + HelpDesiredH(), maxPanel);
    }

    /// <summary>可见内容区（滚动视口）。</summary>
    private RectF HelpViewportRect()
    {
        var r = MoreRect();
        float y = MoreHeaderRect().MaxY + 12f;
        return new RectF
        {
            MinX = r.MinX + MorePad,
            MinY = y,
            MaxX = r.MaxX - MorePad,
            MaxY = MathF.Max(y, r.MaxY - MorePad),
        };
    }

    /// <summary>内容的完整矩形（可以比视口高；绘制时向上平移 _helpScroll）。</summary>
    private RectF HelpFullContentRect()
    {
        var v = HelpViewportRect();
        float h = MathF.Max(v.MaxY - v.MinY, HelpDesiredH());
        return new RectF
        {
            MinX = v.MinX,
            MinY = v.MinY - _helpScroll,
            MaxX = v.MaxX,
            MaxY = v.MinY - _helpScroll + h,
        };
    }

    private float HelpMaxScroll()
    {
        float vh = HelpViewportRect().MaxY - HelpViewportRect().MinY;
        return MathF.Max(0f, HelpDesiredH() - vh);
    }

    private void ScrollHelp(float delta)
    {
        float max = HelpMaxScroll();
        float next = Math.Clamp(_helpScroll + delta, 0f, max);
        if (MathF.Abs(next - _helpScroll) < 0.01f) return;
        _helpScroll = next;
        Invalidate();
    }

    // =====================================================================
    //  绘制
    // =====================================================================

    private void DrawReleaseNotes(ID2D1DeviceContext ctx, in RectF content)
    {
        float w = content.MaxX - content.MinX;
        float y = content.MinY;

        if (HasAvailableUpdateBanner())
        {
            float bh = UpdateBannerHeight(w);
            var banner = new RectF { MinX = content.MinX, MinY = y, MaxX = content.MaxX, MaxY = y + bh };
            DrawUpdateBanner(ctx, banner);
            y += bh + NotesCardGap;
        }

        string currentVer = ProductInfo.Version;
        for (int i = 0; i < ReleaseNotesEntries.Length; i++)
        {
            var entry = ReleaseNotesEntries[i];
            float ch = NoteEntryHeight(entry, w);
            var card = new RectF { MinX = content.MinX, MinY = y, MaxX = content.MaxX, MaxY = y + ch };
            DrawReleaseNoteCard(ctx, card, entry, string.Equals(entry.Version, currentVer, StringComparison.OrdinalIgnoreCase));
            y += ch + NotesCardGap;
        }
    }

    private void DrawUpdateBanner(ID2D1DeviceContext ctx, in RectF card)
    {
        var rr = new RoundedRectangle(new Vortice.RawRectF(card.MinX, card.MinY, card.MaxX, card.MaxY), 12f, 12f);
        var fill = new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, _dark ? 0.16f : 0.08f);
        var edge = new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, _dark ? 0.56f : 0.36f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, fill));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, edge), 1.2f);

        float x = card.MinX + NotesCardPadX;
        float y = card.MinY + NotesCardPadY;
        var headR = new RectF { MinX = x, MinY = y, MaxX = card.MaxX - NotesCardPadX, MaxY = y + NotesHeadH };
        string title = "发现新版本";
        float tw = _widgets.MeasureSemiBold(title, NotesVerFont);
        _widgets.TextSemiBold(ctx, title, headR, NotesVerFont, Brush(ctx, Tokens.Accent), center: false);

        string status = _host?.State.UpdateText ?? "";
        if (status.Length > 0)
        {
            var statusR = new RectF { MinX = x + tw + 10f, MinY = y, MaxX = headR.MaxX, MaxY = y + NotesHeadH };
            _widgets.TextLeftMiddle(ctx, status, statusR, NotesDateFont, Brush(ctx, InkCol));
        }

        string notes = _host?.State.UpdateNotes ?? "";
        if (notes.Length > 0)
        {
            var bodyR = new RectF
            {
                MinX = x, MinY = y + NotesHeadH + NotesItemGap,
                MaxX = card.MaxX - NotesCardPadX, MaxY = card.MaxY - NotesCardPadY,
            };
            _widgets.Text(ctx, notes, bodyR, NotesBodyFont, Brush(ctx, InkCol), center: false);
        }
    }

    private void DrawReleaseNoteCard(ID2D1DeviceContext ctx, in RectF card, in ReleaseNoteEntry entry, bool isCurrent)
    {
        var rr = new RoundedRectangle(new Vortice.RawRectF(card.MinX, card.MinY, card.MaxX, card.MaxY), 12f, 12f);
        Color4 fill = isCurrent
            ? (_dark ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.10f)
                     : new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.045f))
            : (_dark ? new Color4(1f, 1f, 1f, 0.04f) : new Color4(0f, 0f, 0f, 0.025f));
        Color4 border = isCurrent
            ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, _dark ? 0.50f : 0.34f)
            : BorderCol;
        ctx.FillRoundedRectangle(rr, Brush(ctx, fill));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, border), isCurrent ? 1.2f : 1f);

        float x = card.MinX + NotesCardPadX;
        float right = card.MaxX - NotesCardPadX;
        float y = card.MinY + NotesCardPadY;
        string verText = "v" + entry.Version;
        float vw = _widgets.MeasureSemiBold(verText, NotesVerFont);
        var verR = new RectF { MinX = x, MinY = y, MaxX = MathF.Min(right, x + vw + 8f), MaxY = y + NotesHeadH };
        _widgets.TextSemiBold(ctx, verText, verR, NotesVerFont, Brush(ctx, InkCol), center: false);

        if (isCurrent)
        {
            const string badgeText = "当前版本";
            float bw = MathF.Max(52f, _widgets.MeasureSemiBold(badgeText, NotesBadgeFont) + 16f);
            float bx = verR.MaxX + 4f;
            float by = y + (NotesHeadH - 20f) * 0.5f;
            var badgeR = new RectF { MinX = bx, MinY = by, MaxX = bx + bw, MaxY = by + 20f };
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(badgeR.MinX, badgeR.MinY, badgeR.MaxX, badgeR.MaxY), 10f, 10f),
                Brush(ctx, Tokens.Accent));
            _widgets.TextSemiBold(ctx, badgeText, badgeR, NotesBadgeFont, Brush(ctx, Tokens.AccentInk), center: true);
        }

        float dw = _widgets.Measure(entry.Date, NotesDateFont) + 4f;
        var dateR = new RectF { MinX = right - dw, MinY = y, MaxX = right, MaxY = y + NotesHeadH };
        _widgets.TextLeftMiddle(ctx, entry.Date, dateR, NotesDateFont, Brush(ctx, MutedCol));

        float iy = y + NotesHeadH + NotesItemGap;
        float itemX = x + 14f;
        float itemW = MathF.Max(60f, right - itemX);
        var dotCol = isCurrent ? Tokens.Accent : MutedCol;
        for (int i = 0; i < entry.Items.Length; i++)
        {
            string line = entry.Items[i];
            float lineH = MathF.Max(20f, _widgets.MeasureWrappedHeight(line, itemW, NotesBodyFont) + 2f);
            ctx.FillEllipse(new Ellipse(new Vector2(x + 4f, iy + 9.5f), 2.5f, 2.5f), Brush(ctx, dotCol));
            var lr = new RectF { MinX = itemX, MinY = iy, MaxX = right, MaxY = iy + lineH };
            _widgets.Text(ctx, line, lr, NotesBodyFont, Brush(ctx, InkCol), center: false);
            iy += lineH + NotesItemGap;
        }
    }

    // ---- 自检入口（保留旧签名兼容 App.Dev.PageShow.cs）----------------
    internal bool HelpOpenForTest => _moreOpen && _morePage == MorePage.Help;
    internal int HelpTabForTest => 0;
    internal RectF HelpTabRectForTest(int i) => RectF.Empty;

    internal void OpenHelpForTest()
    {
        if (!_moreOpen) OpenMore();
        SetMorePage(MorePage.Help, push: true);
        _moreHover = MoreHitNone;
        _helpScroll = 0f;
        _moreH.Jump(MoreHelpH());
        Invalidate();
    }

    internal void SetHelpTabForTest(int tab) { }
    internal float HelpScrollForTest => _helpScroll;
    internal float HelpMaxScrollForTest => HelpMaxScroll();
    internal RectF HelpViewportRectForTest => HelpViewportRect();
    internal float HelpDesiredHForTest => HelpDesiredH();
    internal float HelpMoreHForTest => MoreHelpH();
}
