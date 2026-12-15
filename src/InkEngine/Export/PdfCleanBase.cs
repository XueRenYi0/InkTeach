// [职责] 导出 PDF 的“干净底页”回读：解到临时文件，供回编时渲染（避免压平层与可编辑层叠加）。
// [测试] --pdfduptest

namespace InkEngine;

/// <summary>
/// 10.5.2 起导出的 PDF 同时带 `inkteach.base.pdf`（原页、不含批注）。
/// 主 PDF 仍把批注压进页面给其他软件看；InkTeach 回编时只渲染干净底页，
/// 所以移动/擦除可编辑对象后不会留下“下面还有一层”的压平墨迹。
/// </summary>
internal static class PdfCleanBase
{
    public static bool TryPrepare(PdfiumDoc exported, out PdfiumDoc renderDoc,
                                  out string tempPath, out string reason)
    {
        renderDoc = null;
        tempPath = null;
        reason = null;
        if (exported == null) return false;
        if (!exported.TryReadAttachment(PdfNotePackage.ManifestName, out var manifestBytes))
            return false;   // 普通 PDF：静默
        if (!PdfNotePackage.TryParse(manifestBytes, out var manifest))
        {
            reason = "内嵌清单损坏，无法确认底页";
            return false;
        }
        if (manifest.Version < PdfNotePackage.CleanBaseVersion)
        {
            reason = "这是旧版导出的 PDF（没有干净底页），请用 10.5.2+ 重新导出";
            return false;
        }
        if (!exported.TryReadAttachment(PdfNotePackage.BaseName, out var baseBytes) || baseBytes.Length == 0)
        {
            reason = "内嵌底页缺失，请重新导出";
            return false;
        }

        string temp = TempRoot.Combine("inkteach-base-" + Guid.NewGuid().ToString("N") + ".pdf");
        PdfiumDoc clean = null;
        try
        {
            File.WriteAllBytes(temp, baseBytes);
            if (!Pdfium.Open(temp, out clean, out string err))
            {
                reason = "内嵌底页打不开：" + err;
                return false;
            }
            if (clean.PageCount != exported.PageCount)
            {
                reason = $"底页页数不对：{clean.PageCount} / {exported.PageCount}";
                return false;
            }
            for (int i = 0; i < clean.PageCount; i++)
            {
                var (bw, bh) = clean.Size(i);
                var (ew, eh) = exported.Size(i);
                if (Math.Abs(bw - ew) > 2f || Math.Abs(bh - eh) > 2f)
                {
                    reason = $"底页第 {i + 1} 页尺寸不对：{bw:F1}x{bh:F1} / {ew:F1}x{eh:F1}";
                    return false;
                }
            }
            renderDoc = clean;
            tempPath = temp;
            Console.WriteLine($"[PDF 导出] 回编使用内嵌干净底页（{clean.PageCount} 页）");
            return true;
        }
        catch (Exception ex)
        {
            reason = "解底页失败：" + ex.Message;
            return false;
        }
        finally
        {
            if (renderDoc == null)
            {
                clean?.Dispose();
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 失败清理不阻塞打开 */ }
            }
        }
    }
}
