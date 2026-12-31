using System.IO.Compression;
using InkEngine;

namespace InkTeach;

/// <summary>
/// PPT 联动的纯逻辑：原生 CLSID 识别、IDispatch 参数倒序、按页文件的"有没有"判断。
/// 不碰 COM、不开放映——真机那条路由 `--pptprobe` / 用户实测确认。
/// </summary>
internal static class UnitTestsPpt
{
    /// <summary>
    /// 微软 PowerPoint 原生 Application CLSID 必须**不看注册表**就认出来：
    /// WPS 劫持 `PowerPoint.Application` 后，按 ProgID 反查会得到 WPS 的 CLSID，
    /// 已开着的微软 PowerPoint 就认不出（症状：先开 WPS 再关、再开 PowerPoint 无翻页条）。
    /// </summary>
    [UnitTest]
    internal static void PptComSource_NativePowerPointMoniker_IsRecognized()
    {
        Check.True(PptComSource.IsAppMoniker(
            "!{91493441-5A91-11CF-8700-00AA0060263B}", out string progId),
            "原生 PowerPoint CLSID 没被认成 Application");
        Check.Equal("PowerPoint.Application", progId);

        // 大小写不敏感（moniker 字符串大小写由系统给，不可依赖）
        Check.True(PptComSource.IsAppMoniker(
            "!{91493441-5a91-11cf-8700-00aa0060263b}", out _),
            "原生 CLSID 小写形态没认出来");

        Check.True(!PptComSource.IsAppMoniker(
            "!{00000000-0000-0000-0000-000000000000}", out _),
            "无关 CLSID 被误认成 PPT Application");
    }

    /// <summary>
    /// IDispatch 的 `rgvarg` 是**倒序**：`GotoSlide(Index, ResetSlide)` 排进去时
    /// 第 0 个必须是 ResetSlide。排反了动画重置参数就丢（或不生效）。
    /// </summary>
    [UnitTest]
    internal static void ComLate_TwoArgOrder_IsReversed()
    {
        Check.Equal((7, 3), ComLate.ReverseTwoArgs(3, 7));
        Check.Equal((ComLate.MsoTrue, 5), ComLate.ReverseTwoArgs(5, ComLate.MsoTrue));
        Check.Equal(-1, ComLate.MsoTrue);
    }

    /// <summary>
    /// 空页翻页"零磁盘 IO"的前提：`HasPageFile` 必须准确回答"盘上有没有这一页"。
    /// 没有 → 翻页时跳过删除（不去碰慢盘 / 杀软扫描）。
    /// </summary>
    [UnitTest]
    internal static void PptStore_HasPageFile_TracksDisk()
    {
        string key = "ut-ppt-" + Guid.NewGuid().ToString("N");
        try
        {
            Check.True(!PptStore.HasPageFile(key, 256), "还没写过就说有文件");
            PptStore.SavePage(key, 256, new byte[] { 1, 2, 3 });
            Check.True(PptStore.HasPageFile(key, 256), "写完了还说没有文件");
            Check.True(!PptStore.HasPageFile(key, 257), "没写的页被误报有文件");
            PptStore.SavePage(key, 256, Array.Empty<byte>());   // 空 = 删除
            Check.True(!PptStore.HasPageFile(key, 256), "空页删除后文件还在");
        }
        finally
        {
            PptStore.DeleteAll(key);
            // 补丁 3 后 DeleteAll 会保留 identity/lineage/归档：测试临时键目录必须显式收掉。
            try { Directory.Delete(Path.Combine(PptStore.Root, key), recursive: true); }
            catch { /* 有意忽略：清理失败不影响结论 */ }
        }
    }

    /// <summary>写一份最小 pptx：每页一段文字，creationId 可省（模拟 WPS 不写的情况）。</summary>
    private static void WriteDeck(string path, bool withIds, params string[] slides)
    {
        File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        for (int i = 0; i < slides.Length; i++)
        {
            string id = withIds ? $"<p14:creationId xmlns:p14=\"m\" val=\"{slides[0].Length * 1000 + i}\"/>" : "";
            using var w = new StreamWriter(zip.CreateEntry($"ppt/slides/slide{i + 1}.xml").Open());
            w.Write($"<p:sld><a:t>{slides[i]}</a:t>{id}</p:sld>");
        }
    }

    /// <summary>
    /// 老师改一个字再保存：批注必须还在；真换成另一份同名课件：旧批注归档、不加载。
    /// 两种课件都测：带 creationId（PowerPoint）和不带（只靠没动过的页认）。
    /// </summary>
    [UnitTest]
    internal static void PptStore_Prepare_KeepsNotesWhenDeckIsEdited()
    {
        foreach (bool withIds in new[] { true, false })
        {
            string key = "ut-edit-" + Guid.NewGuid().ToString("N");
            string deck = Path.Combine(Path.GetTempPath(), key + ".pptx");
            try
            {
                WriteDeck(deck, withIds, "第一课", "例题一", "例题二", "小结");
                PptStore.SavePage(key, 256, new byte[] { 1, 2, 3 });
                Check.True(!PptStore.Prepare(key, deck), "首次绑定被当成换文件");

                WriteDeck(deck, withIds, "第一课", "例题一（改）", "例题二", "小结");
                Check.True(!PptStore.Prepare(key, deck), "改一页再保存被当成换文件");
                WriteDeck(deck, withIds, "第一课", "例题一（改）", "例题二（再改）", "小结");
                Check.True(!PptStore.Prepare(key, deck), "第二次改动被当成换文件");
                Check.True(PptStore.HasPageFile(key, 256), "改过课件后批注不见了");

                WriteDeck(deck, withIds, "另一门课的开头", "导入", "实验", "作业");
                Check.True(PptStore.Prepare(key, deck), "换成另一份课件没认出来");
                Check.True(!PptStore.HasPageFile(key, 256), "另一份课件读到了旧批注");
            }
            finally
            {
                PptStore.DeleteAll(key);
                // 补丁 3 后 DeleteAll 会保留 identity/lineage/归档：测试临时键目录必须显式收掉。
                try { Directory.Delete(Path.Combine(PptStore.Root, key), recursive: true); }
                catch { /* 有意忽略：清理失败不影响结论 */ }
                File.Delete(deck);
            }
        }
    }

    /// <summary>
    /// 批注文件被占用 / 损坏时：不许当成空页删掉；写新内容前先把原文件挪到一边。
    /// 清空只删批注本身，归档留着。
    /// </summary>
    [UnitTest]
    internal static void UnreadableNotes_AreNeverDeletedOrOverwritten()
    {
        string key = "ut-unreadable-" + Guid.NewGuid().ToString("N");
        var old = new byte[] { 1, 2, 3 };
        var fresh = new byte[] { 9, 9 };
        string Aside(string root) => Directory.GetDirectories(Path.Combine(root, key), "unreadable-*")
            .SelectMany(d => Directory.GetFiles(d)).Single();
        try
        {
            // PPT：一页解析失败 → 写新内容，旧字节在归档里，新字节在原位
            PptStore.SavePage(key, 256, old);
            PptStore.MarkUnreadable(key, 256);
            PptStore.SavePage(key, 256, fresh);
            Check.True(PptStore.LoadPage(key, 256).AsSpan().SequenceEqual(fresh), "新批注没写进去");
            Check.True(File.ReadAllBytes(Aside(PptStore.Root)).AsSpan().SequenceEqual(old), "旧批注没保住");
            PptStore.DeleteAll(key);
            Check.True(!PptStore.HasPageFile(key, 256), "清空后页还在");
            Check.True(File.Exists(Aside(PptStore.Root)), "清空把归档也删了");

            // 文档：同一套规则；读成功一次就解除保护
            DocStore.Save(key, old);
            DocStore.MarkUnreadable(key);
            DocStore.Delete(key);
            Check.True(DocStore.Load(key) == null, "清空后还读得到旧批注");
            Check.True(File.ReadAllBytes(Aside(DocStore.Root)).AsSpan().SequenceEqual(old), "旧批注没保住");
            DocStore.Save(key, fresh);
            DocStore.MarkUnreadable(key);
            Check.True(DocStore.Load(key) != null && !DocStore.IsUnreadable(key), "读回来后没解除保护");
        }
        finally
        {
            foreach (string root in new[] { PptStore.Root, DocStore.Root })
                try { Directory.Delete(Path.Combine(root, key), true); }
                catch { /* 有意忽略：清理失败不影响结论 */ }
        }
    }

    /// <summary>读一份笔记要分清三种结果：没有、读到、读不出来（文件被独占）。</summary>
    [UnitTest]
    internal static void NoteStore_Read_TellsMissingFromUnreadable()
    {
        string root = Path.Combine(Path.GetTempPath(), "ut-notestore-" + Guid.NewGuid().ToString("N"));
        var store = new NoteStore(() => root, "自检");
        try
        {
            Check.True(store.Read("k", "0", out _) == NoteRead.Missing, "没有文件应当是 Missing");
            store.WriteNow("k", "0", new byte[] { 7 });
            Check.True(store.Read("k", "0", out var blob) == NoteRead.Loaded && blob.Length == 1, "读不回刚写的");
            using (new FileStream(store.FileOf("k", "0"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check.True(store.Read("k", "0", out blob) == NoteRead.Unreadable && blob == null, "被独占应当是 Unreadable");
            Check.True(store.IsProtected("k", "0"), "读不出来却没受保护");
            Check.True(store.Read("k", "0", out _) == NoteRead.Loaded && !store.IsProtected("k", "0"), "能读了却没解除保护");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { /* 有意忽略：清理失败不影响结论 */ }
        }
    }

    /// <summary>PDF：增量保存 /ID 第一个值不变 → 同一份；换了 ID → 另一份；没有 ID → 认不出。</summary>
    [UnitTest]
    internal static void NoteLineage_Pdf_UsesPermanentId()
    {
        string path = Path.Combine(Path.GetTempPath(), "ut-" + Guid.NewGuid().ToString("N") + ".pdf");
        string Of(string body)
        {
            File.WriteAllText(path, "%PDF-1.7\n" + body);
            return NoteSourceIdentity.LineageOf(new[] { path });
        }
        try
        {
            string first = Of("trailer << /ID [<00112233AABBCCDD><00112233AABBCCDD>] >>");
            Check.True(NoteSourceIdentity.SameLineage(first,
                Of("x trailer << /ID [ <00112233aabbccdd> <99> ] >>")), "增量保存后没认出同一份");
            Check.True(!NoteSourceIdentity.SameLineage(first,
                Of("trailer << /ID [<FF112233AABBCCDD><00>] >>")), "换了 PDF 却认成同一份");
            string none = Of("trailer << >>");
            Check.True(!NoteSourceIdentity.SameLineage(none, none), "认不出的文件不许当成同一份");
        }
        finally { File.Delete(path); }
    }

    /// <summary>
    /// 聚焦放大：图比视口小 → 居中；放大到比视口大 → 两边贴齐夹住（拖不出图外）。
    /// 公式是 `screen = canvas × scale + offset`，和文档缩放同一套。
    /// </summary>
    [UnitTest]
    internal static void PptComSource_FallbackSlide_NoStalePageAcrossDocs()
    {
        // 第④条兜底：没有读到有效页码时从第 1 页起（换课件/退放映已把 _lastShowingSlide 清零），
        // 旧页码超出新课件总页数时夹到最后一页。
        Check.Equal(1, PptComSource.FallbackSlide(0, 10), "无残留页号 → 第 1 页");
        Check.Equal(1, PptComSource.FallbackSlide(0, 0), "总页数未知也回第 1 页");
        Check.Equal(5, PptComSource.FallbackSlide(5, 10), "有效旧页号保留");
        Check.Equal(3, PptComSource.FallbackSlide(99, 3), "旧页码超过总页数时夹到末页");
    }

    [UnitTest]
    internal static void PptFocus_ClampAxis_CentersSmallImage_ClampsZoomedImage()
    {
        // 图 1000 宽、视口 1920、1×：居中 offset = 960 − 500 = 460。
        Check.Near(460f, InkEngine.InkEngine.ClampFocusAxis(0f, 0f, 1000f, 0f, 1920f, 1f));
        // 2×：图 2000 > 1920 → offset 夹在 [1920−2000, 0] = [−80, 0]。
        Check.Near(0f, InkEngine.InkEngine.ClampFocusAxis(5000f, 0f, 1000f, 0f, 1920f, 2f));
        Check.Near(-80f, InkEngine.InkEngine.ClampFocusAxis(-5000f, 0f, 1000f, 0f, 1920f, 2f));
        Check.Near(-40f, InkEngine.InkEngine.ClampFocusAxis(-40f, 0f, 1000f, 0f, 1920f, 2f));
        // 图不在原点也要按它自己的边算：imgMin=100、尺寸 1000、2× → 下限 1920−2200=−280。
        Check.Near(-280f, InkEngine.InkEngine.ClampFocusAxis(-9999f, 100f, 1000f, 0f, 1920f, 2f));
    }

    /// <summary>
    /// 2026-12-16：PPT 命令链的纯逻辑——窗口消息兜底按键映射、Office“忙”HRESULT 判定。
    /// </summary>
    [UnitTest]
    internal static void PptComSource_FallbackVk_And_BusyHr()
    {
        Check.Equal(0x22, PptComSource.NativeFallbackVk("Next"));
        Check.Equal(0x21, PptComSource.NativeFallbackVk("Previous"));
        Check.Equal(0x1B, PptComSource.NativeFallbackVk("Exit"));
        Check.Equal(0, PptComSource.NativeFallbackVk("Goto"));
        Check.True(PptComSource.IsPptBusyHr(unchecked((int)0x80010001)), "CALL_REJECTED 应算忙");
        Check.True(PptComSource.IsPptBusyHr(unchecked((int)0x8001010A)), "RETRYLATER 应算忙");
        Check.True(!PptComSource.IsPptBusyHr(unchecked((int)0x8001010E)), "WRONG_THREAD 不是忙，要重绑");
        Check.True(!PptComSource.IsPptBusyHr(0), "S_OK 不是忙");
    }

    /// <summary>
    /// 2026-12-18：放映临时全局热键纯逻辑——含动态 Undo/Redo(Ctrl+Y &amp; Ctrl+Shift+Z)/ToggleBoard(Ctrl+B)
    /// 与 6 个翻页键；改键后同步更新；Undo/Redo 不带 MOD_NOREPEAT，工具键带。
    /// </summary>
    [UnitTest]
    internal static void BuildPptHotkeys_IncludesRedoBoardAndRespectsCustomKeyMap()
    {
        var keys = KeyMap.Default();
        var table = InkEngine.InkEngine.BuildPptHotkeys(keys);

        bool Has(uint mod, uint vk, KeyAction act, bool? noRepeat = null)
            => table.Any(e => e.Mod == mod && e.Vk == vk && e.Act == act
                              && (noRepeat == null || e.NoRepeat == noRepeat.Value));

        const uint Ctrl = InkEngine.Native.MOD_CONTROL;
        const uint Shift = InkEngine.Native.MOD_SHIFT;
        Check.True(Has(Ctrl, 0x50, KeyAction.ToolPen, true), "缺 ToolPen Ctrl+P 或缺少 MOD_NOREPEAT");
        Check.True(Has(Ctrl, 0x49, KeyAction.ToolHighlighter, true), "缺 ToolHighlighter Ctrl+I");
        Check.True(Has(Ctrl, 0x4C, KeyAction.ToolLaser, true), "缺 ToolLaser Ctrl+L");
        Check.True(Has(Ctrl, 0x45, KeyAction.ToolEraser, true), "缺 ToolEraser Ctrl+E");
        Check.True(Has(Ctrl, 0x5A, KeyAction.Undo, false), "缺 Undo Ctrl+Z 或误加 MOD_NOREPEAT");
        Check.True(Has(Ctrl, 0x59, KeyAction.Redo, false), "缺 Redo Ctrl+Y 或误加 MOD_NOREPEAT");
        Check.True(Has(Ctrl | Shift, 0x5A, KeyAction.Redo, false), "缺 Redo Ctrl+Shift+Z");
        Check.True(Has(Ctrl, 0x42, KeyAction.ToggleBoard, true), "缺 ToggleBoard Ctrl+B");

        Check.True(Has(0, 0x21, KeyAction.FlipPageUp, true), "缺 PageUp 翻页键");
        Check.True(Has(0, 0x22, KeyAction.FlipPageDown, true), "缺 PageDown 翻页键");
        Check.True(Has(0, 0x25, KeyAction.PptPrev, true), "缺 ← 翻页键");
        Check.True(Has(0, 0x26, KeyAction.PptPrev, true), "缺 ↑ 翻页键");
        Check.True(Has(0, 0x27, KeyAction.PptNext, true), "缺 → 翻页键");
        Check.True(Has(0, 0x28, KeyAction.PptNext, true), "缺 ↓ 翻页键");

        // 自定义改键：ToolPen 从 Ctrl+P 改到 Ctrl+Shift+P，动态表要同步且旧键消失。
        var custom = new KeyChord(KeyChord.ModCtrl | KeyChord.ModShift, 0x50);
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.ToolPen, custom, out string err),
            $"改键失败：{err}");
        var customTable = InkEngine.InkEngine.BuildPptHotkeys(keys);
        Check.True(customTable.Any(e => e.Mod == (Ctrl | Shift) && e.Vk == 0x50
                                        && e.Act == KeyAction.ToolPen && e.NoRepeat),
            "自定义 ToolPen Ctrl+Shift+P 没进动态表");
        Check.True(!customTable.Any(e => e.Mod == Ctrl && e.Vk == 0x50 && e.Act == KeyAction.ToolPen),
            "改键后旧 Ctrl+P 仍留在动态表");
    }

    /// <summary>
    /// 2026-12-18：动态 PPT 热键跳过无修饰单字母（防抢打字）并自动去重。
    /// </summary>
    [UnitTest]
    internal static void BuildPptHotkeys_SkipsUnmodifiedLetterAndDedupes()
    {
        var keys = KeyMap.Default();
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.ToolPen,
            new KeyChord(0, 0x50 /*P*/), out string err), $"改键失败：{err}");
        keys.Bindings.Add(new KeyMap.Binding
        {
            Scope = KeyScope.Annotation,
            Action = KeyAction.Undo,
            Chord = new KeyChord(KeyChord.ModCtrl, 0x5A),
            DefaultChord = new KeyChord(KeyChord.ModCtrl, 0x5A),
            Note = "重复绑定",
        });
        var table = InkEngine.InkEngine.BuildPptHotkeys(keys);
        Check.True(!table.Any(e => e.Act == KeyAction.ToolPen),
            "无修饰单字母 P 不应注册成放映全局键");
        var pairs = new HashSet<(uint Mod, uint Vk)>();
        foreach (var e in table)
            Check.True(pairs.Add((e.Mod, e.Vk)), $"动态热键表有重复组合：{e.Mod}/{e.Vk:X2}");
        Check.Equal(1, table.Count(e => e.Act == KeyAction.Undo
                                        && e.Mod == InkEngine.Native.MOD_CONTROL && e.Vk == 0x5A));
    }

    /// <summary>放映临时热键纳入 Clear / ToolMarquee / 独立 CycleColor，并避开常驻全局热键（防 1409）。</summary>
    [UnitTest]
    internal static void BuildPptHotkeys_ExpandsAnnotationActionsAndSkipsGlobalConflicts()
    {
        var keys = KeyMap.Default();
        Check.True(keys.TrySet(KeyScope.Annotation, KeyAction.CycleColor,
            new KeyChord(KeyChord.ModAlt, 0x43 /*C*/), out string e1), e1);
        Check.True(keys.TrySet(KeyScope.Global, KeyAction.ToolPen,
            new KeyChord(KeyChord.ModCtrl, 0x50 /*P*/), out string e2), e2);

        var table = InkEngine.InkEngine.BuildPptHotkeys(keys);
        const uint Ctrl = InkEngine.Native.MOD_CONTROL;
        const uint Alt = InkEngine.Native.MOD_ALT;
        const uint Shift = InkEngine.Native.MOD_SHIFT;
        Check.True(table.Any(e => e.Act == KeyAction.Clear && e.Mod == (Ctrl | Shift) && e.Vk == 0x43),
            "放映临时热键应纳入 Clear Ctrl+Shift+C");
        Check.True(table.Any(e => e.Act == KeyAction.ToolMarquee && e.Mod == Ctrl && e.Vk == 0x4D),
            "放映临时热键应纳入 ToolMarquee Ctrl+M");
        Check.True(table.Any(e => e.Act == KeyAction.CycleColor && e.Mod == Alt && e.Vk == 0x43),
            "放映临时热键应纳入独立 CycleColor Alt+C");
        Check.True(!table.Any(e => e.Mod == Ctrl && e.Vk == 0x50),
            "与全局热键冲突的 Ctrl+P 不应重复进放映临时热键表");
    }

    /// <summary>
    /// 2026-12-30：宿主分类纯逻辑——进程名 / ProgID / Application.Name 都能区分
    /// Office 与 WPS，避免 WPS 与 PowerPoint 混开时把宿主认错。
    /// </summary>
    [UnitTest]
    internal static void PptLaunch_HostClassification_MapsOfficeAndWps()
    {
        // 进程名（忽略大小写）
        Check.Equal(PptShowHost.Office, PptLaunch.HostOfProcessName("POWERPNT"));
        Check.Equal(PptShowHost.Office, PptLaunch.HostOfProcessName("powerpnt"));
        Check.Equal(PptShowHost.Office, PptLaunch.HostOfProcessName("PPTVIEW"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfProcessName("wpp"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfProcessName("WPS"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfProcessName("WpsPresentation"));
        Check.Equal(PptShowHost.None, PptLaunch.HostOfProcessName("WINWORD"));
        Check.Equal(PptShowHost.None, PptLaunch.HostOfProcessName(""));
        Check.Equal(PptShowHost.None, PptLaunch.HostOfProcessId(0));

        // ProgID
        Check.Equal(PptShowHost.Office, PptLaunch.HostOfProgId("PowerPoint.Application"));
        Check.Equal(PptShowHost.Office, PptLaunch.HostOfProgId("powerpoint.slide"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfProgId("KWPP.Application"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfProgId("WPP.Application"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfProgId("Wpp.Application"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfProgId("Kingsoft.Presentation"));
        Check.Equal(PptShowHost.None, PptLaunch.HostOfProgId("Word.Application"));
        Check.Equal(PptShowHost.None, PptLaunch.HostOfProgId(null));

        // Application.Name（文件 moniker 没有 ProgID 时用）
        Check.Equal(PptShowHost.Office, PptLaunch.HostOfAppName("Microsoft PowerPoint"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfAppName("WPS 演示"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfAppName("WpsPresentation"));
        Check.Equal(PptShowHost.Wps, PptLaunch.HostOfAppName("Kingsoft Office"));
        Check.Equal(PptShowHost.None, PptLaunch.HostOfAppName("Microsoft Word"));
        Check.Equal(PptShowHost.None, PptLaunch.HostOfAppName(""));
    }

    /// <summary>
    /// 2026-12-30：跨宿主仲裁——WPS 后台残留 ViewType=9（优先级 2）遇上
    /// 前台 PowerPoint 放映时，绝不能给 WPS 赋同优先级并靠 PreferTie 偏袒它。
    /// </summary>
    [UnitTest]
    internal static void PptComSource_CrossHostArbitration_PrefersActiveShowHost()
    {
        Check.Equal(PptShowHost.Wps, PptComSource.SelectAppHost(PptShowHost.Wps, PptShowHost.Office, PptShowHost.Office));
        Check.Equal(PptShowHost.Office, PptComSource.SelectAppHost(PptShowHost.Office, PptShowHost.Wps, PptShowHost.Wps));
        Check.Equal(PptShowHost.Wps, PptComSource.SelectAppHost(PptShowHost.None, PptShowHost.Wps, PptShowHost.Office));
        Check.Equal(PptShowHost.Wps, PptComSource.SelectAppHost(PptShowHost.None, PptShowHost.Office, PptShowHost.Wps));
        Check.True(PptComSource.HostMatches(PptShowHost.Office, PptShowHost.Office));
        Check.True(PptComSource.HostMatches(PptShowHost.Wps, PptShowHost.Wps));
        Check.True(PptComSource.HostMatches(PptShowHost.None, PptShowHost.Office));
        Check.True(!PptComSource.HostMatches(PptShowHost.Office, PptShowHost.Wps));
        Check.True(!PptComSource.HostMatches(PptShowHost.Office, PptShowHost.None));
        Check.True(!PptComSource.HostMatches(PptShowHost.None, PptShowHost.None));

        Check.True(PptComSource.IsCrossHostConflict(PptShowHost.Wps, PptShowHost.Office));
        Check.True(PptComSource.IsCrossHostConflict(PptShowHost.Office, PptShowHost.Wps));
        Check.True(!PptComSource.IsCrossHostConflict(PptShowHost.Office, PptShowHost.Office));
        Check.True(!PptComSource.IsCrossHostConflict(PptShowHost.None, PptShowHost.Office));
        Check.True(!PptComSource.IsCrossHostConflict(PptShowHost.Wps, PptShowHost.None));

        // 前台 PowerPoint 放映 vs 后台 WPS 残留 ViewType=9（同为 priority=2）
        // 偏好 Office：PowerPoint 胜出（旧 PreferTie 会偏袒 KWPP，这里必须返回 true）
        Check.True(PptComSource.ShouldPreferCandidate(
            2, "PowerPoint.Application", PptShowHost.Office,
            2, "KWPP.Application", PptShowHost.Wps, PptShowHost.Office),
            "偏好 Office 时 PowerPoint 同优先级应胜过 WPS 残留");
        Check.True(!PptComSource.ShouldPreferCandidate(
            2, "KWPP.Application", PptShowHost.Wps,
            2, "PowerPoint.Application", PptShowHost.Office, PptShowHost.Office),
            "偏好 Office 时 WPS 残留不得反超 PowerPoint");

        // 偏好 WPS：WPS 胜出
        Check.True(PptComSource.ShouldPreferCandidate(
            2, "KWPP.Application", PptShowHost.Wps,
            2, "PowerPoint.Application", PptShowHost.Office, PptShowHost.Wps),
            "偏好 WPS 时 WPS 应胜出");
        Check.True(!PptComSource.ShouldPreferCandidate(
            2, "PowerPoint.Application", PptShowHost.Office,
            2, "KWPP.Application", PptShowHost.Wps, PptShowHost.Wps),
            "偏好 WPS 时 PowerPoint 不应胜出");

        // 无偏好：优先级高者胜；同优先级跨宿主冲突不得让 WPS 的 PreferTie 翻盘
        Check.True(PptComSource.ShouldPreferCandidate(
            3, "PowerPoint.Application", PptShowHost.Office,
            2, "KWPP.Application", PptShowHost.Wps, PptShowHost.None),
            "优先级 3 应高于优先级 2");
        Check.True(!PptComSource.ShouldPreferCandidate(
            2, "KWPP.Application", PptShowHost.Wps,
            2, "PowerPoint.Application", PptShowHost.Office, PptShowHost.None),
            "无偏好时跨宿主冲突不应走 PreferTie 偏袒 WPS");
    }

    /// <summary>
    /// 2026-12-16：结束放映首次返回失败（模拟 COM 静默打空）时，watcher 到点复核并重试，
    /// 直到真的退出；不再“发出去就算、按钮点了没反应”。
    /// </summary>
    [UnitTest]
    internal static void PptWatcher_ExitFails_RetriesUntilDelivered()
    {
        var fake = new PptFakeSource { Showing = true, Slide = 1, Total = 3, ExitFailsRemaining = 1 };
        var watcher = new PptWatcher(fake, 0, intervalMs: 20);
        watcher.Start();
        try
        {
            watcher.Post(2);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 2500 && !(fake.ExitCalls >= 2 && !fake.Showing))
                System.Threading.Thread.Sleep(20);
            Check.True(!fake.Showing && fake.ExitCalls >= 2,
                $"首次 ExitShow 失败后应复核重试：ExitCalls={fake.ExitCalls} Showing={fake.Showing}");
            Check.True(watcher.ExitRetryTotal >= 1,
                $"退出重试计数应≥1，实得 {watcher.ExitRetryTotal}");
        }
        finally { watcher.Stop(); }
    }
}
