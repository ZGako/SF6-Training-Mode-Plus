using System;
using System.Collections.Generic;
using REFrameworkNET;
using SF6_Plugin_Core.Services;
using SF6_Plugin_Core.UI.InjectionShared;
using SF6_Plugin_Core.UI.Localization;
using SF6_Plugin_Core.UI.ReplayPauseMenu.Core;
using SF6_Plugin_Core.UI.ReplayPauseMenu.CustomElements;
using SF6_Plugin_Core.UI.ReplayPauseMenu.Requests;

namespace SF6_TMP.Modules.HitboxViewer;

/// <summary>
///     Hosts the shared <see cref="HitboxViewer" /> overlay during Replay and Hijack sessions and injects
///     Hitbox Display and Hitbox Preset spinners into the second tab of both Replay Pause Menus.
/// </summary>
public sealed class ReplayHitboxViewerModule : IDisposable
{
    private static readonly Guid REPLAY_HITBOX_DISPLAY = Guid.NewGuid();
    private static readonly Guid REPLAY_HITBOX_PRESET = Guid.NewGuid();
    private static readonly Guid HIJACK_HITBOX_DISPLAY = Guid.NewGuid();
    private static readonly Guid HIJACK_HITBOX_PRESET = Guid.NewGuid();

    private readonly HitboxViewer _viewer;
    private readonly List<IUIModificationRequest> _modificationRequests = [];
    private bool _isInitialized;

    private ReplayHitboxViewerModule()
    {
        _viewer = new HitboxViewer();
        _viewer.AllowPauseType(app.PauseManager.PauseType.BATTLE_TRAINING_PAUSE);
        _viewer.CustomRenderGate = static () =>
        {
            var ctrl = GameSingletonManager.ReplayUICtrl;
            return ctrl == null ||
                   (!ctrl.IsPauseMenuOpened &&
                    !ctrl.IsResultMenuOpened &&
                    !ctrl.IsBattleSettingOpend &&
                    !ctrl.IsReplayListOpend &&
                    !ctrl.IsHUDSettingOpend &&
                    !ctrl.IsDialogOpend);
        };
    }

    public static ReplayHitboxViewerModule Instance { get; } = new();

    public void Init()
    {
        if (_isInitialized) return;
        _isInitialized = true;

        _viewer.IsActive = true;
        RegisterReplayPauseMenuItems();
    }

    public void Unload()
    {
        if (!_isInitialized) return;
        _isInitialized = false;

        _viewer.IsActive = false;
        _viewer.ResetRuntimeState();

        foreach (var req in _modificationRequests)
            ReplayPauseMenuManager.UnregisterModification(req);
        _modificationRequests.Clear();
    }

    public void Dispose()
    {
        Unload();
        _viewer.Dispose();
    }

    private void RegisterReplayPauseMenuItems()
    {
        var replayDisplaySpinner = CreateDisplaySpinnerNode(REPLAY_HITBOX_DISPLAY);
        var replayPresetSpinner = CreatePresetSpinnerNode(REPLAY_HITBOX_PRESET);
        var replayAppendReq = new ReplayPauseMenuAppendElementsRequest([
            (4, replayDisplaySpinner),
            (4, replayPresetSpinner)
        ]);

        var hijackDisplaySpinner = CreateDisplaySpinnerNode(HIJACK_HITBOX_DISPLAY);
        var hijackPresetSpinner = CreatePresetSpinnerNode(HIJACK_HITBOX_PRESET);
        var hijackAppendReq = new ReplayPauseMenuAppendElementsRequest([
            (5, hijackDisplaySpinner),
            (5, hijackPresetSpinner)
        ]);

        try
        {
            ReplayPauseMenuManager.RegisterReplayMenuModification(replayAppendReq);
            _modificationRequests.Add(replayAppendReq);

            ReplayPauseMenuManager.RegisterHijackMenuModification(hijackAppendReq);
            _modificationRequests.Add(hijackAppendReq);
        }
        catch (Exception ex)
        {
            API.LogError($"[ReplayHitboxViewerModule] Failed to register Replay Pause Menu items: {ex.Message}");
        }
    }

    private UIReplayCustomElementNode CreateDisplaySpinnerNode(Guid functionId)
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");
        var node = new UIReplayCustomElementNode(
            functionId,
            new ReplaySpinnerInitializer(
                CustomMessage.FromKey("HitboxDisplayTitle"),
                [
                    new CustomMessage(HitboxViewerModule.OffMessageGuid),
                    new CustomMessage(HitboxViewerModule.P1MessageGuid),
                    new CustomMessage(HitboxViewerModule.P2MessageGuid),
                    new CustomMessage(HitboxViewerModule.P1P2MessageGuid)
                ],
                app.ReplayMenuItem.ETabType.DispSetting,
                () => (int)_viewer.Config.DisplayTarget));

        node.AddHook(new ReplayDecideHookRequest((_, scrollIndex, _) =>
        {
            _viewer.Config.DisplayTarget = (HitboxDisplayTarget)Math.Clamp(scrollIndex, 0, 3);
            ModConfig.Save();
        }));

        return node;
    }

    private UIReplayCustomElementNode CreatePresetSpinnerNode(Guid functionId)
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");
        var node = new UIReplayCustomElementNode(
            functionId,
            new ReplaySpinnerInitializer(
                CustomMessage.FromKey("HitboxPresetTitle"),
                [
                    CustomMessage.FromKey("HitboxPresetDefault"),
                    CustomMessage.FromKey("HitboxPresetOutline"),
                    CustomMessage.FromKey("HitboxPresetCustom")
                ],
                app.ReplayMenuItem.ETabType.DispSetting,
                () => (int)_viewer.Config.DetectPreset()));

        node.AddHook(new ReplayDecideHookRequest((_, scrollIndex, _) =>
        {
            var preset = (HitboxPresetKind)Math.Clamp(scrollIndex, 0, 2);
            if (preset != HitboxPresetKind.Custom)
            {
                _viewer.Config.ApplyPreset(preset);
                ModConfig.Save();
            }
        }));

        return node;
    }
}

