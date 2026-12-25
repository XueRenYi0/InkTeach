using System.Diagnostics;
using System.Runtime.CompilerServices;
using InkEngine;

namespace InkTeach;

/// <summary>
/// 给纯逻辑用的最小单元测试框架（零 NuGet 依赖、AOT 安全）。
///
/// 为什么不用 xUnit：
///   1. 仓库规矩是不新增包、不改 csproj；本机外网受限，还原新包有风险。
///   2. 新建独立测试项目会绕过宿主现成的临时目录隔离，测试可能直接读写
///      用户真实的 settings / 板书 / 历史目录。
///
/// 为什么用**显式注册表**而不是反射：
///   NativeAOT 会裁剪 `Assembly.GetTypes()` 找不到的类型；反射版在 AOT 产物里
///   一条测试都找不到（2026-11-15 AOT 冒烟实测）。显式列表让测试永远在。
///
/// 用法：
///   .\run.ps1 --unittest            跑全部
///   .\run.ps1 --unittest EditAction 只跑名字里含 EditAction 的
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class UnitTestAttribute : Attribute
{
    public string Name { get; }

    public UnitTestAttribute(string name = null) => Name = name;
}

/// <summary>断言失败时带上 File:Line，AI 不用再 grep 找现场。</summary>
internal static class Check
{
    public static void True(bool cond, string msg = "expected true",
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (!cond) throw new Exception($"{file}:{line} {msg}");
    }

    public static void Equal<T>(T expected, T actual,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{file}:{line} expected <{expected}>, got <{actual}>");
    }

    public static void Near(float expected, float actual, float tol = 0.0001f,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (Math.Abs(expected - actual) > tol)
            throw new Exception($"{file}:{line} expected ~{expected}, got {actual}");
    }
}

internal static class UnitTestRunner
{
    /// <summary>
    /// 测试注册表。新增测试：在 UnitTests.*.cs 里写 internal static void，
    /// 然后在这里加一行。**不要改回反射**（AOT 会裁掉）。
    /// </summary>
    private static readonly (string Name, Action Body)[] Tests =
    {
        (nameof(UnitTestsCore.CollectionFingerprint_SameContent_SameKey),
            UnitTestsCore.CollectionFingerprint_SameContent_SameKey),
        (nameof(UnitTestsCore.EditAction_AddStrokes_UndoRedo),
            UnitTestsCore.EditAction_AddStrokes_UndoRedo),
        (nameof(UnitTestsCore.Serializer_Format_Is_Stable),
            UnitTestsCore.Serializer_Format_Is_Stable),
        (nameof(UnitTestsCore.Serializer_RoundTrip_PreservesCountAndColor),
            UnitTestsCore.Serializer_RoundTrip_PreservesCountAndColor),
        (nameof(UnitTestsConicProperties.ShapeCatalog_ConicCards_MergedToThree),
            UnitTestsConicProperties.ShapeCatalog_ConicCards_MergedToThree),
        (nameof(UnitTestsConicProperties.Serializer_V38_RoundTrip_And_V37Defaults),
            UnitTestsConicProperties.Serializer_V38_RoundTrip_And_V37Defaults),
        (nameof(UnitTestsConicProperties.Hyperbola_AxisSwitch_PreservesCenterFrameAndSize),
            UnitTestsConicProperties.Hyperbola_AxisSwitch_PreservesCenterFrameAndSize),
        (nameof(UnitTestsConicProperties.Parabola_DragDirection_And_AxisSwitchPreservesPAndSpan),
            UnitTestsConicProperties.Parabola_DragDirection_And_AxisSwitchPreservesPAndSpan),
        (nameof(UnitTestsConicProperties.ConicActions_ToggleGeometry_DirtyAndUndo),
            UnitTestsConicProperties.ConicActions_ToggleGeometry_DirtyAndUndo),
        (nameof(UnitTestsConicProperties.ConicAuxGeometry_BasisMeasureAndInvariants),
            UnitTestsConicProperties.ConicAuxGeometry_BasisMeasureAndInvariants),
        (nameof(UnitTestsConicProperties.UnifiedPanel_Layout_RulesAndHitTest),
            UnitTestsConicProperties.UnifiedPanel_Layout_RulesAndHitTest),
        (nameof(UnitTestsConicProperties.ConicEllipse_VerticalFoci_And_StandardAxes),
            UnitTestsConicProperties.ConicEllipse_VerticalFoci_And_StandardAxes),
        (nameof(UnitTestsConicProperties.UnifiedPanel_Layout_AboveWithDemoRow_NoOverlap),
            UnitTestsConicProperties.UnifiedPanel_Layout_AboveWithDemoRow_NoOverlap),
        (nameof(UnitTestsConicProperties.ConicHyperbola_ResizeKeepsAsymptoteCoveringCurve),
            UnitTestsConicProperties.ConicHyperbola_ResizeKeepsAsymptoteCoveringCurve),
        (nameof(UnitTestsConicProperties.UnifiedPanel_Layout_AvoidsFrameAndKeepOut),
            UnitTestsConicProperties.UnifiedPanel_Layout_AvoidsFrameAndKeepOut),
        (nameof(UnitTestsConicProperties.Conic_FocusDots_SolidSinglePointPieces_AndMelt),
            UnitTestsConicProperties.Conic_FocusDots_SolidSinglePointPieces_AndMelt),
        (nameof(UnitTestsElemFunc.ElemFunc_DefaultsAndMathSampling),
            UnitTestsElemFunc.ElemFunc_DefaultsAndMathSampling),
        (nameof(UnitTestsElemFunc.ElemFunc_ClippingStrictInsideBox_AndParamRanges),
            UnitTestsElemFunc.ElemFunc_ClippingStrictInsideBox_AndParamRanges),
        (nameof(UnitTestsElemFunc.ElemFunc_FormulaFormatting),
            UnitTestsElemFunc.ElemFunc_FormulaFormatting),
        (nameof(UnitTestsElemFunc.ElemFunc_SerializerV41_RoundTrip_And_V40Fallback_And_Clone),
            UnitTestsElemFunc.ElemFunc_SerializerV41_RoundTrip_And_V40Fallback_And_Clone),
        (nameof(UnitTestsElemFunc.ElemFunc_SerializerV42_RoundTrip_And_V41Fallback),
            UnitTestsElemFunc.ElemFunc_SerializerV42_RoundTrip_And_V41Fallback),
        (nameof(UnitTestsElemFunc.ElemFunc_AuxGeometry_AndAxesSupport),
            UnitTestsElemFunc.ElemFunc_AuxGeometry_AndAxesSupport),
        (nameof(UnitTestsElemFunc.ElemFunc_CatalogCards_AndToolNames),
            UnitTestsElemFunc.ElemFunc_CatalogCards_AndToolNames),
        (nameof(UnitTestsElemFunc.ElemFunc_PlotDemo_Samples_TraceProgress_And_Clamping),
            UnitTestsElemFunc.ElemFunc_PlotDemo_Samples_TraceProgress_And_Clamping),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_Compare_FourLines_Reference_Intersections_And_Undo),
            UnitTestsElemFuncPanel.ElemFunc_Compare_FourLines_Reference_Intersections_And_Undo),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_Compare_PanelToggle_Undo_AndSpacing),
            UnitTestsElemFuncPanel.ElemFunc_Compare_PanelToggle_Undo_AndSpacing),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_Handles_Positions_And_Inverse),
            UnitTestsElemFuncPanel.ElemFunc_Handles_Positions_And_Inverse),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_PowerHandle_Readout_AndHit),
            UnitTestsElemFuncPanel.ElemFunc_PowerHandle_Readout_AndHit),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_PanelLayout_Dropdown_Forced_Toggle),
            UnitTestsElemFuncPanel.ElemFunc_PanelLayout_Dropdown_Forced_Toggle),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_PanelForced_ToggleAndStable),
            UnitTestsElemFuncPanel.ElemFunc_PanelForced_ToggleAndStable),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_Demo_Readout_And_ForcedBounds),
            UnitTestsElemFuncPanel.ElemFunc_Demo_Readout_And_ForcedBounds),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_OriginSnap_And_FuncUndo),
            UnitTestsElemFuncPanel.ElemFunc_OriginSnap_And_FuncUndo),
        (nameof(UnitTestsElemFuncPanel.ElemFunc_RangeHandles_And_UnitLock_Undo),
            UnitTestsElemFuncPanel.ElemFunc_RangeHandles_And_UnitLock_Undo),
        (nameof(UnitTestsElemFuncPanel.ElemFuncPanel_SerializerV42_RoundTrip_And_V41Fallback),
            UnitTestsElemFuncPanel.ElemFuncPanel_SerializerV42_RoundTrip_And_V41Fallback),
        (nameof(UnitTestsElemFuncBatch2.ElemFuncBatch2_Defaults_LinearAndQuadratic_Sampling),
            UnitTestsElemFuncBatch2.ElemFuncBatch2_Defaults_LinearAndQuadratic_Sampling),
        (nameof(UnitTestsElemFuncBatch2.ElemFuncBatch2_CheckFunc_Sampling_Branches_Aux_AndFormula),
            UnitTestsElemFuncBatch2.ElemFuncBatch2_CheckFunc_Sampling_Branches_Aux_AndFormula),
        (nameof(UnitTestsElemFuncBatch2.ElemFuncBatch2_Handles_Positions_And_DragInverse),
            UnitTestsElemFuncBatch2.ElemFuncBatch2_Handles_Positions_And_DragInverse),
        (nameof(UnitTestsElemFuncBatch2.ElemFuncBatch2_RangeHandles_Undo_And_FieldSetters),
            UnitTestsElemFuncBatch2.ElemFuncBatch2_RangeHandles_Undo_And_FieldSetters),
        (nameof(UnitTestsElemFuncBatch2.ElemFuncBatch2_Panel_Demo_Forced),
            UnitTestsElemFuncBatch2.ElemFuncBatch2_Panel_Demo_Forced),
        (nameof(UnitTestsElemFuncBatch2.ElemFuncBatch2_SerializerV43_RoundTrip_And_V42Fallback),
            UnitTestsElemFuncBatch2.ElemFuncBatch2_SerializerV43_RoundTrip_And_V42Fallback),
        (nameof(UnitTestsElemFuncInterval.ElemFuncInterval_Extrema_Quadratic_And_CheckFunc),
            UnitTestsElemFuncInterval.ElemFuncInterval_Extrema_Quadratic_And_CheckFunc),
        (nameof(UnitTestsElemFuncInterval.ElemFuncInterval_Handles_DragInverse_And_Undo),
            UnitTestsElemFuncInterval.ElemFuncInterval_Handles_DragInverse_And_Undo),
        (nameof(UnitTestsElemFuncInterval.ElemFuncInterval_TrigPanel_Layout_And_Toggles),
            UnitTestsElemFuncInterval.ElemFuncInterval_TrigPanel_Layout_And_Toggles),
        (nameof(UnitTestsElemFuncInterval.ElemFuncInterval_SerializerV44_RoundTrip_And_V43Fallback),
            UnitTestsElemFuncInterval.ElemFuncInterval_SerializerV44_RoundTrip_And_V43Fallback),
        (nameof(UnitTestsTrigOptimization.TrigOptimization_SineDefaultView_Range_Parity_AndPeakUndo),
            UnitTestsTrigOptimization.TrigOptimization_SineDefaultView_Range_Parity_AndPeakUndo),
        (nameof(UnitTestsTrigOptimization.TrigOptimization_CosineParity_AndTroughUndo),
            UnitTestsTrigOptimization.TrigOptimization_CosineParity_AndTroughUndo),
        (nameof(UnitTestsTrigOptimization.TrigOptimization_TangentMultiBranch_Asymptotes_AndDemo),
            UnitTestsTrigOptimization.TrigOptimization_TangentMultiBranch_Asymptotes_AndDemo),
        (nameof(UnitTestsTrigOptimization.TrigOptimization_PanelNoPeriods_Overflow_AndPreview),
            UnitTestsTrigOptimization.TrigOptimization_PanelNoPeriods_Overflow_AndPreview),
        (nameof(UnitTestsTrigOptimization.TrigOptimization_SerializerV46_Placeholders_AndLegacyThreePoint),
            UnitTestsTrigOptimization.TrigOptimization_SerializerV46_Placeholders_AndLegacyThreePoint),
        (nameof(UnitTestsElemFuncStageA.ElemFuncStageA_FourWindow_FrameSamplingAndUndo),
            UnitTestsElemFuncStageA.ElemFuncStageA_FourWindow_FrameSamplingAndUndo),
        (nameof(UnitTestsElemFuncStageA.ElemFuncStageA_SerializerV46_RoundTrip_And_V45Fallback),
            UnitTestsElemFuncStageA.ElemFuncStageA_SerializerV46_RoundTrip_And_V45Fallback),
        (nameof(UnitTestsElemFuncStageA.ElemFuncStageA_SpatialGridRefreshesOnRangeExtend),
            UnitTestsElemFuncStageA.ElemFuncStageA_SpatialGridRefreshesOnRangeExtend),
        (nameof(UnitTestsElemFuncStageA.ElemFuncStageA_AxesExtentsTightEnds_ArrowCovered),
            UnitTestsElemFuncStageA.ElemFuncStageA_AxesExtentsTightEnds_ArrowCovered),
        (nameof(UnitTestsElemFuncStageA.ElemFuncStageA_DemoHidesOriginalCurve_AndRestoresOnExit),
            UnitTestsElemFuncStageA.ElemFuncStageA_DemoHidesOriginalCurve_AndRestoresOnExit),
        (nameof(UnitTestsElemFuncStageB.ElemFuncStageB_UnifiedDemo_AllKinds_AndTrig),
            UnitTestsElemFuncStageB.ElemFuncStageB_UnifiedDemo_AllKinds_AndTrig),
        (nameof(UnitTestsElemFuncStageB.ElemFuncStageB_PowerFiveLines_CompareSamplingAndUndo),
            UnitTestsElemFuncStageB.ElemFuncStageB_PowerFiveLines_CompareSamplingAndUndo),
        (nameof(UnitTestsElemFuncWave.ElemFuncWave_ParamsSamplingClipGhost),
            UnitTestsElemFuncWave.ElemFuncWave_ParamsSamplingClipGhost),
        (nameof(UnitTestsElemFuncWave.ElemFuncWave_FormulaAndCatalogPreview),
            UnitTestsElemFuncWave.ElemFuncWave_FormulaAndCatalogPreview),
        (nameof(UnitTestsElemFuncWave.ElemFuncWave_HandlesDragAndUndo),
            UnitTestsElemFuncWave.ElemFuncWave_HandlesDragAndUndo),
        (nameof(UnitTestsElemFuncWave.ElemFuncWave_FourWindowIntervalAndFivePointDemo),
            UnitTestsElemFuncWave.ElemFuncWave_FourWindowIntervalAndFivePointDemo),
        (nameof(UnitTestsElemFuncWave.ElemFuncWave_SerializerV46AndPanel),
            UnitTestsElemFuncWave.ElemFuncWave_SerializerV46AndPanel),
        (nameof(UnitTestsCore.RawInputSegmentBuffer_AheadOfPointer_NoBackwardAndKeepsTail),
            UnitTestsCore.RawInputSegmentBuffer_AheadOfPointer_NoBackwardAndKeepsTail),
        (nameof(UnitTestsCore.RawInputSegmentBuffer_RejectsNoiseAndBackwardPoints),
            UnitTestsCore.RawInputSegmentBuffer_RejectsNoiseAndBackwardPoints),
        (nameof(UnitTestsCore.RawInputSegmentBuffer_ScaleMismatch_DoesNotOvershoot),
            UnitTestsCore.RawInputSegmentBuffer_ScaleMismatch_DoesNotOvershoot),
        (nameof(UnitTestsCore.UiScale_Snap_To_Nearest_Tier),
            UnitTestsCore.UiScale_Snap_To_Nearest_Tier),
        (nameof(UnitTestsCore.CaptureButtons_FourButtons_OrderAndClampedInViewport),
            UnitTestsCore.CaptureButtons_FourButtons_OrderAndClampedInViewport),
        (nameof(UnitTestsCore.BoardCapturePlacement_NormalAndTall_TopCenteredWithWriteSpace),
            UnitTestsCore.BoardCapturePlacement_NormalAndTall_TopCenteredWithWriteSpace),
        (nameof(UnitTestsCore.DocColorInvert_PreservesHue_And_SoftensBlackWhite),
            UnitTestsCore.DocColorInvert_PreservesHue_And_SoftensBlackWhite),
        (nameof(UnitTestsCore.RadialBandStep_DuplicateColors_VisitsEverySlot),
            UnitTestsCore.RadialBandStep_DuplicateColors_VisitsEverySlot),
        (nameof(UnitTestsCore.RadialBandStep_FallsBackWhenSlotUnusable),
            UnitTestsCore.RadialBandStep_FallsBackWhenSlotUnusable),
        (nameof(UnitTestsCore.LockedObjects_ExcludedFromMarqueeLasso_AndNeverMixedInSelection),
            UnitTestsCore.LockedObjects_ExcludedFromMarqueeLasso_AndNeverMixedInSelection),
        (nameof(UnitTestsCore.StrokeCloneAndDeserialize_PreservePressureAndRecomputeBounds),
            UnitTestsCore.StrokeCloneAndDeserialize_PreservePressureAndRecomputeBounds),
        (nameof(UnitTestsCore.LibraryPlacement_DoesNotClipTop_WhenBarOnTopOrSideOrTallContent),
            UnitTestsCore.LibraryPlacement_DoesNotClipTop_WhenBarOnTopOrSideOrTallContent),
        (nameof(UnitTestsCore.AtomicWrite_ReplacesCleanly_AndRecoversFromTransientLock),
            UnitTestsCore.AtomicWrite_ReplacesCleanly_AndRecoversFromTransientLock),
        (nameof(UnitTestsCore.Sector_Bounds_IncludeArcBulge),
            UnitTestsCore.Sector_Bounds_IncludeArcBulge),
        (nameof(UnitTestsCamera.Camera_Helpers_RoundTrip_At_Scale1),
            UnitTestsCamera.Camera_Helpers_RoundTrip_At_Scale1),
        (nameof(UnitTestsCamera.Camera_Helpers_ScaleFormula_IsSymmetric),
            UnitTestsCamera.Camera_Helpers_ScaleFormula_IsSymmetric),
        (nameof(UnitTestsCamera.DocPanFling_FastFlick_CoastsAndDecays_SlowDragDoesNot),
            UnitTestsCamera.DocPanFling_FastFlick_CoastsAndDecays_SlowDragDoesNot),
        (nameof(UnitTestsCamera.TouchGestures_ZoomedOut_UsesScreenCoordsForPairDistAndPath),
            UnitTestsCamera.TouchGestures_ZoomedOut_UsesScreenCoordsForPairDistAndPath),
        (nameof(UnitTestsCamera.DocPan_PenHotkey_ExitsHandModeWithoutCyclingColor),
            UnitTestsCamera.DocPan_PenHotkey_ExitsHandModeWithoutCyclingColor),
        (nameof(UnitTestsCamera.BoardSwitch_ResetsZoomTo100_AndRestoresDocZoom),
            UnitTestsCamera.BoardSwitch_ResetsZoomTo100_AndRestoresDocZoom),
        ("UnitTestsCamera.BoardPan_At100Pct_AllowsVerticalAndLocksHorizontal_At200Pct_AllowsBounded2D",
            UnitTestsCamera.BoardPan_At100Pct_AllowsVerticalAndLocksHorizontal_At200Pct_AllowsBounded2D),
        (nameof(UnitTestsCamera.Camera_BoardPlanA_BoundsAndReset),
            UnitTestsCamera.Camera_BoardPlanA_BoundsAndReset),
        (nameof(UnitTestsOverlay.OverlayCoords_SecondaryScreen_CanvasWindow_RoundTrip),
            UnitTestsOverlay.OverlayCoords_SecondaryScreen_CanvasWindow_RoundTrip),
        (nameof(UnitTestsOverlay.OverlayCoords_SecondaryScreen_VisibleCanvas_NoDoubleOrigin),
            UnitTestsOverlay.OverlayCoords_SecondaryScreen_VisibleCanvas_NoDoubleOrigin),
        (nameof(UnitTestsOverlay.OverlayCoords_SecondaryScreen_Clip_And_ScreenToWindow),
            UnitTestsOverlay.OverlayCoords_SecondaryScreen_Clip_And_ScreenToWindow),
        (nameof(UnitTestsOverlay.WindowZOrderPolicy_BoardPdfFollowPref_DesktopPptTopmost),
            UnitTestsOverlay.WindowZOrderPolicy_BoardPdfFollowPref_DesktopPptTopmost),
        (nameof(UnitTestsPpt.PptComSource_NativePowerPointMoniker_IsRecognized),
            UnitTestsPpt.PptComSource_NativePowerPointMoniker_IsRecognized),
        (nameof(UnitTestsPpt.ComLate_TwoArgOrder_IsReversed),
            UnitTestsPpt.ComLate_TwoArgOrder_IsReversed),
        (nameof(UnitTestsPpt.PptStore_HasPageFile_TracksDisk),
            UnitTestsPpt.PptStore_HasPageFile_TracksDisk),
        (nameof(UnitTestsPpt.PptFocus_ClampAxis_CentersSmallImage_ClampsZoomedImage),
            UnitTestsPpt.PptFocus_ClampAxis_CentersSmallImage_ClampsZoomedImage),
        (nameof(UnitTestsPpt.PptComSource_FallbackVk_And_BusyHr),
            UnitTestsPpt.PptComSource_FallbackVk_And_BusyHr),
        (nameof(UnitTestsPpt.PptWatcher_ExitFails_RetriesUntilDelivered),
            UnitTestsPpt.PptWatcher_ExitFails_RetriesUntilDelivered),
        (nameof(UnitTestsPpt.BuildPptHotkeys_IncludesRedoBoardAndRespectsCustomKeyMap),
            UnitTestsPpt.BuildPptHotkeys_IncludesRedoBoardAndRespectsCustomKeyMap),
        (nameof(UnitTestsPpt.BuildPptHotkeys_SkipsUnmodifiedLetterAndDedupes),
            UnitTestsPpt.BuildPptHotkeys_SkipsUnmodifiedLetterAndDedupes),
        (nameof(UnitTestsUiProfile.UiCatalog_StableIds_AndLegacyMapping),
            UnitTestsUiProfile.UiCatalog_StableIds_AndLegacyMapping),
        (nameof(UnitTestsUiProfile.UiProfileJson_RoundTrip),
            UnitTestsUiProfile.UiProfileJson_RoundTrip),
        ("UiProfile.FreshUserDefault_HasLabelsSecondaryBottomCornersAndAssistiveDot",
            UnitTestsUiProfile.FreshUserDefault_HasLabelsSecondaryBottomCornersAndAssistiveDot),
        (nameof(UnitTestsUiProfile.UiProfileMigration_LegacyUnpinnedAndOrder),
            UnitTestsUiProfile.UiProfileMigration_LegacyUnpinnedAndOrder),
        (nameof(UnitTestsUiProfile.UiProfileValidator_Rules_ProtectedCapacityAndWarnings),
            UnitTestsUiProfile.UiProfileValidator_Rules_ProtectedCapacityAndWarnings),
        (nameof(UnitTestsUiProfile.UiProfileValidator_WarningsAndTouchLimit),
            UnitTestsUiProfile.UiProfileValidator_WarningsAndTouchLimit),
        (nameof(UnitTestsUiProfile.UiLayoutSolver_CapacityAnchorsAndAttach),
            UnitTestsUiProfile.UiLayoutSolver_CapacityAnchorsAndAttach),
        (nameof(UnitTestsUiProfile.UiProfileStore_SaveLoadActiveAndIdSafety),
            UnitTestsUiProfile.UiProfileStore_SaveLoadActiveAndIdSafety),
        (nameof(UnitTestsUiProfile.UiProfileStore_LegacyMigrationBackupAndCorruption),
            UnitTestsUiProfile.UiProfileStore_LegacyMigrationBackupAndCorruption),
        (nameof(UnitTestsUiProfile.UiLayoutSolver_MeasureBar_ExactGroupedWidthAndOffsets),
            UnitTestsUiProfile.UiLayoutSolver_MeasureBar_ExactGroupedWidthAndOffsets),
        (nameof(UnitTestsUiProfile.UiLayoutSolver_TryPlaceOriginByAnchor_ArbitraryArea),
            UnitTestsUiProfile.UiLayoutSolver_TryPlaceOriginByAnchor_ArbitraryArea),
        (nameof(UnitTestsUiProfile.UiCatalog_GroupOf_MatchesLegacyMainBar),
            UnitTestsUiProfile.UiCatalog_GroupOf_MatchesLegacyMainBar),
        (nameof(UnitTestsUiProfile.UiLayoutSolver_MeasureMainBar_ExactWidths),
            UnitTestsUiProfile.UiLayoutSolver_MeasureMainBar_ExactWidths),
        (nameof(UnitTestsUiProfile.UiProfileValidator_MainBarWidthUnified),
            UnitTestsUiProfile.UiProfileValidator_MainBarWidthUnified),
        (nameof(UnitTestsUiProfile.UiLayoutSolver_SolveSecondaryRect_RuntimeGeometry),
            UnitTestsUiProfile.UiLayoutSolver_SolveSecondaryRect_RuntimeGeometry),
        (nameof(UnitTestsUiProfile.UiProfileStore_CopyDeleteExportImport),
            UnitTestsUiProfile.UiProfileStore_CopyDeleteExportImport),
        (nameof(UnitTestsUiProfile.ProfileEditorLauncher_PathResolution_AndArguments),
            UnitTestsUiProfile.ProfileEditorLauncher_PathResolution_AndArguments),
        (nameof(UnitTestsUiProfile.UiProfileStartup_PrioritiesAndLegacyMtime),
            UnitTestsUiProfile.UiProfileStartup_PrioritiesAndLegacyMtime),
        (nameof(UnitTestsUiProfile.ProfileHandoff_DecodesAndGateBlocksRiskyStates),
            UnitTestsUiProfile.ProfileHandoff_DecodesAndGateBlocksRiskyStates),
        (nameof(UnitTestsUiProfile.TouchGesturePrefs_ProfileMappingDefaultsAndToggles),
            UnitTestsUiProfile.TouchGesturePrefs_ProfileMappingDefaultsAndToggles),
        (nameof(UnitTestsUiProfilePrefs.UiProfilePreferences_KeysAndLegacyFallbackDefaults),
            UnitTestsUiProfilePrefs.UiProfilePreferences_KeysAndLegacyFallbackDefaults),
        (nameof(UnitTestsUiProfilePrefs.UiProfilePreferences_ResolvePriorityAndWritePreserve),
            UnitTestsUiProfilePrefs.UiProfilePreferences_ResolvePriorityAndWritePreserve),
        (nameof(UnitTestsUiProfilePrefs.UiProfilePreferences_CanvasTopmost_DefaultOn_OffWritesZero),
            UnitTestsUiProfilePrefs.UiProfilePreferences_CanvasTopmost_DefaultOn_OffWritesZero),
        (nameof(UnitTestsUiProfilePrefs.UiProfilePreferences_RadialPalette_DefaultOn_OffWritesZero),
            UnitTestsUiProfilePrefs.UiProfilePreferences_RadialPalette_DefaultOn_OffWritesZero),
        (nameof(UnitTestsBarLayout.UiBarLayout_AnchorPlacement_MatchesLegacyDefaultsAndSolver),
            UnitTestsBarLayout.UiBarLayout_AnchorPlacement_MatchesLegacyDefaultsAndSolver),
        (nameof(UnitTestsBarLayout.UiBarLayout_ActionMapping_ItemsFallbackAndCache),
            UnitTestsBarLayout.UiBarLayout_ActionMapping_ItemsFallbackAndCache),
        (nameof(UnitTestsBarLayout.UiRuntimeMode_PrecedenceAndOverrideMerge),
            UnitTestsBarLayout.UiRuntimeMode_PrecedenceAndOverrideMerge),
        (nameof(UnitTestsBarLayout.UiBarLayout_FollowingMainBar_PlacementAndEdgeFallback),
            UnitTestsBarLayout.UiBarLayout_FollowingMainBar_PlacementAndEdgeFallback),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_HorizontalMergedLayout_MenuCenteredAndNoOverlap),
            UnitTestsPageZoomBar.PageZoomBar_HorizontalMergedLayout_MenuCenteredAndNoOverlap),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_VerticalMergedLayout_StacksAndZoomOrder),
            UnitTestsPageZoomBar.PageZoomBar_VerticalMergedLayout_StacksAndZoomOrder),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_VerticalPopups_OpenInwardAndClamped),
            UnitTestsPageZoomBar.PageZoomBar_VerticalPopups_OpenInwardAndClamped),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_Positions_SymmetricAndFollowMainBar),
            UnitTestsPageZoomBar.PageZoomBar_Positions_SymmetricAndFollowMainBar),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_SplitModeIndependentVerticalZoomGeometry),
            UnitTestsPageZoomBar.PageZoomBar_SplitModeIndependentVerticalZoomGeometry),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_PptZoomLadder_StepUpAndBackTo100),
            UnitTestsPageZoomBar.PageZoomBar_PptZoomLadder_StepUpAndBackTo100),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_BottomCenterPlacementAndMainBarAvoidance),
            UnitTestsPageZoomBar.PageZoomBar_BottomCenterPlacementAndMainBarAvoidance),
        (nameof(UnitTestsPageZoomBar.PageZoomBar_MasterSwitchHidesAllBars),
            UnitTestsPageZoomBar.PageZoomBar_MasterSwitchHidesAllBars),
        (nameof(UnitTestsUiLayoutS1.UiProfile_VerticalBarSizeAndOverflow),
            UnitTestsUiLayoutS1.UiProfile_VerticalBarSizeAndOverflow),
        (nameof(UnitTestsUiLayoutS1.UiProfile_ShowLabelsDefaults),
            UnitTestsUiLayoutS1.UiProfile_ShowLabelsDefaults),
        (nameof(UnitTestsUiLayoutS1.UiProfile_SecondaryIconOnlyCompactAndIndependentAnchor),
            UnitTestsUiLayoutS1.UiProfile_SecondaryIconOnlyCompactAndIndependentAnchor),
        (nameof(UnitTestsUiLayoutS1.UiProfile_SecondaryNarrowerThanMaxColumns),
            UnitTestsUiLayoutS1.UiProfile_SecondaryNarrowerThanMaxColumns),
        (nameof(UnitTestsUiLayoutS1.UiProfile_PlaceAttachedFollowsVerticalBar),
            UnitTestsUiLayoutS1.UiProfile_PlaceAttachedFollowsVerticalBar),
        (nameof(UnitTestsUiLayoutS1.UiLayoutSolver_SolveSecondaryRect_VerticalParentStacksColumns),
            UnitTestsUiLayoutS1.UiLayoutSolver_SolveSecondaryRect_VerticalParentStacksColumns),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_ComputeGroups_SingleAndDualBar),
            UnitTestsToolbarSettings.ToolbarSettings_ComputeGroups_SingleAndDualBar),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_Dividers_LayoutCollapseAndWidth),
            UnitTestsToolbarSettings.ToolbarSettings_Dividers_LayoutCollapseAndWidth),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_LockedCells_CursorAndMoreStayProtected),
            UnitTestsToolbarSettings.ToolbarSettings_LockedCells_CursorAndMoreStayProtected),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_OrientationPlacementLinkage),
            UnitTestsToolbarSettings.ToolbarSettings_OrientationPlacementLinkage),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_ComputeGeometry_HeightAndNoOverlap),
            UnitTestsToolbarSettings.ToolbarSettings_ComputeGeometry_HeightAndNoOverlap),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_QuickRadialAndCoursewareGeometry),
            UnitTestsToolbarSettings.ToolbarSettings_QuickRadialAndCoursewareGeometry),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_QuickRadialMasterRow_AboveDotRow),
            UnitTestsToolbarSettings.ToolbarSettings_QuickRadialMasterRow_AboveDotRow),
        (nameof(UnitTestsToolbarSettings.ToolbarSettings_LayoutPresets_MatchAndGeometry),
            UnitTestsToolbarSettings.ToolbarSettings_LayoutPresets_MatchAndGeometry),
        (nameof(UnitTestsCore.SettingsSaveGate_Schedule_Coalesces_AndFailureThrottlesToast),
            UnitTestsCore.SettingsSaveGate_Schedule_Coalesces_AndFailureThrottlesToast),
        (nameof(UnitTestsCore.Settings_TrySave_FailureReturnsReason_SuccessRoundTrip),
            UnitTestsCore.Settings_TrySave_FailureReturnsReason_SuccessRoundTrip),
        (nameof(UnitTestsCore.UserDataPaths_NonSystemDrive_AndConfigurationMigration),
            UnitTestsCore.UserDataPaths_NonSystemDrive_AndConfigurationMigration),
        (nameof(UnitTestsAlgo.IdleMemoryTrimmer_StateTransitions),
            UnitTestsAlgo.IdleMemoryTrimmer_StateTransitions),
        (nameof(UnitTestsR12.IdleMemoryTrimmer_PostModeAndLowRamTimings),
            UnitTestsR12.IdleMemoryTrimmer_PostModeAndLowRamTimings),
        (nameof(UnitTestsR12.DocCamSnapshot_CompactAndRestoreRoundtrip),
            UnitTestsR12.DocCamSnapshot_CompactAndRestoreRoundtrip),
        (nameof(UnitTestsAlgo.TileSyncBudget_PrioritizesFocus_And_ProgressesAtLeastOne),
            UnitTestsAlgo.TileSyncBudget_PrioritizesFocus_And_ProgressesAtLeastOne),
        (nameof(UnitTestsAlgo.TileSyncCatchUp_Transitions_And_HasTileCatchUpWindow),
            UnitTestsAlgo.TileSyncCatchUp_Transitions_And_HasTileCatchUpWindow),
        (nameof(UnitTestsPerf.MultiMonitorSkip_SkipsCleanSecondary_And_CleansUpLeavingPointer),
            UnitTestsPerf.MultiMonitorSkip_SkipsCleanSecondary_And_CleansUpLeavingPointer),
        (nameof(UnitTestsPerf.FramePressureValve_EntersOnSustainedSlow_RecoversOnFast),
            UnitTestsPerf.FramePressureValve_EntersOnSustainedSlow_RecoversOnFast),
        (nameof(UnitTestsPerf.StrokeSimplifier_FreezesTailForTaper_And_CompressesMiddle),
            UnitTestsPerf.StrokeSimplifier_FreezesTailForTaper_And_CompressesMiddle),
        (nameof(UnitTestsPerf.ShapeMelt_ExactPolyline_RoundTrip_And_BypassesTaperAndSimplifier),
            UnitTestsPerf.ShapeMelt_ExactPolyline_RoundTrip_And_BypassesTaperAndSimplifier),
        (nameof(UnitTestsPerf.ShapeAnchorSnap_FindsVertexCenterOrigin_And_RespectsRadius),
            UnitTestsPerf.ShapeAnchorSnap_FindsVertexCenterOrigin_And_RespectsRadius),
        (nameof(UnitTestsPerf.ShapeShiftAspect_LocksSquareAndCircle),
            UnitTestsPerf.ShapeShiftAspect_LocksSquareAndCircle),
        (nameof(UnitTestsPlugins.PluginCatalog_JsonSourceGen_RoundTrip),
            UnitTestsPlugins.PluginCatalog_JsonSourceGen_RoundTrip),
        (nameof(UnitTestsPlugins.PluginPaths_PrefersHigherVersion_AndPortableOnTie),
            UnitTestsPlugins.PluginPaths_PrefersHigherVersion_AndPortableOnTie),
        (nameof(UnitTestsPlugins.PluginRegistry_ImportOfflineZip_ValidAndRejectsZipSlip),
            UnitTestsPlugins.PluginRegistry_ImportOfflineZip_ValidAndRejectsZipSlip),
        (nameof(UnitTestsPlugins.PluginPipe_RoundTrip_RequestAndResponse),
            UnitTestsPlugins.PluginPipe_RoundTrip_RequestAndResponse),
        (nameof(UnitTestsPlugins.PluginProcessManager_IdleTimeout_Calculation),
            UnitTestsPlugins.PluginProcessManager_IdleTimeout_Calculation),
        (nameof(UnitTestsPlugins.PluginHost_AiInstalledFlag_TogglesCleanly),
            UnitTestsPlugins.PluginHost_AiInstalledFlag_TogglesCleanly),
        (nameof(UnitTestsPlugins.PluginHost_DocCam_IsBuiltinEvenWhenPluginDirsEmpty),
            UnitTestsPlugins.PluginHost_DocCam_IsBuiltinEvenWhenPluginDirsEmpty),
        (nameof(UnitTestsPlugins.PluginClipboard_CompositeTransparentAndPngHeader),
            UnitTestsPlugins.PluginClipboard_CompositeTransparentAndPngHeader),
        (nameof(UnitTestsPlugins.PluginRegistry_BuiltinCatalog_ContainsPdfiumAndAi),
            UnitTestsPlugins.PluginRegistry_BuiltinCatalog_ContainsPdfiumAndAi),
        (nameof(UnitTestsPlugins.UpdateSwapScript_PreservesPortablePluginsAndPersonalFiles),
            UnitTestsPlugins.UpdateSwapScript_PreservesPortablePluginsAndPersonalFiles),
        (nameof(UnitTestsPlugins.UpdateFeed_MigrateFromOldBackups_MigratesPdfiumAndCleansRootSkia),
            UnitTestsPlugins.UpdateFeed_MigrateFromOldBackups_MigratesPdfiumAndCleansRootSkia),
        (nameof(UnitTestsPlugins.UpdateSafety_IsProtectedSystemDir_DetectsDesktopDownloadsAndAllowsDedicatedChild),
            UnitTestsPlugins.UpdateSafety_IsProtectedSystemDir_DetectsDesktopDownloadsAndAllowsDedicatedChild),
        (nameof(UnitTestsPlugins.UpdateSafety_IsKnownAppEntry_SeparatesAppAndUserFiles),
            UnitTestsPlugins.UpdateSafety_IsKnownAppEntry_SeparatesAppAndUserFiles),
        (nameof(UnitTestsPlugins.UpdateSafety_RescueAndCleanup_ProtectsMixedBackupAndRestoresUserFiles),
            UnitTestsPlugins.UpdateSafety_RescueAndCleanup_ProtectsMixedBackupAndRestoresUserFiles),
        (nameof(UnitTestsPlugins.PluginVersioning_UpdateDecision_HandlesLegacyAndPluginVersions),
            UnitTestsPlugins.PluginVersioning_UpdateDecision_HandlesLegacyAndPluginVersions),
        (nameof(UnitTestsPlugins.PluginVersioning_HostCompatibility_IsFailOpenAndRejectsFutureHost),
            UnitTestsPlugins.PluginVersioning_HostCompatibility_IsFailOpenAndRejectsFutureHost),
        (nameof(UnitTestsPlugins.PluginRegistry_InstallZipToDir_RejectsVersionMismatchAndKeepsOld),
            UnitTestsPlugins.PluginRegistry_InstallZipToDir_RejectsVersionMismatchAndKeepsOld),
        (nameof(UnitTestsPlugins.PluginRegistry_InstallZipToDir_StampsPluginVersionForLegacyPackage),
            UnitTestsPlugins.PluginRegistry_InstallZipToDir_StampsPluginVersionForLegacyPackage),
        (nameof(UnitTestsPlugins.PluginGate_DocumentFilter_MatchesPdfAvailability),
            UnitTestsPlugins.PluginGate_DocumentFilter_MatchesPdfAvailability),
        (nameof(UnitTestsPlugins.PluginPaths_RecoverInterruptedSwaps_RestoresOldDir),
            UnitTestsPlugins.PluginPaths_RecoverInterruptedSwaps_RestoresOldDir),

        // 启动参数解析（2026-12-08）：mode 判定 / 开关白名单 / --lang / --startup / 语言优先级。
        // 以前这段逻辑埋在 Run() 的 848 行里、零覆盖，踩过"--norawinput 被当成自检 mode"的坑。
        (nameof(UnitTestsArgs.Args_ResolveMode_EmptyAndNull),
            UnitTestsArgs.Args_ResolveMode_EmptyAndNull),
        (nameof(UnitTestsArgs.Args_ResolveMode_RealModeIsRecognized),
            UnitTestsArgs.Args_ResolveMode_RealModeIsRecognized),
        (nameof(UnitTestsArgs.Args_ResolveMode_SwitchIsNotMode),
            UnitTestsArgs.Args_ResolveMode_SwitchIsNotMode),
        (nameof(UnitTestsArgs.Args_ResolveMode_SwitchWithTrailingArgs),
            UnitTestsArgs.Args_ResolveMode_SwitchWithTrailingArgs),
        (nameof(UnitTestsArgs.Args_DataDir_IsNotSelfCheckMode),
            UnitTestsArgs.Args_DataDir_IsNotSelfCheckMode),
        (nameof(UnitTestsArgs.Args_IsSwitchNotMode_IsExactMatchOnly),
            UnitTestsArgs.Args_IsSwitchNotMode_IsExactMatchOnly),
        (nameof(UnitTestsArgs.Args_IsSelfCheck_FollowsMode),
            UnitTestsArgs.Args_IsSelfCheck_FollowsMode),
        (nameof(UnitTestsArgs.Args_GetLangArg_BasicAndFirstWins),
            UnitTestsArgs.Args_GetLangArg_BasicAndFirstWins),
        (nameof(UnitTestsArgs.Args_GetLangArg_MissingValueIsSafe),
            UnitTestsArgs.Args_GetLangArg_MissingValueIsSafe),
        (nameof(UnitTestsArgs.Args_HasFlag_ExactMatch),
            UnitTestsArgs.Args_HasFlag_ExactMatch),
        (nameof(UnitTestsArgs.Args_StartupPassive_BothSpellings),
            UnitTestsArgs.Args_StartupPassive_BothSpellings),
        (nameof(UnitTestsArgs.Args_PickLang_PriorityOrder),
            UnitTestsArgs.Args_PickLang_PriorityOrder),
        (nameof(UnitTestsArgs.Args_PickLang_BlankIsTreatedAsAbsent),
            UnitTestsArgs.Args_PickLang_BlankIsTreatedAsAbsent),
        (nameof(UnitTestsArgs.Args_GetProfileArg_BasicAndFirstWins),
            UnitTestsArgs.Args_GetProfileArg_BasicAndFirstWins),
        (nameof(UnitTestsArgs.Args_GetProfileArg_MissingOrBlankValueIsSafe),
            UnitTestsArgs.Args_GetProfileArg_MissingOrBlankValueIsSafe),
        (nameof(UnitTestsArgs.Args_DocCamSwitchAndActionHandoff),
            UnitTestsArgs.Args_DocCamSwitchAndActionHandoff),
        (nameof(UnitTestsArgs.Args_DesktopShortcuts_ShellShortcut_RoundTrip),
            UnitTestsArgs.Args_DesktopShortcuts_ShellShortcut_RoundTrip),
        (nameof(UnitTestsArgs.Args_ShouldStartInPassThrough_ByEntryScenario),
            UnitTestsArgs.Args_ShouldStartInPassThrough_ByEntryScenario),

        // 视频展台交互（2026-12-06）：工具/移动互斥、浮层不吞第一笔、两种橡皮档位路由、两步确认
        (nameof(UnitTestsDocCam.DocCam_HandModeAndPen_AreMutuallyExclusive),
            UnitTestsDocCam.DocCam_HandModeAndPen_AreMutuallyExclusive),
        (nameof(UnitTestsDocCam.DocCam_PopoverOutsidePress_ClosesAndFallsThrough),
            UnitTestsDocCam.DocCam_PopoverOutsidePress_ClosesAndFallsThrough),
        (nameof(UnitTestsDocCam.DocCam_EraserPresets_RouteToTheRightTool),
            UnitTestsDocCam.DocCam_EraserPresets_RouteToTheRightTool),
        (nameof(UnitTestsDocCam.DocCam_DestructiveAction_NeedsTwoTaps),
            UnitTestsDocCam.DocCam_DestructiveAction_NeedsTwoTaps),
        (nameof(UnitTestsDocCam.DocCam_EscapeClosesLayers_ButNeverTheSession),
            UnitTestsDocCam.DocCam_EscapeClosesLayers_ButNeverTheSession),
        (nameof(UnitTestsDocCam.DocCam_ImportLocalImage_EntersAlbumWithoutCopying),
            UnitTestsDocCam.DocCam_ImportLocalImage_EntersAlbumWithoutCopying),
        (nameof(UnitTestsDocCam.DocCam_PickedSendOrder_IsAlbumTopToBottom),
            UnitTestsDocCam.DocCam_PickedSendOrder_IsAlbumTopToBottom),
        (nameof(UnitTestsDocCam.DocCam_ComparePick_FirstLeftSecondRight),
            UnitTestsDocCam.DocCam_ComparePick_FirstLeftSecondRight),
        (nameof(UnitTestsDocCam.DocCam_SaveMode_SelectsAllByDefault),
            UnitTestsDocCam.DocCam_SaveMode_SelectsAllByDefault),
        (nameof(UnitTestsDocCam.DocCam_SavePicked_WritesOnePngPerPhoto),
            UnitTestsDocCam.DocCam_SavePicked_WritesOnePngPerPhoto),
        (nameof(UnitTestsDocCam.DocCam_TwoFingerGesture_ZoomsAndPansActivePane),
            UnitTestsDocCam.DocCam_TwoFingerGesture_ZoomsAndPansActivePane),
        (nameof(UnitTestsDocCam.DocCam_PalmContact_ClassifiesBySizeAndBaseline),
            UnitTestsDocCam.DocCam_PalmContact_ClassifiesBySizeAndBaseline),
        (nameof(UnitTestsDocCam.PalmErase_UsesSharedTouchEraseSession),
            UnitTestsDocCam.PalmErase_UsesSharedTouchEraseSession),
        (nameof(UnitTestsDocCam.PalmErase_UsesSharedEraserVisual),
            UnitTestsDocCam.PalmErase_UsesSharedEraserVisual),
        (nameof(UnitTestsDocCam.PalmErase_SessionSurvivesFingerHandoff),
            UnitTestsDocCam.PalmErase_SessionSurvivesFingerHandoff),
        (nameof(UnitTestsDocCam.PalmDetector_Thresholds_MatchReferenceProduct),
            UnitTestsDocCam.PalmDetector_Thresholds_MatchReferenceProduct),
        (nameof(UnitTestsDocCam.PalmErase_GuardWindow_BlocksRightAfterPen),
            UnitTestsDocCam.PalmErase_GuardWindow_BlocksRightAfterPen),

        // 阶段 4-1 呼出盘目录 / 小白点纯逻辑（2026-12-17）
        ("UnitTestsRadialDot.RadialIcons_AllSharedActionsMappedToMainAtlas",
            UnitTestsRadialDot.RadialIcons_AllSharedActionsMappedToMainAtlas),
        (nameof(UnitTestsRadialDot.RadialDot_Catalog_DefaultMatchesLegacyAndRoundTrips),
            UnitTestsRadialDot.RadialDot_Catalog_DefaultMatchesLegacyAndRoundTrips),
        (nameof(UnitTestsRadialDot.RadialDot_Catalog_ClampCenter_KeepsAll8SectorsInScreen),
            UnitTestsRadialDot.RadialDot_Catalog_ClampCenter_KeepsAll8SectorsInScreen),
        (nameof(UnitTestsRadialDot.RadialDot_AssistiveDot_FreePosAndSerialize),
            UnitTestsRadialDot.RadialDot_AssistiveDot_FreePosAndSerialize),
        (nameof(UnitTestsRadialDot.RadialDot_Catalog_CustomSectorPersistsAndResetsToDefault),
            UnitTestsRadialDot.RadialDot_Catalog_CustomSectorPersistsAndResetsToDefault),

        // 阶段 4-2 配置传输 / 历史清理默认 1 年（2026-12-19）
        (nameof(UnitTestsConfigTransfer.History_DefaultIsOneYear_AndZeroIsForever),
            UnitTestsConfigTransfer.History_DefaultIsOneYear_AndZeroIsForever),
        (nameof(UnitTestsConfigTransfer.ConfigTransfer_ExportImport_RoundTripAndPrivacyFilter),
            UnitTestsConfigTransfer.ConfigTransfer_ExportImport_RoundTripAndPrivacyFilter),
        (nameof(UnitTestsR12.StrokeTaper_ModeledCatchUpTail_TapersSmoothlyWithoutNeedle),
            UnitTestsR12.StrokeTaper_ModeledCatchUpTail_TapersSmoothlyWithoutNeedle),
        (nameof(UnitTestsR12.PageBarFade_IdleAlphaHoverTapHoldAndZeroFpsSteady),
            UnitTestsR12.PageBarFade_IdleAlphaHoverTapHoldAndZeroFpsSteady),
    };

    public static int Run(string[] args)
    {
        string filter = args.Length > 1 ? args[1] : "";
        ApplyIsolation();

        var selected = new List<(string Name, Action Body)>();
        foreach (var t in Tests)
            if (filter.Length == 0
                || t.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                selected.Add(t);

        if (selected.Count == 0)
        {
            Console.WriteLine($"没有匹配 \"{filter}\" 的单元测试");
            return 1;
        }

        int failed = 0;
        var all = Stopwatch.StartNew();
        foreach (var t in selected)
        {
            var one = Stopwatch.StartNew();
            try
            {
                t.Body();
                Console.WriteLine($"PASS {t.Name} ({one.ElapsedMilliseconds} ms)");
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine($"FAIL {t.Name}: {ex.Message}");
            }
        }

        Console.WriteLine($"unit tests: {selected.Count - failed} passed / {failed} failed / {all.ElapsedMilliseconds} ms");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>和 --selfcheck 同一套隔离：测试绝不碰用户真实配置 / 板书 / 历史。</summary>
    private static void ApplyIsolation()
    {
        string tmp = Path.Combine(SelfTestTemp.Root, "inkteach-unittest");
        try { Directory.CreateDirectory(tmp); } catch { /* 有意忽略：清理/删除失败不影响主流程（ADR-005 D5） */ }

        if (InkSettings.PathOverride == null)
            InkSettings.PathOverride = Path.Combine(tmp, "settings.json");
        if (Recovery.AutoSavePathOverride == null)
            Recovery.AutoSavePathOverride = Path.Combine(tmp, "autosave.ink");
        if (PptStore.RootOverride == null)
            PptStore.RootOverride = Path.Combine(tmp, "ppt");
        if (DocStore.RootOverride == null)
            DocStore.RootOverride = Path.Combine(tmp, "doc");
        if (BoardHistory.DirOverride == null)
            BoardHistory.DirOverride = Path.Combine(tmp, "history");
        DiagLog.Retarget(Path.Combine(tmp, "logs"));
    }
}
