using System.IO;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 自检：文字操作条 →「A」→ 字体/字号/行距三行面板；同时验证逐行双色和存盘。
    ///   --textstyle &lt;out.bmp&gt;
    /// </summary>
    private void TextStyleShow(string outPath)
    {
        Console.WriteLine();
        Console.WriteLine("=== 文本框：字体 / 行距 / 逐行双色 ===");
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        PassThrough = false;
        BoardOn = true;
        Doc.Clear();
        Doc.ClearHistory();
        ShowHud = false;

        InsertPlainTextBoxForTest("第一行：红笔板书 $A \\in B$\n第二行：蓝笔批注 $x^2$");
        var s = Doc.Selected.Count == 1 ? Doc.Selected[0] : null;
        var box = s?.TextBox;
        if (s == null || box == null)
        {
            Console.WriteLine("FAIL：没有文本框");
            ExitCode = 1;
            return;
        }

        var red = new Color4(0.86f, 0.16f, 0.12f, 1f);
        var blue = new Color4(0.12f, 0.30f, 0.80f, 1f);
        s.Color = red;
        box.Ink = red;
        box.LineColors.Clear();
        box.LineColors.Add(red);
        box.LineColors.Add(blue);
        box.Paper = true;
        box.InvalidateLayout();
        s.SyncTextBoxBounds();

        var firstFace = TextBoxFaces.Visible[0];
        SetSelectedTextFaceFromUi(0);      // 当前语言第一档（中文=雅黑；英文=Segoe UI）
        SetSelectedTextSpacingFromUi(1.8f);
        Tool = Tool.Marquee;
        SelPanelOpen = SelPanel.FontSize;
        SettleFrames(500);

        bool shot = ScreenProbe.SaveBmp(outPath, (int)_virtualX, (int)_virtualY,
                                        (int)_virtualW, (int)_virtualH);

        // 面板命中：字体第 2 格 / 行距第 4 格必须分别落到 FaceBase+1、SpacingBase+3。
        var sel = LiveSelectionFrame.CanvasAabb;
        var faceCell = SelectionHandles.FontPanelFaceRect(1, sel, UiUnit, FurnitureViewport);
        var gapCell = SelectionHandles.FontPanelSpacingRect(3, sel, UiUnit, FurnitureViewport);
        var facePart = SelectionHandles.PanelPartAt(
            (faceCell.MinX + faceCell.MaxX) * 0.5f, (faceCell.MinY + faceCell.MaxY) * 0.5f,
            sel, UiUnit, FurnitureViewport, SelPanel.FontSize, SelectionHandles.SwatchCount, true);
        var gapPart = SelectionHandles.PanelPartAt(
            (gapCell.MinX + gapCell.MaxX) * 0.5f, (gapCell.MinY + gapCell.MaxY) * 0.5f,
            sel, UiUnit, FurnitureViewport, SelPanel.FontSize, SelectionHandles.SwatchCount, true);
        bool hit = facePart == (SelectionHandles.PanelPart)((int)SelectionHandles.PanelPart.FaceBase + 1)
                   && gapPart == (SelectionHandles.PanelPart)((int)SelectionHandles.PanelPart.SpacingBase + 3);

        bool saved = false;
        try
        {
            var doc2 = new InkDocument();
            InkSerializer.LoadInto(doc2, InkSerializer.Save(Doc));
            foreach (var st in doc2.Strokes)
            {
                if (st.Kind != StrokeKind.TextBox || st.TextBox == null) continue;
                var b = st.TextBox;
                bool faceOk = b.Face == firstFace.Face
                              && (firstFace.Face != TextBoxFace.Custom
                                  || string.Equals(b.FaceName, firstFace.DirectWrite,
                                                   System.StringComparison.OrdinalIgnoreCase));
                saved = faceOk
                        && MathF.Abs(b.LineSpacing - 1.8f) < 0.01f
                        && b.LineColors.Count == 2
                        && b.Paper;
            }
        }
        catch (System.Exception ex) { Console.WriteLine("存盘失败：" + ex.Message); }

        Console.WriteLine($"字体={TextBoxFaces.Name(box.Face)}，行距={box.LineSpacing:F2}，" +
                          $"逐行色={box.LineColors.Count}，面板命中={(hit ? "OK" : "FAIL")}，" +
                          $"存盘往返={(saved ? "OK" : "FAIL")}");
        Console.WriteLine($"写出：{outPath}");
        ExitCode = shot && saved && hit ? 0 : 1;
    }

    /// <summary>出图：选中文本框 → 字体快捷格 +「更多…」字体下拉（按当前语言列字体）。</summary>
    private void FontListShow(string outPath)
    {
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        PassThrough = false;
        BoardOn = true;
        Doc.Clear();
        Doc.ClearHistory();
        ShowHud = false;

        InsertPlainTextBoxForTest("Aa Bb Cc 123");
        Tool = Tool.Marquee;
        SelPanelOpen = SelPanel.FontSize;
        SettleFrames(120);
        OpenFontList();
        SettleFrames(300);

        var b = LiveSelectionFrame.CanvasAabb;
        var bounds = new RectF
        {
            MinX = b.MinX - 520f, MinY = b.MinY - 520f,
            MaxX = b.MaxX + 900f, MaxY = b.MaxY + 520f,
        };
        bool shot = OffscreenFloatingShot(outPath, bounds);
        Console.WriteLine($"字体列表：{FontListEntries.Length} 个；写出={shot} {outPath}");
        ExitCode = shot ? 0 : 1;
    }

    /// <summary>
    /// `--textops &lt;selected.bmp&gt; &lt;editing.bmp&gt;`：文本操作三态出图——
    /// ① 文本框被选中：操作条（字号/颜色/复制/AI/删除/⋯）；
    /// ② 光标进入编辑：只留光标和文字（没有底部色带、没有完成按钮）。
    /// 只出图，不判定。
    /// </summary>
    private void TextOpsShow(string selectedPath, string editingPath)
    {
        SetUiFactory(() => new InkUi.FullUi());
        SettleFrames(200);
        PassThrough = false;
        SetBoardFromUi(true);
        SetBoardColorFromUi(new Color4(0.97f, 0.97f, 0.95f, 1f));
        Doc.Clear();
        Doc.ClearHistory();
        ShowHud = false;

        InsertPlainTextBoxForTest("文本操作逻辑\n第二行：看选中条和编辑色带");
        var st = Doc.Selected.Count == 1 ? Doc.Selected[0] : null;
        if (st == null) { Console.WriteLine("FAIL：没有文本框"); ExitCode = 1; return; }

        Tool = Tool.Marquee;
        SettleFrames(400);

        var box = st.PaddedBounds;
        var bounds = new RectF
        {
            MinX = MathF.Max(_virtualX, box.MinX - 420f),
            MinY = MathF.Max(_virtualY, box.MinY - 300f),
            MaxX = MathF.Min(_virtualX + _virtualW, box.MaxX + 520f),
            MaxY = MathF.Min(_virtualY + _virtualH, box.MaxY + 420f),
        };
        bool shot1 = OffscreenFloatingShot(selectedPath, bounds);
        Console.WriteLine($"文本选中条：写出={shot1} {selectedPath}");

        BeginTextBoxEdit(st);
        SettleFrames(450);
        // 编辑态：只留光标和文字；UI 色带已经撤掉，改拍真实屏幕核对"没有多余控件"。
        bool shot2 = ScreenProbe.SaveBmp(editingPath,
                                        (int)_virtualX, (int)_virtualY,
                                        (int)_virtualW, (int)_virtualH);
        Console.WriteLine($"文本编辑态（无底部色带）：写出={shot2} {editingPath}");
        EndTextBoxEditFromUi(false);
        ExitCode = shot1 && shot2 ? 0 : 1;
    }
}
