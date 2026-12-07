// [职责] 展台底栏的图标出口：优先走宿主统一图标表（IconAtlas），只补上游没有的几张。
// [测试] --doccamshow 各状态出图检查

using System.Numerics;
using Vortice;
using Vortice.Direct2D1;

namespace InkEngine;

/// <summary>
/// 展台图标（2026-12-06 二版）。
///
/// **一套图标**：除了下面 <see cref="Builtin"/> 里这几张上游图标库没有的，
/// 全部转给宿主注入的 `IconAtlas`（24×24、Fluent UI、1.5 描边）。
/// 上一版这里手画了 15×13 网格、1.65 描边的一整套，和主程序并排看得出粗细不一致。
///
/// 保留自绘的四张，理由和 IconAtlas 里自绘平行四边形一样：
/// Fluent 没有"暂停（冻结）""对比教学""定时拍照"这几个专名，硬凑一个意思会跑偏。
/// 画法统一按 24 网格、1.5 描边，混在主图标里看不出是谁画的。
/// </summary>
internal static class DocCamIcons
{
    private static readonly HashSet<string> Builtin = new(StringComparer.Ordinal)
    {
        "freeze", "timer", "compare", "exit", "save",
    };

    /// <summary>在 (cx, cy) 处画一个图标；sc 是界面缩放。</summary>
    public static void Draw(ID2D1DeviceContext ctx, string iconKey, float cx, float cy, float sc, ID2D1Brush brush)
    {
        float size = 22f * sc;
        if (!Builtin.Contains(iconKey) && DocCamIconHook.Painter != null)
        {
            DocCamIconHook.Painter(ctx, Map(iconKey), cx - size * 0.5f, cy - size * 0.5f, size, brush);
            return;
        }
        DrawBuiltin(ctx, iconKey, cx, cy, size, brush);
    }

    /// <summary>展台叫法和主图标表叫法的对照。</summary>
    private static string Map(string key) => key switch
    {
        "min" => "lineWeight",
        "album" => "image",
        "hand" => "handRight",
        "handui" => "handRight",
        "select" => "mdiSelection",
        "snap" => "camera",
        "cam_badge" => "camera",
        "arrow" => "arrowRight",
        "oval" => "oval",
        "expand" => "chevronUp",
        "collapse" => "chevronDown",
        _ => key,
    };

    private static void DrawBuiltin(ID2D1DeviceContext ctx, string key, float cx, float cy, float size, ID2D1Brush brush)
    {
        float k = size / 24f;
        float x = cx - 12f * k, y = cy - 12f * k;
        float sw = 1.5f * k;

        switch (key)
        {
            case "freeze":
                // 两根竖条（暂停）＝冻结画面，比雪花更直白
                ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(x + 8f * k, y + 5f * k, x + 11f * k, y + 19f * k), 1.2f * k, 1.2f * k), brush);
                ctx.FillRoundedRectangle(new RoundedRectangle(new RawRectF(x + 13f * k, y + 5f * k, x + 16f * k, y + 19f * k), 1.2f * k, 1.2f * k), brush);
                break;

            case "timer":
                ctx.DrawEllipse(new Ellipse(new Vector2(cx, y + 13.5f * k), 7.2f * k, 7.2f * k), brush, sw);
                ctx.DrawLine(new Vector2(x + 9f * k, y + 2.6f * k), new Vector2(x + 15f * k, y + 2.6f * k), brush, sw);
                ctx.DrawLine(new Vector2(cx, y + 2.6f * k), new Vector2(cx, y + 6.3f * k), brush, sw);
                ctx.DrawLine(new Vector2(cx, y + 13.5f * k), new Vector2(cx, y + 9.5f * k), brush, sw);
                ctx.DrawLine(new Vector2(cx, y + 13.5f * k), new Vector2(x + 15.6f * k, y + 15.2f * k), brush, sw);
                break;

            case "compare":
                // 左右两块并排＝对比教学
                ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(x + 3f * k, y + 5.5f * k, x + 11f * k, y + 18.5f * k), 1.6f * k, 1.6f * k), brush, sw);
                ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(x + 13f * k, y + 5.5f * k, x + 21f * k, y + 18.5f * k), 1.6f * k, 1.6f * k), brush, sw);
                break;

            case "save":
                // 软盘：外框 + 上方滑片 + 下方标签（2026-12-07 底栏「保存」）
                ctx.DrawRoundedRectangle(new RoundedRectangle(new RawRectF(x + 3.5f * k, y + 3.5f * k, x + 20.5f * k, y + 20.5f * k), 2f * k, 2f * k), brush, sw);
                ctx.DrawRectangle(new RawRectF(x + 8f * k, y + 3.5f * k, x + 16f * k, y + 9.5f * k), brush, sw);
                ctx.DrawRectangle(new RawRectF(x + 7.5f * k, y + 13f * k, x + 16.5f * k, y + 20.5f * k), brush, sw);
                break;

            case "exit":
                // 向左的箭头＝退出展台回白板
                ctx.DrawLine(new Vector2(x + 19f * k, y + 12f * k), new Vector2(x + 7f * k, y + 12f * k), brush, sw);
                ctx.DrawLine(new Vector2(x + 11.5f * k, y + 7.5f * k), new Vector2(x + 7f * k, y + 12f * k), brush, sw);
                ctx.DrawLine(new Vector2(x + 7f * k, y + 12f * k), new Vector2(x + 11.5f * k, y + 16.5f * k), brush, sw);
                break;

            default:
                // 没有注入宿主图标表时的兜底：画一个圆点，总比空白好定位
                ctx.FillEllipse(new Ellipse(new Vector2(cx, cy), 3f * k, 3f * k), brush);
                break;
        }
    }
}
