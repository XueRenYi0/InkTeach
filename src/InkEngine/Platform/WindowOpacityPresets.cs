namespace InkEngine;

/// <summary>
/// **悬浮工具条外框透明度**档表（用户 2026-11-25："加一个透明度设置"）。
/// 2026-12-31 群反馈起，批注栏、翻页条、缩放条（含对侧精简条）共用这一档，不分别调。
///
/// **档位表只在这一份**（引擎、界面、自检都读它）——本仓的老规矩：
/// 同一份名单写两处必漏一处。
///
/// 现在控制的是**悬浮批注栏外框透明度**：只调主工具条 / 副栏 / 退出尾按钮的卡片外框
/// （底、投影、描边、凹槽）的透明度，**不淡化笔迹、图标与文字**；低透明度下界面会给
/// 图标与文字加自适应对比度光晕，保证深浅背景都清晰。覆盖层根视觉恒为 100% 不透明，
/// 系统湿墨轨迹也不会跟着变透明。命中测试、书写、穿透都不受影响。
///
/// 为什么放 public 而不是 internal：InkUi 是**独立程序集**，界面要用同一份档表
/// 算"下一档"和显示百分比（同 `UiScalePresets` 的做法）。
/// </summary>
public static class WindowOpacityPresets
{
    /// <summary>七档：不透明 / 85% / 70% / 55% / 40% / 20% / 0%（0% = 纯悬浮无框透明）。</summary>
    public static readonly float[] Tiers = { 1f, 0.85f, 0.70f, 0.55f, 0.40f, 0.20f, 0f };

    /// <summary>外框淡了以后，图标与文字光晕的强度（0 = 不画；外框 ≤40% 时满强度）。界面和引擎的条共用。</summary>
    public static float HaloStrength(float opacity)
        => opacity < 0.99f ? System.Math.Clamp((1f - opacity) / 0.6f, 0f, 1f) : 0f;

    /// <summary>吸附到最近档（配置里手改过的怪值 / 旧版残留值不会产生"不存在"的档）。</summary>
    public static float Snap(float v)
    {
        if (float.IsNaN(v)) return Tiers[0];
        float best = Tiers[0], bd = float.MaxValue;
        foreach (var t in Tiers)
        {
            float d = System.MathF.Abs(t - v);
            if (d < bd) { bd = d; best = t; }
        }
        return best;
    }

    /// <summary>下一档（设置页"点一下换一档"的循环；到顶回头）。</summary>
    public static float Next(float v)
    {
        int i = System.Array.IndexOf(Tiers, Snap(v));
        return Tiers[(i + 1) % Tiers.Length];
    }

    /// <summary>存进配置的字符串：**不透明档不写项**（只写和默认不一样的那份的老规矩）。</summary>
    public static string StoreValue(float v)
    {
        v = Snap(v);
        return v >= 0.995f
            ? null
            : v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }
}
