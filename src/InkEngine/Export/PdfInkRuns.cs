// [职责] PDF 矢量笔迹的“可见点段”：按像素橡皮擦区间切段（参数 = 点序号）。
// [测试] --pdftest

namespace InkEngine;

internal static class PdfInkRuns
{
    /// <summary>
    /// 没被像素橡皮擦掉的连续点段。参数 = 点序号；边界上保留端点，
    /// 这样擦出来的断口不会比屏幕上多留一截。
    /// </summary>
    public static List<(int start, int end)> Visible(Stroke s)
    {
        int n = s.Points.Count;
        var runs = new List<(int start, int end)>();
        if (n == 0) return runs;
        if (s.Erased.Count == 0)
        {
            runs.Add((0, n - 1));
            return runs;
        }

        int runStart = -1;
        for (int i = 0; i < n; i++)
        {
            bool hidden = false;
            for (int e = 0; e < s.Erased.Count; e++)
            {
                var (a, b) = s.Erased[e];
                if (i > a + 1e-4f && i < b - 1e-4f) { hidden = true; break; }
            }
            if (!hidden)
            {
                if (runStart < 0) runStart = i;
            }
            else if (runStart >= 0)
            {
                runs.Add((runStart, i - 1));
                runStart = -1;
            }
        }
        if (runStart >= 0) runs.Add((runStart, n - 1));
        return runs;
    }
}
