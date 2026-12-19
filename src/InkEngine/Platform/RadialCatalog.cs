// [职责] 8 扇区呼出盘动作目录、自定义配置序列化、盘心防裁切夹取与动作分发。
// [测试] --unittest RadialDot / --radialtest

using System;
using System.Collections.Generic;
using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

public sealed class RadialActionItem(string id, string label, bool isColor)
{
    public string Id { get; } = id;
    public string Label { get; } = label;
    public bool IsColor { get; } = isColor;
}

/// <summary>可自定义 8 扇区呼出盘纯目录与规则（零 D2D/Win32 依赖）。</summary>
public static class RadialCatalog
{
    public const int SectorCount = 8;

    public static readonly string[] DirectionNames = { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };

    /// <summary>出厂默认 8 扇区（与旧版硬编码顺序完全一致，确保 --radialtest 零破坏）。</summary>
    public static readonly string[] DefaultSectorIds =
    {
        "color.common", "tool.highlighter", "color.next", "tool.marquee",
        "tool.eraser", "edit.clear", "color.prev", "edit.undo",
    };

    public static readonly RadialActionItem[] Candidates =
    {
        new("color.common", "常用色", true),
        new("tool.pen", "画笔", false),
        new("tool.highlighter", "荧光笔", false),
        new("tool.laser", "激光笔", false),
        new("tool.eraser", "橡皮", false),
        new("tool.marquee", "框选", false),
        new("tool.shapes", "图形", false),
        new("tool.text", "文本", false),
        new("tool.capture", "截屏", false),
        new("mode.board", "白板", false),
        new("mode.freeze", "定格", false),
        new("mode.passthrough", "鼠标穿透", false),
        new("color.next", "下一色", true),
        new("color.prev", "上一色", true),
        new("edit.undo", "撤销", false),
        new("edit.redo", "重做", false),
        new("edit.clear", "清屏", false),
        new("page.prev", "上一页", false),
        new("page.next", "下一页", false),
    };

    public static string[] CloneDefault() => (string[])DefaultSectorIds.Clone();

    public static bool IsKnown(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        foreach (var item in Candidates)
            if (item.Id == id) return true;
        return false;
    }

    public static string NormalizeId(string id, string fallback = null)
        => IsKnown(id) ? id : IsKnown(fallback) ? fallback : Candidates[0].Id;

    public static string LabelOf(string id)
    {
        foreach (var item in Candidates)
            if (item.Id == id) return item.Label;
        return "画笔";
    }

    public static string ShortLabelOf(string id) => id switch
    {
        "color.common" => "常用色",
        "tool.pen" => "画笔",
        "tool.highlighter" => "荧光笔",
        "tool.laser" => "激光笔",
        "tool.eraser" => "橡皮",
        "tool.marquee" => "框选",
        "tool.shapes" => "图形",
        "tool.text" => "文本",
        "tool.capture" => "截屏",
        "mode.board" => "白板",
        "mode.freeze" => "定格",
        "mode.passthrough" => "穿透",
        "color.next" => "下一色",
        "color.prev" => "上一色",
        "edit.undo" => "撤销",
        "edit.redo" => "重做",
        "edit.clear" => "清屏",
        "page.prev" => "上页",
        "page.next" => "下页",
        _ => LabelOf(id),
    };

    public static bool IsColorAction(string id)
        => id is "color.common" or "color.next" or "color.prev";

    public static string NextCandidateId(string currentId)
    {
        for (int i = 0; i < Candidates.Length; i++)
            if (Candidates[i].Id == currentId)
                return Candidates[(i + 1) % Candidates.Length].Id;
        return Candidates[0].Id;
    }

    public static string[] ParseSectors(string raw)
    {
        var result = CloneDefault();
        if (string.IsNullOrWhiteSpace(raw)) return result;
        var parts = raw.Split(',', StringSplitOptions.TrimEntries);
        for (int i = 0; i < SectorCount && i < parts.Length; i++)
            if (IsKnown(parts[i])) result[i] = parts[i];
        return result;
    }

    public static bool IsDefault(IReadOnlyList<string> ids)
    {
        if (ids == null || ids.Count != SectorCount) return true;
        for (int i = 0; i < SectorCount; i++)
            if (ids[i] != DefaultSectorIds[i]) return false;
        return true;
    }

    /// <summary>差异序列化：全等于出厂默认返回 null（删键），否则返回逗号分隔的 8 项 ID。</summary>
    public static string SerializeSectors(IReadOnlyList<string> ids)
    {
        if (ids == null || ids.Count != SectorCount) return null;
        var norm = new string[SectorCount];
        for (int i = 0; i < SectorCount; i++)
            norm[i] = IsKnown(ids[i]) ? ids[i] : DefaultSectorIds[i];
        return IsDefault(norm) ? null : string.Join(",", norm);
    }

    /// <summary>贴边点击小白点呼出圆盘时，把盘心向屏内夹紧，确保 8 扇区与盘周留白永不裁切。</summary>
    public static Vector2 ClampRadialCenter(float x, float y, in RectF screen, float dpi)
    {
        float padX = (InkEngine.RadialRadiusLogical + 24f) * dpi;
        float padTop = (InkEngine.RadialRadiusLogical + 24f) * dpi;
        float padBot = (InkEngine.RadialRadiusLogical + 24f) * dpi;
        float minX = screen.MinX + padX, maxX = screen.MaxX - padX;
        float minY = screen.MinY + padTop, maxY = screen.MaxY - padBot;
        float cx = minX <= maxX ? Math.Clamp(x, minX, maxX) : (screen.MinX + screen.MaxX) * 0.5f;
        float cy = minY <= maxY ? Math.Clamp(y, minY, maxY) : (screen.MinY + screen.MaxY) * 0.5f;
        return new Vector2(cx, cy);
    }

    /// <summary>执行指定扇区动作 ID（由 CommitRadialPalette 统一委托）。</summary>
    internal static void Execute(InkEngine app, string actionId)
    {
        if (actionId == "mode.passthrough")
        {
            app.SetPassThrough(!app.PassThrough);
            return;
        }
        if (app.PassThrough) app.SetPassThrough(false, restoreBoard: false);
        switch (actionId)
        {
            case "color.common": app.PickCommonPenColorFromRadial(); break;
            case "color.next": app.CyclePenColorFromRadial(+1); break;
            case "color.prev": app.CyclePenColorFromRadial(-1); break;
            case "tool.pen": app.SetToolFromUi(Tool.Pen); break;
            case "tool.highlighter": app.ToolKeyPress(KeyAction.ToolHighlighter); break;
            case "tool.laser": app.SetToolFromUi(Tool.Laser); break;
            case "tool.eraser": app.ToolKeyPress(KeyAction.ToolEraser); break;
            case "tool.marquee": app.ToolKeyPress(KeyAction.ToolMarquee); break;
            case "tool.shapes": app.ToggleShapesPanel(); break;
            case "tool.text": app.InsertTextBoxFromUi(); break;
            case "tool.capture": app.BeginCaptureModeFromUi(); break;
            case "mode.board": app.SetBoardFromUi(!app.BoardOn); break;
            case "mode.freeze": app.ToggleFreezeFromUi(); break;
            case "edit.undo": app.UndoFromUi(); break;
            case "edit.redo": app.RedoFromUi(); break;
            case "edit.clear": app.ClearCurrentPageFromUi(); break;
            case "page.prev": app.BarPrev(); break;
            case "page.next": app.BarNext(); break;
            default: app.SetToolFromUi(Tool.Pen); break;
        }
    }
}
