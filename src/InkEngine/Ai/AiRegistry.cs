// [职责] AI 独立模块能力注册底座（动作元数据 / 菜单项 / 默认动作）与当前默认动作记忆状态。
// [测试] --unittest Ai

using System;

namespace InkEngine;

internal enum AiActionId
{
    RecognizeText = 0,
    RecognizeCard = 1,
    RecognizePlot = 2,
    VariantQuestion = 3,
    StepHint = 4,
}

internal enum AiIconKind
{
    Text = 0,
    Card = 1,
    Plot = 2,
    Variant = 3,
    StepHint = 4,
}

internal sealed class AiActionSpec
{
    public AiActionId Id;
    public string Key = "";
    public string Label = "";
    public string ShortName = "";
    public AiIconKind Icon;
}

/// <summary>AI 动作的单一来源：键、文案、图标、每种选区表面给哪些项、默认项。</summary>
internal static class AiRegistry
{
    private static readonly AiActionSpec TextSpec = new()
    {
        Id = AiActionId.RecognizeText, Key = "text", Label = "📝 识别文本",
        ShortName = "识别文本", Icon = AiIconKind.Text,
    };
    private static readonly AiActionSpec CardSpec = new()
    {
        Id = AiActionId.RecognizeCard, Key = "card", Label = "🧩 识别内容",
        ShortName = "识别内容", Icon = AiIconKind.Card,
    };
    private static readonly AiActionSpec PlotSpec = new()
    {
        Id = AiActionId.RecognizePlot, Key = "plot", Label = "📈 识别作图",
        ShortName = "识别作图", Icon = AiIconKind.Plot,
    };
    private static readonly AiActionSpec VariantSpec = new()
    {
        Id = AiActionId.VariantQuestion, Key = "variant", Label = "✨ 生成变式题",
        ShortName = "变式题", Icon = AiIconKind.Variant,
    };
    private static readonly AiActionSpec StepHintSpec = new()
    {
        Id = AiActionId.StepHint, Key = "step_hint", Label = "💡 分步讲题",
        ShortName = "分步讲题", Icon = AiIconKind.StepHint,
    };

    private static readonly AiActionSpec[] All =
    {
        TextSpec, CardSpec, PlotSpec, VariantSpec, StepHintSpec,
    };

    private static readonly AiActionSpec[] HandItems = { TextSpec, PlotSpec };
    private static readonly AiActionSpec[] ImageItems = { CardSpec, PlotSpec, VariantSpec, StepHintSpec };
    private static readonly AiActionSpec[] PlotItems = { PlotSpec, VariantSpec, StepHintSpec };

    internal static AiActionSpec[] ItemsFor(InkEngine.AiMenuKind kind) => kind switch
    {
        InkEngine.AiMenuKind.Hand => HandItems,
        InkEngine.AiMenuKind.Image => ImageItems,
        _ => PlotItems,
    };

    internal static AiActionId DefaultFor(InkEngine.AiMenuKind kind) => kind switch
    {
        InkEngine.AiMenuKind.Hand => AiActionId.RecognizeText,
        InkEngine.AiMenuKind.Image => AiActionId.RecognizeCard,
        _ => AiActionId.RecognizePlot,
    };

    internal static bool Allows(InkEngine.AiMenuKind kind, AiActionId id)
    {
        var items = ItemsFor(kind);
        for (int i = 0; i < items.Length; i++)
            if (items[i].Id == id) return true;
        return false;
    }

    internal static AiActionSpec Find(AiActionId id)
    {
        for (int i = 0; i < All.Length; i++)
            if (All[i].Id == id) return All[i];
        return null;
    }

    internal static bool TryParseKey(string key, out AiActionId id)
    {
        id = AiActionId.RecognizeText;
        if (string.IsNullOrWhiteSpace(key)) return false;
        string k = key.Trim();
        for (int i = 0; i < All.Length; i++)
        {
            if (!string.Equals(All[i].Key, k, StringComparison.OrdinalIgnoreCase)) continue;
            id = All[i].Id;
            return true;
        }
        return false;
    }

    internal static string KeyOf(AiActionId id) => Find(id)?.Key ?? "";
}

/// <summary>
/// 选中条 AI 拆分按钮的记忆状态：手写 / 图片各自记住上次选的 AI 动作。
/// 持久化落在 settings.json 的 ui 段（ai.action.hand / ai.action.image；默认档删键，不写盘）。
/// 只由引擎的事件路径读写，**绝不进入 SnapshotState()**。
/// </summary>
internal sealed class AiSelectionState
{
    internal const string HandPrefKey = "ai.action.hand";
    internal const string ImagePrefKey = "ai.action.image";
    internal const string TextPrefKey = "ai.action.text";

    private AiActionId _hand = AiActionId.RecognizeText;
    private AiActionId _image = AiActionId.RecognizeCard;
    private AiActionId _plot = AiActionId.RecognizePlot;
    private Action<string, string> _setPref;

    /// <summary>选中条 AI 格的悬停子区：0 = 无，1 = 左主区，2 = 右箭头区。</summary>
    public int HoverPart;

    /// <summary>绑定 settings.json 偏好读写并加载初始记忆状态。</summary>
    internal void Bind(Func<string, string> getPref, Action<string, string> setPref)
    {
        _setPref = setPref;
        Load(getPref);
    }

    internal static string PersistKey(InkEngine.AiMenuKind kind) => kind switch
    {
        InkEngine.AiMenuKind.Hand => HandPrefKey,
        InkEngine.AiMenuKind.Image => ImagePrefKey,
        _ => TextPrefKey,
    };

    internal AiActionId GetActive(InkEngine.AiMenuKind kind)
    {
        AiActionId id = kind switch
        {
            InkEngine.AiMenuKind.Hand => _hand,
            InkEngine.AiMenuKind.Image => _image,
            _ => _plot,
        };
        if (AiRegistry.Allows(kind, id)) return id;
        id = AiRegistry.DefaultFor(kind);
        Store(kind, id);
        return id;
    }

    internal AiActionSpec GetActiveSpec(InkEngine.AiMenuKind kind)
        => AiRegistry.Find(GetActive(kind));

    /// <summary>
    /// 切换某类选区的默认 AI 动作。调用方传 setPref 时同步落盘（默认档传 null = 删键）。
    /// 返回该动作是否在菜单项里（false = 拒绝，不改状态）。
    /// </summary>
    internal bool SetActive(InkEngine.AiMenuKind kind, AiActionId id, Action<string, string> setPref = null)
    {
        if (!AiRegistry.Allows(kind, id)) return false;
        bool changed = GetActive(kind) != id;
        Store(kind, id);
        var writer = setPref ?? _setPref;
        string prefKey = PersistKey(kind);
        if (!string.IsNullOrEmpty(prefKey) && writer != null)
        {
            if (id == AiRegistry.DefaultFor(kind)) writer(prefKey, null);
            else writer(prefKey, AiRegistry.KeyOf(id));
        }
        return changed;
    }

    private void Store(InkEngine.AiMenuKind kind, AiActionId id)
    {
        switch (kind)
        {
            case InkEngine.AiMenuKind.Hand: _hand = id; break;
            case InkEngine.AiMenuKind.Image: _image = id; break;
            default: _plot = id; break;
        }
    }

    /// <summary>从设置读取已记忆的动作；认不出或不属于该表面时回默认。</summary>
    internal void Load(Func<string, string> getPref)
    {
        ResetToDefaults();
        if (getPref == null) return;
        _hand = ParseOrDefault(getPref(HandPrefKey), InkEngine.AiMenuKind.Hand,
                               AiRegistry.DefaultFor(InkEngine.AiMenuKind.Hand));
        _image = ParseOrDefault(getPref(ImagePrefKey), InkEngine.AiMenuKind.Image,
                                AiRegistry.DefaultFor(InkEngine.AiMenuKind.Image));
        _plot = ParseOrDefault(getPref(TextPrefKey), InkEngine.AiMenuKind.PlotOnly,
                               AiRegistry.DefaultFor(InkEngine.AiMenuKind.PlotOnly));
    }

    internal void ResetToDefaults()
    {
        _hand = AiRegistry.DefaultFor(InkEngine.AiMenuKind.Hand);
        _image = AiRegistry.DefaultFor(InkEngine.AiMenuKind.Image);
        _plot = AiRegistry.DefaultFor(InkEngine.AiMenuKind.PlotOnly);
        HoverPart = 0;
    }

    private static AiActionId ParseOrDefault(string raw, InkEngine.AiMenuKind kind, AiActionId fallback)
        => AiRegistry.TryParseKey(raw, out var id) && AiRegistry.Allows(kind, id) ? id : fallback;
}
