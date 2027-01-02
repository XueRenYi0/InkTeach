// [职责] 内容层合成：分块光栅、相机变换、缩放合成、滚动条。
// [测试] --zoomtest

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
    //  Content layer
    // ------------------------------------------------------------------

    /// <summary>
    /// 文档页层：与这块画布相交的那些页。
    ///   · 已生成 → 画位图（顺带把 CPU 那半份放掉：页图不存档、不导出，重生成就是了）；
    ///   · 没生成 → 浅灰占位；失败 → 浅红占位；
    ///   · 一律描一条很淡的边（页缝的语言，和白板页界线同一族）。
    /// 页图**不参与笔迹的任何东西**（选中 / 橡皮 / 存档 / 导出 / 回放），这里只是"画出来"；
    /// 笔迹画在它上面（<see cref="RasterizeTile"/> 里这一句排在 QueryGrid 之前）。
    /// </summary>
    private void DrawDocPages(InkEngine app, in RectF canvas)
    {
        var pages = app.DocView;
        if (!pages.IsOpen) return;
        if (app.PassThrough) return;      // 穿透 = 全让开（S2）：页不画（位图也在 SyncDocPages 里放了）
        // 白板"不透明"盖上来（"另一张纸"）：页让位、板色盖满。
        // ⚠ 板**半透明**时不藏页——要"透过上面那张纸看到 PDF"（2026-10-09 用户问；见 RasterizeTile）。
        if (app.BoardOn && app.BoardOpacity >= 0.999f) return;

        // 白板半透明时，文档页只画**打开白板那一刻**冻结的那一页；页矩形按
        // (冻结时的文档相机 − 当前白板相机) 平移，所以在屏幕上位置不动。
        bool frozen = app.BoardFrozenDocActive;
        float shiftY = frozen ? app.BoardFrozenDocViewOffsetY - ViewOffsetY : 0f;
        int start = frozen ? app.BoardFrozenDocPage : pages.FirstAtOrAfter(canvas.MinY);
        int end = frozen ? start + 1 : pages.Count;
        if (start < 0 || start >= pages.Count) return;

        ID2D1SolidColorBrush placeholder = null, failed = null, border = null;
        // 深色护眼：占位块用比深色纸略亮一档的灰（浅灰在深底上是一块刺眼的白斑），
        // 页边框改白线（黑线在 `#1A1C20` 上看不见）。
        var placeholderColor = app.DocDarkEye
            ? InkEngine.DarkEyePlaceholderColor
            : new Color4(0.94f, 0.94f, 0.94f, 1f);
        var borderColor = app.DocDarkEye
            ? new Color4(1f, 1f, 1f, 0.14f)
            : new Color4(0f, 0f, 0f, 0.22f);
        for (int i = start; i < end; i++)
        {
            var p = pages.At(i);
            if (!frozen && p.Rect.MinY > canvas.MaxY) break;
            var r = frozen
                ? new RectF
                {
                    MinX = p.Rect.MinX, MaxX = p.Rect.MaxX,
                    MinY = p.Rect.MinY + shiftY, MaxY = p.Rect.MaxY + shiftY,
                }
                : p.Rect;
            if (!r.Intersects(canvas)) continue;

            if (p.Image != null)
            {
                var bmp = p.Image.GetBitmap(_ctx);
                if (bmp != null)
                {
                    _ctx.DrawBitmap(bmp,
                        new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY),
                        1f, Vortice.Direct2D1.InterpolationMode.Linear, null, null);
                    p.Image.DropCpuBytes();
                }
                else
                {
                    placeholder ??= Brush(placeholderColor);
                    _ctx.FillRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY),
                                       placeholder);
                }
            }
            else if (p.Failed)
            {
                failed ??= Brush(new Color4(0.99f, 0.90f, 0.90f, 1f));
                _ctx.FillRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), failed);
            }
            else
            {
                placeholder ??= Brush(placeholderColor);
                _ctx.FillRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY),
                                   placeholder);
            }

            // 高清补丁（PDF / >100%）：**底图之后**盖上去，位置 = 它自己那块画布矩形。
            // 补丁矩形来自"取整后的设备矩形 → 画布"，所以和底图、墨迹严格对齐；
            // 尺寸按设备分辨率，缩放到 200% 时这里才是清楚的（底图只是 1× 拉伸兜底）。
            // ⚠ 白板冻结页不画补丁：它按"冻结相机 − 当前相机"平移过，补丁是按当前视口算的，
            //    硬贴会在页中间留一条"清楚/糊"的接缝；那一页用 1× 底图（和以前一致）。
            if (!frozen && app.DocPatch != null
                && app.DocPatch.TryGetPatch(i, out var patchImg, out var patchRect))
            {
                if (patchRect.Intersects(canvas))
                {
                    var pbmp = patchImg.GetBitmap(_ctx);
                    if (pbmp != null)
                    {
                        _ctx.DrawBitmap(pbmp,
                            new Vortice.RawRectF(patchRect.MinX, patchRect.MinY,
                                                 patchRect.MaxX, patchRect.MaxY),
                            1f, Vortice.Direct2D1.InterpolationMode.Linear, null, null);
                        patchImg.DropCpuBytes();
                    }
                }
            }

            border ??= Brush(borderColor);
            _ctx.DrawRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY),
                               border, 1f);
        }
    }

    /// <summary>
    /// 文档页层同步（每帧渲染前调一次）：
    ///   ① 按视口窗口生成/回收页位图（生成预算 = **一帧一页**——笔优先，10-03 文档 7.5）；
    ///   ② 页层报的脏区 → 分块脏（下次光栅）+ 上屏脏（Present1 的矩形）。
    /// "整层变了"（打开/关闭文档）走 MarkAllDirty + 两帧整屏——和换底色同一套。
    ///
    /// **这一步与笔迹完全无关**：页位图生成不碰 `Doc`，`Doc` 的变化也不碰这里；
    /// 两边各走各的版本号，靠"脏区"在分块缓存里会合。
    /// </summary>
    private void SyncDocPages(InkEngine app)
    {
        _pageDirtyNow.Clear();

        var pages = app.DocView;

        // 穿透 = **全让开**（S2，用户 2026-10-07 定）：页不画、不生成、位图全放（省内存）。
        // **白板且不透明**也走同一条链（"两张纸"上面那张盖住：页让位、位图全放）。
        // ⚠ 板**半透明**时不藏：要透过它看 PDF——这时页位图保持驻留
        //    （内存只在"文档开着＋板半透明"的组合下多花；不透明/无板时照旧省）。
        // 状态翻转那一帧要"整层作废"——分块里烘着页像素，不重铺的话穿透了屏幕还留着卷子。
        bool hidden = app.PassThrough || (app.BoardOn && app.BoardOpacity >= 0.999f);
        if (hidden != _docHidden)
        {
            _docHidden = hidden;
            _tiles.MarkAllDirty();
            _fullFramesLeft = 2;
        }

        // 窗口级只做一次 DocView 窗口同步；仅直接单测 RenderFrame 时兜底调一次。
        if (app.DocViewSyncedFrame != app.FrameCounter)
            app.SyncDocViewWindow(VisibleCanvasRect.MinY, VisibleCanvasRect.MaxY);

        // ⚠ 多屏下只标记、不清单：由引擎在所有窗口都处理完之后统一清除（见 `InkEngine.RenderAll`）。
        if (pages.FullDirty)
        {
            _tiles.MarkAllDirty();
            _fullFramesLeft = 2;
        }
        if (pages.DirtyRects.Count > 0)
        {
            foreach (var r in pages.DirtyRects)
            {
                _tiles.MarkDirty(r);
                _pageDirtyNow.Add(CanvasRectToWindow(r));
            }
        }

        // 补丁的脏区并进同一条路（装上新补丁 / 放掉旧补丁 / 换倍率都走这里）：
        // 分块里烘着补丁像素，不重铺的话 100% 会留着上一张高清图、200% 会缺边。
        //
        // ⚠ **只标记、不清单**：多显示器下每个窗口都要把这块分块重铺一遍，
        // 哪个窗口先清，后面的窗口就漏铺（副屏留着上一张高清图）。
        // 清单一律由引擎在**所有**窗口都渲染完之后清（见 `InkEngine.RenderAll`）。
        if (app.DocPatch is { } patch)
        {
            foreach (var r in patch.DirtyRects)
            {
                _tiles.MarkDirty(r);
                _pageDirtyNow.Add(CanvasRectToWindow(r));
            }
        }
    }

    /// <summary>穿透是否正在把文档页层藏着（上一帧的值；状态翻转要整层重铺）。</summary>
    private bool _docHidden;

    /// <summary>
    /// 把文档的最新状态同步进分块缓存，并把"这一帧要看的新块"光栅化出来。
    ///
    /// 三步，顺序固定：
    ///   ① 文档变了 → 把脏区碰到的块标脏（全是**画布坐标**，与相机无关）
    ///   ② 相机/底色变了 → 块内容一个像素都不用重画，只是合成位置或底变了
    ///   ③ 同步可见块：新露出来的（或脏的）就地光栅化，然后按预算淘汰旧块
    ///
    /// **滚动只走第 ② 步和第 ③ 步里的"没有新块"分支**，所以滚一格的代价
    /// 与文档总量无关——这是分块相对老做法的根本差别。
    /// </summary>
    private void SyncTiles(InkEngine app)
    {
        // 回放期间内容层渲染的是**影子文档**（已出完的笔画；见 InkEngine.RenderDoc）——
        // 这样分块缓存、多窗口、DPI、板色全部白拿，只有"正在长的那一条"走浮动层。
        var doc = app.RenderDoc;

        // 文档页层（图片 / PDF）先同步：按视口窗口生成/回收页位图，
        // 并把它报的脏区转成"分块脏 + 上屏脏"。页位图先就位，这一帧的光栅化才画得出来。
        SyncDocPages(app);

        if (_tilesVersion != doc.Version)
        {
            if (doc.Dirty.Full)
            {
                _tiles.MarkAllDirty();
                _fullFramesLeft = 2;
            }
            else if (doc.StructureChangedSinceRender)
            {
                // 结构变了（删 / 移 / 撤销 / 清空）：块里"只差几条新笔画"的前提没了，
                // 挂着的补画清单一律作废，改成整块重画。
                _tiles.FlushAppendsAsDirty();
                foreach (var r in doc.Dirty.Rects) _tiles.MarkDirty(r);
            }
            else
            {
                // 只增不减：交给"补画"路径——把新笔画记到它覆盖的块上，
                // 不清空整块。这是"同一页墨迹很多还在写"不卡的关键。
                // 注意：这时的脏区全部来自新笔画本身，所以不必再 MarkDirty。
                int missed = 0;
                foreach (var s in doc.AppendedSinceRender)
                    if (!_tiles.MarkAppend(s)) missed++;
                LastAppendMissed = missed;
            }
            _tilesVersion = doc.Version;
        }

        // 相机变了：**分块一律不动**，只是贴的位置变了。后缓冲里躺着的是
        // 滚动前的画面，整块都不可信，所以这一帧整屏重合成。
        if (ViewOffsetY != _lastCamY || ViewOffsetX != _lastCamX)
        {
            // 普通内容只换贴合位置；但白板冻结的 PDF 页是按"冻结相机 − 当前相机"
            // 补偿画进分块的，相机一动就必须重烘，否则页图会跟着白板一起滚走。
            if (app.BoardFrozenDocActive)
                _tiles.MarkAllDirty();
            _lastCamY = ViewOffsetY;
            _lastCamX = ViewOffsetX;
            _fullFramesLeft = 2;      // 相机变了：两个缓冲都要重画到新位置（见字段说明）
        }

        // 缩放变了：分块纹理的倍率跟着换，但**不是每一格滚轮都换**——
        // Ctrl+滚轮一次手势会连过 6 档（75→100→125→150→200），每档都 SetRenderScale
        // 就是把整层分块 Reset + 重烘 6 次，等于手势期间一直卡。
        //
        // 做法（和 Rnote / Xournal++ 的"停手再重排"同一套思路）：先把目标倍率记下来，
        // 相机缩放**稳定 <see cref="TileScaleSettleMs"/> 之后**才真正换一次；手势期间
        // 继续贴旧块（拉伸显示，糊一点但跟手），停手后一次换到目标倍率再整层重烘。
        //
        // ⚠ 这里必须是 NaN 安全的比较：`_lastViewScale` 初值是 NaN（"一次都没应用过"），
        // 而 `MathF.Abs(x - NaN) > eps` 恒为 false——老写法因此永远不进这个分支，
        // 200% 一直是 1× 位图拉伸（--docmem 里 LastTileRenderScale 恒为 1 就是它）。
        float scaleNow = ViewScaleSafe;
        if (!(MathF.Abs(scaleNow - _lastViewScale) <= 0.0005f))
        {
            _lastViewScale = scaleNow;
            _pendingTileScale = scaleNow;
            _scaleSettleAtMs = app.NowMs + TileScaleSettleMs;
        }

        if (float.IsFinite(_pendingTileScale)
            && !(MathF.Abs(_pendingTileScale - _tiles.RenderScale) <= 0.0005f)
            && app.NowMs >= _scaleSettleAtMs)
        {
            _tiles.SetRenderScale(_pendingTileScale);
            TileScaleApplyCount++;         // 自检口径：一次手势只该 +1（见 --zoomtest）
            _tiles.MarkAllDirty();         // 新纹理是空的，全都欠一帧
            _fullFramesLeft = 2;
        }

        // 底色是**画进分块里**的（透明批注 = 擦成全透明；白板 = 板色；文档开着 = 文档垫白），
        // 所以换底色（含"文档开/关""穿透"导致的垫白进出）等于所有块都过期。
        bool paperNow = !app.BoardOn && app.DocView.IsOpen && !app.PassThrough
                        && !DocSecondaryPaperHidden(app);   // 双屏文档模式：副屏不铺纸
        if (app.BoardOn != _lastBoardOn || !app.BoardColor.Equals(_lastBoardColor)
            || paperNow != _lastPaper)
        {
            _lastBoardOn = app.BoardOn;
            _lastBoardColor = app.BoardColor;
            _lastPaper = paperNow;
            _tiles.MarkAllDirty();
            _fullFramesLeft = 2;
        }

        // 空透明桌面快速路径：没有白板/文档/展台/冻结/回放且一笔都没有、分块也是 0 时，
        // 不再分配 60+ 块全透明 256×256 分块纹理（省 15~25MB，--memreclaimtest 分块=0）。
        if (IsEmptyTransparentCanvas(app, doc) && _tiles.Count == 0) { LastTileCount = 0; return; }

        // 分帧时间预算与焦点排序：见 SyncTilesWithBudget（自检走同步光栅，不动）。
        SyncTilesWithBudget(app);

        if (Trace && (_tiles.RasterizedLastFrame > 0 || _tiles.AppendedLastFrame > 0))
            Console.WriteLine($"    [tiles] raster={_tiles.RasterizedLastFrame} append={_tiles.AppendedLastFrame} "
                              + $"camY={ViewOffsetY:F0}");

        RebuildCount += _tiles.RasterizedLastFrame;
        LastRebuildMs = _tiles.RasterMsLastFrame;
        LastAppendedTiles = _tiles.AppendedLastFrame;
        TotalAppendedTiles += _tiles.AppendedLastFrame;
        LastAppendMs = _tiles.AppendedMsLastFrame;
        LastPatchMs = _tiles.RasterMsLastFrame;
        LastPatchCount = _tiles.RasterizedLastFrame;
        LastDrawnStrokes = _tiles.StrokesLastFrame;
        LastTileCount = _tiles.Count;
        LastTileVisible = _tiles.VisibleCount;
        LastTileBudget = _tiles.BudgetNow;      // 可见 + 回滚余量 + 预取环（见 CanvasTileCache.BudgetNow）
        LastTileBytes = _tiles.TileBytes;       // 每块纹理字节（随倍率变；诊断用，不影响分块行为）
        LastTileTextureSize = _tiles.TextureSize;
        LastTileRenderScale = _tiles.RenderScale;
        LastTileRing = _tiles.RingTiles;
        LastTileRingBytes = _tiles.RingBytesNow;
    }

    private static bool IsEmptyTransparentCanvas(InkEngine app, InkDocument doc) =>
        !app.BoardOn && !app.DocView.IsOpen && !app.DocCam.Active
        && !app.BoardFrozenDocActive
        && doc.Strokes.Count == 0 && !app.Replay.Playing;

    /// <summary>视口外一圈还有没有欠着的块（引擎据此排空闲预取拍）。</summary>
    public bool PrefetchNeeded() => _tiles.PrefetchNeeded(VisibleCanvasRect);

    /// <summary>本帧时间预算用完、还有可见脏块没烘完（引擎据此在下一个 VBlank 续烘）。</summary>
    internal bool HasPendingDirtyTiles => _tiles.HasPendingDirtyTiles;

    /// <summary>分帧烘焙刚收尾后的追帧（需要把双缓冲另一帧也补齐）。</summary>
    internal bool HasTileCatchUp => _tiles.CatchUpFramesLeft > 1;

    /// <summary>
    /// 空闲瘦身转发：放掉视口外的分块（见 <see cref="CanvasTileCache.TrimOffscreen"/>）。
    /// 返回释放的块数；<paramref name="dropVisible"/> 只给空桌面穿透用。
    /// </summary>
    internal int TrimIdleTiles(bool dropVisible) => _tiles.TrimOffscreen(dropVisible);

    /// <summary>
    /// 空闲预取一拍：只烘"视口外一圈"里欠着的块，**不合成、不上屏**（上游 Xournal++/Rnote 的
    /// 预渲染思路）。返回 true = 环里还有活，引擎再排下一拍。
    /// </summary>
    public bool PrefetchStep(InkEngine app)
    {
        _app = app;
        bool more = _tiles.Prefetch(VisibleCanvasRect, RasterizeTile);
        LastPrefetch = _tiles.LastPrefetch;
        LastPrefetchMs = _tiles.PrefetchMsLastFrame;
        LastPrefetchPending = more;
        if (Trace && _tiles.LastPrefetch > 0)
            Console.WriteLine($"    [prefetch] {_tiles.LastPrefetch} 块 {_tiles.PrefetchMsLastFrame:F2}ms "
                              + $"pending={more} camY={ViewOffsetY:F0}");
        return more;
    }

    /// <summary>
    /// 光栅化一块：把与这块画布矩形相交的笔画画进它的纹理。
    ///
    /// **这一层唯一的坐标换算就是"减块原点"**，相机不参与——相机只出现在
    /// <see cref="CompositeTiles"/> 那一步。老做法里"脏区、裁剪、快路径"
    /// 各要记得换算一次，漏一处就出残影；现在想漏也没地方漏。
    ///
    /// 块纹理正好是"块 + 一圈 gutter"的大小（<paramref name="canvas"/> 已经外扩过，见
    /// CanvasTileCache.PaintRectOf），所以画出界的部分会被渲染目标自己裁掉，
    /// 不需要额外的裁剪矩形（这也顺带避免了抗锯齿接缝）。
    /// </summary>
    private int RasterizeTile(ID2D1Bitmap1 target, RectF canvas, List<Stroke> onlyThese)
    {
        var app = _app;
        var doc = app.RenderDoc;      // 回放期间是影子文档（见 SyncTiles 的说明）

        _ctx.Target = target;
        _ctx.BeginDraw();
        // **先减块原点、再缩放**：块纹理是 (TileSize × RenderScale) 像素，
        // 合成时 `src = (画布 − 块原点) × RenderScale`（见 CompositeTiles），
        // 所以这里必须是同一个方向：Texture = (Canvas − Origin) × Scale。
        // System.Numerics 是行向量约定（`A * B` = 先 A 后 B），写反成
        // `CreateScale * CreateTranslation` 就成了 `Canvas × Scale − Origin`，
        // 整块内容平移 (Scale−1)×Origin 个纹理像素——**100% 时两条式子恰好相等**
        // （Scale=1），所以这个错只在缩放时才露出来：200% 下墨迹被推到块外，
        // 屏幕上只剩纯色页（用户看到的"200% 只有页、没有墨"）。
        //
        // gutter：块原点在纹理里是 (G, G)。原点**按块网格取回整数倍**再平移，不直接用外扩后的
        // canvas.MinX——那是"原点 − G/倍率"，非整数倍率下带浮点误差，会让相邻块的抗锯齿
        // 覆盖差出零点几个像素（接缝防线：块内变换必须是整数平移，见 CanvasTileCache 文件头）。
        float ts = CanvasTileCache.TileSize;
        float ox = MathF.Round((canvas.MinX + _tiles.GutterCanvas) / ts) * ts;
        float oy = MathF.Round((canvas.MinY + _tiles.GutterCanvas) / ts) * ts;
        const float gt = CanvasTileCache.GutterTexels;
        _ctx.Transform = Matrix3x2.CreateTranslation(-ox, -oy)
                       * Matrix3x2.CreateScale(_tiles.RenderScale)
                       * Matrix3x2.CreateTranslation(gt, gt);

        // 只补画新增的笔画：不清空、不遍历块内原有的笔画。
        // 内容层"只增不减"（正在写字）时才走这条路，见 SyncTiles 里的判断。
        if (onlyThese != null)
        {
            foreach (var s in onlyThese)
            {
                // 被摘出去的那一批（拖动预览）不画进内容层：它们此刻由浮动层画，
                // 位置是每帧都在变的实时变换。见 InkEngine.DetachForDrag。
                if (app.IsContentDetached(s)) continue;
                DrawStroke(s);
            }
            _ctx.Transform = Matrix3x2.Identity;
            var hrAppend = _ctx.EndDraw();
            _ctx.Target = null;
            if (hrAppend.Failure) LastError = "tile append EndDraw: " + hrAppend.Description;
            return onlyThese.Count;
        }

        // Clear() 无视裁剪，用 Copy 混合的填充来"擦"这一块（老规矩）。
        //
        // **矩形要写画布坐标，不能写 (0,0,TileSize,TileSize)**：当前的变换是
        // "画布 → 块内"，直接给块内坐标会被再减一次块原点，整块擦到画面外去，
        // 结果就是"内容确实重画了，但旧墨没被擦掉"——擦除后屏幕上留着鬼影。
        // （实测踩过：橡皮擦掉了数据，屏幕上三条线还在。）
        //
        // "两张纸"的底（2026-10-09）：**半透明白板盖文档**时，底要先铺"文档的纸"、
        // 页图再画、最后才把板色（带透明度）盖上去——透出来的是 **PDF**，不是桌面。
        bool boardOverDocTranslucent =
            app.BoardOn && app.DocView.IsOpen && app.BoardOpacity < 0.999f;

        // 多擦 1 画布像素：gutter 边缘那一列不能因为浮点差一点点就只擦到 99%（出界部分被目标裁掉）
        var clearRect = new Vortice.RawRectF(
            canvas.MinX - 1f, canvas.MinY - 1f, canvas.MaxX + 1f, canvas.MaxY + 1f);
        _ctx.PrimitiveBlend = PrimitiveBlend.Copy;
        _ctx.FillRectangle(clearRect,
            boardOverDocTranslucent ? Brush(app.ActiveDocPaperColor) : BoardBrush(app));
        _ctx.PrimitiveBlend = PrimitiveBlend.SourceOver;

        // 白板模式：画**底纹**（方格/横线）。页界线的一屏一页逻辑仍保留在
        // PageHeightCanvas / 翻页 / 页码里，但**视觉上不再绘制**——它和底纹
        // 混在一起会让老师写字时分心；这里只去掉“看得见的那条线”。
        if (app.BoardOn && !boardOverDocTranslucent)
        {
            DrawBoardPattern(app, canvas);
        }

        // 文档页层：**在底纹之上、笔迹之下**。页图是内容层的一部分，
        // 所以它跟着分块缓存走——滚动、写字都不重画它。
        DrawDocPages(app, canvas);

        // 聚焦放大：冻结的整屏图也当"纸"（同样在笔迹下面、跟着分块缓存走）。
        // 相机缩放/平移由 CompositeTiles 统一带上，所以图和笔迹一起缩放。
        if (app.FocusActive) DrawFocusImage(app);

        // 半透明盖文档：**板色（带透明度）盖在页图上**——"透过上面那张纸看到下面那张"。
        if (boardOverDocTranslucent)
        {
            _ctx.FillRectangle(clearRect, BoardBrush(app));
            DrawBoardPattern(app, canvas);
        }

        // 空间索引按**带笔宽外扩**的框返回候选，所以跨在块边界上的粗笔画
        // 两边都会被画到，不会出现"贴边被削掉一半"的缺口。
        //
        // **穿透 = 让开（2026-10-17 用户定）：默认连墨迹也不画**——屏幕只剩下层程序
        // 和我们的面板，不再"各槽的墨一起浮着、分不清在哪一层"。
        // **例外**：
        //   · PPT 放映（2026-12-13 用户定）——穿透只是把鼠标临时还给 PPT，
        //     批注是老师的参照，必须留着；
        //   · 桌面批注「保留墨迹（穿透）」（2026-12-27 三选一升级）——老师要边看墨迹边点下层应用。
        // 白板 / 文档仍然全让开。
        int drawn = 0;
        if (!app.PassThrough || app.PptMode || app.KeepInkInPassThroughNow)
        {
            doc.QueryGrid(canvas, _strokeScratch);

            // **按文档列表的 z 序画**（2026-10-17 修"置顶/置底没用"）：网格查询返回的是
            // **格子顺序**，不是层级；而置顶/置底只改 `Doc.Strokes` 列表——不按列表重排的话，
            // 画面顺序根本不变（用户真机抓到：图片置底后仍压着墨迹）。
            // 缓存：列表一变（Version++）重建一次 下标表；之后每次查询只做 O(k log k) 排序。
            if (_zCacheVersion != doc.Version)
            {
                _zCache.Clear();
                var all = doc.Strokes;
                for (int i = 0; i < all.Count; i++) _zCache[all[i]] = i;
                _zCacheVersion = doc.Version;
            }
            _strokeScratch.Sort((a, b) =>
            {
                int ia = _zCache.TryGetValue(a, out int va) ? va : 0;
                int ib = _zCache.TryGetValue(b, out int vb) ? vb : 0;
                return ia.CompareTo(ib);
            });

            foreach (var s in _strokeScratch)
            {
                if (!s.PaddedBounds.Intersects(canvas)) continue;
                if (app.IsContentDetached(s)) continue;      // 同上：拖动预览那一批不进内容层
                DrawStroke(s);
                drawn++;
            }
        }

        _ctx.Transform = Matrix3x2.Identity;
        var hr = _ctx.EndDraw();
        _ctx.Target = null;

        if (hr.Failure) LastError = "tile EndDraw: " + hr.Description;
        return drawn;
    }

    /// <summary>
    /// 把可见分块贴到后缓冲上这一块区域里。
    ///
    /// **相机在整个内容层里只出现在这里**：窗口矩形 → 画布矩形，取每块相交的
    /// 子矩形，贴回窗口上对应的位置。块在画布空间里待着不动，所以"滚动"在
    /// 这里是一堆**子矩形拷贝**——和 Win32 的 ScrollWindowEx、浏览器合成器
    /// 滚动图层是同一个手法：搬的是已经画好的像素，不是重新画。
    ///
    /// 必须是子矩形而不是整块：写字时脏区只有一小块，整块贴就等于每帧多搬
    /// 几十万像素。
    /// </summary>
    private void CompositeTiles(in RectF windowRect)
    {
        // 窗口 → 画布（CanvasToWindow 的逆）：c = (w + Origin − ViewOffset) / ViewScale
        var canvasRect = new RectF
        {
            MinX = WindowToCanvasX(windowRect.MinX),
            MinY = WindowToCanvasY(windowRect.MinY),
            MaxX = WindowToCanvasX(windowRect.MaxX),
            MaxY = WindowToCanvasY(windowRect.MaxY),
        };

        // 块纹理 = 画布 × RenderScale；src 必须写在**纹理像素**里。
        float tex = _tiles.RenderScale;
        bool oneToOne = MathF.Abs(tex - ViewScaleSafe) < 0.0005f;
        // 纹理像素 = 屏幕像素时用 NearestNeighbor：线性过滤会在块边界上把邻居的
        // 像素混进来（半透明笔迹会糊出淡边）。只有页位图被内存档位压低、和相机
        // 倍率不一致时，才交给 Linear 做那一次放大。
        var interp = oneToOne
            ? Vortice.Direct2D1.InterpolationMode.NearestNeighbor
            : Vortice.Direct2D1.InterpolationMode.Linear;

        foreach (var tile in _tiles.Visible)
        {
            var tr = CanvasTileCache.RectOf(tile.Tx, tile.Ty);

            float l = MathF.Max(tr.MinX, canvasRect.MinX);
            float t = MathF.Max(tr.MinY, canvasRect.MinY);
            float r = MathF.Min(tr.MaxX, canvasRect.MaxX);
            float b = MathF.Min(tr.MaxY, canvasRect.MaxY);
            if (r <= l || b <= t) continue;

            // src = (画布子矩形 − 块原点) × RenderScale + gutter（纹理像素）：块原点在纹理里是 (G, G)，
            // 外面那一圈只给 Linear 采样当邻居读（见 CanvasTileCache.GutterTexels），src 本身不碰它。
            // dst 由 CanvasToWindow 换算：缩放时同一块在窗口上更大，由 DrawBitmap 拉伸。
            const float g = CanvasTileCache.GutterTexels;
            var src = new Vortice.RawRectF((l - tr.MinX) * tex + g, (t - tr.MinY) * tex + g,
                                           (r - tr.MinX) * tex + g, (b - tr.MinY) * tex + g);
            var dst = new Vortice.RawRectF(
                CanvasToWindowX(l), CanvasToWindowY(t),
                CanvasToWindowX(r), CanvasToWindowY(b));

            _ctx.DrawBitmap(tile.Source, dst, 1f, interp, src, null);
        }
    }

    /// <summary>
    /// 画布矩形 → 窗口矩形。
    ///
    /// **凡是来自文档的矩形（脏区、笔画包围盒）在送进 ClipToWindow /
    /// PushAxisAlignedClip 之前都必须过这一步**——那些函数吃的是窗口坐标。
    /// 相机为 0 时两者恰好相等，一滚动就全错，症状是"滚完写不了字"
    /// 或者"写了看不见"。
    ///
    /// 这个坑踩过两次：第一次修的是"整层重建"那条路（RebuildAll），
    /// 但真正写字走的是"追加一笔"的快路径（DrawOnlyPatch）——没修到。
    /// </summary>
    internal RectF CanvasRectToWindow(in RectF r) => new()
    {
        MinX = CanvasToWindowX(r.MinX), MinY = CanvasToWindowY(r.MinY),
        MaxX = CanvasToWindowX(r.MaxX), MaxY = CanvasToWindowY(r.MaxY),
    };
    /// <summary>
    /// 窗口矩形夹进 [0,Width]×[0,Height]。**吃窗口坐标**（2026-11-16 起；以前夹的是屏幕范围
    /// [OriginX, OriginX+Width]，和画的时候"当窗口坐标用"对不上，副屏上全错）。
    /// </summary>
    private RectF ClipToWindow(RectF r) => OverlayCoords.ClipToWindow(r, Width, Height);

    /// <summary>
    /// 旋转度数标签的矩形（**画布坐标**）。抽成独立函数，是因为有两处必须
    /// 用**同一套几何**：画它，以及把它算进每帧脏区。少算一处，屏幕上就会
    /// 留一块擦不掉的残影（选中框那一套 UI 已经踩过这个坑）。
    ///
    /// 位置贴在旋转手柄外侧（跟着手柄转，和 Figma 一样），并且夹在当前可见
    /// 画布范围内——选区贴到屏幕边上的时候，标签不会跑到屏幕外面去。
    /// </summary>
    /// <summary>
    /// 度数标签的盒子**宽度跟着文案走**：角度不设上限之后会出现 "-1234°" 这种长数字，
    /// 写死 64 逻辑像素会把字裁掉（D2D 画在固定矩形里，超出部分直接不见）。
    /// 用和绘制同一个文字格式量一遍宽度——**量完要留着那点余量**，
    /// 所以宽度 = 文字宽 + 两侧内边距。
    /// </summary>
    internal RectF RotationReadoutRect(in SelectionFrame frame, float dpi, string text)
    {
        const float minWidthLogical = 64f, heightLogical = 30f;
        float widthLogical = minWidthLogical;
        if (!string.IsNullOrEmpty(text))
        {
            // 量一次就够了：标签只在拖动中出现，每帧一次测量对帧率没有影响
            // （比"按字数估宽"可靠——中英文、正负号、度数符号宽度都不一样）。
            float textW = MeasureTextWidth(text, ReadoutFormat(dpi));
            widthLogical = MathF.Max(minWidthLogical, textW / dpi + 24f);
        }
        var rot = SelectionHandles.CanvasPosition(SelHandle.Rotate, frame, dpi);
        float w = widthLogical * dpi, h = heightLogical * dpi;
        float gap = (SelectionHandles.RotateGripLogical * 0.5f + 9f) * dpi;

        float cx = rot.X, cy = rot.Y - gap - h * 0.5f;
        var r = new RectF
        {
            MinX = cx - w * 0.5f, MinY = cy - h * 0.5f,
            MaxX = cx + w * 0.5f, MaxY = cy + h * 0.5f,
        };

        var vis = VisibleCanvasRect;
        float pad = 4f * dpi;
        if (r.MinX < vis.MinX + pad) { r.MaxX += vis.MinX + pad - r.MinX; r.MinX = vis.MinX + pad; }
        if (r.MaxX > vis.MaxX - pad) { r.MinX -= r.MaxX - (vis.MaxX - pad); r.MaxX = vis.MaxX - pad; }
        if (r.MinY < vis.MinY + pad) { r.MaxY += vis.MinY + pad - r.MinY; r.MinY = vis.MinY + pad; }
        if (r.MaxY > vis.MaxY - pad) { r.MinY -= r.MaxY - (vis.MaxY - pad); r.MaxY = vis.MaxY - pad; }
        return r;
    }

    /// <summary>
    /// 倾斜角标签的盒子：贴在**正在拖的那个端点**外侧（挂在它上方），按文案量宽，
    /// 最后夹进当前可见画布。
    ///
    /// 和旋转标签同一套做法（连"按文案量宽"和夹取都照抄），只有锚点不同：
    /// 旋转标签挂旋转柄，这个挂在**指针此刻所在的那个端点**上——拖到哪儿跟到哪儿，
    /// 眼睛不用在两个地方来回找。
    /// </summary>
    internal RectF InclinationReadoutRect(Vector2 anchor, float dpi, string text)
        => ReadoutPillRect(anchor, dpi, text, 30f, 84f, ReadoutFormat(dpi), PillPlace.Above);

    /// <summary>读数胶囊贴在锚点的哪一侧。</summary>
    private enum PillPlace
    {
        /// <summary>锚点正上方（倾斜角 / 顶点读数那一套）。</summary>
        Above,
        /// <summary>锚点左边、竖直方向对齐（角标：贴在那个角的外侧）。</summary>
        LeftOf,
        /// <summary>锚点右边、竖直方向对齐（角标）。</summary>
        RightOf,
    }

    /// <summary>
    /// 一颗读数胶囊的盒子：**按文案量宽**、贴到锚点的一侧、再夹进当前可见画布。
    ///
    /// 全工程只有这一份"量宽 + 夹取"的实现（倾斜角 α、圆的 r/d、椭圆 a/b、旋转 Δ，
    /// 以及第③轮的那些角标都走它）：那边当年就是"量一次、画另一份"出的残影，
    /// 分开写迟早会在盒子的宽窄上再犯一次。
    /// </summary>
    private RectF ReadoutPillRect(Vector2 anchor, float dpi, string text,
                                  float heightLogical, float minWidthLogical,
                                  IDWriteTextFormat fmt, PillPlace place)
    {
        float widthLogical = minWidthLogical;
        if (!string.IsNullOrEmpty(text))
        {
            float textW = MeasureTextWidth(text, fmt);
            widthLogical = MathF.Max(minWidthLogical, textW / dpi + 24f);
        }

        float w = widthLogical * dpi, h = heightLogical * dpi;
        float gap = (SelectionHandles.VisualSizeLogical * 0.5f + 9f) * dpi;
        float cx, cy;
        switch (place)
        {
            case PillPlace.LeftOf: cx = anchor.X - gap - w * 0.5f; cy = anchor.Y; break;
            case PillPlace.RightOf: cx = anchor.X + gap + w * 0.5f; cy = anchor.Y; break;
            default: cx = anchor.X; cy = anchor.Y - gap - h * 0.5f; break;    // Above
        }
        var r = new RectF
        {
            MinX = cx - w * 0.5f, MinY = cy - h * 0.5f,
            MaxX = cx + w * 0.5f, MaxY = cy + h * 0.5f,
        };

        var vis = VisibleCanvasRect;
        float pad = 4f * dpi;
        if (r.MinX < vis.MinX + pad) { r.MaxX += vis.MinX + pad - r.MinX; r.MinX = vis.MinX + pad; }
        if (r.MaxX > vis.MaxX - pad) { r.MinX -= r.MaxX - (vis.MaxX - pad); r.MaxX = vis.MaxX - pad; }
        if (r.MinY < vis.MinY + pad) { r.MaxY += vis.MinY + pad - r.MinY; r.MinY = vis.MinY + pad; }
        if (r.MaxY > vis.MaxY - pad) { r.MinY -= r.MaxY - (vis.MaxY - pad); r.MaxY = vis.MaxY - pad; }
        return r;
    }

    /// <summary>
    /// 滚动条（样式 B：Win11 / Figma 那根细线）。
    ///
    /// 默认隐藏，滚动时浮现，**静止 3 秒淡出**（InkClass 实测 1.5 秒太快，
    /// 用户会找不到它）。画在浮动层上——它每帧都在变（淡出），进内容层就等于
    /// 每帧重画内容。
    ///
    /// 比例滑块靠"画布范围"（内容边界 ∪ 一屏，见 InkDocument.Extent）：
    /// 没有总高度就没有比例可算。画布只有一屏时干脆不画。
    ///
    /// 用 <c>_scratch</c> 而不是 Brush(颜色)：淡出时颜色每帧都在变，
    /// Brush() 是按颜色缓存的，会一帧往缓存里塞一个画刷。
    /// </summary>
    private void DrawScrollBar(InkEngine app)
    {
        if (!TryVisibleScrollBar(app, out var sb, out bool hot, out float alpha)) return;
        float dpi = Dpi / 96f;

        float w = (hot ? 9f : 4f) * dpi;
        float x0 = sb.AxisX - w * 0.5f;
        float r = w * 0.5f;

        // 轨道：极淡，只用来"知道这儿有东西"，不抢视觉
        _scratch.Color = new Color4(0.50f, 0.52f, 0.55f, (hot ? 0.22f : 0.16f) * alpha);
        _ctx.FillRoundedRectangle(
            new RoundedRectangle(new Vortice.RawRectF(x0, sb.Top, x0 + w, sb.Bottom), r, r), _scratch);

        // 滑块：中灰带透明度，浅色深色背景上都立得住
        _scratch.Color = new Color4(0.47f, 0.49f, 0.53f, (hot ? 0.86f : 0.75f) * alpha);
        _ctx.FillRoundedRectangle(
            new RoundedRectangle(new Vortice.RawRectF(x0, sb.ThumbTop, x0 + w, sb.ThumbTop + sb.ThumbLen), r, r),
            _scratch);
    }

    private bool TryVisibleScrollBar(InkEngine app, out ScrollBarLayout sb, out bool hot, out float alpha)
    {
        sb = default;
        hot = app.ScrollBarHover || app.ScrollBarDragging;
        double idle = (app.NowMs - app.ScrollBarActiveAtMs) / 1000.0;
        alpha = hot || idle <= 3.0 ? 1f : MathF.Max(0f, 1f - (float)((idle - 3.0) / 0.4));
        return app.ScrollBarVisible && alpha > 0.01f && TryScrollBar(app, out sb);
    }

    internal RectF ScrollBarDirtyBounds(InkEngine app)
    {
        if (!TryVisibleScrollBar(app, out var sb, out bool hot, out _)) return RectF.Empty;
        float half = (hot ? 9f : 4f) * Dpi / 192f + 2f;
        return ScreenRectToWindow(new RectF { MinX = sb.AxisX - half, MaxX = sb.AxisX + half,
                           MinY = sb.Top - 2f, MaxY = sb.Bottom + 2f });
    }

    /// <summary>
    /// 滚动条的几何（**屏幕坐标**，和 OriginX/Width 同一套）。
    /// 画和拖动共用它——两处各算一份，改一处忘一处是这类代码的经典翻车点。
    /// 返回 false = 现在不该有滚动条（画布只有一屏）。
    /// </summary>
    internal bool TryScrollBar(InkEngine app, out ScrollBarLayout l)
    {
        l = default;
        float dpi = Dpi / 96f;
        var extent = app.CanvasExtent;
        float extentH = extent.MaxY - extent.MinY;
        if (extentH <= Height + 1f) return false;

        float top = OriginY + 40f * dpi;
        float bottom = OriginY + Height - 40f * dpi;
        float trackLen = bottom - top;
        if (trackLen < 40f * dpi) return false;

        // 滑块长度 = 一屏 / 画布总高；位置 = 视口顶在画布里的比例
        float thumbLen = MathF.Max(40f * dpi, trackLen * (Height / extentH));
        float maxTravel = trackLen - thumbLen;
        // 视口顶部对应的画布 Y。WindowToCanvasY 吃**窗口坐标**：窗口顶 = 0（以前传 OriginY，原点被加两次）
        float viewTop = WindowToCanvasY(0f);
        float frac = extentH - Height > 1f
            ? (viewTop - extent.MinY) / (extentH - Height) : 0f;
        frac = Math.Clamp(frac, 0f, 1f);

        l = new ScrollBarLayout
        {
            AxisX = OriginX + Width - 8f * dpi,
            Top = top,
            Bottom = bottom,
            ThumbTop = top + maxTravel * frac,
            ThumbLen = thumbLen,
            MaxTravel = maxTravel,
            ExtentMinY = extent.MinY,
            ExtentH = extentH,
        };
        return true;
    }
}
