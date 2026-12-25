# 已运行状态下右键打开 PDF 不显示内容（11.0.7 修复记录）

日期：2026-12-22

## 现象

InkTeach 已打开（停在桌面穿透待命态）时，资源管理器右键一份批注 PDF →「用 InkTeach 打开」，
第二个进程正常退出，但运行中的 InkTeach 窗口没有显示 PDF 内容，也无法批注。

## 根因

1. 右键注册命令是 `"<exe>" --doc "%1"`。已有实例在运行时，第二实例经单实例互斥体
   `Local\InkTeach.SingleInstance` 判断后，通过 `WM_COPYDATA`（`InkT` magic）把文件路径
   转交给已运行实例（`Program.cs` → `Engine.Host.cs` WndProc）。
2. 运行中的实例默认处于桌面穿透（`PassThrough=true`）。穿透状态下
   `Overlay.Content.DrawDocPages` 直接跳过绘制、页位图也会被释放，所以打开成功但屏幕透明无内容。
3. 界面里「打开…」路径（`OpenDocumentFromUi` / `OpenBoardAnyCore`）在 `OpenDocuments()`
   成功后都会调用 `PrepareAnnotateAfterOpen()`（穿透里自动退出穿透并切回画笔）；
   而单实例转交入口漏掉了这一步，形成“文件已打开但看不见”的假成功。
4. 首次启动时带 `--doc` 不会进入穿透（`StartupArgs.ShouldStartInPassThrough` 把 `--doc` 视为
   已打开文档），所以只有“已运行实例 + 右键转交”这条路触发。

## 修复

`src/InkEngine/Core/Engine.Host.cs`：`WM_COPYDATA` 文件转交分支在 `OpenDocuments()` 成功后补调
`PrepareAnnotateAfterOpen()`，与界面「打开…」同一条成功收尾：

- 在穿透里：退出穿透（`restoreBoard:false`，保持当前文档画面）+ 切回画笔；
- 不在穿透里：保持原有行为；
- 打开失败：仍只显示失败提示，不改变原状态。

## 验证

- `dotnet build src/InkTeach/InkTeach.csproj -c Release`：0 警告 / 0 错误。
- 构建测试包 `InkTeach-openpdf-fix-win-x64`，用户真机实测：已运行状态下右键批注 PDF →
  「用 InkTeach 打开」正常显示内容，确认无问题。
- 按用户要求，本次修复与发版未跑自检 / 质检。

## 流程

- 分支：`fix/11.0.6-open-pdf-running`（自 `v11.0.6` 开出；`main` 上图形优化的未提交改动保持不动）。
- 用户确认后发 11.0.7；后续图形优化完成后再合并。
