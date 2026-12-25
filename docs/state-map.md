# 状态地图（自动生成，勿手改）

> 生成：2026-12-25 10:07 ／ 脚本：`tools/gen-state-map.ps1` ／ ADR-005 D4
> 用法：改一个私有字段前，先在这里查它被哪些同族文件读写；只列被 >=2 个文件引用的字段。
> 它降低定位成本，不降低验证成本；拆不拆类看 ADR-005 D4 的触发条件，不按行数。

## Engine（24 文件 / 387 字段 / 301 个跨文件字段）

| 字段 | 引用文件 | 主要文件 | 写入点 |
| --- | --- | --- | --- |
| `_dirty` | 24 | Engine.cs, Engine.Host.cs, Engine.Selection.Beautify.cs, Engine.Selection.cs, Engine.Selection.Gesture.cs, Engine.Selection.Vertex.cs …+18 | 400 |
| `_windows` | 14 | Engine.cs, Engine.Host.cs, Engine.Capture.cs, Engine.Clipboard.cs, Engine.Input.cs, Engine.Hotkey.cs …+8 | 1 |
| `_drawing` | 10 | Engine.cs, Engine.Host.cs, Engine.SelectionBar.cs, Engine.Input.cs, Engine.TouchGestures.cs, Engine.Radial.cs …+4 | 46 |
| `_libraryPending` | 8 | Engine.Host.cs, Engine.Hotkey.cs, Engine.Radial.cs, Engine.Library.cs, Engine.Library.Input.cs, Engine.Library.Layout.cs …+2 | 14 |
| `_libraryPendingTitle` | 8 | Engine.Host.cs, Engine.Hotkey.cs, Engine.Radial.cs, Engine.Library.cs, Engine.Library.Input.cs, Engine.Library.Layout.cs …+2 | 13 |
| `_restoreToolAfterLibrarySelection` | 8 | Engine.Input.cs, Engine.Hotkey.cs, Engine.Radial.cs, Engine.Library.cs, Engine.Library.Input.cs, Engine.Library.Layout.cs …+2 | 4 |
| `_selDragMoved` | 7 | Engine.cs, Engine.Selection.cs, Engine.Selection.Gesture.cs, Engine.Selection.Vertex.cs, Engine.SelectionBar.cs, Engine.TouchGestures.cs …+1 | 9 |
| `_shapeOneShot` | 7 | Engine.Input.cs, Engine.Hotkey.cs, Engine.Radial.cs, Engine.Library.cs, Engine.Library.Menu.cs, Engine.Library.Pair.cs …+1 | 6 |
| `_uiHover` | 6 | Engine.cs, Engine.Host.cs, Engine.Input.cs, Engine.Update.cs, Engine.Cursor.cs, Engine.UiBridge.cs | 15 |
| `_dragHandle` | 6 | Engine.cs, Engine.Selection.cs, Engine.Selection.Gesture.cs, Engine.Selection.Vertex.cs, Engine.Cursor.cs, Engine.Library.Pair.cs | 12 |
| `_quit` | 6 | Engine.cs, Engine.Host.cs, Engine.Selection.Beautify.cs, Engine.Hotkey.cs, Engine.Update.cs, Engine.UiBridge.cs | 9 |
| `_libraryCategoryInfos` | 6 | Engine.Keyboard.cs, Engine.UiBridge.cs, Engine.Library.cs, Engine.Library.Input.cs, Engine.Library.Layout.cs, Engine.Library.Menu.cs | 2 |
| `_camAnimating` | 5 | Engine.cs, Engine.Host.cs, Engine.Update.cs, Engine.Cursor.cs, Engine.UiBridge.cs | 10 |
| `_stepPlan` | 5 | Engine.cs, Engine.Input.cs, Engine.Hotkey.cs, Engine.Library.Pair.cs, Engine.ShapeTools.cs | 9 |
| `_dragIsMove` | 5 | Engine.cs, Engine.Selection.cs, Engine.Selection.Gesture.cs, Engine.Selection.Vertex.cs, Engine.Cursor.cs | 8 |
| `_eraserKind` | 5 | Engine.Host.cs, Engine.TouchGestures.cs, Engine.Hotkey.cs, Engine.Keyboard.cs, Engine.UiBridge.cs | 8 |
| `_uiInputShown` | 5 | Engine.cs, Engine.Host.cs, Engine.Hotkey.cs, Engine.Keyboard.cs, Engine.Update.cs | 8 |
| `_selDragMatrix` | 5 | Engine.cs, Engine.Selection.cs, Engine.Selection.Gesture.cs, Engine.Selection.Vertex.cs, Engine.TouchGestures.cs | 7 |
| `_autoSelCollapsed` | 5 | Engine.cs, Engine.Selection.Gesture.cs, Engine.Hotkey.cs, Engine.Library.Layout.cs, Engine.Library.Pair.cs | 6 |
| `_capturePressHandled` | 5 | Engine.cs, Engine.Capture.cs, Engine.Input.cs, Engine.Library.Pair.cs, Engine.ShapeTools.cs | 6 |

## App（30 文件 / 21 字段 / 8 个跨文件字段）

| 字段 | 引用文件 | 主要文件 | 写入点 |
| --- | --- | --- | --- |
| `_clickTargetHwnd` | 2 | App.Dev.ClickTarget.cs, App.cs | 3 |
| `_benchPts` | 2 | App.Dev.Render.cs, App.Modes.Shape.cs | 1 |
| `_benchPressure` | 2 | App.Dev.Render.cs, App.Modes.Shape.cs | 1 |
| `_benchSpread` | 2 | App.Dev.Render.cs, App.Modes.Shape.cs | 1 |
| `_panelShowMore` | 2 | App.Dev.PageShow.cs, App.cs | 1 |
| `_panelShowBand` | 2 | App.Dev.PageShow.cs, App.cs | 1 |
| `_clickLogFile` | 2 | App.Dev.ClickTarget.cs, App.cs | 1 |
| `_panelShowMini` | 2 | App.Dev.PageShow.cs, App.cs | 1 |

## Overlay（15 文件 / 139 字段 / 99 个跨文件字段）

| 字段 | 引用文件 | 主要文件 | 写入点 |
| --- | --- | --- | --- |
| `_ctx` | 11 | Overlay.Capture.cs, Overlay.Content.cs, Overlay.cs, Overlay.Frame.cs, Overlay.PptBar.BoardBg.cs, Overlay.PptBar.cs …+5 | 5 |
| `_scratch` | 11 | Overlay.Capture.cs, Overlay.Content.cs, Overlay.cs, Overlay.Frame.cs, Overlay.PptBar.BoardBg.cs, Overlay.PptBar.cs …+5 | 1 |
| `_fullFramesLeft` | 5 | Overlay.Capture.cs, Overlay.Content.cs, Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 17 |
| `_app` | 5 | Overlay.Content.cs, Overlay.cs, Overlay.Frame.cs, Overlay.Readout.cs, Overlay.Ui.cs | 4 |
| `_tiles` | 5 | Overlay.Capture.cs, Overlay.Content.cs, Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 1 |
| `_tilesVersion` | 4 | Overlay.Content.cs, Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 4 |
| `_inkStyle` | 4 | Overlay.Capture.cs, Overlay.cs, Overlay.PptBar.cs, Overlay.Ui.cs | 3 |
| `_backBuffer` | 4 | Overlay.Capture.cs, Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 1 |
| `_frameDirty` | 4 | Overlay.Capture.cs, Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 1 |
| `_libraryRectPrev` | 3 | Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 4 |
| `_pageEdgeFmt` | 3 | Overlay.Capture.cs, Overlay.cs, Overlay.Readout.cs | 3 |
| `_uiBounds` | 3 | Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 3 |
| `_ctx2` | 3 | Overlay.cs, Overlay.PptBar.cs, Overlay.Ui.cs | 3 |
| `_dcomp` | 3 | Overlay.Capture.cs, Overlay.cs, Overlay.Frame.cs | 2 |
| `_drewWetStrokeThisFrame` | 3 | Overlay.Capture.cs, Overlay.cs, Overlay.Frame.cs | 2 |
| `_readoutFormatSmall` | 3 | Overlay.Capture.cs, Overlay.cs, Overlay.Readout.cs | 2 |
| `_readoutFormat` | 3 | Overlay.Capture.cs, Overlay.cs, Overlay.Readout.cs | 2 |
| `_inkSegs` | 3 | Overlay.cs, Overlay.PptBar.cs, Overlay.Ui.cs | 1 |
| `_pageDirtyNow` | 3 | Overlay.Content.cs, Overlay.cs, Overlay.Frame.cs | 1 |
| `_uiBoundsHistory` | 3 | Overlay.cs, Overlay.Frame.cs, Overlay.Ui.cs | 1 |

## FullUi（20 文件 / 208 字段 / 155 个跨文件字段）

| 字段 | 引用文件 | 主要文件 | 写入点 |
| --- | --- | --- | --- |
| `_host` | 14 | FullUi.Ai.cs, FullUi.AiMenu.cs, FullUi.ApiSettings.cs, FullUi.BandCard.cs, FullUi.BandCard.Hit.cs, FullUi.BandCard.Test.cs …+8 | 29 |
| `_dark` | 12 | FullUi.Ai.cs, FullUi.ApiSettings.cs, FullUi.BandCard.cs, FullUi.BandCard.Eraser.cs, FullUi.BandCard.Highlighter.cs, FullUi.BandCard.Text.cs …+6 | 4 |
| `_widgets` | 12 | FullUi.Ai.cs, FullUi.AiMenu.cs, FullUi.ApiSettings.cs, FullUi.BandCard.Capture.cs, FullUi.BandCard.Eraser.cs, FullUi.BandCard.Select.cs …+6 | 2 |
| `_screen` | 10 | FullUi.Ai.cs, FullUi.AiMenu.cs, FullUi.BandCard.cs, FullUi.BandCard.Test.cs, FullUi.Hide.Test.cs, FullUi.MorePanel.cs …+4 | 2 |
| `_moreOpen` | 8 | FullUi.Ai.cs, FullUi.ApiSettings.cs, FullUi.BandCard.Hit.cs, FullUi.MorePanel.cs, FullUi.Pages.cs, FullUi.Settings.cs …+2 | 11 |
| `_penPickerOpen` | 7 | FullUi.Ai.cs, FullUi.BandCard.Test.cs, FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Settings.PenPicker.cs, FullUi.cs …+1 | 6 |
| `_moreH` | 6 | FullUi.ApiSettings.cs, FullUi.MorePanel.cs, FullUi.Pages.cs, FullUi.Settings.cs, FullUi.cs, FullUi.Interaction.cs | 1 |
| `_more` | 6 | FullUi.ApiSettings.cs, FullUi.MorePanel.cs, FullUi.Pages.cs, FullUi.Settings.cs, FullUi.cs, FullUi.Interaction.cs | 1 |
| `_moreHover` | 5 | FullUi.ApiSettings.cs, FullUi.MorePanel.cs, FullUi.Pages.cs, FullUi.Settings.cs, FullUi.Interaction.cs | 54 |
| `_cardCtx` | 5 | FullUi.BandCard.cs, FullUi.BandCard.Hit.cs, FullUi.BandCard.Test.cs, FullUi.cs, FullUi.Interaction.cs | 26 |
| `_press` | 5 | FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Settings.PenPicker.cs, FullUi.cs, FullUi.Interaction.cs | 20 |
| `_bandCell` | 5 | FullUi.BandCard.cs, FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.cs, FullUi.Interaction.cs | 18 |
| `_sliderDragging` | 5 | FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Settings.PenPicker.cs, FullUi.cs, FullUi.Interaction.cs | 8 |
| `_textFontMenuOpen` | 5 | FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Settings.PenPicker.cs, FullUi.cs, FullUi.Interaction.cs | 5 |
| `_aiOpen` | 5 | FullUi.Ai.cs, FullUi.BandCard.Hit.cs, FullUi.MorePanel.cs, FullUi.cs, FullUi.Interaction.cs | 2 |
| `_pickerText` | 5 | FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Settings.PenPicker.cs, FullUi.cs, FullUi.Interaction.cs | 1 |
| `_pickerHighlighter` | 5 | FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Settings.PenPicker.cs, FullUi.cs, FullUi.Interaction.cs | 1 |
| `_barPlan` | 5 | FullUi.BandCard.cs, FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.cs, FullUi.Interaction.cs | 1 |
| `_peek` | 5 | FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Settings.PenPicker.cs, FullUi.cs, FullUi.Interaction.cs | 1 |
| `_morePage` | 4 | FullUi.Ai.cs, FullUi.MorePanel.cs, FullUi.Settings.cs, FullUi.Interaction.cs | 35 |

## Model（9 文件 / 104 字段 / 5 个跨文件字段）

| 字段 | 引用文件 | 主要文件 | 写入点 |
| --- | --- | --- | --- |
| `_auxBoundsRevision` | 2 | Model.Stroke.Curves.cs, Model.Stroke.Tangent.cs | 4 |
| `_builtSmoothVer` | 2 | Model.Stroke.cs, Model.Stroke.Tangent.cs | 3 |
| `_builtInkModelVer` | 2 | Model.Stroke.cs, Model.Stroke.Tangent.cs | 3 |
| `_builtRawLive` | 2 | Model.Stroke.cs, Model.Stroke.Tangent.cs | 2 |
| `_grid` | 2 | Model.EditActions.cs, Model.InkDocument.cs | 2 |

共 73 行；完整字段清单用 `tools/gen-state-map.ps1` 重跑（本文件不手工维护）。
