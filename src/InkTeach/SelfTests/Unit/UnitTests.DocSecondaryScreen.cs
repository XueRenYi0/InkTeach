// [职责] 双屏文档模式副屏让开、文档概览缩略图侧栏布局/缓存与导出批注 PDF 默认路径/文件名单测。
// [测试] --unittest DocSecondaryScreen / --unittest DocOverview / --unittest PdfExport

using System;
using System.IO;
using System.Threading;
using InkEngine;

namespace InkTeach;

/// <summary>
/// 双屏文档模式副屏让开（DocSecondaryScreen）、文档概览侧栏（DocOverview）与导出批注 PDF 默认路径/文件名。
/// 不起窗口、不碰 GPU：纯逻辑直测。
/// </summary>
internal static class UnitTestsDocSecondaryScreen
{
    private static RectF R(float l, float t, float r, float b) => new() { MinX = l, MinY = t, MaxX = r, MaxY = b };

    [UnitTest]
    internal static void DocSecondaryScreen_YieldsOnlySecondaryInDocMode()
    {
        Check.True(DocSecondaryScreen.ShouldYield(2, 1920, 0, docOpen: true, boardOn: false,
            docCamActive: false, passThrough: false, modalCapture: false), "双屏文档模式副屏应让开");
        Check.True(DocSecondaryScreen.ShouldYield(2, -1920, 0, true, false, false, false, false), "左侧副屏应让开");
        Check.True(DocSecondaryScreen.ShouldYield(3, 0, -1080, true, false, false, false, false), "上方副屏应让开");

        Check.True(!DocSecondaryScreen.ShouldYield(2, 0, 0, true, false, false, false, false), "主屏不让开");
        Check.True(!DocSecondaryScreen.ShouldYield(1, 0, 0, true, false, false, false, false), "单屏不让开");
        Check.True(!DocSecondaryScreen.ShouldYield(2, 1920, 0, false, false, false, false, false), "桌面批注副屏不让开");
        Check.True(!DocSecondaryScreen.ShouldYield(2, 1920, 0, true, true, false, false, false), "白板开着副屏不让开");
        Check.True(!DocSecondaryScreen.ShouldYield(2, 1920, 0, true, false, true, false, false), "展台时副屏不让开");
        Check.True(!DocSecondaryScreen.ShouldYield(2, 1920, 0, true, false, false, true, false), "全局穿透时不单独处理");
        Check.True(!DocSecondaryScreen.ShouldYield(2, 1920, 0, true, false, false, false, true), "截图/吸管期间副屏不让开");
    }

    [UnitTest]
    internal static void DocSecondaryScreen_PaperHiddenIgnoresPassThrough()
    {
        Check.True(DocSecondaryScreen.PaperHidden(2, 1920, 0, true, false, false), "副屏文档模式不铺纸");
        Check.True(!DocSecondaryScreen.PaperHidden(2, 0, 0, true, false, false), "主屏照铺纸");
        Check.True(!DocSecondaryScreen.PaperHidden(1, 0, 0, true, false, false), "单屏照铺纸");
        Check.True(!DocSecondaryScreen.PaperHidden(2, 1920, 0, true, true, false), "白板开着副屏照铺板色");
        Check.True(!DocSecondaryScreen.PaperHidden(2, 1920, 0, false, false, false), "没开文档副屏不涉及纸");
    }

    [UnitTest]
    internal static void PdfExport_SuggestedName_ContainsInkTeach()
    {
        Check.Equal("课件-InkTeach 批注.pdf", InkEngine.InkEngine.SuggestedAnnotatedPdfName("课件"));
        Check.Equal("lesson 1-InkTeach 批注.pdf", InkEngine.InkEngine.SuggestedAnnotatedPdfName("lesson 1"));
    }

    [UnitTest]
    internal static void PdfExport_DefaultDir_PrefersSourcePdfDir_AndFallsBack()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "inkteach-pdfdir-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            string srcPdf = Path.Combine(tmpDir, "期末复习.pdf");
            var (dir1, name1) = InkEngine.InkEngine.ResolveAnnotatedPdfSaveTarget(srcPdf, "期末复习.pdf", "/fallback/dir");
            Check.Equal(tmpDir, dir1);
            Check.Equal("期末复习-InkTeach 批注.pdf", name1);

            string missingPdf = Path.Combine(tmpDir, "no-such-folder", "ch1.pdf");
            var (dir2, name2) = InkEngine.InkEngine.ResolveAnnotatedPdfSaveTarget(missingPdf, "ch1.pdf", "/fallback/dir");
            Check.Equal("/fallback/dir", dir2);
            Check.Equal("ch1-InkTeach 批注.pdf", name2);

            var (dir3, name3) = InkEngine.InkEngine.ResolveAnnotatedPdfSaveTarget("", "", "/fallback/dir");
            Check.Equal("/fallback/dir", dir3);
            Check.Equal("课件-InkTeach 批注.pdf", name3);

            string dir4 = InkEngine.InkEngine.ResolveAnnotatedPdfSaveDir(null, null);
            Check.Equal("", dir4);
        }
        finally
        {
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }
    }

    [UnitTest]
    internal static void DocOverview_TargetScreen_PrimaryVsSecondary()
    {
        var dual = new[] { R(0, 0, 1920, 1080), R(1920, 0, 3840, 1080) };
        var sSec = DocOverviewLayout.ResolveTargetScreen(dual, DocOverviewScreen.Secondary, out bool hasSec, out bool onSec);
        Check.True(hasSec && onSec, "双屏偏好扩展屏应选副屏");
        Check.Near(1920f, sSec.MinX, 0.1f);

        var sPri = DocOverviewLayout.ResolveTargetScreen(dual, DocOverviewScreen.Primary, out bool hasSec2, out bool onSec2);
        Check.True(hasSec2 && !onSec2, "双屏偏好主屏应选主屏");
        Check.Near(0f, sPri.MinX, 0.1f);

        var single = new[] { R(0, 0, 1920, 1080) };
        var sOne = DocOverviewLayout.ResolveTargetScreen(single, DocOverviewScreen.Secondary, out bool hasSec3, out bool onSec3);
        Check.True(!hasSec3 && !onSec3, "单屏无副屏应回退主屏");
        Check.Near(0f, sOne.MinX, 0.1f);
    }

    [UnitTest]
    internal static void DocOverview_Layout_DockAndHitTest()
    {
        var dual = new[] { R(0, 0, 1920, 1080), R(1920, 0, 3840, 1080) };
        var mLeft = DocOverviewLayout.Compute(dual, 1f, DocOverviewDock.Left, DocOverviewScreen.Secondary, 20, 0f);
        Check.True(mLeft.OnSecondary && mLeft.HasSecondary, "应落在副屏");
        Check.True(mLeft.Panel.MinX >= 1920f && mLeft.Panel.MaxX < 2300f, "应停靠副屏左侧");
        Check.True(mLeft.HasScrollbar, "20 页应出现滚动条");

        var mRight = DocOverviewLayout.Compute(dual, 1f, DocOverviewDock.Right, DocOverviewScreen.Primary, 20, 0f);
        Check.True(!mRight.OnSecondary, "应落在主屏");
        Check.True(mRight.Panel.MaxX <= 1920f && mRight.Panel.MinX > 1500f, "应停靠主屏右侧");

        // 命中页眉按钮
        Check.Equal(DocOverviewHitKind.Close, DocOverviewLayout.HitTest(in mLeft,
            (mLeft.CloseBtn.MinX + mLeft.CloseBtn.MaxX) * 0.5f, (mLeft.CloseBtn.MinY + mLeft.CloseBtn.MaxY) * 0.5f).Kind);
        Check.Equal(DocOverviewHitKind.ToggleDock, DocOverviewLayout.HitTest(in mLeft,
            (mLeft.DockBtn.MinX + mLeft.DockBtn.MaxX) * 0.5f, (mLeft.DockBtn.MinY + mLeft.DockBtn.MaxY) * 0.5f).Kind);
        Check.Equal(DocOverviewHitKind.ToggleScreen, DocOverviewLayout.HitTest(in mLeft,
            (mLeft.ScreenBtn.MinX + mLeft.ScreenBtn.MaxX) * 0.5f, (mLeft.ScreenBtn.MinY + mLeft.ScreenBtn.MaxY) * 0.5f).Kind);

        // 命中第 2 页卡片（索引 1）
        var c1 = mLeft.CardRect(1);
        var hitPage = DocOverviewLayout.HitTest(in mLeft, (c1.MinX + c1.MaxX) * 0.5f, (c1.MinY + c1.MaxY) * 0.5f);
        Check.Equal(DocOverviewHitKind.Page, hitPage.Kind);
        Check.Equal(1, hitPage.PageIndex);

        // 面板外
        Check.Equal(DocOverviewHitKind.None, DocOverviewLayout.HitTest(in mLeft, 100f, 100f).Kind);
    }

    [UnitTest]
    internal static void DocOverview_Scroll_AndThumbAspect()
    {
        var mon = new[] { R(0, 0, 1920, 1080) };
        var m = DocOverviewLayout.Compute(mon, 1f, DocOverviewDock.Left, DocOverviewScreen.Primary, 30, 0f);
        float s1 = DocOverviewLayout.ScrollByWheel(in m, 0f, -120);
        Check.True(s1 > 0f && s1 <= m.MaxScroll, "向下滚轮应增大 ScrollY");
        float s0 = DocOverviewLayout.ScrollByWheel(in m, s1, 240);
        Check.Near(0f, s0, 0.1f);

        float follow = DocOverviewLayout.EnsurePageVisible(in m, 25, 0f);
        Check.True(follow > 0f && follow <= m.MaxScroll, "跳到第 26 页应自动滚进视口");

        var (tw, th) = DocOverviewLayout.ThumbPixelSize(1920, 1080);
        Check.True(tw == 200 && th == 112, $"16:9 缩略图尺寸异常: {tw}x{th}");
        var (pw, ph) = DocOverviewLayout.ThumbPixelSize(800, 1200);
        Check.True(pw <= 200 && ph == 260, $"竖版缩略图尺寸异常: {pw}x{ph}");
    }

    [UnitTest]
    internal static void DocOverview_ThumbCache_LazyAndLru()
    {
        using var cache = new DocThumbnailCache(capacity: 4);
        int generated = 0;
        var done = new ManualResetEventSlim(false);
        cache.Open(
            pageCount: 10,
            sizeAt: _ => (400, 600),
            generator: (_, w, h) =>
            {
                Interlocked.Increment(ref generated);
                return new byte[w * h * 4];
            },
            onReady: () => { if (cache.CachedCount >= 3) done.Set(); });

        cache.RequestRange(0, 2);
        Check.True(done.Wait(3000), "后台缩略图应在 3s 内生成完毕");
        Check.True(cache.TryGet(0, out var i0) && i0 != null, "第 1 页应命中缓存");
        Check.True(cache.TryGet(2, out var i2) && i2 != null, "第 3 页应命中缓存");
        Check.True(!cache.TryGet(8, out _), "未请求页不应预先生成");

        // 超出容量 4 触发 LRU 淘汰
        var done2 = new ManualResetEventSlim(false);
        cache.Open(
            pageCount: 10,
            sizeAt: _ => (400, 600),
            generator: (_, w, h) => new byte[w * h * 4],
            onReady: () => { if (cache.CachedCount >= 4) done2.Set(); });
        cache.RequestRange(0, 5);
        Check.True(done2.Wait(3000), "第二轮缩略图应生成");
        Thread.Sleep(80);
        Check.True(cache.CachedCount <= 4, $"缓存不应超过上限 4，实际 {cache.CachedCount}");

        cache.InvalidateAppearance();
        Check.Equal(0, cache.CachedCount);
        Check.True(generated >= 3, "确实调用了生成器");
    }

    [UnitTest]
    internal static void DocOverview_ThumbCache_DeferredReleaseOnCallerThread()
    {
        using var cache = new DocThumbnailCache(capacity: 4);
        int committed = 0;
        var allDone = new ManualResetEventSlim(false);
        cache.Open(
            pageCount: 8,
            sizeAt: _ => (400, 600),
            generator: (_, w, h) => new byte[w * h * 4],
            onReady: () =>
            {
                if (Interlocked.Increment(ref committed) >= 6) allDone.Set();
            });

        // 请求 6 页超过容量 4：后台线程应把淘汰出的 2 张图留在待释放队列，不在后台线程直接 Release
        cache.RequestRange(0, 5);
        Check.True(allDone.Wait(5000), "6 页缩略图应在 5s 内提交完毕");
        Check.True(cache.CachedCount <= 4, $"缓存不应超过上限 4，实际 {cache.CachedCount}");
        Check.True(cache.PendingReleaseCount >= 2,
            $"淘汰的位图应排入延迟释放队列等待 UI 线程释放，实际 {cache.PendingReleaseCount}");

        int released = cache.DrainPendingReleases();
        Check.True(released >= 2, $"调用线程应释放至少 2 张被淘汰缩略图，实际 {released}");
        Check.Equal(0, cache.PendingReleaseCount);
    }

    [UnitTest]
    internal static void DocOverview_HitTestCloseDockScreenAndRightEdge()
    {
        var dual = new[] { R(0, 0, 1920, 1080), R(1920, 0, 3840, 1080) };
        var m = DocOverviewLayout.Compute(dual, 1f, DocOverviewDock.Right, DocOverviewScreen.Primary, 10, 0f);

        float cx = (m.CloseBtn.MinX + m.CloseBtn.MaxX) * 0.5f;
        float cy = (m.CloseBtn.MinY + m.CloseBtn.MaxY) * 0.5f;
        Check.Equal(DocOverviewHitKind.Close, DocOverviewLayout.HitTest(in m, cx, cy).Kind);

        float dx = (m.DockBtn.MinX + m.DockBtn.MaxX) * 0.5f;
        float dy = (m.DockBtn.MinY + m.DockBtn.MaxY) * 0.5f;
        Check.Equal(DocOverviewHitKind.ToggleDock, DocOverviewLayout.HitTest(in m, dx, dy).Kind);

        float sx = (m.ScreenBtn.MinX + m.ScreenBtn.MaxX) * 0.5f;
        float sy = (m.ScreenBtn.MinY + m.ScreenBtn.MaxY) * 0.5f;
        Check.Equal(DocOverviewHitKind.ToggleScreen, DocOverviewLayout.HitTest(in m, sx, sy).Kind);

        // 靠右边缘点击（面板内侧右缘）应命中滚动条或背景，绝不返回 None
        var rightEdge = DocOverviewLayout.HitTest(in m, m.Panel.MaxX - 2f, m.ListViewport.MinY + 20f);
        Check.True(rightEdge.Kind != DocOverviewHitKind.None, "靠右区域应在侧栏内命中");
    }
}
