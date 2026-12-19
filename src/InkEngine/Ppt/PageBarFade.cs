// [职责] 翻页/缩放条待机半透明的纯状态机（42% 待机、淡入 120ms、淡出 240ms、悬停停留 1.2s、点击停留 2.0s）。
// [测试] --unittest PageBarFade_IdleAlphaHoverTapHoldAndZeroFpsSteady

namespace InkEngine;

internal sealed class PageBarFade
{
    public const float IdleAlpha = 0.42f;
    public const float SolidAlpha = 1.0f;
    public const double FadeInMs = 120.0;
    public const double FadeOutMs = 240.0;
    public const double HoverHoldMs = 1200.0;
    public const double TapHoldMs = 2000.0;

    /// <summary>引擎进程级实例（ADR-005 D3：不往 InkEngine 叠私有字段）。</summary>
    internal static readonly PageBarFade Host = new();

    private float _alpha = SolidAlpha;
    private double _lastMs = -1;
    private double _holdUntilMs;

    public float Alpha => _alpha;
    public bool IsAnimating { get; private set; }

    public void NotifyInteraction(double nowMs, bool fromTap)
    {
        double hold = nowMs + (fromTap ? TapHoldMs : HoverHoldMs);
        if (hold > _holdUntilMs) _holdUntilMs = hold;
    }

    public void ResetSolid(double nowMs)
    {
        _alpha = SolidAlpha;
        _lastMs = nowMs;
        _holdUntilMs = nowMs;
        IsAnimating = false;
    }

    public float Step(double nowMs, bool enabled, bool keepSolid)
    {
        if (!enabled)
        {
            _alpha = SolidAlpha;
            _lastMs = nowMs;
            IsAnimating = false;
            return _alpha;
        }
        bool wantSolid = keepSolid || nowMs < _holdUntilMs;
        float target = wantSolid ? SolidAlpha : IdleAlpha;
        if (_lastMs < 0) _lastMs = nowMs;
        double dt = Math.Clamp(nowMs - _lastMs, 0.0, 100.0);
        _lastMs = nowMs;

        float diff = target - _alpha;
        if (MathF.Abs(diff) <= 0.004f)
        {
            _alpha = target;
            IsAnimating = false;
            return _alpha;
        }
        double dur = diff > 0 ? FadeInMs : FadeOutMs;
        float step = (float)(dt / dur) * (SolidAlpha - IdleAlpha);
        _alpha = diff > 0 ? MathF.Min(target, _alpha + step) : MathF.Max(target, _alpha - step);
        IsAnimating = MathF.Abs(target - _alpha) > 0.004f;
        return _alpha;
    }

    /// <summary>主循环空闲等待时间（ms）：0 = 稳态无需唤醒（0 FPS）；>0 = 等停留期满后唤醒淡出。</summary>
    public int WaitMs(double nowMs, bool enabled, bool keepSolid)
    {
        if (!enabled || keepSolid || IsAnimating) return 0;
        if (_alpha <= IdleAlpha + 0.004f) return 0;
        double remain = _holdUntilMs - nowMs;
        if (remain <= 0) return 1;
        return (int)Math.Min(5000, Math.Ceiling(remain));
    }
}
