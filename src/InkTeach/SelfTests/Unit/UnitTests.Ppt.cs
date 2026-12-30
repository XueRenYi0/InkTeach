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
