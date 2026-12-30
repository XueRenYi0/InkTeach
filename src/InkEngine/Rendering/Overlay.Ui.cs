// [职责] 界面层合成与界面位图上传。
// [测试] --uitest

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using InkLocalization;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>Process memory sampling, used to attribute the footprint to each
/// stage of start-up rather than quoting a single number.</summary>

internal sealed partial class OverlayWindow
{
    // ------------------------------------------------------------------
    //  界面层
    // ------------------------------------------------------------------

    /// <summary>
    /// 界面矩形是否盖住这个**逻辑**屏幕坐标（用于输入的第一次命中测试）。
    /// 传进来的坐标已由引擎除以 DPI 缩放，和界面自己的坐标系一致。
    /// </summary>
    public bool UiBoundsLogicalContains(float screenX, float screenY)
    {
        if (_uiLogicalBounds.IsEmpty) return false;
        return screenX >= _uiLogicalBounds.MinX && screenX < _uiLogicalBounds.MaxX
            && screenY >= _uiLogicalBounds.MinY && screenY < _uiLogicalBounds.MaxY;
    }

    /// <summary>诊断用：界面这一帧占的屏幕矩形。</summary>
    public string UiDebug => _uiBounds.IsEmpty
        ? "无"
        : $"({_uiBounds.MinX:F0},{_uiBounds.MinY:F0})-({_uiBounds.MaxX:F0},{_uiBounds.MaxY:F0})";

    /// <summary>
    /// 布局界面。返回界面这一帧是否可见。
    ///
    /// 坐标约定（这是引擎和界面之间最容易出错的一点，写死在这里）：
    /// 界面拿到的是"自己那块画布"的坐标，永远从 (0,0) 开始，单位是逻辑像素；
    /// 它把悬浮条摆在自己画布里的哪个位置，返回哪个矩形。引擎负责把逻辑矩形
    /// 乘以 dpiScale 变成屏幕上的物理矩形——界面不需要知道物理像素和 DPI。
    /// </summary>
    private bool PrepareUi(InkEngine app)
    {
        // 截图取景/调整期间：界面整块收起来（8.3.0）。
        //
        // 遮罩是"模态"的：工具条留在上面会跟遮罩打架（它在遮罩之上画、会亮着），
        // 而且"直接截取"会把它拍进图里。收起这一块由引擎做（不管界面自己怎么想），
        // 只是这一帧不画/不接输入——"界面崩了再造一个"那三级阶梯说的是 Ui 对象，不受影响。
        if (app.CaptureActive || app.ColorPickActive || app.LibraryPlacementMode)
        {
            _uiLogicalBounds = RectF.Empty;
            _uiBounds = RectF.Empty;
            return false;
        }

        if (!app.UiVisibleNow)
        {
            _uiLogicalBounds = RectF.Empty;
            _uiBounds = RectF.Empty;
            return false;
        }

        float k = Dpi / 96f * app.UiScale;   // 物理 = 界面逻辑 × k（DPI × 界面缩放）

        // 界面看到的"屏幕"是**整块虚拟桌面**，和 `IUiHost.Screen` 是同一个东西。
        //
        // 以前这里给的是**本窗口那一块显示器**的矩形（OriginX/Width 是覆盖窗口自己的）：
        // 同一个概念两个答案，界面按哪个算都会有一个是错的——副屏上"贴右下角"
        // 立刻偏一块。多显示器下每个覆盖窗口都会用这个值调一次 Layout，
        // 现在它们传的是同一个矩形，界面那边就是幂等的。
        //
        // 注：这里的逻辑尺寸仍用全局 DpiScale（第一块屏）。副屏 DPI 不同的完整支持
        // 是二期（难点 4），届时改成按窗口取。
        var uiScreen = app.UiLogicalScreen;   // 已除以 UiScale（界面放大后，它能摆的地方变小）

        // 界面只在布局会变的时候调（尺寸/DPI 变化）。正常每帧都走缓存。
        if (_uiLayoutBounds.IsEmpty || _uiLayoutDpi != k
            || !_uiLayoutScreen.Equals(uiScreen))
        {
            _uiLayoutBounds = app.UiLayoutNow(uiScreen, k);
        _uiLayoutScreen = uiScreen;
        _uiLayoutDpi = k;
        }

        // 占用矩形每帧都问一次：悬浮条被拖动、展开调色板、折叠收起、暂时消失，
        // 都靠这个方法告诉引擎；否则命中测试和脏区会一直停在旧位置。
        var live = app.UiQueryBoundsNow();
        _uiLogicalBounds = live;
        // 物理像素的占用矩形。**连"画到外面那一圈"一起算**（投影，见 IOverlayUi.PaintMargin）：
        // 不算进去的话，面板一移动（拖动/展开/收起），旧投影就擦不掉——脏区里没有它，
        // 屏幕上会留下一条越来越脏的印子。命中测试用的是上面那份**没放大的**逻辑矩形。
        float paintPad = app.UiPaintMarginNow * k;
        _uiBounds = live.IsEmpty ? RectF.Empty : new RectF
        {
            MinX = live.MinX * k - paintPad,
            MinY = live.MinY * k - paintPad,
            MaxX = live.MaxX * k + paintPad,
            MaxY = live.MaxY * k + paintPad,
        };

        return !live.IsEmpty;
    }

    private RectF _uiLayoutScreen = RectF.Empty;
    private float _uiLayoutDpi = -1f;
    /// <summary>Layout 上一次返回的逻辑矩形，用来判断是否需要重新布局。</summary>
    private RectF _uiLayoutBounds = RectF.Empty;

    /// <summary>
    /// 换界面时必须把它清掉：不然新界面**永远不会被调 Layout**（屏幕和 DPI 都没变，
    /// 缓存看起来还有效），它的 QueryBounds 会一直返回空——
    /// 表现就是"换上去的界面看不见、也点不到"。
    /// </summary>
    internal void InvalidateUiLayout()
    {
        _uiLayoutScreen = RectF.Empty;
        _uiLayoutDpi = -1f;
        _uiLayoutBounds = RectF.Empty;
    }

    /// <summary>
    /// 把内容层**整层作废**（回放切换"影子文档 / 真文档"、往回拖进度时用）。
    ///
    /// 为什么不能只靠 `doc.Version`：两份文档的版本号可能撞上，SyncTiles 里
    /// `_tilesVersion != doc.Version` 一比就"看起来没变"，屏幕上是上一份文档的像素。
    /// </summary>
    internal void ForceContentRebuild()
    {
        _tilesVersion = -1;
        _fullFramesLeft = 2;
        _tiles.MarkAllDirty();
    }

    /// <summary>
    /// 把界面画到后缓冲上。
    ///
    /// 每帧只重画界面自己那一小块矩形（裁剪 + 按其逻辑坐标绘制），整屏的其它
    /// 部分一律不动。实测这块的代价在 1 毫秒以内，和一个脏区补丁同量级。
    ///
    /// 两种"更省"的做法都试过，都不成立，别走回头路：
    ///  1) 把界面画进一张位图再 DrawBitmap 贴上去 —— Direct2D 的位图一旦作为
    ///     渲染目标，就不能再当绘制源，贴上去永远是一张空图（内容层因此才需要
    ///     _contentTarget / _contentSource 两个视图）。
    ///  2) 把界面的绘制录成 ID2D1CommandList 再重放 —— 录下来的命令重放时
    ///     在 2 倍屏上会被放大四次或被推到画布外，本机未能拿到稳定结果。
    /// 等界面真的变得很复杂（大量模糊/阴影）再回来解决，届时要连 4K 一起量。
    /// </summary>
    private void DrawUi(InkEngine app)
    {
        float k = Dpi / 96f * app.UiScale;
        // 界面画在自己的绝对逻辑坐标里（和它 Layout 拿到的逻辑屏幕同一套），
        // 引擎负责换算成物理像素：先乘 k（DPI × 界面缩放），再减去窗口原点。
        //
        // **这里绝对不能带相机**：界面是贴在屏幕上的工具条，画布滚它不动。
        // 以前这里用的是 CanvasToWindow（含 ViewOffsetY），相机为 0 时看不出
        // 问题，一滚动整个界面就会跟着内容往上跑——正是"坐标换算漏一处"
        // 那一类 bug 的又一例。
        _ctx.SetDpi(96f, 96f);
        _ctx.Transform = Matrix3x2.CreateScale(k)
                       * Matrix3x2.CreateTranslation(-OriginX, -OriginY);
        // 裁剪矩形同样用逻辑坐标（会被上面的变换一起作用）。
        // **往外放一圈**：界面会画到占用矩形外面（投影、浮出的预览，见 IOverlayUi.PaintMargin）。
        // 占用矩形本身**不放**——它同时是命中测试与输入小窗的矩形。
        float pad = app.UiPaintMarginNow;
        var clip = new Vortice.RawRectF(_uiLogicalBounds.MinX - pad, _uiLogicalBounds.MinY - pad,
                                        _uiLogicalBounds.MaxX + pad, _uiLogicalBounds.MaxY + pad);
        _ctx.PushAxisAlignedClip(clip, AntialiasMode.Aliased);
        // 防弹入口在引擎那边（`UiRenderNow`）：界面连抛三次就整体停用，笔迹照常。
        // 主题参数给的是"当前浮层主题"（界面推上来的那套）——我们的界面自己带令牌，
        // 不读这个参数；但万一将来有个界面想用引擎给的配色，拿到的应该是同一套。
        app.UiRenderNow(_ctx, app.FloatingTheme);
        _ctx.Transform = Matrix3x2.Identity;
        _ctx.PopAxisAlignedClip();
    }

    /// <summary>供分辨率实测复用同一套绘制路径。</summary>
    public void DrawStrokeForTest(Stroke s) => DrawStroke(s);

    /// <summary>
    /// 把一批对象画到**离屏位图**上并读回 BGRA（复制到剪贴板时给外部程序那张图用）。
    ///
    /// 背景是**全透明**——粘到别处时不该带上我们的白底或桌面。
    /// <paramref name="region"/> 是这批对象在画布坐标里的范围（调用方算好，含一点留白），
    /// 位图尺寸 = 它的像素尺寸（画布坐标就是物理像素，1:1）。
    /// 返回 null = 建位图/绘制失败（调用方就当"这次没图"，对象格式照放）。
    /// </summary>
    /// <summary>字形轮廓填充渲染（开发/自检用）：走 <see cref="GlyphFill"/>。</summary>
    public byte[] RenderGlyphToBgra(string svg, Color4 color, out int w, out int h)
        => GlyphFill.Render(_ctx, svg, color, out w, out h);

    public byte[] RenderStrokesToBgra(IReadOnlyList<Stroke> strokes, RectF region, int w, int h)
    {
        if (_ctx == null || strokes == null || strokes.Count == 0 || w <= 0 || h <= 0) return null;

        var pf = new Vortice.DCommon.PixelFormat(
            Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied);
        ID2D1Bitmap1 target = null, cpu = null;
        try
        {
            target = _ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
                new BitmapProperties1(pf, 96f, 96f, BitmapOptions.Target | BitmapOptions.CannotDraw));
            cpu = _ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
                new BitmapProperties1(pf, 96f, 96f, BitmapOptions.CpuRead | BitmapOptions.CannotDraw));

            _ctx.Target = target;
            _ctx.BeginDraw();
            _ctx.Clear(new Color4(0f, 0f, 0f, 0f));
            _ctx.Transform = Matrix3x2.CreateTranslation(-region.MinX, -region.MinY);
            foreach (var s in strokes) DrawStroke(s);
            _ctx.Transform = Matrix3x2.Identity;
            var hr = _ctx.EndDraw();
            _ctx.Target = null;
            if (hr.Failure) { LastError = "复制到剪贴板的离屏绘制失败: " + hr.Description; return null; }

            // D2D 位图 → CPU 可读位图 → 拷进内存
            cpu.CopyFromBitmap(new System.Drawing.Point(0, 0), target);
            var m = cpu.Map(MapOptions.Read);
            var buf = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                Marshal.Copy(IntPtr.Add(m.Bits, (int)(y * m.Pitch)), buf, y * w * 4, w * 4);
            cpu.Unmap();
            return buf;
        }
        catch (Exception ex)
        {
            LastError = "复制到剪贴板失败: " + ex.Message;
            return null;
        }
        finally
        {
            target?.Dispose();
            cpu?.Dispose();
        }
    }

    /// <summary>
    /// PDF 导出：把一页的**非矢量对象**（图片/文本/AI 图卡/虚线等）在画布坐标
    /// <paramref name="bounds"/> 那一块里离屏画成透明 BGRA。页面本身由 PDFsharp
    /// 克隆原矢量页，自由笔迹由 `PdfExport` 直接画矢量路径；这里只兜底剩下那些
    /// “重画一遍必然走样”的对象，所以按 200/300 DPI 出图。
    /// </summary>
    public byte[] RenderCanvasInkToBgra(InkEngine app, in RectF bounds,
                                        IReadOnlyList<Stroke> strokes, float scale,
                                        out int w, out int h)
    {
        w = h = 0;
        if (_ctx == null || app == null || strokes == null) return null;
        float bw = bounds.MaxX - bounds.MinX, bh = bounds.MaxY - bounds.MinY;
        if (bounds.IsEmpty || bw <= 0f || bh <= 0f) return null;
        if (!(scale > 0f)) scale = 1f;

        w = (int)MathF.Ceiling(bw * scale);
        h = (int)MathF.Ceiling(bh * scale);
        if (w <= 0 || h <= 0 || w > 12000 || h > 12000) return null;

        _app = app;
        var pf = new Vortice.DCommon.PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm,
                                                 Vortice.DCommon.AlphaMode.Premultiplied);
        ID2D1Bitmap1 target = null, cpu = null;
        try
        {
            target = _ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
                new BitmapProperties1(pf, 96f, 96f, BitmapOptions.Target | BitmapOptions.CannotDraw));
            cpu = _ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
                new BitmapProperties1(pf, 96f, 96f, BitmapOptions.CpuRead | BitmapOptions.CannotDraw));

            _ctx.Target = target;
            _ctx.BeginDraw();
            _ctx.Clear(new Color4(0f, 0f, 0f, 0f));
            _ctx.SetDpi(96f, 96f);
            _ctx.Transform = Matrix3x2.CreateScale(scale)
                           * Matrix3x2.CreateTranslation(-bounds.MinX * scale, -bounds.MinY * scale);

            foreach (var s in strokes)
            {
                if (s == null || app.IsContentDetached(s)) continue;
                DrawStroke(s);
            }

            _ctx.Transform = Matrix3x2.Identity;
            var hr = _ctx.EndDraw();
            _ctx.Target = null;
            if (hr.Failure) { LastError = "PDF 墨迹层绘制失败: " + hr.Description; return null; }

            cpu.CopyFromBitmap(new System.Drawing.Point(0, 0), target);
            var m = cpu.Map(MapOptions.Read);
            var buf = new byte[(long)w * h * 4];
            for (int y = 0; y < h; y++)
                Marshal.Copy(IntPtr.Add(m.Bits, (int)(y * m.Pitch)), buf, y * w * 4, w * 4);
            cpu.Unmap();
            return buf;
        }
        catch (Exception ex)
        {
            LastError = "PDF 墨迹层绘制失败: " + ex.Message;
            return null;
        }
        finally
        {
            target?.Dispose();
            cpu?.Dispose();
        }
    }

    /// <summary>
    /// 把**界面**离屏画进一张位图并读回 BGRA（开发期出图用）。
    ///
    /// 为什么单开这条路：平时的出图是"截屏"，那要求屏幕亮着、会话没锁，
    /// 图里还会混进桌面上的东西。这条路把界面画到自己的位图上——
    /// **锁屏 / 远程 / 这台机器上没人看着**的时候照样能出图，以后也便于接 CI。
    ///
    /// 背景用一层浅灰（不是透明）：半透明白面板压在透明底上看不清边界。
    /// </summary>
    public byte[] RenderUiToBgra(InkEngine app, int padPx, out int w, out int h)
    {
        if (app.Ui == null) { w = h = 0; return null; }
        return RenderUiToBgra(app, padPx, app.UiQueryBoundsNow(), out w, out h);
    }

    /// <summary>
    /// 同上，但**画哪一块自己指定**（逻辑像素）。
    ///
    /// 界面自己的占用区只够拍那颗球和那条带子；像"选中框 + 操作条 + 导出格式面板"
    /// 这类画在浮动层上的东西压根不在里面，得把范围一起给进来。
    /// </summary>
    public byte[] RenderUiToBgra(InkEngine app, int padPx, in RectF bounds, out int w, out int h)
        => RenderToBgra(app, padPx, bounds, dpiScale: Dpi / 96f,
                        floatingCanvasSpace: false, out w, out h);

    /// <summary>
    /// 同上，但底色**透明**（给"用界面自己的渲染生成程序图标"用，见 `--makeicon`）。
    ///
    /// 为什么单开一条而不是给上面那条加参数：那条的灰底是给"出图给人看"用的
    /// （图里得有底色才看得清白卡片），而图标要的是"只有那个圆"。
    /// </summary>
    public byte[] RenderUiToBgraTransparent(InkEngine app, int padPx, in RectF bounds,
                                            out int w, out int h)
        => RenderToBgra(app, padPx, bounds, dpiScale: Dpi / 96f,
                        floatingCanvasSpace: false, out w, out h,
                        clear: new Color4(0f, 0f, 0f, 0f));

    /// <summary>
    /// **浮动层**离屏出图：选中框、八个手柄、操作条、挂在条下面的小面板（颜色/层级/导出格式）。
    ///
    /// 和上面那条的区别只在**坐标系**：界面画在自己的逻辑屏幕坐标里（乘 DPI 就完事），
    /// 浮动层画的是**画布坐标**（相机还没减）。所以这里不乘缩放，直接把
    /// "画布坐标 → 位图"写出来，`bounds` 也要给画布坐标。
    ///
    /// 单开这条的理由和界面那条一样：这些家具全在浮动层上，桌面截图截不到干净的一版，
    /// 而它们的排版（字有没有居中、两条线离多远）**只能靠图看**，几何自检看不出来。
    /// </summary>
    public byte[] RenderFloatingToBgra(InkEngine app, int padPx, in RectF canvasBounds,
                                      out int w, out int h, Color4? clear = null)
        => RenderToBgra(app, padPx, canvasBounds, dpiScale: Dpi / 96f,
                        floatingCanvasSpace: true, out w, out h, clear: clear);

    private byte[] RenderToBgra(InkEngine app, int padPx, in RectF bounds, float dpiScale,
                                bool floatingCanvasSpace, out int w, out int h,
                                Color4? clear = null)
    {
        w = h = 0;
        if (_ctx == null) return null;
        // 浮动层这条路不画界面，所以不要求界面挂着；界面那条必须挂着才有东西可画。
        if (!floatingCanvasSpace && (app.Ui == null || !app.UiVisibleNow)) return null;
        if (bounds.IsEmpty) return null;
        _app = app;                 // 画的过程中有几处要读"当前窗口"的状态

        float dpi = dpiScale;
        // 界面的离屏出图必须和 DrawUi 用同一个乘数（DPI × 界面缩放）；
        // 浮动层那条不乘（画布坐标本来就是物理像素，见下面 unit 一段）。
        float uiK = dpi * app.UiScale;
        // **两条路的单位不一样**（这一条踩过）：界面画在自己的**逻辑**坐标里，要乘 DPI 换成
        // 物理像素；画布坐标**本身就是物理像素**（上下文 DPI 固定 96，`CanvasToWindow`
        // 也不带缩放），所以 1 个单位就是 1 个位图像素。第一版给浮动层也乘了 DPI，
        // 位图开成两倍大、内容却按 1:1 画，整个画面被推到左边去了。
        float unit = floatingCanvasSpace ? 1f : uiK;
        w = (int)MathF.Ceiling((bounds.MaxX - bounds.MinX) * unit) + padPx * 2;
        h = (int)MathF.Ceiling((bounds.MaxY - bounds.MinY) * unit) + padPx * 2;
        if (w <= 0 || h <= 0 || w > 8000 || h > 8000) return null;

        var pf = new Vortice.DCommon.PixelFormat(
            Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied);
        ID2D1Bitmap1 target = null, cpu = null;
        try
        {
            target = _ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
                new BitmapProperties1(pf, 96f, 96f, BitmapOptions.Target | BitmapOptions.CannotDraw));
            cpu = _ctx.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0,
                new BitmapProperties1(pf, 96f, 96f, BitmapOptions.CpuRead | BitmapOptions.CannotDraw));

            _ctx.Target = target;
            _ctx.BeginDraw();
            // 底色：**没指定**才铺浅灰（出图给人看时要有底）；指定了就照指定的来——
            // 尤其是"指定成全透明"（图标那条路），以前用 `clear.A > 0` 判，
            // 把"没指定"和"要透明"混成了一件事，结果图标里永远垫着一块浅灰方块
            //（2026-09-29 用户："图标虽然是圆的，但它实际上是一个方形"）。
            _ctx.Clear(clear ?? new Color4(0.93f, 0.94f, 0.96f, 1f));
            _ctx.SetDpi(96f, 96f);

            if (floatingCanvasSpace)
            {
                // 画布坐标就是物理像素：只挪，不平移缩放（见上面 unit 那一段）。
                _ctx.Transform = Matrix3x2.CreateTranslation(padPx - bounds.MinX,
                                                             padPx - bounds.MinY);
                // 拍这一块里的墨（内容层），否则取景框、选中框都浮在空白上，
                // 看不出"框有没有圈住东西"。只画和这一块相交的那几条。
                foreach (var s in app.Doc.Strokes)
                    if (s.PaddedBounds.Intersects(bounds) && !app.IsContentDetached(s)) DrawStroke(s);
                // 拖端点手势中：模型还是旧几何，临时几何只活在浮动层上——
                // 出图这条路不补画它，拍出来的就是"手柄不见了、线也没动"的空镜头。
                // （被摘出去的那一批上面已经跳过，所以不会出现"旧线 + 新线"双影。）
                DrawVertexPreview(app);
                // **拖动预览**（移动/旋转手势中被摘出内容层的那一批）同理：
                // 不补画的话，"旋转中"那张图会只剩一个框、线不见了（2026-09-18 出图核对时踩到）。
                DrawDragPreview(app);
                // **正在书写的那一笔**（画线中的实时几何）也不在 Doc 里，得单独补——
                // 不然"画线过程中的 α 读数"这张图拍出来只有一颗标签、没有线。
                if (app.ActiveStroke != null && !app.SuppressActiveStroke
                    && !(TrailDrawing && app.IsSystemWetStroke(app.ActiveStroke)))
                    DrawStroke(app.ActiveStroke);
                if (app.PredictTailActive && !app.ActiveStroke.HiddenForPairing
                    && !(TrailDrawing && app.IsSystemWetStroke(app.ActiveStroke)))
                    DrawPredictTail(app.ActiveStroke.Color, app.PredictTailWidth);
                DrawSelection(app);
                // **图库面板**同理（2026-09-22 加）：它是浮动层上的东西，不补画的话
                // "面板长什么样"这张图永远拍不到（这条路是给自检/出图用的，
                // 少画一样就是"看了一张没有面板的图还以为面板没开"）。
                DrawLibraryGhost(app);
                DrawLibraryPanel(app);
                DrawShapeInclination(app);
                DrawPolylineDraft(app);
                DrawCaptureOverlay(app, _ctx.Transform);   // 截图取景（含遮罩/冻结帧）——不在截图态就直接返回
                // PPT / 白板底栏 + ☰ 菜单：出图路径原本不画它，导致白板菜单截图是空白。
                if (app.PageBarVisible) DrawPptBar(app);
                if (app.PageEdgeVisible) DrawPageEdges(app);
                DrawAssistiveDot(app);
                DrawRadialPalette(app);
            }
            else
            {
                // 和 DrawUi 同一套坐标：先乘 DPI×界面缩放，再把界面左上角挪到留白处
                _ctx.Transform = Matrix3x2.CreateScale(uiK)
                               * Matrix3x2.CreateTranslation(-bounds.MinX * uiK + padPx,
                                                             -bounds.MinY * uiK + padPx);
                app.UiRenderNow(_ctx, app.FloatingTheme);
                if (app.UiOverlayOpen && (app.PageBarPreviewActive || app.RadialPreviewActive || app.AssistiveDotVisible))
                    DrawUiOffscreenPreview(app, bounds, uiK, padPx);
            }
            _ctx.Transform = Matrix3x2.Identity;
            var hr = _ctx.EndDraw();
            _ctx.Target = null;
            if (hr.Failure) { LastError = "界面离屏绘制失败: " + hr.Description; return null; }

            cpu.CopyFromBitmap(new System.Drawing.Point(0, 0), target);
            var m = cpu.Map(MapOptions.Read);
            var buf = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                Marshal.Copy(IntPtr.Add(m.Bits, (int)(y * m.Pitch)), buf, y * w * 4, w * 4);
            cpu.Unmap();
            return buf;
        }
        catch (Exception ex)
        {
            LastError = "界面离屏绘制失败: " + ex.Message;
            return null;
        }
        finally
        {
            target?.Dispose();
            cpu?.Dispose();
        }
    }

    /// <summary>离屏 UI 出图：把设置页实时预览（翻页缩放条 + 快捷呼出盘 + 小白点）一并画进 UI 图。</summary>
    private void DrawUiOffscreenPreview(InkEngine app, in RectF bounds, float uiK, int padPx)
    {
        if (app.PageBarPreviewActive)
        {
            _ctx.Transform = Matrix3x2.CreateTranslation(-bounds.MinX * uiK + padPx, -bounds.MinY * uiK + padPx);
            DrawPptBar(app);
            DrawPageEdges(app);
        }
        if (app.RadialPreviewActive)
        {
            _ctx.Transform = Matrix3x2.CreateScale(ViewScaleSafe)
                * Matrix3x2.CreateTranslation(ViewOffsetX - bounds.MinX * uiK + padPx, ViewOffsetY - bounds.MinY * uiK + padPx);
            DrawRadialPreview(app);
        }
        if (!app.AssistiveDotVisible || app.RadialPreviewActive) return;
        _ctx.Transform = Matrix3x2.CreateScale(ViewScaleSafe)
            * Matrix3x2.CreateTranslation(ViewOffsetX - bounds.MinX * uiK + padPx, ViewOffsetY - bounds.MinY * uiK + padPx);
        DrawAssistiveDot(app);
    }

    /// <summary>供分辨率实测复用同一套"擦掉一块"逻辑。</summary>
    public void ClearRectForTest(RectF r)
    {
        _ctx.PrimitiveBlend = PrimitiveBlend.Copy;
        _ctx.FillRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), _transparentBrush);
        _ctx.PrimitiveBlend = PrimitiveBlend.SourceOver;
    }

    /// <summary>
    /// 这一帧"**只画辅助几何、不画主体**"的那一个对象：
    /// 双曲线三步式的第一步（正在晃渐近线）——屏幕上先只出那两条虚线，
    /// 曲线要等第 2 下点击之后才出现（见 <see cref="InkEngine.HyperAsymptotePreviewOnly"/>）。
    ///
    /// 由 <see cref="RenderFrame"/> 每帧开头设一次，**不进数据对象、不进存档、也不影响导出**
    /// （导出走的是另一条渲染路径，根本不设它）。
    /// </summary>
    private Stroke _auxOnlyStroke;

    /// <summary>
    /// 画一个对象。**调用方负责把 ctx 变换设成"画布坐标 → 窗口坐标"**，
    /// 这里只在对象自己带变换时再左乘一下。
    ///
    /// 单位变换（绝大多数对象）走的是原路，一次多余的取/设变换都不做——
    /// 这条路径每帧要给上万个对象跑，不能为了"以后可能用到"先付成本。
    ///
    /// <paramref name="extra"/> 是"额外再叠一层实时矩阵"的场合（拖动预览），
    /// 传了就不去动 ctx 变换（见下面的分岔）。
    /// </summary>
    private void DrawStroke(Stroke s, Matrix3x2? extra = null)
    {
        // **配对期的那一笔先别画**（用户 2026-09-25 定："识别的那一刻，第一笔就该消失"）。
        //
        // ⚠ 放在**逐笔绘制**这一层、不是放在主循环里：这样**所有调用方**都会跳过它
        //   （主渲染 / 导出 / 自检 / 剪贴板），一处就够，不会出现"某条路忘了过滤、
        //   导出的图里多出一条墨"那种不一致。
        //   这一位只管**画**：文档不动、撤销不动（见 `Stroke.HiddenForPairing`）。
        if (s.HiddenForPairing) return;

        // **"线宽不变"的对象**（图形，见 Stroke.KeepsWidth）：变换折进几何里
        //（BuildCanvasGeometry），描边发生在**画布空间** —— 宽度就是 Width，
        // 不会被缩放。好处很直接：横着拉一个矩形，四条边还是原来那么粗。
        if (s.KeepsWidth && (!s.Transform.IsIdentity || extra.HasValue))
        {
            DrawStrokeCore(s, extra);
            return;
        }

        if (s.Transform.IsIdentity && extra == null)
        {
            DrawStrokeCore(s);
            return;
        }

        // 局部 → 画布（s.Transform × extra），再 画布 → 窗口（调用方设的）。
        // 乘法顺序按 System.Numerics 的约定：先作用左边的。
        var canvasToWindow = _ctx.Transform;
        _ctx.Transform = s.Transform * (extra ?? Matrix3x2.Identity) * canvasToWindow;
        DrawStrokeCore(s);
        _ctx.Transform = canvasToWindow;
    }

    /// <summary>
    /// B4 预测尾（`--predict2`）：**只画显示的"影子"**——独立的一小段几何、每帧重建，
    /// 不进文档/存档/命中/撤销（它连 Stroke 都不是）。起点锚在"正在显示的平滑输出末点"上
    /// （见 Engine.UpdatePredictTail），接头处连续；长度由引擎侧限速平滑——
    /// 旧系统"突突跳"的正身（甩出去/缩回来）就是被这个限速和"断笔后缓慢回收"治的。
    /// </summary>
    private void DrawPredictTail(Color4 color, float width)
    {
        var eng = _app;
        if (eng == null) return;
        var pts = eng.PredictTailPoints;
        if (pts.Count < 2) return;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.BeginFigure(pts[0], FigureBegin.Hollow);
            for (int i = 1; i < pts.Count; i++) sink.AddLine(pts[i]);
            sink.EndFigure(FigureEnd.Open);
            sink.Close();               // ⚠ 必须显式 Close：Dispose 不保证把几何封口（不封 = 空几何）
        }
        _ctx.DrawGeometry(geo, Brush(color), MathF.Max(1f, width), Gfx.StyleFor(StrokeDash.Solid));
    }

    /// <summary>字形填充对象：逐条闭合轮廓 → even-odd 填充。</summary>
    private void DrawGlyphStroke(Stroke s)
    {
        if (s.Points.Count < 3 || _ctx == null) return;
        using var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            sink.SetFillMode(Vortice.Direct2D1.FillMode.Alternate);
            int i = 0;
            while (i < s.Points.Count)
            {
                var p0 = s.Points[i];
                sink.BeginFigure(new Vector2(p0.X, p0.Y), FigureBegin.Filled);
                i++;
                while (i < s.Points.Count && s.Points[i].P >= 0)
                {
                    var p = s.Points[i];
                    sink.AddLine(new Vector2(p.X, p.Y));
                    i++;
                }
                sink.EndFigure(FigureEnd.Closed);
            }
            sink.Close();
        }
        _ctx.FillGeometry(geo, Brush(s.Color));
    }

    private void DrawStrokeCore(Stroke s, Matrix3x2? extra = null)
    {
        if (s.Kind == StrokeKind.Glyph) { DrawGlyphStroke(s); return; }

        // AI 题卡：结构化内容，由 DirectWrite 逐行画；不是位图、也不是几何。
        // **必须放在最前面**：它和图像一样没有可描边的中心线。
        if (s.Kind == StrokeKind.TextBox)
        {
            DrawTextBox(s);
            return;
        }

        // 交互矢量图（AI 作图 v2）：D2D 直接画曲线/文字，不生成位图。
        // 和 TextBox 一样必须在几何分支之前分流：它没有可描边的中心线。
        if (s.Kind == StrokeKind.Figure)
        {
            DrawFigure(s, extra);
            return;
        }

        // 图像对象：画的是位图，不是几何。**必须放在最前面**——它和图形一样
        // 属于"非自由笔迹"，走到下面那条 DrawGeometry 分支就会被描一个矩形边框。
        if (s.IsImage)
        {
            var bmp = s.Image?.GetBitmap(_ctx);
            if (bmp == null) return;
            var a = new Vector2(s.Points[0].X, s.Points[0].Y);
            var b = s.Points.Count > 1
                ? new Vector2(s.Points[^1].X, s.Points[^1].Y)
                : a;
            var dst = new Vortice.RawRectF(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y),
                                           MathF.Max(a.X, b.X), MathF.Max(a.Y, b.Y));
            // 缩放时用线性插值：最近邻在投影上会让文字边缘全是锯齿（放大看更明显）。
            _ctx.DrawBitmap(bmp, dst, 1f, Vortice.Direct2D1.InterpolationMode.Linear, null, null);
            return;
        }

        // **只画辅助几何、先不画主体**的那个判据（见 _auxOnlyStroke 那段说明）。
        bool auxOnly = ReferenceEquals(s, _auxOnlyStroke);
        bool pilot = ConicAuxGeometry.IsPilotOrFunc(s);

        void DrawMain()
        {
            var geo = auxOnly ? null : s.BuildCanvasGeometry(Gfx.D2DFactory, Stroke.GeoLayer.Main, extra);
            if (geo == null) return;
            // 两种画法：
            //   · 单点笔迹 → 几何本身就是一个圆，填充它（零长度的线描边什么都画不出来）；
            //   · 其余（笔迹的中心线、直线/矩形/椭圆/箭头）→ 统一交给 D2D 描边：
            //     宽度、端帽、拐角全由它算；**线型就在这一步按 StrokeDash 选描边样式**。
            // 独立平面坐标系 2.0：轴线一律跟随对象自身的笔色 s.Color 与正常线宽 s.Width，
            // 不强行降灰、不变细——回归元老版干干净净的十字坐标轴；数轴同此一条。
            if (s.RendersAsDot) _ctx.FillGeometry(geo, Brush(s.Color));
            else if (!DrawPressureInk(s))
                _ctx.DrawGeometry(geo, Brush(s.Color),
                    MathF.Max(1f, s.Width), Gfx.StyleFor(s.Dash));
        }

        void DrawAux()
        {
            if (s.PreviewNoAux) return;
            var aux = s.BuildCanvasGeometry(Gfx.D2DFactory, Stroke.GeoLayer.Aux, extra);
            if (aux == null) return;
            bool grid = s.Kind == StrokeKind.Coordinate && s.Grid;
            bool waveGhost = s.Kind == StrokeKind.Wave && s.FuncShowInverse;
            bool funcOrigGhost = ElemFuncTransform.IsActive(s) && s.FuncShowOrigGhost;
            var auxColor = grid ? Stroke.Fade(s.Color, Stroke.AxisGridAlpha)
                : waveGhost ? new Color4(0.55f, 0.58f, 0.62f, 0.62f)
                : funcOrigGhost ? new Color4(0.45f, 0.50f, 0.58f, 0.42f)
                : s.Color;
            if (s.PreviewAuxAlpha > 0.01f) auxColor = Stroke.Fade(auxColor, s.PreviewAuxAlpha);
            float auxScale = grid ? (s.Kind == StrokeKind.Coordinate ? 0.34f : Stroke.AxisGridWidthFactor)
                            : waveGhost ? 0.55f
                            : funcOrigGhost ? 0.75f
                            : (s.PreviewAuxWidthScale > 0.01f ? s.PreviewAuxWidthScale : 0.6f);
            _ctx.DrawGeometry(aux, Brush(auxColor),
                              MathF.Max(1f, s.Width * auxScale),
                              Gfx.StyleFor(grid ? StrokeDash.Solid : StrokeDash.Dashed));
        }

        // 7 类初等函数卡片小样：仍不画辅助虚线与定点圆点，但坐标轴单独用极轻淡灰细线画出来
        // （一眼看出象限与截距关系，绝不喧宾夺主）。
        bool previewAxes = s.PreviewSmooth && s.ShowAxes
            && ElemFuncGeometry.IsElemFuncKind(s.Kind)
            && (s.PreviewNoAux || s.Kind == StrokeKind.Tangent);
        void DrawPilotLayer(Stroke.GeoLayer layer, float widthScale, StrokeDash dash, float fade = 1f)
        {
            // 2026-12-23：三件试点的局部坐标系分层画——
            //   · Grid  网格：参照现有「坐标系」工具，细一半、淡一半的实线；
            //   · Light 轴线：和曲线同色同宽、不画刻度（用户："粗细要和椭圆一样"）；
            //   · Aux   准线 / 渐近线（虚线）。
            if (s.PreviewNoAux && !(previewAxes && layer == Stroke.GeoLayer.Light)) return;
            var geo = s.BuildCanvasGeometry(Gfx.D2DFactory, layer, extra);
            if (geo == null) return;
            var col = fade < 1f ? Stroke.Fade(s.Color, fade) : s.Color;
            float drawWidth = MathF.Max(1f, s.Width * widthScale);
            if (previewAxes && layer == Stroke.GeoLayer.Light)
            {
                col = Stroke.Fade(col, 0.32f);
                drawWidth = MathF.Max(1f, s.Width * widthScale * 0.45f);
            }
            else if (layer == Stroke.GeoLayer.Light && !s.PreviewSmooth)
            {
                // 全「曲线」组（圆锥曲线 + 初等函数 + 三角函数）局部坐标系：中性深灰、0.68× 线宽，
                // 换笔色时只有曲线变色，坐标轴稳重打底不抢戏。
                col = new Color4(0.32f, 0.35f, 0.40f, 0.78f);
                drawWidth = MathF.Max(1.2f, s.Width * widthScale * 0.68f);
            }
            if (s.PreviewAuxAlpha > 0.01f) col = Stroke.Fade(col, s.PreviewAuxAlpha);
            _ctx.DrawGeometry(geo, Brush(col), drawWidth, Gfx.StyleFor(dash));
        }

        if (pilot)
        {
            // 计划 §5.4 的层级：局部坐标系网格 → 轴线 → 准线 / 渐近线（虚线）→ 焦点三角形/焦点 → 曲线本体。
            // 焦点三角形/焦点与曲线都在主几何里，主几何最后画。网格在轴线下面当底纹。
            DrawPilotLayer(Stroke.GeoLayer.Grid, Stroke.AxisGridWidthFactor, StrokeDash.Solid, Stroke.AxisGridAlpha);
            DrawPilotLayer(Stroke.GeoLayer.Light, 1f, StrokeDash.Solid);
            DrawAux();
            // 正态分布：3σ 递进阴影 / 区间概率阴影铺在曲线主体之下，保持曲线清晰锐利。
            if (!auxOnly && s.Kind == StrokeKind.NormalDist) DrawNormalDistFills(s, extra);
            DrawMain();
        }
        else
        {
            // 其余对象保持原顺序：主体 → 辅助几何（网格/被挡棱/渐近线），不改变既有像素行为。
            DrawMain();
            if (!auxOnly) DrawAux();
            else DrawAux();
        }

        // 独立平面坐标系 2.0 的刻度 / 刻度数字 / y=x / 象限 / 复平面标签，以及智能数轴的刻度与区间图形。
        // 画在主体与网格之后（开启区间时半透明填充会盖住轴线一点点，端点空心圆的白底要遮住轴线）。
        if (s.Kind is StrokeKind.Coordinate or StrokeKind.NumberLine)
            DrawAxis2Decorations(s, extra);

        // 空间直角坐标系装饰（轴标 / xOy 坐标面 / 负半轴虚线 / 单位刻度）：默认只开轴标，
        // 卡片小样（PreviewNoAux / PreviewSmooth）在方法内直接跳过。
        if (!auxOnly && s.Kind == StrokeKind.SpaceCoordinate)
            DrawSpaceCoordDecorations(s, extra);

        // 立体几何第二阶段辅助装饰（高线 / 对角线 / 外接球 / 轴截面 / 球截面圆）：
        // 默认全关；只在 Solid2Schema 立体且对应开关打开时才有绘制，卡片小样与旧文件完全干净。
        if (!auxOnly) DrawSolid2Decorations(s, extra);

        // 平面几何 2.0（三角形 / 圆）辅助装饰：默认全关；只在 PlaneGeom2Schema 且对应开关打开时绘制，
        // 卡片小样 / 旧存档 100% 干净。
        if (!auxOnly) DrawPlaneGeom2Decorations(s, extra);

        // 高中单位圆（三角函数线）装饰：坐标轴箭头 / 角度弧 / 正余弦正切线 / 特殊角 / 象限符号 / 点 P 坐标。
        // 卡片小样（PreviewNoAux / PreviewSmooth）不画文字与辅助线，只保留主几何的极简十字轴 + 圆 + 终边射线。
        if (!auxOnly) DrawUnitCircleDecorations(s, extra);

        // 正态分布：3σ 教材数值 / 虚线对称轴 / 区间概率标签（阴影已在主几何之前铺设）。
        if (!auxOnly) DrawNormalDistOverlays(s, extra);

        // **圆锥曲线静态实心点**（2026-12-25 实机：焦点曾画成空心小圆环）：
        //   · 正式画布：双曲线 / 焦点椭圆两焦点、抛物线焦点、定义点与垂足统一用 FillEllipse 实心圆点，
        //     半径与线宽协调（max(2.6, Width×1.15)），熔墨保留成单点笔迹；
        //   · 卡片小样（PreviewFocusDots）：缩到固定 1.3 逻辑像素小实心点，不抢曲线。
        if (!auxOnly && ConicAuxGeometry.IsPilot(s))
        {
            if (s.PreviewFocusDots)
            {
                var m = s.Transform * (extra ?? Matrix3x2.Identity);
                float r = 1.3f * (Dpi / 96f);
                var dotBrush = Brush(s.Color);
                void Dot(Vector2 local)
                    => _ctx.FillEllipse(new Ellipse(Vector2.Transform(local, m), r, r), dotBrush);
                switch (s.Kind)
                {
                    case StrokeKind.ConicEllipse:
                    {
                        var (f1, f2) = s.ConicEllipseFociLocal();
                        Dot(f1); Dot(f2);
                        break;
                    }
                    case StrokeKind.Hyperbola:
                    {
                        var (f1, f2) = s.HyperbolaFociLocal();
                        Dot(f1); Dot(f2);
                        break;
                    }
                    case StrokeKind.Parabola:
                        Dot(s.ParabolaFocusLocal());
                        break;
                }
            }
            else DrawPilotSolidDots(s, extra);
        }
        // P2 阶段 3：三件圆锥曲线「焦点弦 / 中点弦」叠加绘制（默认关闭，仅开开关时出现）。
        if (!auxOnly) DrawConicFocalChord(s, extra);

        // **圆心点是墨迹本身**（2026-10-18 用户定）：只有圆要，一直存在，
        // 选中不消失、导出/存档都带着。画在主几何之后，颜色同笔迹；大小固定。
        DrawShapeCenterInk(s, extra);
        // 初等函数定点（指数 (0,1) / 对数 (1,0) / 幂函数 (1,1)）实心小圆点。
        DrawElemFuncKeyDot(s, extra);
        // 初等函数通用定义域区间 [x₁, x₂] 高亮与最值标尺（浅蓝底带 / 虚线边界 / 曲线高亮 / 最值点）。
        DrawElemFuncInterval(s, extra);
        // 指数 / 对数「经典四线对比」/ 幂函数「经典五线对比」：彩色曲线 + 参照线/共点 + 解析式标签。
        DrawElemFuncCompare(s, extra);
        // 初等函数解析式标签（局部框右上角内侧；跟随颜色 / 变换 / 幽灵预览）。
        DrawElemFuncFormula(s, extra);
        // 初等 / 三角函数通用「动切线 &amp; 斜率」：暖橙切线、白底切点、避让斜率标签。
        DrawElemFuncTangent(s, extra);
        // M4 自定义函数教学三件套：导函数虚线 / 零点极值标注 / 水平穿线 y=m 与交点计数。
        if (!auxOnly) FuncAnalysisRenderer.DrawElemFuncAnalysis(_ctx, Dpi, s, extra,
            Brush, FuncFormulaFormat, MeasureTextWidth, DrawElemFuncCompareTag);
        // 正弦 / 余弦「五点标注」实心小圆点。
        DrawTrigKeyDots(s, extra);
        // 正弦型「五点标注」：五颗关键点 + 坐标小标签。
        DrawElemFuncWaveKeyPoints(s, extra);
        // 一键顶点字母（三角形 / 长方体 / 棱锥 / 棱柱 / 棱台 / 圆 / 球）：画在最上层，随图形实时联动。
        DrawVertexLabels(s, extra);
    }

    /// <summary>
    /// 画交互矢量图（AI 作图 v2）：白卡 + 坐标轴/网格/刻度 + 曲线 + 标题/图例/参数。
    /// 坐标系是**局部 1100×760**，`s.Transform` 负责放置/缩放；字号和线宽跟着缩放
    /// （像图片，不像几何图形）。不生成位图、不进额外缓存。
    /// </summary>
    private void DrawFigure(Stroke s, Matrix3x2? extra)
    {
        var spec = s.Figure;
        if (spec == null || s.Points.Count < 2) return;

        var p0 = new Vector2(s.Points[0].X, s.Points[0].Y);
        var p1 = new Vector2(s.Points[1].X, s.Points[1].Y);
        float w = MathF.Abs(p1.X - p0.X);
        float h = MathF.Abs(p1.Y - p0.Y);
        if (w < 20f || h < 20f) return;
        float ox = MathF.Min(p0.X, p1.X), oy = MathF.Min(p0.Y, p1.Y);

        var saved = _ctx.Transform;
        // DrawStroke 已经在外面把 s.Transform × extra 放进 ctx 了；
        // 这里直接用局部坐标画，不能再乘一次（会双重缩放/偏移）。
        _ctx.PushAxisAlignedClip(new Vortice.RawRectF(ox, oy, ox + w, oy + h),
                                 AntialiasMode.Aliased);
        try
        {
            var bg = new RoundedRectangle(new Vortice.RawRectF(ox, oy, ox + w, oy + h), 26f, 26f);
            _ctx.FillRoundedRectangle(bg, Brush(new Color4(1f, 1f, 1f, 1f)));

            float top = spec.Params.Count > 0 ? 94f : 64f;
            float left = 92f, right = 44f, bottom = 74f;
            float pw = w - left - right;
            float ph = h - top - bottom;
            if (pw < 50f || ph < 50f) return;

            float xMin = spec.XMin, xMax = spec.XMax;
            int samples = Math.Clamp((int)(pw * 1.4f), 600, 1800);
            var curves = PlotSampling.Build(spec, samples, out float yMin, out float yMax);
            PlotSampling.FitConicAspect(spec, ref xMin, ref xMax, ref yMin, ref yMax, pw, ph);

            float X(float x) => ox + left + (x - xMin) / (xMax - xMin) * pw;
            float Y(float y) => oy + top + (yMax - y) / (yMax - yMin) * ph;

            var gridColor = new Color4(0.91f, 0.92f, 0.94f, 1f);
            var axisColor = new Color4(0.27f, 0.29f, 0.32f, 1f);
            var tickColor = new Color4(0.35f, 0.37f, 0.40f, 1f);
            var labelColor = new Color4(0.32f, 0.34f, 0.37f, 1f);
            var faint = new Color4(0.48f, 0.50f, 0.55f, 0.82f);

            float xStep = NiceStep(xMax - xMin, 8);
            float yStep = NiceStep(yMax - yMin, 7);
            for (float x = MathF.Ceiling(xMin / xStep) * xStep;
                 x <= xMax + 1e-4f; x += xStep)
                _ctx.DrawLine(new Vector2(X(x), oy + top),
                              new Vector2(X(x), oy + top + ph),
                              Brush(gridColor), 1f);
            for (float y = MathF.Ceiling(yMin / yStep) * yStep;
                 y <= yMax + 1e-4f; y += yStep)
                _ctx.DrawLine(new Vector2(ox + left, Y(y)),
                              new Vector2(ox + left + pw, Y(y)),
                              Brush(gridColor), 1f);

            float axisY = Y(0f);
            float axisX = X(0f);
            if (axisY < oy + top || axisY > oy + top + ph) axisY = oy + top + ph;
            if (axisX < ox + left || axisX > ox + left + pw) axisX = ox + left;

            _ctx.DrawLine(new Vector2(ox + left, axisY),
                          new Vector2(ox + left + pw, axisY), Brush(axisColor), 2f);
            _ctx.DrawLine(new Vector2(axisX, oy + top + ph),
                          new Vector2(axisX, oy + top), Brush(axisColor), 2f);
            // 箭头
            _ctx.DrawLine(new Vector2(ox + left + pw, axisY),
                          new Vector2(ox + left + pw - 12f, axisY - 6f), Brush(axisColor), 2f);
            _ctx.DrawLine(new Vector2(ox + left + pw, axisY),
                          new Vector2(ox + left + pw - 12f, axisY + 6f), Brush(axisColor), 2f);
            _ctx.DrawLine(new Vector2(axisX, oy + top),
                          new Vector2(axisX - 6f, oy + top + 12f), Brush(axisColor), 2f);
            _ctx.DrawLine(new Vector2(axisX, oy + top),
                          new Vector2(axisX + 6f, oy + top + 12f), Brush(axisColor), 2f);

            var tickFmt = AiTextFormat(20f, false, true);
            for (float x = MathF.Ceiling(xMin / xStep) * xStep;
                 x <= xMax + 1e-4f; x += xStep)
            {
                if (MathF.Abs(x) < xStep * 0.01f) continue;
                _ctx.DrawLine(new Vector2(X(x), axisY - 4f),
                              new Vector2(X(x), axisY + 4f), Brush(tickColor), 1.6f);
                FigureText(Fmt(x), X(x), axisY + 29f, 40f, 24f, tickFmt, labelColor);
            }
            for (float y = MathF.Ceiling(yMin / yStep) * yStep;
                 y <= yMax + 1e-4f; y += yStep)
            {
                if (MathF.Abs(y) < yStep * 0.01f) continue;
                _ctx.DrawLine(new Vector2(axisX - 4f, Y(y)),
                              new Vector2(axisX + 4f, Y(y)), Brush(tickColor), 1.6f);
                FigureText(Fmt(y), axisX - 30f, Y(y), 48f, 24f, tickFmt, labelColor);
            }
            FigureText("O", axisX - 14f, axisY + 24f, 30f, 26f, tickFmt, labelColor);
            FigureText("x", ox + left + pw - 14f, axisY - 16f, 30f, 26f, tickFmt, labelColor);
            FigureText("y", axisX + 16f, oy + top + 10f, 30f, 26f, tickFmt, labelColor);

            // 曲线
            _ctx.PushAxisAlignedClip(
                new Vortice.RawRectF(ox + left, oy + top, ox + left + pw, oy + top + ph),
                AntialiasMode.Aliased);
            foreach (var curve in curves)
            {
                using var geo = BuildCurveGeometry(curve.Points, X, Y, ph);
                if (geo == null) continue;
                _ctx.DrawGeometry(geo, Brush(curve.Series.Color), 3.2f,
                                  Gfx.StyleFor(curve.Series.Dashed
                                      ? StrokeDash.Dashed : StrokeDash.Solid));
                if (curve.Breaks != null)
                {
                    var whiteDot = Brush(new Color4(1f, 1f, 1f, 1f));
                    var colorDot = Brush(curve.Series.Color);
                    foreach (var (bx, by, filled) in curve.Breaks)
                    {
                        if (!float.IsFinite(bx) || !float.IsFinite(by)) continue;
                        var c = new Vector2(X(bx), Y(by));
                        if (filled)
                            _ctx.FillEllipse(new Ellipse(c, 4.4f, 4.4f), colorDot);
                        else
                        {
                            _ctx.FillEllipse(new Ellipse(c, 4.4f, 4.4f), whiteDot);
                            _ctx.DrawEllipse(new Ellipse(c, 3.5f, 3.5f), colorDot, 1.8f);
                        }
                    }
                }
            }
            if (spec.Kind == "conic" && spec.Conic != null)
                DrawConicFeaturesD2D(spec.Conic, X, Y, ox + left, oy + top, pw, ph,
                                     xMin, xMax);
            _ctx.PopAxisAlignedClip();

            // 图例
            bool wantLegend = curves.Count > 1
                              || (spec.Kind == "conic" && curves.Count > 0);
            if (wantLegend)
            {
                var legendFmt = AiTextFormat(17f, false, false);
                float maxText = 0f;
                foreach (var c in curves)
                {
                    string text = string.IsNullOrWhiteSpace(c.Series.Label)
                        ? "y=" + c.Series.Expr : c.Series.Label;
                    maxText = MathF.Max(maxText, MeasureTextWidth(text, legendFmt));
                }
                float lw = maxText + 56f;
                float lh = curves.Count * 26f + 16f;
                float lx = ox + left + pw - lw - 10f;
                float ly = oy + top + 12f;
                var lr = new Vortice.RawRectF(lx, ly, lx + lw, ly + lh);
                _ctx.FillRoundedRectangle(new RoundedRectangle(lr, 8f, 8f),
                    Brush(new Color4(1f, 1f, 1f, 0.92f)));
                _ctx.DrawRoundedRectangle(new RoundedRectangle(lr, 8f, 8f),
                    Brush(new Color4(0.86f, 0.88f, 0.90f, 1f)), 1f);
                for (int i = 0; i < curves.Count; i++)
                {
                    var c = curves[i];
                    float yy = ly + 8f + 13f + i * 26f;
                    _ctx.DrawLine(new Vector2(lx + 10f, yy), new Vector2(lx + 38f, yy),
                                  Brush(c.Series.Color), 3.2f);
                    string text = string.IsNullOrWhiteSpace(c.Series.Label)
                        ? "y=" + c.Series.Expr : c.Series.Label;
                    _ctx.DrawText(text, legendFmt,
                        new Rect(lx + 46f, yy - 11f, lw - 52f, 24f),
                        Brush(new Color4(0.23f, 0.25f, 0.28f, 1f)));
                }
            }

            // 标题 / 参数
            if (!string.IsNullOrWhiteSpace(spec.Title))
            {
                var titleFmt = AiTextFormat(26f, false, false);
                _ctx.DrawText(spec.Title, titleFmt,
                    new Rect(ox + left, oy + 12f, pw, 36f),
                    Brush(new Color4(0.13f, 0.15f, 0.18f, 1f)));
            }
            if (spec.Params.Count > 0)
            {
                var keys = new List<string>(spec.Params.Keys);
                keys.Sort(StringComparer.Ordinal);
                var parts = new List<string>(keys.Count);
                foreach (var k in keys)
                    parts.Add(k + " = " + Fmt((float)spec.Params[k]));
                var paramFmt = AiTextFormat(18f, false, false);
                _ctx.DrawText(Loc.T("参数：{0}", string.Join("，", parts)), paramFmt,
                    new Rect(ox + left, oy + 46f, pw, 26f),
                    Brush(new Color4(0.36f, 0.38f, 0.42f, 1f)));
            }
        }
        finally
        {
            _ctx.PopAxisAlignedClip();
            _ctx.Transform = saved;
        }
    }

    private static ID2D1PathGeometry BuildCurveGeometry(
        List<(float X, float Y)> pts, Func<float, float> X, Func<float, float> Y,
        float plotHeight)
    {
        if (pts == null || pts.Count < 2) return null;
        var geo = Gfx.D2DFactory.CreatePathGeometry();
        using (var sink = geo.Open())
        {
            bool open = false;
            float prevY = 0f;
            foreach (var (x, y) in pts)
            {
                if (!float.IsFinite(x) || !float.IsFinite(y))
                {
                    if (open) { sink.EndFigure(FigureEnd.Open); open = false; }
                    continue;
                }
                float sx = X(x), sy = Y(y);
                bool jump = open && MathF.Abs(sy - prevY) > plotHeight * 1.4f;
                if (!open || jump)
                {
                    if (open) sink.EndFigure(FigureEnd.Open);
                    sink.BeginFigure(new Vector2(sx, sy), FigureBegin.Hollow);
                    open = true;
                }
                else sink.AddLine(new Vector2(sx, sy));
                prevY = sy;
            }
            if (open) sink.EndFigure(FigureEnd.Open);
            sink.Close();               // ⚠ 必须显式 Close：Dispose 不保证封口（不封 = 空几何）
        }
        return geo;
    }

    private void DrawConicFeaturesD2D(PlotConic c, Func<float, float> X, Func<float, float> Y,
                                      float left, float top, float pw, float ph,
                                      float xMin, float xMax)
    {
        float a = MathF.Max(0.0001f, MathF.Abs(c.A));
        float b = MathF.Max(0.0001f, MathF.Abs(c.B));
        string type = (c.Type ?? "").ToLowerInvariant();
        var dashColor = new Color4(0.48f, 0.50f, 0.55f, 0.82f);
        var dotColor = new Color4(0.77f, 0.30f, 0.24f, 1f);
        var labelColor = new Color4(0.67f, 0.27f, 0.21f, 1f);
        var tiny = AiTextFormat(15f, false, false);
        var dashStyle = Gfx.StyleFor(StrokeDash.Dashed);

        void Vertical(float x, string text)
        {
            float sx = X(x);
            if (sx < left - 4f || sx > left + pw + 4f) return;
            _ctx.DrawLine(new Vector2(sx, top), new Vector2(sx, top + ph),
                          Brush(dashColor), 1.6f, dashStyle);
            _ctx.DrawText(text, tiny, new Rect(sx + 4f, top + ph - 24f, 60f, 20f),
                          Brush(labelColor));
        }
        void Horizontal(float y, string text)
        {
            float sy = Y(y);
            if (sy < top - 4f || sy > top + ph + 4f) return;
            _ctx.DrawLine(new Vector2(left, sy), new Vector2(left + pw, sy),
                          Brush(dashColor), 1.6f, dashStyle);
            _ctx.DrawText(text, tiny, new Rect(left + 6f, sy - 22f, 60f, 20f),
                          Brush(labelColor));
        }
        void Focus(float x, float y, string text)
        {
            float sx = X(x), sy = Y(y);
            if (sx < left - 8f || sx > left + pw + 8f ||
                sy < top - 8f || sy > top + ph + 8f) return;
            _ctx.FillEllipse(new Ellipse(new Vector2(sx, sy), 5f, 5f), Brush(dotColor));
            _ctx.DrawText(text, tiny, new Rect(sx + 7f, sy - 24f, 40f, 20f),
                          Brush(labelColor));
        }

        if (type == "ellipse")
        {
            float cc = MathF.Sqrt(MathF.Max(0f, a * a - b * b));
            if (cc > 0.001f)
            {
                Focus(c.H - cc, c.K, "F1");
                Focus(c.H + cc, c.K, "F2");
                Vertical(c.H - a * a / cc, "准线");
                Vertical(c.H + a * a / cc, "准线");
            }
        }
        else if (type == "hyperbola")
        {
            float cc = MathF.Sqrt(a * a + b * b);
            bool vertical = (c.Axis ?? "x").ToLowerInvariant() is "y" or "vertical";
            if (vertical)
            {
                Focus(c.H, c.K - cc, "F1");
                Focus(c.H, c.K + cc, "F2");
                Horizontal(c.K - a * a / cc, "准线");
                Horizontal(c.K + a * a / cc, "准线");
                float slope = a / b;
                foreach (float sgn in new[] { -1f, 1f })
                {
                    float y1 = c.K + sgn * slope * (xMin - c.H);
                    float y2 = c.K + sgn * slope * (xMax - c.H);
                    _ctx.DrawLine(new Vector2(X(xMin), Y(y1)),
                                  new Vector2(X(xMax), Y(y2)),
                                  Brush(dashColor), 1.6f, dashStyle);
                }
            }
            else
            {
                Focus(c.H - cc, c.K, "F1");
                Focus(c.H + cc, c.K, "F2");
                Vertical(c.H - a * a / cc, "准线");
                Vertical(c.H + a * a / cc, "准线");
                float slope = b / a;
                foreach (float sgn in new[] { -1f, 1f })
                {
                    float y1 = c.K + sgn * slope * (xMin - c.H);
                    float y2 = c.K + sgn * slope * (xMax - c.H);
                    _ctx.DrawLine(new Vector2(X(xMin), Y(y1)),
                                  new Vector2(X(xMax), Y(y2)),
                                  Brush(dashColor), 1.6f, dashStyle);
                }
            }
        }
        else
        {
            float p = a;
            float half = p * 0.5f;
            switch ((c.Axis ?? "right").ToLowerInvariant())
            {
                case "left":
                    Focus(c.H - half, c.K, "F");
                    Vertical(c.H + half, "准线");
                    break;
                case "up":
                    Focus(c.H, c.K + half, "F");
                    Horizontal(c.K - half, "准线");
                    break;
                case "down":
                    Focus(c.H, c.K - half, "F");
                    Horizontal(c.K + half, "准线");
                    break;
                default:
                    Focus(c.H + half, c.K, "F");
                    Vertical(c.H - half, "准线");
                    break;
            }
        }
    }

    private void FigureText(string text, float cx, float cy, float w, float h,
                            IDWriteTextFormat fmt, Color4 color)
        => _ctx.DrawText(text, fmt, new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h),
                         Brush(color));

    private static string Fmt(float v)
    {
        if (MathF.Abs(v) < 1e-6f) return "0";
        return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static float NiceStep(float range, int target)
    {
        if (range <= 0 || !float.IsFinite(range)) return 1f;
        float raw = range / Math.Max(2, target);
        float mag = MathF.Pow(10f, MathF.Floor(MathF.Log10(raw)));
        float norm = raw / mag;
        float nice = norm <= 1.5f ? 1f : norm <= 3f ? 2f : norm <= 7f ? 5f : 10f;
        return nice * mag;
    }

    /// <summary>
    /// 画一张 AI 题卡。**逐行画**：排版（断行、行高、折叠）在 <see cref="TextBoxLayout"/> 里算好，
    /// 这里只负责把每一行贴到卡片局部坐标上——折叠/变宽时重排一次，不需要重新截图。
    /// </summary>
    private void DrawTextBox(Stroke s)
    {
        // 正在编辑的文本框由无窗口 RichEdit 宿主完整绘制（纸面/背景 + 文字）；
        // 这里必须跳过，否则透明背景时会出现“旧字/双份字”。
        if (_app != null && _app.TextBoxEditing && _app.IsTextBoxEditingStroke(s)) return;
        var card = s.TextBox;
        if (card == null) return;
        if (s.Points.Count == 0) return;
        float u = MathF.Max(0.5f, card.Unit);
        Vector2 o = new(s.Points[0].X, s.Points[0].Y);
        if (card.Role == TextBoxRole.AiQuestion && !PluginHost.Shared.IsInstalled("ai"))
        {
            float ph = MathF.Max(84f * u, card.LayoutHeight);
            var phRect = new Vortice.RawRectF(o.X, o.Y, o.X + card.Width, o.Y + ph);
            var phRr = new RoundedRectangle(phRect, 12f * u, 12f * u);
            _ctx.FillRoundedRectangle(phRr, Brush(new Color4(0.96f, 0.97f, 0.98f, 0.96f)));
            _ctx.DrawRoundedRectangle(phRr, Brush(new Color4(0.78f, 0.80f, 0.84f, 1f)), 1f);
            _ctx.DrawText("AI 题卡（请前往「更多 → 插件」安装 AI 助手查看）",
                AiTextFormat(13.5f * u, false, true),
                new Rect(phRect.Left + 12f * u, phRect.Top, card.Width - 24f * u, ph),
                Brush(AiMuted));
            return;
        }
        var lines = card.EnsureLayout();
        var rect = new Vortice.RawRectF(o.X, o.Y, o.X + card.Width, o.Y + card.LayoutHeight);
        Color4 fill = card.Fill;
        Color4 border = card.Border;
        float r = Math.Clamp(card.Radius, 0f, 40f) * u;
        var rr = new RoundedRectangle(rect, r, r);
        if (fill.A > 0.001f) _ctx.FillRoundedRectangle(rr, Brush(fill));
        if (border.A > 0.001f) _ctx.DrawRoundedRectangle(rr, Brush(border), 1f);

        // 卡片内容裁剪在里面：公式/长英文万一超宽也不会画到卡片外。
        _ctx.PushAxisAlignedClip(rect, AntialiasMode.Aliased);
        try
        {
            float pad = 18f * u;
            string family = TextBoxFaces.FamilyOf(card);
            // ??????????????????????????? ScrollY?
            float scrolledY = o.Y - card.ScrollY;
            foreach (var line in lines)
            {
                switch (line.Kind)
                {
                    case TextBoxLineKind.Divider:
                        _ctx.DrawLine(
                            new Vector2(o.X + line.X, scrolledY + line.Y),
                            new Vector2(o.X + line.Box.MaxX, scrolledY + line.Y),
                            Brush(new Color4(0.90f, 0.91f, 0.93f, 1f)), MathF.Max(1f, u));
                        break;

                    case TextBoxLineKind.Toggle:
                    {
                        var b = new Vortice.RawRectF(o.X + line.Box.MinX, scrolledY + line.Box.MinY,
                                                     o.X + line.Box.MaxX, scrolledY + line.Box.MaxY);
                        var pill = new RoundedRectangle(b, 8f * u, 8f * u);
                        _ctx.FillRoundedRectangle(pill, Brush(AiRedSoft));
                        _ctx.DrawRoundedRectangle(pill, Brush(new Color4(0.88f, 0.60f, 0.57f, 1f)), 1f);
                        _ctx.DrawText(line.Text, AiTextFormat(line.Size, false, true),
                            new Rect(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top),
                            Brush(AiRed));
                        break;
                    }

                    case TextBoxLineKind.Text when line.Runs != null:
                    {
                        foreach (var run in line.Runs)
                        {
                            float rx = o.X + line.X + run.X;
                            float ry = scrolledY + line.Y + run.Y;
                            if (run.IsMath)
                            {
                                Color4 ink = run.Tint
                                    ?? line.Tint
                                    ?? (card.Role == TextBoxRole.Normal ? s.Color : AiColor(line.Ink));
                                D2dMathEngine.Draw(_ctx, run.MathBox, rx, ry, ink, _scratch,
                                    (sz, bld, itl) => AiTextFormat(sz, bld, false, itl, "Cambria Math"));
                            }
                            else
                            {
                                Color4 ink = run.Tint
                                    ?? line.Tint
                                    ?? (card.Role == TextBoxRole.Normal ? s.Color : AiColor(line.Ink));
                                _ctx.DrawText(run.Text, AiTextFormat(run.Size, run.Bold, false, run.Italic, family),
                                    new Rect(rx, ry, run.Width + 2f, run.Height), Brush(ink));
                            }
                        }
                        break;
                    }

                    case TextBoxLineKind.Image:
                    {
                        var bmp = line.Image?.GetBitmap(_ctx);
                        if (bmp == null) break;
                        var dst = new Vortice.RawRectF(o.X + line.X, scrolledY + line.Y,
                                                       o.X + line.X + line.ImageW,
                                                       scrolledY + line.Y + line.ImageH);
                        _ctx.DrawBitmap(bmp, dst, 1f, Vortice.Direct2D1.InterpolationMode.Linear, null, null);
                        break;
                    }

                    case TextBoxLineKind.Math:
                    {
                        if (line.MathBox == null) break;
                        Color4 ink = line.Tint ?? AiColor(line.Ink);
                        float scale = line.MathBox.Width > 0.5f
                            ? MathF.Min(1f, line.MathW / line.MathBox.Width) : 1f;
                        D2dMathEngine.Draw(_ctx, line.MathBox, o.X + line.X, scrolledY + line.Y,
                            ink, _scratch,
                            (sz, bld, itl) => AiTextFormat(sz, bld, false, itl, "Cambria Math"),
                            scale);
                        break;
                    }

                    default:
                    {
                        float w = MathF.Max(10f, card.Width - line.X - pad);
                        Color4 ink = line.Tint
                            ?? (card.Role == TextBoxRole.Normal && line.Ink == TextBoxInk.Black
                                ? s.Color : AiColor(line.Ink));
                        _ctx.DrawText(line.Text, AiTextFormat(line.Size, line.Bold, false, false, family),
                            new Rect(o.X + line.X, scrolledY + line.Y, w, line.Height),
                            Brush(ink));
                        break;
                    }
                }
            }

            // 内容溢出时右侧一根细滚动条：告诉老师"下面还有"，滚轮可滚。
            if (card.MaxScroll > 0.5f)
            {
                float trackW = 3f * u;
                float gap = 14f * u;
                float tx = o.X + card.Width - gap - trackW;
                float top = o.Y + pad;
                float trackH = Math.Max(8f, card.LayoutHeight - pad * 2f);
                float thumbH = MathF.Max(20f * u, trackH * (card.Height / MathF.Max(1f, card.ContentHeight)));
                thumbH = MathF.Min(thumbH, trackH);
                float thumbY = top + (trackH - thumbH) * (card.ScrollY / card.MaxScroll);
                Color4 trackColor = card.Role == TextBoxRole.Normal
                    ? new Color4(s.Color.R, s.Color.G, s.Color.B, 0.10f)
                    : new Color4(AiMuted.R, AiMuted.G, AiMuted.B, 0.18f);
                Color4 barColor = card.Role == TextBoxRole.Normal
                    ? new Color4(s.Color.R, s.Color.G, s.Color.B, 0.42f)
                    : new Color4(AiMuted.R, AiMuted.G, AiMuted.B, 0.55f);
                var track = new RoundedRectangle(
                    new Vortice.RawRectF(tx, top, tx + trackW, top + trackH),
                    trackW * 0.5f, trackW * 0.5f);
                _ctx.FillRoundedRectangle(track, Brush(trackColor));
                var thumb = new RoundedRectangle(
                    new Vortice.RawRectF(tx, thumbY, tx + trackW, thumbY + thumbH),
                    trackW * 0.5f, trackW * 0.5f);
                _ctx.FillRoundedRectangle(thumb, Brush(barColor));
            }

            // 卡片内容里的操作提示（只在选择工具 + 已选中时才响应命中）。
            // 画在内容层，所以**不能随选中状态变样式**：否则选区一变就要重烘分块。
            if (card.Role == TextBoxRole.AiQuestion)
            {
                var close = new Rect(o.X + card.Width - 38f * u, o.Y + 6f * u, 30f * u, 30f * u);
                _ctx.DrawText("✕", AiTextFormat(13f * u, false, true), close, Brush(AiMuted));
            }
        }
        finally
        {
            _ctx.PopAxisAlignedClip();
        }
    }

    private static Color4 AiColor(TextBoxInk ink) => ink switch
    {
        TextBoxInk.Red => AiRed,
        TextBoxInk.Muted => AiMuted,
        TextBoxInk.Accent => AiRed,
        _ => AiBlack,
    };

    private IDWriteTextFormat AiTextFormat(float size, bool bold, bool center, bool italic = false,
                                           string family = null)
    {
        int px = Math.Max(8, (int)MathF.Round(size));
        family = string.IsNullOrWhiteSpace(family) ? Loc.FontFamily : family;
        var key = (px, bold, center, italic, family);
        if (_aiFormats.TryGetValue(key, out var f)) return f;
        f = Gfx.WriteFactory.CreateTextFormat(family, null,
            bold ? FontWeight.SemiBold : FontWeight.Normal,
            italic ? FontStyle.Italic : FontStyle.Normal,
            FontStretch.Normal, px, Loc.LocaleName);
        f.WordWrapping = WordWrapping.NoWrap;
        if (center)
        {
            f.TextAlignment = TextAlignment.Center;
            f.ParagraphAlignment = ParagraphAlignment.Center;
        }
        _aiFormats[key] = f;
        return f;
    }

    /// <summary>
    /// **圆**的圆心点（**墨迹**，不是界面装饰；2026-10-18 用户定）。
    ///
    /// 规则：
    ///   · **只有圆**要，椭圆不要；
    ///   · 选中/未选中、移动/缩放后、导出/存档/复制都带着；
    ///   · 点**大小固定**：半径约 1.25 逻辑像素，不随圆半径/选中框缩放变粗变大；
    ///     圆心位置跟着图形变换走。
    ///
    /// 为什么放在 DrawStrokeCore 而不是浮动层：它就是图形墨迹的一部分，必须进
    /// 内容分块和导出；选中切换不需要额外重烘。
    /// </summary>
    private void DrawShapeCenterInk(Stroke s, Matrix3x2? extra)
    {
        if (s.Kind != StrokeKind.Circle) return;

        float unit = Dpi / 96f;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        var c = Vector2.Transform(s.ShapeCenterLocal, m);

        // 固定大小：不按半径收、不按变换缩放。
        float r = 1.25f * unit;
        _ctx.FillEllipse(new Ellipse(c, r, r), Brush(s.Color));
    }

    /// <summary>圆锥曲线静态实心圆点（与初等函数定点 / 熔墨单点同一口径）：画布坐标下 FillEllipse。</summary>
    private void DrawPilotSolidDots(Stroke s, Matrix3x2? extra)
    {
        if (!ConicAuxGeometry.IsPilot(s) || s.Points.Count < 1) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float r = s.ConicDotRadius() * (Dpi / 96f);
        var brush = Brush(s.Color);
        void Dot(Vector2 local, float scale = 1f)
        {
            var p = Vector2.Transform(local, m);
            float rr = r * scale;
            _ctx.FillEllipse(new Ellipse(p, rr, rr), brush);
        }
        switch (s.Kind)
        {
            case StrokeKind.ConicEllipse:
            {
                var (f1, f2) = s.ConicEllipseFociLocal();
                Dot(f1); Dot(f2);
                break;
            }
            case StrokeKind.Hyperbola:
            {
                var (f1, f2) = s.HyperbolaFociLocal();
                Dot(f1); Dot(f2);
                if (s.HyperbolaFocusTriangle && !s.ConicDemoOn)
                    Dot(s.HyperbolaFocusPointLocal(s.HyperbolaFocusPointBranchLocal));
                break;
            }
            case StrokeKind.Parabola:
            {
                // 默认极致干净：焦点 / 动点 P 只在对应开关开启时画黑点。
                if (s.ParabolaFocusVisible)
                    Dot(s.ParabolaFocusLocal());
                if (!s.ConicDemoOn && s.ParabolaShowDefinition)
                {
                    var p = s.ParabolaPointLocal();
                    Dot(p);
                    Dot(s.ParabolaDirectrixFootLocal(p), 0.85f);
                }
                break;
            }
        }
    }

    private static readonly Color4 FocalChordOrange = new(0.96f, 0.45f, 0.08f, 0.98f);
    private static readonly Color4 FocalChordLabel = new(0.82f, 0.32f, 0.03f, 0.98f);

    /// <summary>三件圆锥曲线「焦点弦 / 中点弦」叠加绘制：暖橙弦 AB、A/B 白边实心点与标注、M 白心空心点、OM 淡虚线。</summary>
    private void DrawConicFocalChord(Stroke s, Matrix3x2? extra)
    {
        if (s == null || !ConicFocalChord.IsConicKind(s)) return;
        if (!s.ConicFocalChordOn) return;
        // 卡片小样 / 缩略图保持极致干净。
        if (s.PreviewNoAux || s.PreviewSmooth || s.PreviewFocusDots) return;
        if (!ConicFocalChord.TrySolve(s, out var g) || !g.Valid) return;

        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        float chordW = MathF.Max(1.6f, s.Width * 0.66f);
        float fadeW = MathF.Max(1f, s.Width * 0.46f);

        // 中心 O → 中点 M 的淡虚线 OM（点差法：k_OM · k_AB = −b²/a² 或 b²/a²）。
        if (g.HasCenter && Vector2.DistanceSquared(g.Center, g.Mid) > 1f)
        {
            SolidSegment(g.Center, g.Mid, m, Stroke.Fade(FocalChordOrange, 0.62f),
                fadeW, dashed: true, 6.5f * ui, 4.5f * ui);
            SolidLabelAt("O", g.Center, m, -13f * ui, 12f * ui, FocalChordLabel, ui, backing: true);
        }

        // 焦点弦 AB（暖橙高对比实线）。
        SolidSegment(g.A, g.B, m, FocalChordOrange, chordW, dashed: false, 0f, 0f);

        // A / B：白边实心高对比圆点 + 轻巧字母（极轻白底胶囊遮罩，压在曲线 / 坐标轴上仍清晰）。
        var dotCol = new Color4(FocalChordOrange.R, FocalChordOrange.G, FocalChordOrange.B, 1f);
        SolidKeyDot(g.A, m, dotCol, ui);
        SolidKeyDot(g.B, m, dotCol, ui);
        SolidLabelAt("A", g.A, m, -16f * ui, -13f * ui, FocalChordLabel, ui, backing: true);
        SolidLabelAt("B", g.B, m, 15f * ui, -13f * ui, FocalChordLabel, ui, backing: true);

        // M：白心空心圆点（讲中点弦 / 点差法时一眼看到弦中点）+ 白底标签。
        SolidHollowDot(g.Mid, m, FocalChordOrange, ui);
        SolidLabelAt("M", g.Mid, m, 15f * ui, 13f * ui, FocalChordLabel, ui, backing: true);
    }

    /// <summary>初等函数定点实心小圆点（尊重 PreviewNoAux，卡片小样不画；演示态交给叠加层样本点）。</summary>
    private void DrawElemFuncKeyDot(Stroke s, Matrix3x2? extra)
    {
        if (s.PreviewNoAux || s.ConicDemoOn || !ElemFuncGeometry.IsElemFuncKind(s.Kind)
            || ElemFuncTransform.IsActive(s)) return;
        var keys = ElemFuncGeometry.KeyPointsLocal(s);
        if (keys.Count == 0) return;
        float r = ElemFuncGeometry.KeyDotRadius * (Dpi / 96f);
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        var brush = Brush(s.Color);
        foreach (var kp in keys)
            _ctx.FillEllipse(new Ellipse(Vector2.Transform(kp, m), r, r), brush);
    }

    /// <summary>初等函数通用定义域区间 [x₁, x₂] 的渲染：浅蓝底带 / 虚线边界 / 强调蓝重描区间曲线 /
    /// 最大最小点与 y 轴值域高亮。跟随 s.Transform 与拖动幽灵 extra；PreviewNoAux 时不画。</summary>
    private void DrawElemFuncInterval(Stroke s, Matrix3x2? extra)
    {
        if (!ElemFuncGeometry.IsElemFunc(s) || !s.FuncShowInterval || s.PreviewNoAux || s.Points.Count < 2) return;
        // 正态分布的区间概率阴影与精确误差函数标注由 DrawNormalDistFills / DrawNormalDistOverlays 专门绘制。
        if (s.Kind == StrokeKind.NormalDist) return;
        ElemFuncInterval.EffectiveInterval(s, out float x1, out float x2);
        ElemFuncInterval.EvaluateExtrema(s, x1, x2, out var ext);
        if (!ext.Valid) return;
        ElemFuncGeometry.LocalFrame(s, out var o, out float unit, out _, out _);
        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        var accent = new Color4(0.0f, 0.47f, 0.83f, 0.95f);
        float lx1 = o.X + x1 * unit, lx2 = o.X + x2 * unit;

        // 区间竖向底带（极轻半透明浅蓝）
        using (var geo = Gfx.D2DFactory.CreatePathGeometry())
        {
            using (var sink = geo.Open())
            {
                sink.BeginFigure(Vector2.Transform(new Vector2(lx1, box.MinY), m), FigureBegin.Filled);
                sink.AddLine(Vector2.Transform(new Vector2(lx2, box.MinY), m));
                sink.AddLine(Vector2.Transform(new Vector2(lx2, box.MaxY), m));
                sink.AddLine(Vector2.Transform(new Vector2(lx1, box.MaxY), m));
                sink.EndFigure(FigureEnd.Closed);
                sink.Close();
            }
            _ctx.FillGeometry(geo, Brush(new Color4(0.18f, 0.48f, 0.92f, 0.07f)));
        }

        DrawElemFuncIntervalLines(s, m, o, lx1, lx2, box, ext, accent);

        // 区间内曲线段：强调蓝重描
        using (var geo = Gfx.D2DFactory.CreatePathGeometry())
        {
            using (var sink = geo.Open())
            {
                for (int i = 0; i < ext.HighlightSegments.Count; i++)
                {
                    var seg = ext.HighlightSegments[i];
                    if (seg.Count < 2) continue;
                    sink.BeginFigure(Vector2.Transform(seg[0], m), FigureBegin.Hollow);
                    for (int k = 1; k < seg.Count; k++) sink.AddLine(Vector2.Transform(seg[k], m));
                    sink.EndFigure(FigureEnd.Open);
                }
                sink.Close();
            }
            _ctx.DrawGeometry(geo, Brush(accent), MathF.Max(2.2f, s.Width * 1.25f),
                Gfx.StyleFor(StrokeDash.Solid));
        }

        // 最大 / 最小点：清晰实心高亮圆点（白底圈 + 强调蓝实心）
        float unitPx = Dpi / 96f;
        float dotR = MathF.Max(2.6f, 4.2f * unitPx);
        Vector2 minC = Vector2.Transform(ext.MinPoint, m);
        Vector2 maxC = Vector2.Transform(ext.MaxPoint, m);
        var white = Brush(new Color4(1f, 1f, 1f, 0.92f));
        _ctx.FillEllipse(new Ellipse(minC, dotR + 1.4f * unitPx, dotR + 1.4f * unitPx), white);
        _ctx.FillEllipse(new Ellipse(maxC, dotR + 1.4f * unitPx, dotR + 1.4f * unitPx), white);
        var accentBrush = Brush(accent);
        _ctx.FillEllipse(new Ellipse(minC, dotR, dotR), accentBrush);
        _ctx.FillEllipse(new Ellipse(maxC, dotR, dotR), accentBrush);
    }

    private void DrawElemFuncIntervalLines(Stroke s, in Matrix3x2 m, Vector2 o, float lx1, float lx2,
                                           in RectF box, in IntervalExtrema ext, Color4 accent)
    {
        // 左右边界竖直虚线
        using (var geo = Gfx.D2DFactory.CreatePathGeometry())
        {
            using (var sink = geo.Open())
            {
                float xb = lx1, xe = lx2;
                sink.BeginFigure(Vector2.Transform(new Vector2(xb, box.MinY), m), FigureBegin.Hollow);
                sink.AddLine(Vector2.Transform(new Vector2(xb, box.MaxY), m));
                sink.EndFigure(FigureEnd.Open);
                sink.BeginFigure(Vector2.Transform(new Vector2(xe, box.MinY), m), FigureBegin.Hollow);
                sink.AddLine(Vector2.Transform(new Vector2(xe, box.MaxY), m));
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }
            _ctx.DrawGeometry(geo, Brush(new Color4(accent.R, accent.G, accent.B, 0.82f)),
                MathF.Max(1.2f, s.Width * 0.5f), Gfx.StyleFor(StrokeDash.Dashed));
        }

        // 最值点水平投影到 y 轴的轻虚线
        Vector2 minLocal = Vector2.Transform(ext.MinPoint, m);
        Vector2 maxLocal = Vector2.Transform(ext.MaxPoint, m);
        Vector2 minAxis = Vector2.Transform(new Vector2(o.X, ext.MinPoint.Y), m);
        Vector2 maxAxis = Vector2.Transform(new Vector2(o.X, ext.MaxPoint.Y), m);
        using (var geo = Gfx.D2DFactory.CreatePathGeometry())
        {
            using (var sink = geo.Open())
            {
                sink.BeginFigure(minLocal, FigureBegin.Hollow);
                sink.AddLine(minAxis);
                sink.EndFigure(FigureEnd.Open);
                sink.BeginFigure(maxLocal, FigureBegin.Hollow);
                sink.AddLine(maxAxis);
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }
            _ctx.DrawGeometry(geo, Brush(new Color4(accent.R, accent.G, accent.B, 0.45f)),
                MathF.Max(1.0f, s.Width * 0.4f), Gfx.StyleFor(StrokeDash.Dashed));
        }

        // y 轴上的值域 [y_min, y_max] 加粗高亮线段
        _ctx.DrawLine(minAxis, maxAxis, Brush(accent), MathF.Max(3.0f, s.Width * 1.6f));
    }

    /// <summary>正弦 / 余弦「五点标注」：开启 FocusTriangle 时在可见窗口内所有 1/4 周期关键点画实心小圆点（演示态由叠加层画）。</summary>
    private void DrawTrigKeyDots(Stroke s, Matrix3x2? extra)
    {
        if (s.PreviewNoAux || s.ConicDemoOn || !s.FocusTriangle || s.Points.Count < 2
            || ElemFuncTransform.IsActive(s)) return;
        if (s.Kind is not (StrokeKind.Sine or StrokeKind.Cosine)) return;
        float r = 2.6f * (Dpi / 96f);
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        var brush = Brush(s.Color);
        foreach (var local in ElemFuncTrig.QuarterKeyPointsLocal(s))
        {
            var c = Vector2.Transform(local, m);
            _ctx.FillEllipse(new Ellipse(c, r, r), brush);
        }
    }

    /// <summary>正弦型「五点标注」：开启 FocusTriangle 时在 FivePointsLocal 处画实心小圆点与坐标标签（演示态由叠加层画）。</summary>
    private void DrawElemFuncWaveKeyPoints(Stroke s, Matrix3x2? extra)
    {
        if (s.PreviewNoAux || s.ConicDemoOn || !s.FocusTriangle || s.Kind != StrokeKind.Wave || s.Points.Count < 2
            || ElemFuncTransform.IsActive(s))
            return;
        var pts = ElemFuncWave.FivePointsLocal(s);
        if (pts.Count == 0) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float unitPx = Dpi / 96f;
        float r = 2.8f * unitPx;
        var brush = Brush(s.Color);
        foreach (var fp in pts)
        {
            var c = Vector2.Transform(fp.Local, m);
            _ctx.FillEllipse(new Ellipse(c, r, r), brush);
        }
        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        float halfShort = MathF.Min(box.MaxX - box.MinX, box.MaxY - box.MinY) * 0.5f;
        if (!(halfShort > 0.5f)) return;
        float pxF = Math.Clamp(halfShort * 0.16f, 8f, 18f);
        int px = Math.Max(8, (int)MathF.Round(pxF));
        var fmt = FuncFormulaFormat(px);
        float textH = px * 1.45f;
        var saved = _ctx.Transform;
        _ctx.Transform = m * saved;
        try
        {
            foreach (var fp in pts)
            {
                float w = MathF.Max(MeasureTextWidth(fp.Label, fmt), px * 1.2f);
                float halfW = w * 0.5f + 4f;
                float atX = fp.Local.X + px * 1.1f + halfW;
                atX = Math.Clamp(atX, box.MinX + halfW + 2f,
                    MathF.Max(box.MinX + halfW + 2f, box.MaxX - halfW - 2f));
                float minY = box.MinY + textH * 0.5f + 2f;
                float maxY = MathF.Max(minY, box.MaxY - textH * 0.5f - 2f);
                float atY = Math.Clamp(fp.Local.Y - px * 1.35f, minY, maxY);
                DrawElemFuncCompareTag(fp.Label, new Vector2(atX, atY), s.Color, fmt, w, textH);
            }
        }
        finally { _ctx.Transform = saved; }
    }

    /// <summary>
    /// 初等函数解析式标签：局部框右上角内侧（留边距、避开坐标轴箭头），DirectWrite 绘制，
    /// 颜色跟 Stroke.Color、位置/朝向/缩放跟 Stroke.Transform（含幽灵预览的 extra）。
    /// </summary>
    private void DrawElemFuncFormula(Stroke s, Matrix3x2? extra)
    {
        if (!ElemFuncGeometry.IsElemFuncKind(s.Kind) || !s.FuncShowFormula || s.PreviewNoAux) return;
        if (s.Points.Count < 2) return;
        string text = ElemFuncGeometry.FormatFormula(s);
        if (string.IsNullOrEmpty(text)) return;
        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        float halfShort = MathF.Min(box.MaxX - box.MinX, box.MaxY - box.MinY) * 0.5f;
        if (!(halfShort > 0.5f)) return;
        float fontPx = Math.Clamp(halfShort * 0.28f, 9f, 26f);
        int px = Math.Max(8, (int)MathF.Round(fontPx));
        var fmt = FuncFormulaFormat(px);
        float margin = MathF.Max(4f, halfShort * 0.10f);
        var rect = new Rect(box.MinX + margin, box.MinY + margin,
                            MathF.Max(1f, box.MaxX - box.MinX - 2f * margin), px * 1.45f);
        var saved = _ctx.Transform;
        _ctx.Transform = s.Transform * (extra ?? Matrix3x2.Identity) * saved;
        // 解析式标签底：紧贴文字的极轻柔白圆角底，压在网格/虚线上也不干扰阅读。
        float tw = MeasureTextWidth(text, fmt);
        if (!(tw > 0.5f)) tw = rect.Width;
        float rectX = box.MinX + margin, rectY = box.MinY + margin;
        float rectW = MathF.Max(1f, box.MaxX - box.MinX - 2f * margin);
        float textW = MathF.Min(rectW, tw);
        float padX = 4f, padY = 2f;
        var backing = new Vortice.RawRectF(rectX + rectW - textW - padX, rectY - padY,
                                           rectX + rectW + padX, rectY + px * 1.45f + padY);
        _ctx.FillRoundedRectangle(new RoundedRectangle(backing, 4f, 4f),
            Brush(new Color4(1f, 1f, 1f, 0.72f)));
        _ctx.DrawText(text, fmt, rect, Brush(s.Color));
        _ctx.Transform = saved;
    }

    /// <summary>
    /// 初等 / 三角函数通用「动切线 &amp; 斜率」：在四向窗口内画暖橙切线（#EA580C 细实线）、
    /// 切点 P 实心圆点（白底外圈防遮挡）与避让曲线的斜率标签（k = 1 / k = 0）。
    /// 跟随 s.Transform 与幽灵 extra；PreviewNoAux / 演示态不画。
    /// </summary>
    private void DrawElemFuncTangent(Stroke s, Matrix3x2? extra)
    {
        if (!ElemFuncTangent.Supports(s.Kind) || !s.FuncShowTangent
            || s.PreviewNoAux || s.ConicDemoOn || s.Points.Count < 2) return;
        if (!ElemFuncTangent.TryGeometryLocal(s, out bool hasLine, out var pLocal,
                out var la, out var lb, out _, out float slope)) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        var orange = new Color4(0.918f, 0.345f, 0.047f, 1f);
        float unitPx = Dpi / 96f;
        if (hasLine)
        {
            float width = MathF.Max(1.5f * unitPx, s.Width * 0.78f);
            _ctx.DrawLine(Vector2.Transform(la, m), Vector2.Transform(lb, m), Brush(orange), width);
        }
        var pc = Vector2.Transform(pLocal, m);
        float dotR = MathF.Max(3.4f * unitPx, s.Width * 0.9f + 1.2f * unitPx);
        float halo = dotR + 1.8f * unitPx;
        _ctx.FillEllipse(new Ellipse(pc, halo, halo), Brush(new Color4(1f, 1f, 1f, 0.95f)));
        _ctx.FillEllipse(new Ellipse(pc, dotR, dotR), Brush(orange));

        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        float halfShort = MathF.Min(box.MaxX - box.MinX, box.MaxY - box.MinY) * 0.5f;
        if (!(halfShort > 0.5f)) return;
        string text = ElemFuncTangent.FormatSlopeLabel(slope);
        float fontPx = Math.Clamp(halfShort * 0.17f, 9f, 18f);
        int px = Math.Max(8, (int)MathF.Round(fontPx));
        var fmt = FuncFormulaFormat(px);
        float textH = px * 1.45f;
        var saved = _ctx.Transform;
        _ctx.Transform = m * saved;
        try
        {
            float w = MeasureTextWidth(text, fmt);
            if (!(w > 0.5f)) w = px * 3f;
            // 标签沿切线法向避开曲线（k = 0 时在切点正上方）。
            var t = new Vector2(1f, -slope);
            float tl = t.Length();
            var normal = tl > 1e-4f ? new Vector2(t.Y, -t.X) / tl : new Vector2(0f, -1f);
            var center = pLocal + normal * (px * 1.35f + textH * 0.5f);
            float halfW = w * 0.5f + 4f;
            float minX = box.MinX + halfW + 2f;
            float maxX = MathF.Max(minX, box.MaxX - halfW - 2f);
            center.X = Math.Clamp(center.X, minX, maxX);
            float minY = box.MinY + textH * 0.5f + 2f;
            float maxY = MathF.Max(minY, box.MaxY - textH * 0.5f - 2f);
            center.Y = Math.Clamp(center.Y, minY, maxY);
            DrawElemFuncCompareTag(text, center, orange, fmt, w, textH);
        }
        finally { _ctx.Transform = saved; }
    }

    /// <summary>
    /// 指数 / 对数「经典四线对比」与幂函数「经典五线对比」：同一局部框内画 4/5 条经典曲线、
    /// 参照虚线（指数/对数）与对应色交点 / 共过 (1, 1) 双环（幂函数）、柔白底衬解析式标签。
    /// 跟随 Transform 与幽灵 extra；PreviewNoAux 时不画。
    /// </summary>
    private void DrawElemFuncCompare(Stroke s, Matrix3x2? extra)
    {
        if (!s.FuncShowFourCompare || s.PreviewNoAux || s.Points.Count < 2) return;
        if (!ElemFuncCompare.IsCompareKind(s.Kind)) return;
        var box = ElemFuncGeometry.BoxLocal(s);
        if (box.IsEmpty) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        var curves = ElemFuncCompare.CurvePolylines(s);
        DrawElemFuncCompareCurves(s, curves, m);
        DrawElemFuncCompareReference(s, m);
        DrawElemFuncCompareText(s, box, curves, extra);
    }

    private void DrawElemFuncCompareCurves(Stroke s, System.Collections.Generic.List<System.Collections.Generic.List<Vector2>> curves,
                                           in Matrix3x2 m)
    {
        float width = MathF.Max(1.8f, s.Width * 0.9f);
        for (int i = 0; i < curves.Count; i++)
        {
            var pts = curves[i];
            if (pts.Count < 2) continue;
            using var geo = Gfx.D2DFactory.CreatePathGeometry();
            using (var sink = geo.Open())
            {
                sink.BeginFigure(Vector2.Transform(pts[0], m), FigureBegin.Hollow);
                for (int k = 1; k < pts.Count; k++) sink.AddLine(Vector2.Transform(pts[k], m));
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }
            _ctx.DrawGeometry(geo, Brush(ElemFuncCompare.ColorOf(s.Kind, i)), width,
                Gfx.StyleFor(StrokeDash.Solid));
        }
    }

    private void DrawElemFuncCompareReference(Stroke s, in Matrix3x2 m)
    {
        float scale = MathF.Max(0.5f, Dpi / 96f);
        if (ElemFuncCompare.IsPowerCompare(s.Kind))
        {
            DrawElemFuncPowerSharedPoint(s, m, scale);
            return;
        }
        if (ElemFuncCompare.TryReferenceLineLocal(s, out var a, out var b))
        {
            using var geo = Gfx.D2DFactory.CreatePathGeometry();
            using (var sink = geo.Open())
            {
                sink.BeginFigure(Vector2.Transform(a, m), FigureBegin.Hollow);
                sink.AddLine(Vector2.Transform(b, m));
                sink.EndFigure(FigureEnd.Open);
                sink.Close();
            }
            _ctx.DrawGeometry(geo, Brush(new Color4(0.26f, 0.29f, 0.35f, 0.72f)),
                MathF.Max(1.2f, s.Width * 0.45f), Gfx.StyleFor(StrokeDash.Dashed));
        }
        float r = MathF.Max(3.2f, 4.3f * scale);
        foreach (var hit in ElemFuncCompare.Intersections(s))
        {
            if (!hit.InBox) continue;
            var c = Vector2.Transform(hit.Local, m);
            _scratch.Color = new Color4(1f, 1f, 1f, 0.95f);
            _ctx.FillEllipse(new Ellipse(c, r + 1.4f * scale, r + 1.4f * scale), _scratch);
            _scratch.Color = hit.Color;
            _ctx.FillEllipse(new Ellipse(c, r, r), _scratch);
        }
    }

    /// <summary>幂函数五线共过第一象限定点 (1, 1)：柔白底 + 主蓝双环 + 实心圆点高亮。</summary>
    private void DrawElemFuncPowerSharedPoint(Stroke s, in Matrix3x2 m, float scale)
    {
        var accent = ElemFuncCompare.PowerColors[1];
        float outer = 8.6f * scale;
        foreach (var hit in ElemFuncCompare.Intersections(s))
        {
            if (!hit.InBox) continue;
            var c = Vector2.Transform(hit.Local, m);
            _scratch.Color = new Color4(1f, 1f, 1f, 0.97f);
            _ctx.FillEllipse(new Ellipse(c, outer + 1.6f * scale, outer + 1.6f * scale), _scratch);
            _scratch.Color = accent;
            _ctx.DrawEllipse(new Ellipse(c, outer, outer), _scratch, 2.0f * scale);
            _ctx.DrawEllipse(new Ellipse(c, 5.5f * scale, 5.5f * scale), _scratch, 1.5f * scale);
            _ctx.FillEllipse(new Ellipse(c, 2.7f * scale, 2.7f * scale), _scratch);
        }
    }

    private void DrawElemFuncCompareText(Stroke s, in RectF box,
        System.Collections.Generic.List<System.Collections.Generic.List<Vector2>> curves, Matrix3x2? extra)
    {
        float halfShort = MathF.Min(box.MaxX - box.MinX, box.MaxY - box.MinY) * 0.5f;
        if (!(halfShort > 0.5f)) return;
        float pxF = Math.Clamp(halfShort * 0.20f, 8f, 18f);
        int px = Math.Max(8, (int)MathF.Round(pxF));
        var fmt = FuncFormulaFormat(px);
        float textH = px * 1.45f;
        var center = new Vector2((box.MinX + box.MaxX) * 0.5f, (box.MinY + box.MaxY) * 0.5f);
        int n = curves.Count;
        var texts = new string[n];
        var anchors = new Vector2[n];
        var widths = new float[n];
        var ys = new float[n];
        var ok = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var pts = curves[i];
            if (pts.Count < 2) continue;
            var end = pts[pts.Count - 1];
            var toCenter = center - end;
            float len = toCenter.Length();
            var dir = len > 1e-4f ? toCenter / len : new Vector2(0f, 1f);
            var anchor = end + dir * (halfShort * 0.16f + px * 0.6f);
            texts[i] = ElemFuncCompare.Formula(s.Kind, i);
            widths[i] = MathF.Max(MeasureTextWidth(texts[i], fmt), px * 1.2f);
            float halfW = widths[i] * 0.5f + 4f;
            anchor.X = Math.Clamp(anchor.X, box.MinX + halfW + 2f, box.MaxX - halfW - 2f);
            float minY = box.MinY + textH * 0.5f + 2f;
            float maxY = box.MaxY - textH * 0.5f - 2f;
            anchor.Y = maxY >= minY ? Math.Clamp(anchor.Y, minY, maxY) : center.Y;
            anchors[i] = anchor;
            ys[i] = anchor.Y;
            ok[i] = true;
        }
        ElemFuncCompare.SpaceLabels(ys, textH + 4f);
        float stackLo = float.MaxValue, stackHi = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            if (!ok[i]) continue;
            stackLo = MathF.Min(stackLo, ys[i]);
            stackHi = MathF.Max(stackHi, ys[i]);
        }
        float boxLo = box.MinY + textH * 0.5f + 2f;
        float boxHi = box.MaxY - textH * 0.5f - 2f;
        float shift = 0f;
        if (stackHi > boxHi && stackHi > stackLo) shift = boxHi - stackHi;
        else if (stackLo < boxLo) shift = boxLo - stackLo;
        var saved = _ctx.Transform;
        _ctx.Transform = s.Transform * (extra ?? Matrix3x2.Identity) * saved;
        if (ElemFuncCompare.IsPowerCompare(s.Kind))
            DrawElemFuncPowerSharedText(s, box, fmt, px, textH);
        else
        {
            ElemFuncGeometry.LocalFrame(s, out var o, out float unit, out float maxU, out float maxV);
            string refText = ElemFuncCompare.ReferenceLabel(s.Kind);
            float refW = MathF.Max(MeasureTextWidth(refText, fmt), px * 1.2f);
            Vector2 refCenter = s.Kind == StrokeKind.Exponential
                ? new Vector2(Math.Clamp(o.X + unit, box.MinX + refW * 0.5f + 6f, box.MaxX - refW * 0.5f - 6f),
                              box.MinY + textH * 0.5f + 4f)
                : new Vector2(box.MaxX - refW * 0.5f - 6f, o.Y - unit);
            DrawElemFuncCompareTag(refText, refCenter, new Color4(0.26f, 0.29f, 0.35f, 0.95f), fmt, refW, textH);
        }
        for (int i = 0; i < n; i++)
        {
            if (!ok[i]) continue;
            var at = new Vector2(anchors[i].X, ys[i] + shift);
            DrawElemFuncCompareTag(texts[i], at, ElemFuncCompare.ColorOf(s.Kind, i), fmt, widths[i], textH);
        }
        _ctx.Transform = saved;
    }

    private void DrawElemFuncPowerSharedText(Stroke s, in RectF box,
        IDWriteTextFormat fmt, int px, float textH)
    {
        var hits = ElemFuncCompare.Intersections(s);
        if (hits.Count == 0 || !hits[0].InBox) return;
        const string label = "(1, 1)";
        float w = MathF.Max(MeasureTextWidth(label, fmt), px * 1.4f);
        var local = hits[0].Local;
        float halfW = w * 0.5f + 4f;
        float minX = box.MinX + halfW + 2f, maxX = MathF.Max(minX, box.MaxX - halfW - 2f);
        float minY = box.MinY + textH * 0.5f + 2f, maxY = MathF.Max(minY, box.MaxY - textH * 0.5f - 2f);
        var at = new Vector2(
            Math.Clamp(local.X + px * 1.45f, minX, maxX),
            Math.Clamp(local.Y - px * 1.35f, minY, maxY));
        DrawElemFuncCompareTag(label, at, ElemFuncCompare.PowerColors[1], fmt, w, textH);
    }

    private void DrawElemFuncCompareTag(string text, Vector2 center, Color4 color,
        IDWriteTextFormat fmt, float textW, float textH)
    {
        const float padX = 4f, padY = 2f;
        float left = center.X - textW * 0.5f - padX;
        float top = center.Y - textH * 0.5f - padY;
        var rect = new Vortice.RawRectF(left, top, left + textW + padX * 2f, top + textH + padY * 2f);
        _ctx.FillRoundedRectangle(new RoundedRectangle(rect, 4f, 4f),
            Brush(new Color4(1f, 1f, 1f, 0.82f)));
        _ctx.DrawText(text, fmt, new Rect(left + padX, top + padY, textW + 0.5f, textH), Brush(color));
    }

    private IDWriteTextFormat FuncFormulaFormat(int px)
    {
        if (_funcFormulaFormats.TryGetValue(px, out var f)) return f;
        f = Gfx.WriteFactory.CreateTextFormat(Loc.FontFamily, null,
            FontWeight.SemiBold, FontStyle.Normal, FontStretch.Normal, px, Loc.LocaleName);
        f.WordWrapping = WordWrapping.NoWrap;
        f.TextAlignment = TextAlignment.Trailing;
        f.ParagraphAlignment = ParagraphAlignment.Near;
        _funcFormulaFormats[px] = f;
        return f;
    }

    /// <summary>
    /// **有压感的自由笔迹**走 D2D 的原生墨迹（`ID2D1Ink`：每个点自带半径 → 变宽）。
    ///
    /// 为什么不自己拼变宽轮廓：官方对这套图元写得很直白——"比过去应用自己用一串椭圆和
    /// 四边形去管墨迹**更快也更漂亮**"，而我们 2026-09-14 删掉的那一层正是那种自拼轮廓
    /// （折角被削、自交挖洞、起笔毛边都是它带来的）。用它等于把"变宽"这件事交回给 D2D。
    ///
    /// **四个前提，缺一个就返回 false 走回等宽描边**（老那条路一个字没改）：
    ///   · 这台机器拿得到 `ID2D1DeviceContext2`（见 Gfx.InkAvailable）；
    ///   · 这一笔**真的有压感**（设备报的，不是我们猜的，见 Stroke.HasPressure）；
    ///   · **实线**——光栅化墨迹不吃 dash 图案，虚线/点线笔迹必须走老路；
    ///   · **没被像素橡皮擦断**（擦除区间是"按段不画"，而 ink 是整条一次性铺出来的）。
    ///
    /// 两个实现细节：
    ///   · **段数封顶 120**：压力是慢变量，长笔按步长抽稀即可（位置精度由 D2D 在段内插值补）。
    ///     抽稀也让"每条笔每次重画"的代价封住——我们不缓存 ink 对象（它只能从设备上下文建，
    ///     缓存就得按窗口分开管生命周期，不划算）；
    ///   · **压力先做一次指数平滑**（只在这一层做，存档里留的是原始值）：
    ///     10 bit 的原始压力在轻压段抖动明显，直接喂给宽度会"笔墨发毛"。
    /// </summary>
    private bool DrawPressureInk(Stroke s)
    {
        if (_ctx2 == null || _inkStyle == null) return false;
        if (!InkAvailable) return false;
        // 熔墨产物是**精确折线**：绝不能进压感 / 笔锋通道（那会重新变宽、把直角拉圆）。
        if (s.ExactPolyline) return false;
        // 变宽通道放行 = 「有压感参与（压感开且这笔有压力）」或「笔锋生效」之一。
        // 有压感的笔迹在压感关掉后仍可因笔锋开而走这条路（中段等宽、末端尖尾）。
        bool taperOn = StrokeTaper.Eligible(s);
        bool pressureOn = PressureWidth.Enabled && s.HasPressure;
        if ((!pressureOn && !taperOn) || s.Dash != StrokeDash.Solid) return false;
        if (s.Erased.Count > 0 || s.Kind != StrokeKind.Freehand) return false;

        // 段由两条路生成（旧的"按步长抽稀" / `--smooth` 的"曲线化"），
        // 生成完的 `_inkSegs` ＋ `nSeg` 在这里交给同一条 D2D 墨迹通道画出去。
        if (!BuildPressureSegments(s, out float startRadius, out int nSeg)) return false;

        try
        {
            // **为什么这里每帧整条重建、不做 `ID2D1Ink.AddSegments` 增量追加**（2026-11-25 结论）：
            // 墨迹点半径在书写过程中**不是只追加**——`StrokeTaper.Factors` 的尾长按"当前整条
            // 末段速度/总长"重算，`stroke` 一变长，前面所有点的收尖系数都可能改；默认档的
            // 抽稀步长 `stride` 也随总点数变化，采样点会整体重排。增量追加只能把新段接上去，
            // 改不了已追加段的半径与位置，接出来的笔锋与现在**不是同一条曲线**。
            // 所以这条通道保持"整条重建"，宁可慢一点，也不拿笔锋画质换。
            var ink = _ctx2.CreateInk(new Vortice.Direct2D1.InkPoint
            {
                X = s.Points[0].X, Y = s.Points[0].Y, Radius = startRadius,
            });
            try
            {
                ink.AddSegments(_inkSegs, (uint)nSeg);
                PressureInkDraws++;
                _ctx2.DrawInk(ink, Brush(s.Color), _inkStyle);
            }
            finally { ink.Dispose(); }
            return true;
        }
        catch (Exception ex)
        {
            // **出问题就整体退回等宽描边，绝不静默画成空白**——而且只报一次、
            // 之后不再走这条路（否则每一帧都要抛一次，日志会被刷屏）。
            InkAvailable = false;
            InkNote = "运行中失败（" + ex.Message + "）→ 压感笔迹退回等宽描边";
            Console.WriteLine("墨迹通道（ID2D1Ink）失败：" + ex.Message + " → 压感笔迹退回等宽描边");
            return false;
        }
    }

    /// <summary>
    /// 生成压感墨迹的段（含渲染尾），写进复用的 <c>_inkSegs</c>。两条路：
    ///   · **曲线化开着**（`--smooth`）→ <see cref="StrokeSmoothing"/> 的过点贝塞尔；
    ///     段数按点数走，**不再按 120 抽稀**（抽稀会把刚算出来的弯又拉直）；
    ///   · **关着**（默认）→ 原来的"按步长抽稀到 ≤120 段 ＋ 控制点落在直线上"，行为一字不改。
    ///
    /// <paramref name="maxParam"/> 是**回放前缀**用的点序号上限（可带小数；整笔传 MaxValue）：
    /// 只喂到那一处，必要时在末尾补一个插值点——这样回放里"正在长"的压感笔迹
    /// 仍然走 D2D 原生变宽，而不是先等宽、写完突然变粗。前缀**不接渲染尾**。
    ///
    /// 返回 false = 没有段，调用方直接不画。
    /// </summary>
    private bool BuildPressureSegments(Stroke s, out float startRadius, out int count,
                                       float maxParam = float.MaxValue)
    {
        var pts = s.Points;
        int n = pts.Count;
        count = 0;
        startRadius = 0f;
        if (n < 2) return false;

        bool clipped = maxParam < n - 1 - 1e-4f;
        // 运动模型（实验，`--motion`）：整条用选中的模型输出 + 压力（M2 已按时间加权插值压力）。
        // 只对"整笔、没被橡皮擦过"生效；回放前缀/擦除过的一律照旧走原始点。
        bool useModel = !clipped && s.Erased.Count == 0 && StrokeMotion.Build(s);
        if (useModel) n = StrokeMotion.Count;
        int lastIdx = clipped ? Math.Clamp((int)MathF.Floor(maxParam), 0, n - 1) : n - 1;
        float frac = clipped ? maxParam - lastIdx : 0f;
        bool tailPoint = frac > 1e-4f;
        if (clipped && lastIdx < 1 && !tailPoint) return false;   // 还没长到第二个点

        // 源点访问器：原始采样点 / 建模输出（x, y, 压力）二选一。
        float Px(int i) => useModel ? StrokeMotion.At(i).X : pts[i].X;
        float Py(int i) => useModel ? StrokeMotion.At(i).Y : pts[i].Y;
        float Pp(int i) => useModel ? StrokeMotion.At(i).Z : pts[i].P;

        // 收笔笔锋：**有压感的笔迹也生效**（真笔是主要设备）。逐点系数 k 乘在
        // PressureWidth.HalfWidth **之外**（Factor 有 0.22 地板，压不住尖端）。
        // 无压感笔迹的基准半径取 s.Width*0.5 等宽（P 不可用），有压感用 PressureWidth.HalfWidth。
        // 回放前缀（clipped）按"前缀末端"重算系数，尖端随书写推进平滑移动；
        // 建模输出（mean2 含收笔追赶点）沿实际渲染点列按真实弧长重算系数，避免按原始下标
        // 提前截断/把追赶段整段钳在最尖系数上形成“鼠尾针尖”。
        var taperF = clipped
            ? StrokeTaper.Factors(s, lastIdx, frac)
            : (useModel
                ? StrokeTaper.FactorsForPath(s, n, Px, Py)
                : StrokeTaper.Factors(s));
        float K(int i) => taperF == null ? 1f : taperF[Math.Clamp(i, 0, taperF.Length - 1)];
        bool hasPressure = s.HasPressure && PressureWidth.Enabled;
        float HalfW(float p) => hasPressure
            ? PressureWidth.HalfWidth(s.Width, p)
            : s.Width * 0.5f;   // 压感关 / 无压感：中段等宽，只叠末端尖尾
        // 极细笔的 InkMinRadius=0.4 会把笔锋尖端钳住（看不出变细）；笔锋生效时下限收到
        // 系数下限 × 压感地板对应的半径，让尖端仍能视觉变细。只在 taper 时生效；
        // 不生效时保持 InkMinRadius——有压感的旧下限不动（否则压感轻写段会消失，见 PressureWidth.Min）。
        // 有真实压感时：压感衰减 × 笔锋收尖双重相乘会把末端跌穿成 0.1px 针尖，按基宽抬到
        // 至少 0.8×TipFloor 对应的半径（且 ≥0.45 逻辑像素），保留清晰收锋又不成发丝。
        float minR;
        if (taperF != null)
        {
            minR = hasPressure
                ? MathF.Max(0.45f, s.Width * 0.5f * StrokeTaper.TipFloorFactor(s.Width) * 0.80f)
                : MathF.Max(0.05f, s.Width * 0.5f * PressureWidth.Min * StrokeTaper.MinFactor);
        }
        else
        {
            minR = InkMinRadius;
        }

        startRadius = MathF.Max(minR, HalfW(Pp(0)) * K(0));
        float lastX = Px(0), lastY = Py(0), lastR = startRadius;

        // `--nosmooth`（StrokeSmoothing.Enabled=false）时整体退回折线：
        // 模型量出来的点再密，也不上曲线。这样"开/关"才是一个有效对照。
        bool curveBranch = StrokeSmoothing.Enabled && (useModel || (!useModel && !s.RawWhileLive));
        Stroke.GeomTrace(s, "B", useModel ? "模型" : "原始", curveBranch,
                         $"clipped={clipped} erased={s.Erased.Count} model={useModel} live={s.RawWhileLive} enabled={StrokeSmoothing.Enabled}");
        if (curveBranch)
        {
            // 把源点（原始采样点 / 建模输出）喂进过点曲线：建模输出本来已经去过抖，
            // 再过一次曲线只是为了消掉"输出点之间的折线"（mean2 的快写折线感）。
            StrokeSmoothing.Begin();
            for (int i = 0; i <= lastIdx; i++) StrokeSmoothing.Add(Px(i), Py(i), Pp(i));
            if (tailPoint)
            {
                int j = lastIdx + 1;
                StrokeSmoothing.Add(Px(lastIdx) + (Px(j) - Px(lastIdx)) * frac,
                                    Py(lastIdx) + (Py(j) - Py(lastIdx)) * frac,
                                    Pp(lastIdx) + (Pp(j) - Pp(lastIdx)) * frac);
            }
            int segs = StrokeSmoothing.Finish();
            if (segs <= 0) return false;
            EnsureInkSegs(segs);

            var cs = StrokeSmoothing.Out;
            float ema = StrokeSmoothing.PressureAt(0);
            for (int k = 0; k < segs; k++)
            {
                float pk2 = StrokeSmoothing.PressureAt(k + 1);
                ema += (pk2 - ema) * (pk2 > ema ? InkPressureEma : InkPressureEmaDown);
                float kk = K(StrokeSmoothing.SrcIndexOf(k + 1));
                float r1 = MathF.Max(minR, HalfW(ema) * kk);
                _inkSegs[count++] = new InkBezierSegment
                {
                    Point1 = new Vortice.Direct2D1.InkPoint
                    {
                        X = cs[k].C1.X, Y = cs[k].C1.Y, Radius = lastR + (r1 - lastR) / 3f,
                    },
                    Point2 = new Vortice.Direct2D1.InkPoint
                    {
                        X = cs[k].C2.X, Y = cs[k].C2.Y, Radius = lastR + (r1 - lastR) * 2f / 3f,
                    },
                    Point3 = new Vortice.Direct2D1.InkPoint { X = cs[k].P1.X, Y = cs[k].P1.Y, Radius = r1 },
                };
                lastR = r1;
                lastX = cs[k].P1.X;
                lastY = cs[k].P1.Y;
            }
        }
        else
        {
            // 采样步长：保证段数 ≤ 上限，且**最后一点一定画到**。
            // 建模输出的点已经很密（≥180Hz），上限给大得多——按 120 抽会把刚平滑出来的弯拉直。
            int maxSegs = useModel ? InkMaxSegmentsModeled : InkMaxSegments;
            int stride = Math.Max(1, (int)MathF.Ceiling((n - 1) / (float)maxSegs));
            if (useModel) EnsureInkSegs(Math.Min(n, maxSegs));
            int cap = Math.Min(_inkSegs.Length, maxSegs);
            float sm = Pp(0);
            float sx = Px(0), sy = Py(0), sr = startRadius;
            for (int i = 1; i <= lastIdx && count < cap; i++)
            {
                float pi2 = Pp(i);
                sm += (pi2 - sm) * (pi2 > sm ? InkPressureEma : InkPressureEmaDown);   // 平滑只作用于压力，不动位置
                if (i % stride != 0 && i != lastIdx) continue; // 中间的按步长抽稀（末点必留）

                float ex = Px(i), ey = Py(i);
                float er = MathF.Max(minR, HalfW(sm) * K(i));
                // 直线段写成三次贝塞尔：控制点落在两端之间 → 位置是直线，半径沿途线性插值。
                //
                // 注意**必须全限定** `Vortice.Direct2D1.InkPoint`：我们自己也有一个
                // `InkEngine.InkPoint`（笔迹的采样点 X/Y/P/T），写裸名会被它遮住，
                // 报错是"未包含 Radius 的定义"——一个不容易一眼看懂的编译错误。
                _inkSegs[count++] = new InkBezierSegment
                {
                    Point1 = new Vortice.Direct2D1.InkPoint
                    {
                        X = sx + (ex - sx) / 3f, Y = sy + (ey - sy) / 3f,
                        Radius = sr + (er - sr) / 3f,
                    },
                    Point2 = new Vortice.Direct2D1.InkPoint
                    {
                        X = sx + (ex - sx) * 2f / 3f, Y = sy + (ey - sy) * 2f / 3f,
                        Radius = sr + (er - sr) * 2f / 3f,
                    },
                    Point3 = new Vortice.Direct2D1.InkPoint { X = ex, Y = ey, Radius = er },
                };
                sx = ex; sy = ey; sr = er;
                lastX = sx; lastY = sy; lastR = sr;
            }
            // 前缀落在两个采样点之间：补一个插值终点（位置/压力都线性插），
            // 不然回放的笔尖会"一格一格跳"。
            if (tailPoint && count < cap)
            {
                int j = lastIdx + 1;
                float ex = Px(lastIdx) + (Px(j) - Px(lastIdx)) * frac;
                float ey = Py(lastIdx) + (Py(j) - Py(lastIdx)) * frac;
                float piTail = Pp(lastIdx) + (Pp(j) - Pp(lastIdx)) * frac;
                sm += (piTail - sm) * (piTail > sm ? InkPressureEma : InkPressureEmaDown);
                float er = MathF.Max(minR, HalfW(sm) * K(j));
                _inkSegs[count++] = new InkBezierSegment
                {
                    Point1 = new Vortice.Direct2D1.InkPoint
                    {
                        X = sx + (ex - sx) / 3f, Y = sy + (ey - sy) / 3f,
                        Radius = sr + (er - sr) / 3f,
                    },
                    Point2 = new Vortice.Direct2D1.InkPoint
                    {
                        X = sx + (ex - sx) * 2f / 3f, Y = sy + (ey - sy) * 2f / 3f,
                        Radius = sr + (er - sr) * 2f / 3f,
                    },
                    Point3 = new Vortice.Direct2D1.InkPoint { X = ex, Y = ey, Radius = er },
                };
                lastX = ex; lastY = ey; lastR = er;
            }
        }

        if (count == 0) return false;

        // [删除 2026-10-05] 渲染尾（预测段）拼接：随老预测系统移除。
        return true;
    }

    /// <summary>段缓冲按需增长（曲线化时一条笔的段数可能远超 120）。</summary>
    private void EnsureInkSegs(int need)
    {
        if (_inkSegs.Length >= need) return;
        Array.Resize(ref _inkSegs, Math.Max(need, _inkSegs.Length * 2));
    }

    /// <summary>
    /// 抓屏专用的一帧：整窗清成全透明，不画内容/界面/光标。
    /// 窗口不藏，DWM 仍然合成桌面，所以 BitBlt 能直接看到下层；比 HiddenOverlay 少一次闪屏。
    /// </summary>
    private void RenderTransparentForCapture()
    {
        _frameDirty.Clear();
        _frameDirty.Add(FullWindowRect);

        _ctx.Target = _backBuffer;
        _ctx.BeginDraw();
        _ctx.Transform = Matrix3x2.Identity;
        _ctx.PrimitiveBlend = PrimitiveBlend.Copy;
        _ctx.FillRectangle(new Vortice.RawRectF(0f, 0f, Width, Height),
                           Brush(new Color4(0f, 0f, 0f, 0f)));
        _ctx.PrimitiveBlend = PrimitiveBlend.SourceOver;
        var hr = _ctx.EndDraw();
        _ctx.Target = null;
        if (hr.Failure) LastError = "transparent capture EndDraw: " + hr.Description;

        _uiBoundsHistory[0] = RectF.Empty;
        _uiBoundsHistory[1] = RectF.Empty;
        _libraryRectPrev = RectF.Empty;
    }


    /// <summary>
    /// 聚焦放大的"冻结整屏图"：按它的画布矩形、1× 原样画进内容层（笔迹之下）。
    /// 相机缩放/平移由外层的 `CompositeTiles` 统一处理——图和笔迹永远同源。
    /// （放在这个文件是因为 `Overlay.Content.cs` 已经贴着 800 行上限。）
    /// </summary>
    private void DrawFocusImage(InkEngine app)
    {
        var img = app.FocusImageData;
        var r = app.FocusImageCanvasRect;
        if (img == null || r.IsEmpty) return;
        var bmp = img.GetBitmap(_ctx);
        if (bmp == null) return;
        _ctx.DrawBitmap(bmp, new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY),
                        1f, Vortice.Direct2D1.InterpolationMode.Linear, null, null);
        // ⚠ 不能 DropCpuBytes：换倍率时这块要重烘，CPU 像素得留到退出聚焦。
    }

    /// <summary>
    /// PPT 翻页条上的聚焦放大镜：圆环 + 手柄 + 镜片里的加号（比例照 UI 的 Focus 图标）。
    /// （和 `DrawFocusImage` 都归"聚焦"这一块；放这里是为了让 `Overlay.PptBar.cs`
    ///   留在 800 行上限以内。）
    /// </summary>
    private void DrawPptFocusButton(InkEngine app, in RectF box, bool hot, bool active)
    {
        float dpi = app.UiUnit;
        var theme = app.FloatingTheme;
        if (active || hot)
        {
            float inset = 4f * dpi;
            var bg = new Vortice.RawRectF(box.MinX + inset, box.MinY + inset,
                                          box.MaxX - inset, box.MaxY - inset);
            float br = MathF.Min(bg.Right - bg.Left, bg.Bottom - bg.Top) * 0.3f;
            _scratch.Color = active ? theme.ActiveBg : theme.Hover;
            _ctx.FillRoundedRectangle(new RoundedRectangle(bg, br, br), _scratch);
        }

        _scratch.Color = active ? theme.ActiveText : hot ? theme.Text : theme.TextMuted;
        float cx = (box.MinX + box.MaxX) * 0.5f, cy = (box.MinY + box.MaxY) * 0.5f;
        float k = 22f * dpi / 24f;                 // 图标 22 逻辑像素，坐标按 24 网格缩放
        float x0 = cx - 12f * k, y0 = cy - 12f * k;
        float lw = 1.6f * dpi;
        var c = new Vector2(x0 + 10.2f * k, y0 + 10.2f * k);
        _ctx.DrawEllipse(new Ellipse(c, 6.4f * k, 6.4f * k), _scratch, lw);
        _ctx.DrawLine(new Vector2(x0 + 15.1f * k, y0 + 15.1f * k),
                      new Vector2(x0 + 20.4f * k, y0 + 20.4f * k), _scratch, 1.8f * dpi);
        _ctx.DrawLine(new Vector2(x0 + 7.6f * k, y0 + 10.2f * k),
                      new Vector2(x0 + 12.8f * k, y0 + 10.2f * k), _scratch, 1.5f * dpi);
        _ctx.DrawLine(new Vector2(x0 + 10.2f * k, y0 + 7.6f * k),
                      new Vector2(x0 + 10.2f * k, y0 + 12.8f * k), _scratch, 1.5f * dpi);
    }
}
