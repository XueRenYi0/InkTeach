// [职责] 自检模式注册表：Doc 域（ADR-005 D2）。新增模式只改本文件。
// [测试] --list-modes / --unittest

using System.Buffers;
using System.Diagnostics;
using System.Numerics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;
namespace InkTeach;

internal sealed partial class App
{
    private ModeEntry[] BuildModeTableDoc() => new ModeEntry[]
    {
        new("--docstates", "", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            DocStatesProbe(args.Length > 1 ? args[1] : null);
            return null;
        }),
        new("--doctest", "", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            DocumentTest();
            return null;
        }),
        new("--notetest", "笔记隔离自检（PDF/白板/PPT 互不串槽；盘上对象计数）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            NoteIsolationTest();
            return null;
        }),
        new("--pdftest", "PDF 批注导出自检（矢量页 + 墨迹层 + 内嵌可回编笔记 + 页范围）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PdfExportTest();
            return null;
        }),
        new("--pdfvisual", "[输出目录] [源PDF]  PDF 导出出图（默认 reports/pdfvisual；给源 PDF 时用真实文件）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PdfExportVisual(args.Length > 1 ? args[1] : "reports/pdfvisual",
                            args.Length > 2 ? args[2] : null);
            return null;
        }),
        new("--pdfperf", "<源PDF>   PDF 全量导出测速（200 DPI，真实文件）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PdfExportPerf(args.Length > 1 ? args[1] : null);
            return null;
        }),
        new("--pdfflat", "[源PDF|页数] [dpi]   图片模式导出探针（默认 300 DPI；传页数可现造 N 页样本）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PdfFlatProbe(args.Length > 1 ? args[1] : null,
                         args.Length > 2 && int.TryParse(args[2], out int d) ? d : 300);
            return null;
        }),
        new("--pdfreal", "<源PDF>   真实 PDF 导出→回开探针（前 3 页，验 B 层回编）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PdfExportRealReopen(args.Length > 1 ? args[1] : null);
            return null;
        }),
        new("--pdfduptest", "[源PDF]  PDF 导出重复层回归（回开后擦除，页面内容不得残留）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PdfExportDuplicateTest(args.Length > 1 ? args[1] : null);
            return null;
        }),
        new("--pdfinspect", "<PDF>   打开 PDF 并打印页数/可编辑对象/回编失败原因", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PdfInspect(args.Length > 1 ? args[1] : null);
            return null;
        }),
        new("--zoomtest", "文档缩放自检（50~300%：中心不动、页矩形不变、底图恒 1×＋高清补丁、页+墨一起缩、回到 100%）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            ZoomTest();
            return null;
        }),
        new("--docmem", "文档缩放内存归因（100→200→100 ×3 ＋ 50→200 ＋ 300；WS/私有/托管/LOH/GPU/底图/补丁/分块，含 100ms 峰值与回收后快照）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            DocMem();
            return null;
        }),
        new("--doccloseprobe", "<pdf> [zoom]  关文档耗时探针（打开→等页渲染→缩放→关）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            DocCloseProbe(args.Length > 1 ? args[1] : null,
                          args.Length > 2 && float.TryParse(args[2], out var z) ? z : 2f);
            return null;
        }),
        new("--handocr", "", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            SetUiFactory(() => new InkUi.FullUi());
            SettleFrames(200);
            HandOcrPng(args.Length > 1 ? args[1] : "",
                       args.Length > 2 ? args[2] : "",
                       args.Length > 3 ? args[3] : "reports/handocr.png",
                       args.Length > 4 && float.TryParse(args[4], out float tl2) ? tl2 : 480f,
                       args.Contains("--real"),
                       args.Contains("--allformulas"));
            _quit = true;
            return null;
        }),
        new("--pdfprobe", "", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            int pn = args.Length > 2 && int.TryParse(args[2], out var ptmp) ? ptmp : 3;
            PdfProbe(args.Length > 1 ? args[1] : null, pn);
            return null;
        }),
        new("--pptprobe", "[秒]     PPT 连接探针（真机跑：打开 PPT 按 F5，看连不连得上）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            double secs = 12;
            if (args.Length > 1 && double.TryParse(args[1], out var ps)) secs = ps;
            PptProbe(secs);
            return null;
        }),
        new("--pptshow", "", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PptShow(args.Length > 1 ? args[1] : null);
            return null;
        }),
        new("--boardbgshow", "白板 ☰ 菜单 / 白板背景浮层出图", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            BoardBgShow(args.Length > 1 ? args[1] : "reports/boardbg-menu.bmp",
                        args.Length > 2 ? args[2] : "reports/boardbg-flyout.bmp");
            return null;
        }),
        new("--ppttest", "PPT 模式自检（假页码源：隔离 / 页内滚动 / 清除全部墨迹=所有页且可撤销 / 退出写盘 / 再进读回）", args =>
        {
            _autoExitAt = double.MaxValue;
            _nextLogAt = double.MaxValue;
            PptTest();
            return null;
        }),
    };
}
