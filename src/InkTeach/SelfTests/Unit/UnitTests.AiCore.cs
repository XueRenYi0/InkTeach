// [职责] AI 独立模块底座单测：AiHttpClient 请求体/关思考/JSON 抽取、AiRegistry 与记忆状态持久化、选中条 ClassIn 式 AI 拆分按钮几何与命中。
// [测试] --unittest Ai

using System.Collections.Generic;
using System.IO;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsAiCore
{
    public static void AiHttpClient_BuildChatBody_ThinkingAndJsonExtract()
    {
        var ds = new OcrClient.OcrConfig
        {
            BaseUrl = "https://api.deepseek.com",
            Key = "sk-test",
            Model = "deepseek-flash",
            Thinking = "auto",
        };
        string dsBody = AiHttpClient.BuildChatBody(ds, "sys", "hello", null, 0, 1200);
        Check.True(dsBody.Contains("\"thinking\":{\"type\":\"disabled\"}"),
            "DeepSeek auto 模式应自动追加关思考字段");

        var zhipu = new OcrClient.OcrConfig
        {
            BaseUrl = "https://open.bigmodel.cn/api/paas/v4",
            Key = "sk-test",
            Model = "glm-4.5v",
            Thinking = "auto",
        };
        string zpBody = AiHttpClient.BuildChatBody(zhipu, "sys", "hello", null, 0, 1200);
        Check.True(zpBody.Contains("\"thinking\":{\"type\":\"disabled\"}"),
            "智谱 auto 模式应自动追加关思考字段");

        var qwen = new OcrClient.OcrConfig
        {
            BaseUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1",
            Key = "sk-test",
            Model = "qwen3.5-ocr",
            Thinking = "auto",
        };
        string qwenBody = AiHttpClient.BuildChatBody(qwen, null, "ocr", new byte[] { 1, 2, 3 }, 0, 2400);
        Check.True(!qwenBody.Contains("\"thinking\""),
            "阿里百炼 auto 模式不应附加 thinking 字段");
        Check.True(qwenBody.Contains("data:image/png;base64,AQID"),
            "多模态图片应正确 base64 编码");

        var low = new OcrClient.OcrConfig
        {
            BaseUrl = "https://api.example.com/v1",
            Key = "sk-test",
            Model = "m",
            Thinking = "low",
        };
        string lowBody = AiHttpClient.BuildChatBody(low, null, "x", null, 0.2, 512);
        Check.True(lowBody.Contains("\"reasoning_effort\":\"low\""),
            "Thinking=low 应输出 reasoning_effort:low");

        string extracted = AiHttpClient.ExtractJson("前导说明\n```json\n{\"kind\":\"functions\",\"a\":1}\n```\n尾部说明");
        Check.Equal("{\"kind\":\"functions\",\"a\":1}", extracted);

        // 预置百炼默认模型应已更新为 qwen3.5-ocr
        bool foundDash = false;
        foreach (var p in OcrProviders.Presets)
        {
            if (p.Id == "dashscope")
            {
                foundDash = true;
                Check.Equal("qwen3.5-ocr", p.DefaultModel);
            }
        }
        Check.True(foundDash, "应存在 dashscope 预置");
    }

    public static void AiRegistry_StateMemory_AndPersistenceRoundTrip()
    {
        var prefs = new Dictionary<string, string>();
        string GetPref(string k) => prefs.TryGetValue(k, out var v) ? v : null;
        void SetPref(string k, string v)
        {
            if (v == null) prefs.Remove(k);
            else prefs[k] = v;
        }

        var st = new AiSelectionState();
        st.Bind(GetPref, SetPref);
        Check.Equal(AiActionId.RecognizeText, st.GetActive(InkEngine.InkEngine.AiMenuKind.Hand));
        Check.Equal(AiActionId.RecognizeCard, st.GetActive(InkEngine.InkEngine.AiMenuKind.Image));
        Check.Equal(AiActionId.RecognizePlot, st.GetActive(InkEngine.InkEngine.AiMenuKind.PlotOnly));

        // 切到手写作图 → 写入偏好且手写/图片互不干扰
        Check.True(st.SetActive(InkEngine.InkEngine.AiMenuKind.Hand, AiActionId.RecognizePlot),
            "手写切到识别作图应返回 changed=true");
        Check.Equal("plot", GetPref(AiSelectionState.HandPrefKey));
        Check.Equal(AiActionId.RecognizeCard, st.GetActive(InkEngine.InkEngine.AiMenuKind.Image));

        // 图片切到作图
        Check.True(st.SetActive(InkEngine.InkEngine.AiMenuKind.Image, AiActionId.RecognizePlot),
            "图片切到识别作图应返回 changed=true");
        Check.Equal("plot", GetPref(AiSelectionState.ImagePrefKey));

        // 拒绝非法跨表面动作
        Check.True(!st.SetActive(InkEngine.InkEngine.AiMenuKind.Hand, AiActionId.RecognizeCard),
            "手写表面不应接受 RecognizeCard");

        // 新建实例从 prefs 重新加载应恢复记忆
        var st2 = new AiSelectionState();
        st2.Bind(GetPref, SetPref);
        Check.Equal(AiActionId.RecognizePlot, st2.GetActive(InkEngine.InkEngine.AiMenuKind.Hand));
        Check.Equal(AiActionId.RecognizePlot, st2.GetActive(InkEngine.InkEngine.AiMenuKind.Image));

        // 切回默认项应清除落盘键
        Check.True(st2.SetActive(InkEngine.InkEngine.AiMenuKind.Hand, AiActionId.RecognizeText));
        Check.True(!prefs.ContainsKey(AiSelectionState.HandPrefKey),
            "切回默认项后应删除偏好键，遵循默认不落盘规范");

        // 真正的 InkSettings 落盘往返（写 settings.json -> 重新读 ui 段 -> Bind 恢复）
        string oldPath = InkSettings.PathOverride;
        string dir = Path.Combine(SelfTestTemp.Root, "ai-core-ut-" + System.Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(dir);
            InkSettings.PathOverride = Path.Combine(dir, "settings.json");
            var diskPrefs = new Dictionary<string, string>
            {
                [AiSelectionState.HandPrefKey] = "plot",
                [AiSelectionState.ImagePrefKey] = "plot",
            };
            bool saved = InkSettings.TrySave(KeyMap.Default(), diskPrefs, null, out string err);
            Check.True(saved && File.Exists(InkSettings.PathOverride), "AI 动作偏好写盘失败：" + err);
            string text = File.ReadAllText(InkSettings.PathOverride);
            Check.True(text.Contains("\"ai.action.hand\": \"plot\"")
                       && text.Contains("\"ai.action.image\": \"plot\""),
                "settings.json 应包含 ai.action.* 键");

            var reloaded = new Dictionary<string, string>();
            InkSettings.LoadUiPrefs(reloaded);
            var fromDisk = new AiSelectionState();
            fromDisk.Bind(k => reloaded.TryGetValue(k, out var v) ? v : null,
                (k, v) => { if (v == null) reloaded.Remove(k); else reloaded[k] = v; });
            Check.Equal(AiActionId.RecognizePlot,
                fromDisk.GetActive(InkEngine.InkEngine.AiMenuKind.Hand));
            Check.Equal(AiActionId.RecognizePlot,
                fromDisk.GetActive(InkEngine.InkEngine.AiMenuKind.Image));

            fromDisk.SetActive(InkEngine.InkEngine.AiMenuKind.Hand, AiActionId.RecognizeText);
            Check.True(!reloaded.ContainsKey(AiSelectionState.HandPrefKey),
                "恢复默认动作后内存偏好应删键");
        }
        finally
        {
            InkSettings.PathOverride = oldPath;
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch { /* 有意忽略：清理临时测试目录失败不影响断言结果（ADR-005 D5） */ }
        }
    }

    public static void SelectionHandles_AiSplitButton_GeometryAndHitTest()
    {
        var sel = new RectF { MinX = 300, MinY = 200, MaxX = 500, MaxY = 300 };
        var vis = new RectF { MinX = 0, MinY = 0, MaxX = 1920, MaxY = 1080 };
        float dpi = 1.5f;

        // 含 AI 的条比等格数无 AI 条宽出 14dp * dpi（54 - 40 = 14）
        var barNormal = SelectionHandles.BarRect(sel, dpi, vis, SelBarSurface.Normal);
        int aiIdx = SelectionHandles.BarIndexOf(SelBarButton.Ai, SelBarSurface.Normal);
        Check.True(aiIdx >= 0, "Normal 表面应包含 AI 按钮");

        var aiBtn = SelectionHandles.BarButtonRectIn(barNormal, aiIdx, dpi, SelBarSurface.Normal);
        Check.Near(SelectionHandles.BarButtonWidthFor(SelBarButton.Ai) * dpi, aiBtn.MaxX - aiBtn.MinX, 0.05f);
        Check.Near(SelectionHandles.BarButtonWidthFor(SelBarButton.Copy) * dpi,
            SelectionHandles.BarButtonRectIn(barNormal, 0, dpi, SelBarSurface.Normal).MaxX
                - SelectionHandles.BarButtonRectIn(barNormal, 0, dpi, SelBarSurface.Normal).MinX, 0.05f);

        SelectionHandles.AiSplitParts(aiBtn, dpi, out var mainPart, out var arrowPart);
        Check.True(mainPart.MaxX <= arrowPart.MinX + 0.01f, "左主区与右箭头区不得重叠");
        Check.True(mainPart.MaxX - mainPart.MinX > arrowPart.MaxX - arrowPart.MinX,
            "左主动作区应宽于右箭头区");

        // 命中测试：左区与右区中心都命中 aiIdx，且分别落在 mainPart / arrowPart 内
        float mx = (mainPart.MinX + mainPart.MaxX) * 0.5f;
        float my = (mainPart.MinY + mainPart.MaxY) * 0.5f;
        float ax = (arrowPart.MinX + arrowPart.MaxX) * 0.5f;
        float ay = (arrowPart.MinY + arrowPart.MaxY) * 0.5f;
        Check.Equal(aiIdx, SelectionHandles.BarButtonAtIn(mx, my, barNormal, dpi, SelBarSurface.Normal));
        Check.Equal(aiIdx, SelectionHandles.BarButtonAtIn(ax, ay, barNormal, dpi, SelBarSurface.Normal));
        Check.True(mainPart.Contains(mx, my) && !arrowPart.Contains(mx, my), "左中点应只命中左主区");
        Check.True(arrowPart.Contains(ax, ay) && !mainPart.Contains(ax, ay), "右中点应只命中右箭头区");

        // 不含 AI 的图形条：与原 count 重载宽度完全一致
        var barShape = SelectionHandles.BarRect(sel, dpi, vis, SelBarSurface.Shape);
        var barShapeCount = SelectionHandles.BarRect(sel, dpi, vis, SelectionHandles.BarButtonCountFor(SelBarSurface.Shape));
        Check.Near(barShapeCount.MaxX - barShapeCount.MinX, barShape.MaxX - barShape.MinX, 0.05f);
    }

    public static void AiPlotMapper_Functions_Conics_Solids_Planes_MapToNativeV11()
    {
        var box = new RectF { MinX = 200f, MinY = 100f, MaxX = 1100f, MaxY = 740f };
        var ink = new Color4(0.12f, 0.14f, 0.18f, 1f);

        // 1) 含单参非 a 函数：自动映射主参数到 a，接入原生 CustomFuncParamA
        var fnSpec = new PlotSpec { Kind = "functions", XMin = -4f, XMax = 4f, Title = "含参二次" };
        fnSpec.Params["k"] = 2.5;
        fnSpec.Series.Add(new PlotSeries { Expr = "y = k*x^2 - 2*x + 1" });
        var fnStrokes = AiPlotMapper.BuildStrokes(fnSpec, box, 1f, ink);
        Check.Equal(1, fnStrokes.Count);
        Check.Equal(StrokeKind.CustomFunc, fnStrokes[0].Kind);
        Check.True(fnStrokes[0].ShowAxes && fnStrokes[0].FuncShowFormula, "函数应自带坐标系和解析式");
        Check.Near(2.5f, fnStrokes[0].CustomFuncParamA, 0.01f);
        Check.True(ElemFuncCustom.Validate(fnStrokes[0].CustomFuncExpr, out _), "映射后的表达式应通过 CustomFunc 校验");

        // 2) 同坐标系多条曲线：共享原点与单位格距，仅首条画坐标系
        var multiSpec = new PlotSpec { Kind = "functions", XMin = -5f, XMax = 5f };
        multiSpec.Series.Add(new PlotSeries { Expr = "x^2" });
        multiSpec.Series.Add(new PlotSeries { Expr = "2*x+1" });
        var multi = AiPlotMapper.BuildStrokes(multiSpec, box, 1f, ink);
        Check.Equal(2, multi.Count);
        Check.True(multi[0].ShowAxes && !multi[1].ShowAxes, "同系多曲线仅首条开坐标系");
        Check.Near(multi[0].Points[0].X, multi[1].Points[0].X, 0.01f);
        Check.Near(multi[0].Points[0].Y, multi[1].Points[0].Y, 0.01f);
        Check.Near(multi[0].FuncUnitLocal, multi[1].FuncUnitLocal, 0.01f);

        // 3) 分段函数：每段转为共享坐标系的原生 CustomFunc
        var pwSpec = new PlotSpec { Kind = "functions", XMin = -4f, XMax = 4f };
        var pwSeries = new PlotSeries();
        pwSeries.Pieces.Add(new PlotPiece { Expr = "2^x", MinX = 0f });
        pwSeries.Pieces.Add(new PlotPiece { Expr = "x^2", MaxX = 0f });
        pwSpec.Series.Add(pwSeries);
        var pw = AiPlotMapper.BuildStrokes(pwSpec, box, 1f, ink);
        Check.Equal(2, pw.Count);
        Check.Equal(StrokeKind.CustomFunc, pw[0].Kind);
        Check.Equal(StrokeKind.CustomFunc, pw[1].Kind);

        // 4) 圆锥曲线：圆 → Circle (PlaneGeom2)，椭圆/双曲线/抛物线 → 原生对象
        var circleSpec = new PlotSpec { Kind = "conic", Conic = new PlotConic { Type = "ellipse", A = 3f, B = 3f } };
        var circle = AiPlotMapper.BuildStrokes(circleSpec, box, 1f, ink);
        Check.Equal(1, circle.Count);
        Check.Equal(StrokeKind.Circle, circle[0].Kind);
        Check.True(circle[0].FuncShowAreaRect, "圆应启用 PlaneGeom2 schema");

        var ellSpec = new PlotSpec { Kind = "conic", Conic = new PlotConic { Type = "ellipse", A = 4f, B = 2f } };
        Check.Equal(StrokeKind.ConicEllipse, AiPlotMapper.BuildStrokes(ellSpec, box, 1f, ink)[0].Kind);

        var hypSpec = new PlotSpec { Kind = "conic", Conic = new PlotConic { Type = "hyperbola", A = 3f, B = 2f, Axis = "x" } };
        var hyp = AiPlotMapper.BuildStrokes(hypSpec, box, 1f, ink)[0];
        Check.Equal(StrokeKind.Hyperbola, hyp.Kind);
        Check.True(hyp.ShowAxes && hyp.ShowAsymptotes, "双曲线应带坐标系和渐近线");

        var parSpec = new PlotSpec { Kind = "conic", Conic = new PlotConic { Type = "parabola", A = 2f, Axis = "up" } };
        var par = AiPlotMapper.BuildStrokes(parSpec, box, 1f, ink)[0];
        Check.Equal(StrokeKind.Parabola, par.Kind);
        Check.Equal(CurveAxis.OpenUp, par.CurveAxis);

        // 5) 立体几何：全部走原生 Solid2（FuncShowAreaRect=true）
        var cubeSpec = new PlotSpec { Kind = "solid", SolidType = "cube", Title = "正方体" };
        var cube = AiPlotMapper.BuildStrokes(cubeSpec, box, 1f, ink)[0];
        Check.Equal(StrokeKind.Cuboid, cube.Kind);
        Check.True(cube.FuncShowAreaRect && cube.TrigPeriods == 1, "正方体应启用 Solid2 schema");

        var pyrSpec = new PlotSpec { Kind = "solid", SolidType = "pyramid", SolidSides = 3, Title = "三棱锥" };
        var pyr = AiPlotMapper.BuildStrokes(pyrSpec, box, 1f, ink)[0];
        Check.Equal(StrokeKind.Pyramid, pyr.Kind);
        Check.Equal(3, pyr.PrismSides);

        var sphSpec = new PlotSpec { Kind = "solid", Title = "半径为2的球" };
        Check.Equal(StrokeKind.Sphere, AiPlotMapper.BuildStrokes(sphSpec, box, 1f, ink)[0].Kind);

        // 6) 平面几何：三角形走原生 PlaneGeom2 并保留直角几何比例
        var triSpec = new PlotSpec { Kind = "plane", PlaneType = "triangle", Figure = new FigureSpec() };
        triSpec.Figure.Points2D["A"] = new System.Numerics.Vector2(0, 0);
        triSpec.Figure.Points2D["B"] = new System.Numerics.Vector2(4, 0);
        triSpec.Figure.Points2D["C"] = new System.Numerics.Vector2(0, 3);
        var tri = AiPlotMapper.BuildStrokes(triSpec, box, 1f, ink)[0];
        Check.Equal(StrokeKind.Triangle, tri.Kind);
        Check.True(tri.FuncShowAreaRect, "三角形应启用 PlaneGeom2 schema");
        Check.Equal(3, tri.Points.Count);
    }

    public static void D2dMathEngine_ParsesAndMeasuresHighSchoolFormulas_ZeroPlugin()
    {
        // AI 现为原生内置，无需外部 plugins\ai 子进程
        Check.True(PluginHost.Shared.IsInstalled("ai"), "AI 应为原生内置能力，无需独立插件");

        string[] samples =
        {
            @"\frac{-b \pm \sqrt{b^2 - 4ac}}{2a}",
            @"\sqrt[3]{x^2 + 1}",
            @"\sum_{i=1}^{n} a_i = \frac{n(a_1+a_n)}{2}",
            @"\int_{0}^{\pi} \sin x \, dx = 2",
            @"\lim_{x \to 0} \frac{\sin x}{x} = 1",
            @"\vec{AB} \cdot \vec{AC} = |\vec{AB}||\vec{AC}|\cos\theta",
            @"f(x) = \begin{cases} 2^x, & x \ge 0 \\ x^2, & x < 0 \end{cases}",
            @"\left( \frac{x}{a} \right)^2 + \left( \frac{y}{b} \right)^2 = 1",
            @"\begin{pmatrix} 1 & 2 \\ 3 & 4 \end{pmatrix}",
            @"\overline{AB} \parallel \overline{CD}, \angle ABC = 90^\circ",
        };
        foreach (string latex in samples)
        {
            var box = D2dMathEngine.Measure(latex, 18f);
            Check.True(box != null && box.Width > 8f && box.Height > 10f && box.Ascent > 0f,
                $"纯 D2D 公式引擎应能解析并测量：{latex}");
        }

        // 畸形公式不抛异常、不死循环
        var malformed = D2dMathEngine.Measure(@"\frac{1}{ + \sqrt{ \left( x", 18f);
        Check.True(malformed != null && malformed.Width > 0f, "不完整 LaTeX 应容错返回有效布局");

        // 分式高度应显著大于普通单行文本高度（真正二维排版）
        var plain = D2dMathEngine.Measure("x + 1", 18f);
        var frac = D2dMathEngine.Measure(@"\frac{x+1}{x-1}", 18f);
        Check.True(frac.Height > plain.Height * 1.4f, "分式应具备二维上下结构高度");
    }

    public static void AiTeachingClient_FigureCrop_Variants_AndStepHint()
    {
        // 1) 提取 0..1 与 0..1000 配图标记并剥离标记文本
        string raw = "1. 如图，在三角形ABC中求面积。\n[FIG: 0.50, 0.20, 0.90, 0.80]\n2. 如图求函数值。\n[FIG: 100, 500, 400, 900]";
        var boxes = AiTeachingClient.ExtractFigureBoxes(raw, out string cleaned);
        Check.Equal(2, boxes.Count);
        Check.True(!cleaned.Contains("FIG"), "清洗后的题干不应残留 [FIG:...] 标记");
        Check.Near(0.50f, boxes[0].X0, 0.001f);
        Check.Near(0.10f, boxes[1].X0, 0.001f);
        Check.Near(0.90f, boxes[1].Y1, 0.001f);

        // 2) 纯内存 BGRA 像素裁切（验证颜色和尺寸正确、零 GDI+/Skia）
        int w = 100, h = 100;
        byte[] bgra = new byte[w * h * 4];
        for (int y = 20; y < 80; y++)
            for (int x = 50; x < 90; x++)
            {
                int idx = (y * w + x) * 4;
                bgra[idx + 0] = 0x11;
                bgra[idx + 1] = 0x22;
                bgra[idx + 2] = 0xCC;
                bgra[idx + 3] = 0xFF;
            }
        var srcImg = ImageData.AdoptPremultiplied(w, h, bgra);
        var cropped = AiTeachingClient.CropFigure(srcImg, boxes[0]);
        Check.True(cropped != null && cropped.Width >= 40 && cropped.Height >= 60,
            "配图裁切应返回合法 ImageData");
        int mid = ((cropped.Height / 2) * cropped.Width + (cropped.Width / 2)) * 4;
        Check.Equal((byte)0xCC, cropped.Bgra[mid + 2]);

        // 3) 变式题与分步讲题 JSON 解析
        string varJson = "```json\n{\"title\":\"二次函数变式\",\"items\":[{\"stem\":\"变式1：$y=x^2-2x$\",\"answer\":\"$(1,-1)$\",\"analysis\":\"配方\"},{\"stem\":\"变式2\",\"answer\":\"2\",\"analysis\":\"代入\"}]}\n```";
        var vr = AiTeachingClient.ParseTeachingResponse(varJson, new AiTeachingClient.TeachingResult());
        Check.True(vr.Ok && vr.Items.Count == 2 && vr.Title == "二次函数变式",
            "应解析出 2 道变式题");

        // 4) 注册表扩展后：图片和文本框/题卡均支持变式题与分步讲题，且文本框可记忆偏好
        Check.True(AiRegistry.Allows(InkEngine.InkEngine.AiMenuKind.Image, AiActionId.VariantQuestion),
            "图片菜单应包含变式题");
        Check.True(AiRegistry.Allows(InkEngine.InkEngine.AiMenuKind.Image, AiActionId.StepHint),
            "图片菜单应包含分步讲题");
        Check.True(AiRegistry.Allows(InkEngine.InkEngine.AiMenuKind.PlotOnly, AiActionId.VariantQuestion),
            "题卡/文本框菜单应包含变式题");
        Check.True(AiRegistry.Allows(InkEngine.InkEngine.AiMenuKind.PlotOnly, AiActionId.StepHint),
            "题卡/文本框菜单应包含分步讲题");

        var prefs = new Dictionary<string, string>();
        var st = new AiSelectionState();
        st.Bind(k => prefs.TryGetValue(k, out var v) ? v : null,
                (k, v) => { if (v == null) prefs.Remove(k); else prefs[k] = v; });
        Check.True(st.SetActive(InkEngine.InkEngine.AiMenuKind.PlotOnly, AiActionId.VariantQuestion));
        Check.Equal("variant", prefs[AiSelectionState.TextPrefKey]);
    }
}
