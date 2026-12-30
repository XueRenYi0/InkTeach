// [职责] 自定义函数一体化公式编辑器引擎交互宿主（非 partial）：打开/关闭/提交、浮层槽位点击、实体键盘直通（WM_KEYDOWN / WM_CHAR / 剪贴板）、焦点借用与归还、公式标签命中与双击武装。
// [测试] --unittest CustomFuncAndTemplates / --conicpaneltest

using System;
using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

internal static class FuncExprEditorHost
{
    /// <summary>打开自定义函数公式编辑器浮层（一次只服务一个选中对象）。</summary>
    internal static void Open(InkEngine e, Stroke s)
    {
        if (s == null || s.Kind != StrokeKind.CustomFunc) return;
        var ed = e.ConicPanel.FuncExprEditor;
        if (ed.IsOpen && ReferenceEquals(ed.Target, s))
        {
            e._dirty = true;
            return;
        }
        if (ed.IsOpen) ed.Close();
        // 打开时收起其它浮层，避免叠卡遮挡。
        e.ConicPanel.MoreOpen = false;
        e.ConicPanel.MoreStroke = null;
        e.ConicPanel.HoverMoreRow = -1;
        e.ConicPanel.DropdownOpen = false;
        e.ConicPanel.DropdownStroke = null;
        e.ConicPanel.HoverDropdownRow = -1;
        e.ConicPanel.ClearFuncTransformOpen();
        e.CloseSelectionMenu();
        e.ConicPanel.ClearFuncExprOffset();

        ed.Open(s);
        ed.HoverSlot = -1;
        e._dirty = true;
        if (!e.SelfCheckMode)
        {
            if (!e.ConicPanel.FuncExprEditorFocusBorrowed)
            {
                e.BorrowFocusForDialog();
                e.ConicPanel.FuncExprEditorFocusBorrowed = true;
            }
            if (e._windows.Count > 0) Native.SetFocus(e._windows[0].Hwnd);
        }
    }

    /// <summary>取消关闭公式编辑器浮层（不修改模型），并归还借用的焦点。</summary>
    internal static void Close(InkEngine e)
    {
        var ed = e.ConicPanel.FuncExprEditor;
        bool wasOpen = ed.IsOpen;
        ed.Close();
        e.ConicPanel.ClearFuncExprOffset();
        if (e.ConicPanel.FuncExprEditorFocusBorrowed)
        {
            e.ConicPanel.FuncExprEditorFocusBorrowed = false;
            if (!e.SelfCheckMode) e.ReturnFocusAfterDialog();
        }
        if (wasOpen) e._dirty = true;
    }

    /// <summary>校验合法则提交一步撤销动作、记录最近使用历史并关闭；非法只提示，不关闭。</summary>
    internal static void Commit(InkEngine e)
    {
        var ed = e.ConicPanel.FuncExprEditor;
        if (!ed.IsOpen) return;
        ed.Revalidate();
        if (!ed.IsValid)
        {
            e.SetInkStatus("函数表达式无效：" + ed.ValidationError);
            e._dirty = true;
            return;
        }
        var s = ed.Target;
        string next = (ed.Text ?? "").Trim();
        if (s != null && s.Kind == StrokeKind.CustomFunc)
        {
            // M3：原先参数 a / 量程非法时重置回合法默认（1 / 5），应用含参公式后副行立即可用。
            if (!float.IsFinite(s.CustomFuncParamA) || !ElemFuncCustom.IsValidParamRange(s.CustomFuncParamRange))
                s.SetCustomFuncParam(
                    float.IsFinite(s.CustomFuncParamA) ? s.CustomFuncParamA : ElemFuncCustom.DefaultParamA,
                    s.CustomFuncParamRange);
            var act = new SetCustomFuncExprAction(s, next);
            if (act.HasChange)
            {
                act.Redo(e.Doc);
                e.Doc.CommitInteractive(act);
            }
            FuncExprEditorState.RecordHistory(next);
            Close(e);
            e.SetInkStatus("已更新函数表达式：" + ElemFuncCustom.FormatFormula(s));
        }
        else
        {
            Close(e);
        }
        e._dirty = true;
    }

    /// <summary>公式编辑器浮层内的点击分发（布局与命中同源：统一读 ContextPanelLayout.FuncExprRects）。</summary>
    internal static bool HandleClick(InkEngine e, in ContextPanelLayout L, float x, float y)
    {
        var ed = e.ConicPanel.FuncExprEditor;
        if (!ed.IsOpen) return false;
        int slot = UnifiedShapePanel.FuncExprSlotAt(L, x, y);
        if (UnifiedShapePanel.IsFuncExprDragZone(L, x, y))
        {
            e.BeginFuncExprDrag(x, y);
            return true;
        }
        if (slot < 0) return true;          // 浮层空白一律吃掉，不落到画布
        var fs = (FuncExprSlot)slot;
        switch (fs)
        {
            case FuncExprSlot.Close:
            case FuncExprSlot.Cancel:
                Close(e);
                return true;
            case FuncExprSlot.Apply:
                Commit(e);
                return true;
            case FuncExprSlot.Input:
            {
                var r = L.FuncExprRects[slot];
                float dpi = e.FurnitureDpi;
                float pad = 8f * dpi;
                float w = MathF.Max(1f, r.MaxX - r.MinX - 2f * pad);
                ed.PlaceCaretByFraction((x - (r.MinX + pad)) / w);
                e._dirty = true;
                return true;
            }
            case FuncExprSlot.Clear:
                ed.Clear();
                e._dirty = true;
                return true;
            case FuncExprSlot.CursorLeft:
                ed.MoveLeft();
                e._dirty = true;
                return true;
            case FuncExprSlot.CursorRight:
                ed.MoveRight();
                e._dirty = true;
                return true;
            case FuncExprSlot.KeyBackspace:
                ed.Backspace();
                e._dirty = true;
                return true;
            default:
                break;
        }
        if (UnifiedShapePanel.IsFuncExprTabSlot(slot))
        {
            ed.SetActiveTab(UnifiedShapePanel.FuncExprTabIndexOf(slot));
            e._dirty = true;
            return true;
        }
        if (UnifiedShapePanel.IsFuncExprPresetSlot(slot))
        {
            int idx = UnifiedShapePanel.FuncExprPresetIndexOf(slot);
            if (idx >= 0 && idx < ed.PresetCount)
            {
                var item = ed.PresetAt(ed.ActiveTab, idx);
                if (item.Expr.Length > 0) ed.ApplyPreset(item.Expr);
            }
            e._dirty = true;
            return true;
        }
        if (UnifiedShapePanel.IsFuncExprKeySlot(slot))
        {
            ed.InsertText(UnifiedShapePanel.FuncExprKeyInsertText(slot),
                UnifiedShapePanel.FuncExprKeyCaretOffsetOf(slot));
            e._dirty = true;
            return true;
        }
        return true;
    }

    /// <summary>编辑器打开时的 WM_KEYDOWN 直通：快捷键全吃，不触发白板工具快捷键。</summary>
    internal static bool HandleKeyDown(InkEngine e, IntPtr wParam, IntPtr lParam)
    {
        var ed = e.ConicPanel.FuncExprEditor;
        if (!ed.IsOpen) return false;
        int vk = wParam.ToInt32() & 0xFFFF;
        bool repeat = (lParam.ToInt64() & 0x40000000) != 0;
        bool ctrl = (Native.GetKeyState(0x11 /*VK_CONTROL*/) & 0x8000) != 0;
        switch (vk)
        {
            case 0x1B: // Esc
                if (!repeat) Close(e);
                return true;
            case 0x0D: // Enter
            case 0x0A:
                if (!repeat) Commit(e);
                return true;
            case 0x08: // Backspace
                ed.Backspace();
                e._dirty = true;
                return true;
            case 0x2E: // Delete
                ed.Delete();
                e._dirty = true;
                return true;
            case 0x25: // Left
                ed.MoveLeft();
                e._dirty = true;
                return true;
            case 0x27: // Right
                ed.MoveRight();
                e._dirty = true;
                return true;
            case 0x24: // Home
                ed.Home();
                e._dirty = true;
                return true;
            case 0x23: // End
                ed.End();
                e._dirty = true;
                return true;
        }
        if (ctrl)
        {
            switch (vk)
            {
                case 0x41: // Ctrl+A
                    ed.SelectAll();
                    e._dirty = true;
                    return true;
                case 0x43: // Ctrl+C
                {
                    string text = ed.SelectedOrAllText();
                    if (!string.IsNullOrEmpty(text)) ClipboardText.Set(text);
                    return true;
                }
                case 0x56: // Ctrl+V
                {
                    string clip = ClipboardText.Get();
                    if (!string.IsNullOrEmpty(clip))
                    {
                        ed.PasteText(clip);
                        e._dirty = true;
                    }
                    return true;
                }
            }
        }
        return true;
    }

    /// <summary>编辑器打开时的 WM_CHAR：过滤控制字符，可打印字符（含中文全角 / 竖线）直接送入文本状态。</summary>
    internal static bool HandleChar(InkEngine e, IntPtr wParam)
    {
        var ed = e.ConicPanel.FuncExprEditor;
        if (!ed.IsOpen) return false;
        int code = wParam.ToInt32() & 0xFFFF;
        if (code < 0x20 || code == 0x7F) return true;
        ed.InsertText(((char)code).ToString());
        e._dirty = true;
        return true;
    }

    /// <summary>穿透模式 WM_NCHITTEST 用：公式编辑器浮层在屏幕坐标（物理像素）下的包含判据。</summary>
    internal static bool ContainsScreen(InkEngine e, float screenX, float screenY)
    {
        if (!e.ConicPanel.FuncExprEditor.IsOpen || !e.UnifiedPanelActive) return false;
        var L = e.UnifiedPanelLayoutNow();
        if (L == null || L.FuncExprEditorPopup.IsEmpty) return false;
        float cx = e.ScreenToCanvasX(screenX), cy = e.ScreenToCanvasY(screenY);
        return L.FuncExprEditorPopup.Contains(cx, cy);
    }

    /// <summary>画布解析式标签区域命中（自绘标签在局部框右上角内侧；变换后反算局部坐标）。</summary>
    internal static Stroke HitFormulaLabel(InkEngine e, float x, float y)
    {
        if (e.Doc == null) return null;
        var strokes = e.Doc.Strokes;
        for (int i = strokes.Count - 1; i >= 0; i--)
        {
            var s = strokes[i];
            if (s == null || s.Kind != StrokeKind.CustomFunc || !s.FuncShowFormula
                || s.PreviewNoAux || s.Points.Count < 2) continue;
            var box = ElemFuncGeometry.BoxLocal(s);
            if (box.IsEmpty) continue;
            float halfShort = MathF.Min(box.MaxX - box.MinX, box.MaxY - box.MinY) * 0.5f;
            if (!(halfShort > 0.5f)) continue;
            float fontPx = Math.Clamp(halfShort * 0.28f, 9f, 26f);
            float px = Math.Max(8f, MathF.Round(fontPx));
            float margin = MathF.Max(4f, halfShort * 0.10f);
            var label = new RectF
            {
                MinX = box.MinX + margin,
                MinY = box.MinY + margin - 2f,
                MaxX = box.MaxX - margin,
                MaxY = box.MinY + margin + px * 1.45f + 2f,
            };
            if (s.Transform.IsIdentity)
            {
                if (label.Contains(x, y)) return s;
            }
            else if (Matrix3x2.Invert(s.Transform, out var inv))
            {
                var p = Vector2.Transform(new Vector2(x, y), inv);
                if (label.Contains(p.X, p.Y)) return s;
            }
        }
        return null;
    }

    /// <summary>双击已选中的自定义函数：记下时间戳，第二击且 450ms 内武装「松手未拖动则打开编辑器」。</summary>
    internal static void ArmDoubleClick(InkEngine e, Stroke s)
    {
        if (s == null) return;
        double now = e.NowMs;
        bool dbl = ReferenceEquals(e.ConicPanel.FuncExprLastClickStroke, s)
                   && now - e.ConicPanel.FuncExprLastClickMs < 450;
        e.ConicPanel.FuncExprLastClickStroke = s;
        e.ConicPanel.FuncExprLastClickMs = now;
        if (!dbl) return;
        e.ConicPanel.FuncExprPendingEdit = true;
        e.ConicPanel.FuncExprPendingStroke = s;
    }
}
