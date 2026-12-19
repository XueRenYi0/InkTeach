// [职责] 白板/文档拖页的纯数学夹紧判据：位移阈值、横向解锁倍率、惯性停轴判定。
// [测试] --doctest / --touchtest / --unittest

using System;

namespace InkEngine;

internal static class BoardPanBounds
{
    public const float PanEpsilon = 0.01f;
    public const float FlingEpsilon = 1e-4f;
    public const float HorizontalUnlockScale = 1.0005f;

    public static bool IsSubpixel(float dx, float dy) =>
        MathF.Abs(dx) < PanEpsilon && MathF.Abs(dy) < PanEpsilon;

    public static bool CanPanY(float dy) => MathF.Abs(dy) >= PanEpsilon;

    public static bool HorizontalAllowed(float viewScale) =>
        viewScale > HorizontalUnlockScale;

    public static bool CanPanX(float dx, float viewScale) =>
        HorizontalAllowed(viewScale) && MathF.Abs(dx) >= PanEpsilon;

    public static bool IsFlingStepZero(float stepX, float stepY) =>
        MathF.Abs(stepX) < FlingEpsilon && MathF.Abs(stepY) < FlingEpsilon;

    public static bool AxisClampStopped(float before, float after, float delta, bool allowed) =>
        !allowed || (MathF.Abs(delta) > FlingEpsilon && MathF.Abs(after - before) < PanEpsilon);
}
