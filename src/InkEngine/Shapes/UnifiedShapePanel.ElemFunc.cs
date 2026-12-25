// [职责] 统一上下文面板的初等函数扩展（条目目录、溢出项、下拉档位与最近档位索引），与主文件同属 UnifiedShapePanel。
// [测试] --unittest ElemFunc / --conicpaneltest

using System;

namespace InkEngine;

internal static partial class UnifiedShapePanel
{
    private static readonly ContextItem FuncBasePresetItem =
        new(ContextItemId.FuncBasePreset, ContextItemKind.Dropdown, "底数", DropdownWidthLogical);
    private static readonly ContextItem FuncPowerPresetItem =
        new(ContextItemId.FuncPowerPreset, ContextItemKind.Dropdown, "幂指数", DropdownWidthLogical);

    private static readonly ContextItem[] ReciprocalMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] ExponentialMath =
    {
        AxesItem,
        FuncBasePresetItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] PowerFuncMath =
    {
        AxesItem,
        FuncPowerPresetItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] LinearMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] QuadraticMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] CheckFuncMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    // 正弦型 y = A sin(ωx + φ) + B（StrokeKind.Wave）：数学区单行 [✕] [坐标系] [▶演示] [⌄更多]。
    private static readonly ContextItem[] SineWaveMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    // 三角函数（正弦 / 余弦 / 正切）：与正弦型 / 7 类初等函数统一数学区 [✕][坐标系][▶演示][⌄更多]，
    // 取消 [T ▾] 周期数下拉；更多溢出 4 行（五点标注/解析式/网格/区间最值 或 渐近线/解析式/网格/区间最值）。
    private static readonly ContextItem[] TrigWaveMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItem[] TrigTangentMath =
    {
        AxesItem,
        DemoItem,
        MoreMathItem,
    };

    private static readonly ContextItemId[] ReciprocalOverflow =
    {
        ContextItemId.FuncAreaRect, ContextItemId.Asymptote, ContextItemId.FuncFormula, ContextItemId.AxesGrid,
        ContextItemId.FuncInterval,
    };

    private static readonly ContextItemId[] ExpLogOverflow =
    {
        ContextItemId.FuncInverse, ContextItemId.FuncFourCompare, ContextItemId.Asymptote,
        ContextItemId.FuncFormula, ContextItemId.AxesGrid, ContextItemId.FuncInterval,
    };

    private static readonly ContextItemId[] PowerFuncOverflow =
    {
        ContextItemId.FuncFourCompare, ContextItemId.Asymptote, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval,
    };

    private static readonly ContextItemId[] LinearOverflow =
    {
        ContextItemId.FuncFormula, ContextItemId.AxesGrid,
        ContextItemId.FuncInterval,
    };

    private static readonly ContextItemId[] CurveAxisOverflow =
    {
        ContextItemId.Asymptote, ContextItemId.FuncFormula, ContextItemId.AxesGrid,
        ContextItemId.FuncInterval,
    };

    private static readonly ContextItemId[] TrigWaveOverflow =
    {
        ContextItemId.TrigKeyPoints, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval,
    };

    // 正弦型：原图 sin x（复用 FuncInverse）/ 五点标注（复用 TrigKeyPoints）/ 解析式 / 网格 / 区间最值。
    private static readonly ContextItemId[] SineWaveOverflow =
    {
        ContextItemId.FuncInverse, ContextItemId.TrigKeyPoints, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval,
    };

    private static readonly ContextItemId[] TrigTangentOverflow =
    {
        ContextItemId.Asymptote, ContextItemId.FuncFormula,
        ContextItemId.AxesGrid, ContextItemId.FuncInterval,
    };

    /// <summary>指数 / 对数常用底数档位（面板顺序）。</summary>
    public static readonly float[] FuncBasePresetValues =
        { 2f, 3f, MathF.E, 0.5f, 1f / 3f };

    /// <summary>幂函数经典 8 档（面板顺序：3, 2, 1, 1/2, 1/3, -1/2, -1, -2）。</summary>
    public static readonly float[] FuncPowerPresetValues =
        { 3f, 2f, 1f, 0.5f, 1f / 3f, -0.5f, -1f, -2f };

    private static readonly string[] FuncBasePresetLabels =
        { "a = 2", "a = 3", "a = e", "a = 1/2", "a = 1/3" };

    private static readonly string[] FuncPowerPresetLabels =
        { "α = 3", "α = 2", "α = 1", "α = 1/2", "α = 1/3", "α = -1/2", "α = -1", "α = -2" };

    public static bool IsElemFuncPilot(PilotKind kind)
        => kind is PilotKind.Reciprocal or PilotKind.Exponential
                or PilotKind.Logarithmic or PilotKind.PowerFunc
                or PilotKind.Linear or PilotKind.Quadratic or PilotKind.CheckFunc
                or PilotKind.SineWave;

    private static string FuncToggleLabel(ContextItemId id) => id switch
    {
        ContextItemId.FuncAreaRect => "面积矩形",
        ContextItemId.FuncInverse => "反函数镜像",
        ContextItemId.FuncFourCompare => "四线对比",
        ContextItemId.FuncFormula => "解析式",
        ContextItemId.FuncInterval => "区间最值",
        _ => "",
    };

    private static string FuncToggleLabel(Stroke s, ContextItemId id)
    {
        if (id == ContextItemId.FuncFourCompare && s != null && s.Kind == StrokeKind.PowerFunc)
            return "五线对比";
        if (id == ContextItemId.FuncInverse && s != null && s.Kind == StrokeKind.Wave)
            return "原图 sin x";
        return FuncToggleLabel(id);
    }

    private static string FuncDropdownText(Stroke s, ContextItemId id)
    {
        if (id == ContextItemId.FuncBasePreset)
            return "底数 " + ElemFuncHandles.FormatBaseShort(ElemFuncGeometry.EffectiveParam(s));
        if (id == ContextItemId.FuncPowerPreset)
        {
            float alpha = ElemFuncGeometry.EffectiveParam(s);
            if (ElemFuncHandles.TryPowerClassicLabel(alpha, out string label)) return "α = " + label;
            return "α = " + alpha.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        }
        return "";
    }

    private static int FuncDropdownOpenIndex(Stroke s, ContextItemId id)
    {
        if (s == null) return -1;
        float current = ElemFuncGeometry.EffectiveParam(s);
        if (id == ContextItemId.FuncBasePreset)
        {
            int best = -1;
            float bestD = 0.12f;
            for (int i = 0; i < FuncBasePresetValues.Length; i++)
            {
                float d = MathF.Abs(current - FuncBasePresetValues[i]);
                if (d > bestD) continue;
                bestD = d;
                best = i;
            }
            return best;
        }
        if (id == ContextItemId.FuncPowerPreset)
        {
            int best = -1;
            float bestD = 0.12f;
            for (int i = 0; i < FuncPowerPresetValues.Length; i++)
            {
                float d = MathF.Abs(current - FuncPowerPresetValues[i]);
                if (d > bestD) continue;
                bestD = d;
                best = i;
            }
            return best;
        }
        return -1;
    }

    private static string FuncDropdownOptionLabel(PilotKind kind, int i)
    {
        if (kind is PilotKind.Exponential or PilotKind.Logarithmic)
            return i >= 0 && i < FuncBasePresetLabels.Length ? FuncBasePresetLabels[i] : "";
        if (kind == PilotKind.PowerFunc)
            return i >= 0 && i < FuncPowerPresetLabels.Length ? FuncPowerPresetLabels[i] : "";
        return "";
    }

    private static float FuncDropdownOptionValue(PilotKind kind, int i)
    {
        if (kind is PilotKind.Exponential or PilotKind.Logarithmic)
            return i >= 0 && i < FuncBasePresetValues.Length ? FuncBasePresetValues[i] : float.NaN;
        if (kind == PilotKind.PowerFunc)
            return i >= 0 && i < FuncPowerPresetValues.Length ? FuncPowerPresetValues[i] : float.NaN;
        return float.NaN;
    }

    public static ContextItemKind KindOf(ContextItemId id) => id switch
    {
        ContextItemId.Collapse => ContextItemKind.Collapse,
        ContextItemId.Asymptote or ContextItemId.FocusTriangle or ContextItemId.Axes
            or ContextItemId.AxesGrid or ContextItemId.Focus or ContextItemId.Directrix
            or ContextItemId.Definition or ContextItemId.FuncAreaRect
            or ContextItemId.FuncInverse or ContextItemId.FuncFourCompare or ContextItemId.FuncFormula
            or ContextItemId.FuncInterval or ContextItemId.TrigKeyPoints => ContextItemKind.Toggle,
        ContextItemId.TransverseAxis or ContextItemId.OpenDirection
            or ContextItemId.FuncBasePreset or ContextItemId.FuncPowerPreset => ContextItemKind.Dropdown,
        ContextItemId.Demo => ContextItemKind.Demo,
        ContextItemId.MoreMath => ContextItemKind.More,
        ContextItemId.Separator => ContextItemKind.Separator,
        _ => ContextItemKind.Generic,
    };

    public static SelBarButton GenericButtonOf(ContextItemId id) => id switch
    {
        ContextItemId.GenericColor => SelBarButton.Color,
        ContextItemId.GenericCopy => SelBarButton.Copy,
        ContextItemId.GenericDelete => SelBarButton.Delete,
        ContextItemId.GenericMore => SelBarButton.More,
        _ => SelBarButton.Collapse,
    };

    /// <summary>是否属于通用操作区（命中不串格用）。</summary>
    public static bool IsGenericItem(ContextItemId id)
        => id is ContextItemId.GenericColor or ContextItemId.GenericCopy
             or ContextItemId.GenericDelete or ContextItemId.GenericMore;
}
