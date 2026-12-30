// [职责] AI 独立模块底座单测：AiHttpClient 请求体/关思考/JSON 抽取、AiRegistry 与记忆状态持久化、选中条 ClassIn 式 AI 拆分按钮几何与命中。
// [测试] --unittest Ai

using System.Collections.Generic;
using System.IO;
using InkEngine;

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
}
