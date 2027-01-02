// [职责] PPT 墨迹保存/恢复开关拆分与按场次历史存储单元测试。
// [测试] --unittest PptSessionStore_

using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsPptSession
{
    private static byte[] MakeStrokeBlob(float x0, float y0, float x1, float y1)
    {
        var s = new Stroke { Tool = Tool.Pen, Color = new Color4(1f, 0f, 0f, 1f), Width = 4f };
        s.Points.Add(new InkPoint { X = x0, Y = y0, P = 0.5f });
        s.Points.Add(new InkPoint { X = x1, Y = y1, P = 0.5f });
        return InkSerializer.SaveStrokes(new[] { s });
    }

    public static void PptSessionStore_RestoreToggleLogic_SeparatesAutoSaveAndAutoRestore()
    {
        // 自动保存开 + 自动恢复关：只保存、不自动恢复，进放映前归档旧根文件避免覆盖
        var p1 = PptSessionStore.ResolveEntryPolicy(autoSaveOn: true, autoRestoreOn: false);
        Check.True(!p1.ShouldAutoRestore, "关闭自动恢复时绝不能自动加载");
        Check.True(p1.ShouldSave, "开启自动保存时应正常保存");
        Check.True(p1.ShouldArchiveAndClearRoot, "只存不恢复时应先归档旧活动目录再开空白页");

        // 自动保存开 + 自动恢复开
        var p2 = PptSessionStore.ResolveEntryPolicy(autoSaveOn: true, autoRestoreOn: true);
        Check.True(p2.ShouldAutoRestore && p2.ShouldSave && !p2.ShouldArchiveAndClearRoot, "双开应自动恢复并保存");

        // 自动保存关 + 自动恢复开：只读恢复、不写盘
        var p3 = PptSessionStore.ResolveEntryPolicy(autoSaveOn: false, autoRestoreOn: true);
        Check.True(p3.ShouldAutoRestore && !p3.ShouldSave && !p3.ShouldArchiveAndClearRoot, "关保存开恢复应只读加载");

        // 双关
        var p4 = PptSessionStore.ResolveEntryPolicy(autoSaveOn: false, autoRestoreOn: false);
        Check.True(!p4.ShouldAutoRestore && !p4.ShouldSave && !p4.ShouldArchiveAndClearRoot, "双关不读不写");
    }

    public static void PptSessionStore_ArchiveAndList_PreservesMultipleSessionsInOrder()
    {
        string key = "ut-pptsess-" + Guid.NewGuid().ToString("N");
        try
        {
            byte[] s1p1 = MakeStrokeBlob(10, 20, 100, 120);
            byte[] s2p1 = MakeStrokeBlob(200, 300, 400, 500);
            byte[] s2p2 = MakeStrokeBlob(50, 60, 150, 160);

            // 模拟第一次课：写入活动目录
            PptStore.SavePage(key, 256, s1p1);
            Check.True(PptStore.HasPageFile(key, 256), "第一次课页应已落盘");

            // 模拟第二次课（关闭自动恢复、开启自动保存）：先归档并清空活动目录
            string archivedId = PptSessionStore.ArchiveActiveRootIfNeeded(
                key, new Dictionary<int, int> { [256] = 1 }, clearRoot: true);
            Check.True(!string.IsNullOrEmpty(archivedId), "旧活动目录应归档为历史场次");
            Check.True(!PptStore.HasPageFile(key, 256), "清根后活动目录应为空，确保新会话空白开始");

            // 模拟第二次课保存新快照
            string secondId = PptSessionStore.SaveSessionSnapshot(
                key,
                new Dictionary<int, byte[]> { [256] = s2p1, [257] = s2p2 },
                new Dictionary<int, int> { [256] = 1, [257] = 2 },
                createdUtcOverride: DateTime.UtcNow.AddMinutes(5));
            Check.True(!string.IsNullOrEmpty(secondId) && secondId != archivedId, "第二次课应产生独立场次");

            // 列表倒序（UI 用）：最新在前
            var uiList = PptSessionStore.ListSessions(key);
            Check.Equal(2, uiList.Count);
            Check.Equal(secondId, uiList[0].Id);
            Check.Equal(archivedId, uiList[1].Id);
            Check.Equal(2, uiList[0].PageCount);
            Check.Equal(2, uiList[0].StrokeCount);
            Check.Equal(1, uiList[1].PageCount);
            Check.Equal(1, uiList[1].StrokeCount);

            // 手动调取第一次课：读回的笔迹与原内容一致
            var loaded1 = PptSessionStore.LoadSessionPages(key, archivedId);
            Check.Equal(1, loaded1.Count);
            var strokes1 = InkSerializer.LoadStrokes(loaded1[256], out _);
            Check.Equal(1, strokes1.Count);
            Check.Near(10f, strokes1[0].Points[0].X, 0.5f);
        }
        finally
        {
            try { Directory.Delete(Path.Combine(PptStore.Root, key), recursive: true); }
            catch { /* 测试临时目录清理 */ }
        }
    }

    public static void PptSessionStore_DeduplicatesIdenticalSnapshots_AndPersistsSlideMap()
    {
        string key = "ut-pptsess-dedup-" + Guid.NewGuid().ToString("N");
        try
        {
            byte[] blob = MakeStrokeBlob(1, 2, 30, 40);
            var pages = new Dictionary<int, byte[]> { [256] = blob };
            var map = new Dictionary<int, int> { [256] = 1, [259] = 4 };
            PptSessionStore.SaveSlideMap(key, map);

            string id1 = PptSessionStore.SaveSessionSnapshot(key, pages, map);
            string id2 = PptSessionStore.SaveSessionSnapshot(key, pages, map);
            Check.Equal(id1, id2);
            Check.Equal(1, PptSessionStore.ListSessions(key).Count);

            var readMap = PptSessionStore.LoadSlideMap(key);
            Check.Equal(1, readMap[256]);
            Check.Equal(4, readMap[259]);
        }
        finally
        {
            try { Directory.Delete(Path.Combine(PptStore.Root, key), recursive: true); }
            catch { /* 测试临时目录清理 */ }
        }
    }
}
