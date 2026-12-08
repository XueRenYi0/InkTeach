// [职责] 手掌尺寸判定：手指基线自适应 + "多宽算手掌"。主界面与视频展台共用同一套。
// [测试] --palmerasetest（纯判定）、--doctest / --passtest 里的触摸路径

using System;

namespace InkEngine;

/// <summary>
/// 手掌判定器（2026-12-08 从 `DocCamSession` 抽出，供主界面共用）。
///
/// **为什么抽出来**：手掌擦原先只在视频展台里可用——判定、手指基线、宽触点阈值
/// 全塞在 `DocCamSession` 私有字段里。老师一关展台、直接在桌面批注，
/// 手掌落下去就只会被当成一根手指写字，永远擦不掉。把判定抽成无状态依赖的小类，
/// 主界面和展台才能共用**同一条**规则（避免两边各调一套、行为不一致）。
///
/// **判定规则**（参考 Ink-Canvas-Ultra 的 BoundsWidth / ThresholdValue）：
/// <list type="bullet">
/// <item>手指基线：&lt;45 逻辑像素的触点当作手指样本，用 EMA（0.75/0.25）学习这台屏的"指纹"；</item>
/// <item>手掌：≥75 逻辑像素（= Ultra 的 30 × 2.5），或明显大于本机基线（&gt;2.5 倍且 &gt;40）。</item>
/// </list>
///
/// **接触面积为 0 的屏（部分红外 / 驱动）必须直接禁用**——绝不按坐标猜：
/// 猜错一次就是"写字时手掌擦把字擦了"，比没有这个功能糟糕得多。
///
/// **误触保护不在这里**（那是调用方的事，因为要看的触发条件各不相同）：
/// 真正决定"这一下要不要当手掌擦"的还有两条，在 `DocCamSession` / `InkEngine` 里：
/// 笔压着屏幕时不擦、最近 500ms 有笔时不擦。
/// </summary>
internal sealed class PalmDetector
{
    /// <summary>这台屏的"手指基线"（逻辑像素）。0 = 还没学到。</summary>
    private float _fingerSizeLogical;

    /// <summary>上次打印判定日志的时刻（限流到 1 条/秒，避免刷爆日志）。</summary>
    private long _lastLogTick;

    /// <summary>当前学到的基线（自检 / 诊断用）。</summary>
    public float FingerSizeLogical => _fingerSizeLogical;

    /// <summary>把一次触点样本喂进来，返回"这一下算不算手掌"。</summary>
    /// <param name="touchSizePx">接触宽度（物理像素，来自 <c>ReadTouchSize</c>）。</param>
    /// <param name="dpi">当前 DPI 缩放。</param>
    /// <param name="tag">日志前缀（`[DocCam]` / `[手掌]`）。</param>
    public bool Feed(float touchSizePx, float dpi, string tag = "[手掌]")
    {
        float scale = MathF.Max(1f, dpi);
        float logical = touchSizePx / scale;
        if (logical <= 0f) return false;          // 没有面积信息 = 这台屏不支持，禁用

        float baseline = _fingerSizeLogical;
        if (logical < 45f)
        {
            // 手指样本：EMA 学基线。第一次直接用本次样本。
            _fingerSizeLogical = baseline <= 0f ? logical : baseline * 0.75f + logical * 0.25f;
            return false;
        }

        bool palm = IsPalmContact(logical, _fingerSizeLogical);
        long now = Environment.TickCount64;
        if (now - _lastLogTick >= 1000)
        {
            _lastLogTick = now;
            Console.WriteLine($"{tag} 宽触点 {logical:F0} 逻辑px（手指基线 {_fingerSizeLogical:F0}）→ {(palm ? "手掌擦" : "按手指处理")}");
        }
        return palm;
    }

    /// <summary>
    /// 纯判定：接触宽度（逻辑像素）是否按手掌处理。
    /// **这是唯一一处阈值定义**，主界面、展台、单元测试都调它。
    /// </summary>
    public static bool IsPalmContact(float logical, float baseline)
        => logical >= 75f || (baseline > 0f && logical > 40f && logical > baseline * 2.5f);

    /// <summary>换个屏幕 / 用户重新校准：清掉学到的基线。</summary>
    public void Reset() => _fingerSizeLogical = 0f;
}
