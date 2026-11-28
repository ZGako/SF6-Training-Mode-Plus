using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SF6_Plugin_Core.Services;
using SF6_Plugin_Core.UI.Helpers;
using SF6_Plugin_Core.UI.InjectionShared;
using SF6_Plugin_Core.UI.Localization;
using SF6_Plugin_Core.UI.TrainingPauseMenu.Core;
using SF6_Plugin_Core.UI.TrainingPauseMenu.CustomElements;
using SF6_Plugin_Core.UI.TrainingPauseMenu.Requests;
using SF6_TMP.Modules.TrainingParametersAndRandomizer.Core;

namespace SF6_TMP.Modules.TrainingParametersAndRandomizer.Features;

public partial class PositionalSettings : RandomizableFeatureBase<PositionalSettings>
{
    private const int MinScreenPos = -765;
    private const int MaxScreenPos = 765;
    private const int DefaultMinRelativeDistance = 70;
    private const int DefaultMaxRelativeDistance = 490;
    private static readonly Guid RELATIVE_POSITION_SPINNER = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_POINT_BLANK = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_ROUNDSTART = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_CLOSE_RANGE = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_MID_RANGE = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_FAR_RANGE = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_THROW_TECH = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_ZONING = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_MAX_RANGE = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_CUSTOM = Guid.NewGuid();

    private static readonly Guid RELATIVE_POS_SUBMENU_CUSTOM = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_SUBMENU_ENABLE_RANDOMIZER = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_SUBMENU_RANDOMIZER_MODE = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_SUBMENU_UPPER_BOUND = Guid.NewGuid();
    private static readonly Guid RELATIVE_POS_SUBMENU_LOWER_BOUND = Guid.NewGuid();

    private static readonly Guid SCREEN_POS_17 = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_33 = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_67 = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_83 = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_CUSTOM = Guid.NewGuid();

    private static readonly Guid SCREEN_POS_SUBMENU_CUSTOM = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_SUBMENU_ENABLE_RANDOMIZER = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_SUBMENU_RANDOMIZER_MODE = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_SUBMENU_UPPER_BOUND = Guid.NewGuid();
    private static readonly Guid SCREEN_POS_SUBMENU_LOWER_BOUND = Guid.NewGuid();

    private static readonly Guid SIDE_SUBMENU_ENABLE_RANDOMIZER = Guid.NewGuid();

    private static readonly Guid SHORTCUT_DOUBLE_PRESS_RESET_SPINNER = Guid.NewGuid();
    private static readonly Guid SHORTCUT_DOUBLE_PRESS_RESET_OFF = Guid.NewGuid();
    private static readonly Guid SHORTCUT_DOUBLE_PRESS_RESET_ON = Guid.NewGuid();

    private static readonly (string Name, RelativePositionType Type)[] RelativePresetOptions =
    [
        ("Point Blank", RelativePositionType.PointBlank),
        ("Close Range", RelativePositionType.CloseRange),
        ("Mid Range", RelativePositionType.MidRange),
        ("Far Range", RelativePositionType.FarRange),
        ("Throw Tech Distance", RelativePositionType.ThrowTech),
        ("Roundstart Distance", RelativePositionType.Roundstart),
        ("Zoning Range", RelativePositionType.ZoningRange),
        ("Max Range", RelativePositionType.MaxRange)
    ];

    private static readonly (string Name, ScreenPositionType Type)[] ScreenPresetOptions =
    [
        ("Left", ScreenPositionType.Left),
        ("Left (17%)", ScreenPositionType.Pos17),
        ("Center-Left (33%)", ScreenPositionType.Pos33),
        ("Center", ScreenPositionType.Center),
        ("Center-Right (67%)", ScreenPositionType.Pos67),
        ("Right (83%)", ScreenPositionType.Pos83),
        ("Right", ScreenPositionType.Right)
    ];

    private static readonly TypeDefinition? BattleType = API.GetTDB().FindType("gBattle");

    private static readonly Method? GetBodyPushMethod =
        nBattle.cPlayer.REFType?.GetMethod("getBodyPush") ?? nBattle.cWork.REFType?.GetMethod("getBodyPush");

    private static readonly Field? HitRectSizeXField = CharacterAsset.HitRect16Base.REFType?.GetField("SizeX");
    private static readonly Field? HitRectOffsetXField = CharacterAsset.HitRect16Base.REFType?.GetField("OffsetX");

    private static readonly List<(string LocalizationKey, string FallbackName, RelativePositionType Type, CustomMessage Message)>
        RelativePresetMessages = [];

    private static Dictionary<string, string[]>? _relativePresetBaseTranslations;
    private static (int Min, int Max, int TotalOffset)? _lastPresetLabelBounds;

    private static Config _config = new();
    private static bool _isInitialized;

    private static ScreenPositionType _initialScreenPosition = ScreenPositionType.Center;
    private static int _initialScreenPositionValue;

    private static RelativePositionType _initialRelativePosition = RelativePositionType.Roundstart;
    private static int _initialRelativePositionValue = 300;

    // set when the training "refresh" shortcut is used, consumed by the next RestartGame call
    private static bool _shortcutResetPending;

    // the latest (layout, side flip) used with the shortcut + a direction
    private static (app.EConfigInitLayout StartLocation, bool IsSideFlip)? _lastShortcutUse;

    private readonly List<UICustomElementRequestNode> _relativeRandomizerDependentNodes = [];
    private readonly List<UICustomElementRequestNode> _screenRandomizerDependentNodes = [];

    private PositionalSettings()
    {
        TrainingParametersAndRandomizer.ConfigSection.BindSection(
            nameof(PositionalSettings),
            () => _config,
            cfg => _config = cfg,
            PositionalSettingsConfigJsonContext.Default.Config);
    }

    private bool EnabledRelativePositionRandomizer
    {
        get => _config.EnabledRelativePositionRandomizer;
        set
        {
            _config.EnabledRelativePositionRandomizer = value;
            UpdateRandomizedEnabledState();
        }
    }

    private bool EnabledScreenPositionRandomizer
    {
        get => _config.EnabledScreenPositionRandomizer;
        set
        {
            _config.EnabledScreenPositionRandomizer = value;
            UpdateRandomizedEnabledState();
        }
    }

    private bool EnabledSideRandomizer
    {
        get => _config.EnabledSideRandomizer;
        set
        {
            _config.EnabledSideRandomizer = value;
            UpdateRandomizedEnabledState();
        }
    }

    private static ScreenPositionType CurrentScreenPosition { get; set; } = ScreenPositionType.Center;

    private static RelativePositionType CurrentRelativePosition { get; set; } = RelativePositionType.Roundstart;

    private static bool OpeningRandomizerSubmenu { get; set; }

    private void UpdateRandomizedEnabledState()
    {
        IsRandomizedEnabled = IsRandomizerFeatureEnabled &&
                              (_config.EnabledRelativePositionRandomizer ||
                               _config.EnabledScreenPositionRandomizer ||
                               _config.EnabledSideRandomizer);
    }

    private static string FormatUnits(int value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{value / 100.0:F2} units");
    }

    private static string FormatRelativePreset(int index)
    {
        var preset = RelativePresetOptions[Math.Clamp(index, 0, RelativePresetOptions.Length - 1)];
        return $"{preset.Name} ({FormatUnits(preset.Type.Value)})";
    }

    private static bool TryReadBodyPush(ManagedObject? playerMo, out short sizeX, out short offsetX)
    {
        sizeX = 0;
        offsetX = 0;

        if (GetBodyPushMethod == null || HitRectSizeXField == null || HitRectOffsetXField == null || playerMo == null)
            return false;

        var playerAddr = playerMo.GetAddress();
        if (playerAddr == 0 || !ManagedObject.IsManagedObject(playerAddr))
            return false;

        var pushMo = GetBodyPushMethod.InvokeBoxed(typeof(ManagedObject), playerMo, []) as ManagedObject;
        if (pushMo == null)
            return false;

        var pushAddr = pushMo.GetAddress();
        if (pushAddr == 0 || !ManagedObject.IsManagedObject(pushAddr))
            return false;

        sizeX = Marshal.ReadInt16((nint)HitRectSizeXField.GetDataRaw(pushAddr, false));
        offsetX = Marshal.ReadInt16((nint)HitRectOffsetXField.GetDataRaw(pushAddr, false));
        return sizeX > 0;
    }

    private static (int MinRelDist, int MaxRelDist, int TotalOffset) GetRelativeDistanceMetrics()
    {
        try
        {
            var playerMo = BattleType?.Statics?.GetField("Player") as ManagedObject;
            if (playerMo != null && ManagedObject.IsManagedObject(playerMo.GetAddress()))
            {
                var mcPlayerMo = (playerMo as IObject)?.GetField("mcPlayer") as ManagedObject;
                var playerArray = mcPlayerMo?.As<_System.Array>();
                if (playerArray is { Length: >= 2 })
                {
                    var p1Mo = playerArray[0] as ManagedObject;
                    var p2Mo = playerArray[1] as ManagedObject;
                    if (TryReadBodyPush(p1Mo, out var p1SizeX, out var p1OffsetX) &&
                        TryReadBodyPush(p2Mo, out var p2SizeX, out var p2OffsetX))
                    {
                        var minRelDist = p1SizeX + p2SizeX;
                        var totalOffset = p1OffsetX + p2OffsetX;
                        var maxRelDist = Math.Max(minRelDist, DefaultMaxRelativeDistance - totalOffset);
                        return (minRelDist, maxRelDist, totalOffset);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            API.LogWarning($"[PositionalSettings] Failed to resolve player pushbox metrics: {ex.Message}");
        }

        return (DefaultMinRelativeDistance, DefaultMaxRelativeDistance, 0);
    }

    private static int GetMinRelativeDistance()
    {
        return GetRelativeDistanceMetrics().MinRelDist;
    }

    private static int GetMaxRelativeDistance()
    {
        return GetRelativeDistanceMetrics().MaxRelDist;
    }

    private static Dictionary<string, string[]> GetRelativePresetBaseTranslations()
    {
        if (_relativePresetBaseTranslations != null)
            return _relativePresetBaseTranslations;

        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        const int languageCount = (int)via.Language.Max;

        try
        {
            if (File.Exists(TrainingModePlus.LocalizationFilePath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(TrainingModePlus.LocalizationFilePath));
                foreach (var entry in doc.RootElement.EnumerateObject())
                {
                    if (!entry.Name.StartsWith("RelativePosition", StringComparison.Ordinal) ||
                        entry.Value.ValueKind != JsonValueKind.Object)
                        continue;

                    var fallback = entry.Value.TryGetProperty(nameof(via.Language.English), out var engProp) &&
                                   engProp.ValueKind == JsonValueKind.String
                        ? engProp.GetString() ?? entry.Name
                        : entry.Name;

                    var langArray = new string[languageCount];
                    Array.Fill(langArray, fallback);

                    foreach (var langProp in entry.Value.EnumerateObject())
                        if (Enum.TryParse<via.Language>(langProp.Name, true, out var langEnum) &&
                            langProp.Value.ValueKind == JsonValueKind.String)
                        {
                            var idx = (int)langEnum;
                            if (idx >= 0 && idx < languageCount)
                                langArray[idx] = langProp.Value.GetString() ?? fallback;
                        }

                    result[entry.Name] = langArray;
                }
            }
        }
        catch (Exception ex)
        {
            API.LogWarning($"[PositionalSettings] Failed to load relative preset translations: {ex.Message}");
        }

        _relativePresetBaseTranslations = result;
        return result;
    }

    private static void ApplyFormattedRelativePresetMessage(
        CustomMessage message,
        string localizationKey,
        string fallbackName,
        int resolvedValue)
    {
        var translations = GetRelativePresetBaseTranslations();
        var hasTranslations = translations.TryGetValue(localizationKey, out var baseNames);
        var formattedUnits = FormatUnits(resolvedValue);

        for (var lang = 0; lang < (int)via.Language.Max; lang++)
        {
            var baseName = hasTranslations && baseNames != null ? baseNames[lang] : fallbackName;
            message.AddTranslation((via.Language)lang, $"{baseName} ({formattedUnits})");
        }
    }

    private static void RefreshRelativePresetMessages(int minDist, int maxDist, int totalOffset)
    {
        var bounds = (minDist, maxDist, totalOffset);
        if (_lastPresetLabelBounds == bounds || RelativePresetMessages.Count == 0) return;

        _lastPresetLabelBounds = bounds;

        foreach (var (localizationKey, fallbackName, type, message) in RelativePresetMessages)
        {
            ApplyFormattedRelativePresetMessage(
                message,
                localizationKey,
                fallbackName,
                type.ResolveValue(minDist, maxDist, totalOffset));
            message.ClearCachedEngineStrings();
        }
    }

    private static (int Lower, int Upper) GetResolvedRelativeRandomizerBounds(int minDist, int maxDist)
    {
        var lowerGap = Math.Max(0, _config.RelativeLowerBoundEdgeGap);
        var upperGap = Math.Max(lowerGap, _config.RelativeUpperBoundEdgeGap);
        var lower = Math.Clamp(minDist + lowerGap, minDist, maxDist);
        var upper = Math.Clamp(minDist + upperGap, lower, maxDist);
        return (lower, upper);
    }

    private static void SyncRelativeUnitsFromPresets()
    {
        var (minDist, maxDist, totalOffset) = GetRelativeDistanceMetrics();
        var lowerIdx = Math.Clamp(_config.RelativeLowerBoundPreset, 0, RelativePresetOptions.Length - 1);
        var upperIdx = Math.Clamp(_config.RelativeUpperBoundPreset, lowerIdx, RelativePresetOptions.Length - 1);
        _config.RelativeLowerBoundPreset = lowerIdx;
        _config.RelativeUpperBoundPreset = upperIdx;
        var lowerVal = RelativePresetOptions[lowerIdx].Type.ResolveValue(minDist, maxDist, totalOffset);
        var upperVal = RelativePresetOptions[upperIdx].Type.ResolveValue(minDist, maxDist, totalOffset);
        _config.RelativeLowerBoundEdgeGap = Math.Max(0, lowerVal - minDist);
        _config.RelativeUpperBoundEdgeGap = Math.Max(_config.RelativeLowerBoundEdgeGap, upperVal - minDist);
    }

    private static void SyncRelativePresetsFromUnits()
    {
        var (minDist, maxDist, totalOffset) = GetRelativeDistanceMetrics();
        var (lower, upper) = GetResolvedRelativeRandomizerBounds(minDist, maxDist);
        _config.RelativeLowerBoundPreset = GetClosestRelativePresetIndex(lower, minDist, maxDist, totalOffset);
        _config.RelativeUpperBoundPreset = GetClosestRelativePresetIndex(upper, minDist, maxDist, totalOffset);
    }

    private static int GetClosestRelativePresetIndex(int units, int minDist, int maxDist, int totalOffset)
    {
        var bestIndex = 0;
        var bestDiff = Math.Abs(RelativePresetOptions[0].Type.ResolveValue(minDist, maxDist, totalOffset) - units);

        for (var i = 1; i < RelativePresetOptions.Length; i++)
        {
            var diff = Math.Abs(RelativePresetOptions[i].Type.ResolveValue(minDist, maxDist, totalOffset) - units);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private static void SyncScreenUnitsFromPresets()
    {
        var lowerIdx = Math.Clamp(_config.ScreenLowerBoundPreset, 0, ScreenPresetOptions.Length - 1);
        var upperIdx = Math.Clamp(_config.ScreenUpperBoundPreset, lowerIdx, ScreenPresetOptions.Length - 1);
        _config.ScreenLowerBoundPreset = lowerIdx;
        _config.ScreenUpperBoundPreset = upperIdx;
        _config.ScreenLowerBoundUnits = ScreenPresetOptions[lowerIdx].Type.Value;
        _config.ScreenUpperBoundUnits = ScreenPresetOptions[upperIdx].Type.Value;
    }

    private static void SyncScreenPresetsFromUnits()
    {
        _config.ScreenLowerBoundUnits = Math.Clamp(_config.ScreenLowerBoundUnits, MinScreenPos, MaxScreenPos);
        _config.ScreenUpperBoundUnits =
            Math.Clamp(_config.ScreenUpperBoundUnits, _config.ScreenLowerBoundUnits, MaxScreenPos);
        _config.ScreenLowerBoundPreset = GetClosestScreenPresetIndex(_config.ScreenLowerBoundUnits);
        _config.ScreenUpperBoundPreset = GetClosestScreenPresetIndex(_config.ScreenUpperBoundUnits);
    }

    private static int GetClosestScreenPresetIndex(int units)
    {
        var steps = ScreenPresetOptions.Length - 1;
        var index = (int)Math.Floor((double)(units - MinScreenPos) / (MaxScreenPos - MinScreenPos) * steps + 0.5);
        return Math.Clamp(index, 0, steps);
    }

    [MethodHook(typeof(app.training.UITrainingMenu), "StartMenu(System.Int32, app.training.BaseParam)",
        MethodHookType.Post)]
    public static void OnStartMenu(ref ulong _)
    {
        if (!_isInitialized) return;

        GetCurrentScreenPosition(null!);
        GetCurrentRelativePosition(null!);

        _initialScreenPosition = CurrentScreenPosition;
        _initialScreenPositionValue = CurrentScreenPosition.Value;
        _initialRelativePosition = CurrentRelativePosition;
        _initialRelativePositionValue = CurrentRelativePosition.Value;
    }

    [MethodHook(typeof(app.training.UITrainingMenu), "OnCancelStart()", MethodHookType.Pre)]
    public static PreHookResult OnCancelStart(Span<ulong> _)
    {
        if (!_isInitialized) return PreHookResult.Continue;

        var screenPosChanged = CurrentScreenPosition != _initialScreenPosition ||
                               CurrentScreenPosition.Value != _initialScreenPositionValue;

        var relativePosChanged = CurrentRelativePosition != _initialRelativePosition ||
                                 CurrentRelativePosition.Value != _initialRelativePositionValue;

        if (screenPosChanged || relativePosChanged)
            GameSingletonManager.TrainingManager?.MenuFunc.RestartGame(false);

        return PreHookResult.Continue;
    }

    [MethodHook(typeof(app.training.tf_ShortCutSetting), "_UpdatePositionReset()", MethodHookType.Pre)]
    public static PreHookResult OnShortcutUpdatePositionReset(Span<ulong> _)
    {
        if (!_isInitialized) return PreHookResult.Continue;

        _shortcutResetPending = true;
        return PreHookResult.Continue;
    }

    [MethodHook(typeof(app.training.tf_SelectMenu.FuncData), "RestartGame(System.Boolean)", MethodHookType.Pre)]
    public static PreHookResult OnRestartGame(Span<ulong> _)
    {
        if (!_isInitialized) return PreHookResult.Continue;

        // consume the flag
        if (!_shortcutResetPending) return PreHookResult.Continue;
        _shortcutResetPending = false;

        var tm = GameSingletonManager.TrainingManager;
        if (tm == null) return PreHookResult.Continue;

        var selectMenu = tm._tData.SelectMenu;
        var startLocation = selectMenu.StartLocation;

        ScreenPositionType screenPos;
        switch (startLocation)
        {
            case app.EConfigInitLayout.CENTER:
                screenPos = ScreenPositionType.Center;
                break;
            case app.EConfigInitLayout.LEFT:
                screenPos = ScreenPositionType.Left;
                break;
            case app.EConfigInitLayout.RIGHT:
                screenPos = ScreenPositionType.Right;
                break;
            default:
                // shortcut pressed on its own: the game keeps the menu settings, nothing to do
                _lastShortcutUse = null;
                return PreHookResult.Continue;
        }

        var current = (startLocation, selectMenu.Is_Side_Flip);

        if (_config.ShortcutDoublePressResetsRelativePosition && _lastShortcutUse == current)
        {
            // same as last time: let the game's call through, but resync our state like on init
            GetCurrentScreenPosition(null!);
            GetCurrentRelativePosition(null!);
            return PreHookResult.Continue;
        }

        _lastShortcutUse = current;
        CurrentScreenPosition = screenPos;
        SetPositioningData();
        return PreHookResult.Continue;
    }

    public override void Init()
    {
        if (_isInitialized) return;
        _isInitialized = true;

        var includeRandomizer = IsRandomizerFeatureEnabled;

        if (_config.RelativeRandomizerUsePresets)
            SyncRelativeUnitsFromPresets();
        else
            SyncRelativePresetsFromUnits();

        if (_config.ScreenRandomizerUsePresets)
            SyncScreenUnitsFromPresets();
        else
            SyncScreenPresetsFromUnits();

        UpdateRandomizedEnabledState();
        _relativeRandomizerDependentNodes.Clear();
        _screenRandomizerDependentNodes.Clear();

        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");

        var relativePosSpinner = new UICustomElementRequestNode(RELATIVE_POSITION_SPINNER,
            new SpinnerInitializer(
                CustomMessage.FromKey("RelativePositionTitle"),
                CustomMessage.FromKey("RelativePositionDescription")));

        relativePosSpinner.AddChildren([.. CreateRelativeSpinnerItems()]);

        relativePosSpinner.AddHook(new OptionYHookRequest((baseParam, viewData, _) =>
        {
            var index = viewData.Index;
            var selectedChildFuncType = (int)viewData.Data.ChildData[index].FuncType;
            if (!UIHelpers.TryGetFunctionType(RELATIVE_POS_CUSTOM, out var funcType)) return false;

            if (funcType != selectedChildFuncType) return false;
            OpeningRandomizerSubmenu = false;
            GameSingletonManager.TrainingManager?.OpenMenu(app.training.TrainingManager.MenuType.SPINLIST,
                baseParam);
            GameSingletonManager.TrainingManager?.RequestSE(
                app.training.TrainingManager.SETriggerType.DECIDE_OPTION,
                0);

            return false;
        }));

        if (includeRandomizer)
            relativePosSpinner.AddHook(new OptionXHookRequest((baseParam, _, _) =>
            {
                OpeningRandomizerSubmenu = true;
                GameSingletonManager.TrainingManager?.OpenMenu(app.training.TrainingManager.MenuType.SPINLIST,
                    baseParam);
                GameSingletonManager.TrainingManager?.RequestSE(
                    app.training.TrainingManager.SETriggerType.DECIDE_OPTION,
                    0);

                return false;
            }));

        relativePosSpinner.AddHook(new SpinBoxHookRequest(GetCurrentRelativePosition));

        var appendRelativeReq = new PauseMenuAppendElementsRequest([(2, relativePosSpinner)]);

        // Reorder original ScreenPosition spinner items from [Center(0), Right(1), Left(2)] -> [Left(2), Center(0), Right(1)]
        // and append custom items so final order is: Left, 17%, 33%, Center, 67%, 83%, Right, Custom
        var screenPosReorderReq = new ReorderRequest([2, 0, 1]);
        var screenPosAppendReq = new PauseMenuAppendElementsRequest(CreateScreenPositionSpinnerItems());
        var screenPosSpinInitHook = new SpinBoxHookRequest(GetCurrentScreenPosition);

        var screenPosOptionYHook = new OptionYHookRequest((baseParam, viewData, _) =>
        {
            var index = viewData.Index;
            var selectedChildFuncType = (int)viewData.Data.ChildData[index].FuncType;
            if (!UIHelpers.TryGetFunctionType(SCREEN_POS_CUSTOM, out var funcType)) return false;

            if (funcType != selectedChildFuncType) return false;
            OpeningRandomizerSubmenu = false;
            GameSingletonManager.TrainingManager?.OpenMenu(app.training.TrainingManager.MenuType.SPINLIST,
                baseParam);
            GameSingletonManager.TrainingManager?.RequestSE(
                app.training.TrainingManager.SETriggerType.DECIDE_OPTION,
                0);

            return false;
        });

        // here we add hooks to the original ScreenPosition spinner to our ease of use
        var centerScreenHook = new FunctionHookRequest((_, _, _) =>
        {
            CurrentScreenPosition = ScreenPositionType.Center;
            SetPositioningData();
            return false;
        });
        var rightScreenHook = new FunctionHookRequest((_, _, _) =>
        {
            CurrentScreenPosition = ScreenPositionType.Right;
            SetPositioningData();
            return false;
        });
        var leftScreenHook = new FunctionHookRequest((_, _, _) =>
        {
            CurrentScreenPosition = ScreenPositionType.Left;
            SetPositioningData();
            return false;
        });

        try
        {
            PauseMenuManager.RegisterModification([1], appendRelativeReq);
            ModificationRequests.Add(appendRelativeReq);

            // hooks to the functions (registered before reorder/append using original indices 0=Center, 1=Right, 2=Left)
            PauseMenuManager.RegisterModification([1, 1, 0], centerScreenHook);
            ModificationRequests.Add(centerScreenHook);
            PauseMenuManager.RegisterModification([1, 1, 1], rightScreenHook);
            ModificationRequests.Add(rightScreenHook);
            PauseMenuManager.RegisterModification([1, 1, 2], leftScreenHook);
            ModificationRequests.Add(leftScreenHook);

            // ScreenPosition spinner modifications
            PauseMenuManager.RegisterModification([1, 1], screenPosReorderReq);
            ModificationRequests.Add(screenPosReorderReq);
            PauseMenuManager.RegisterModification([1, 1], screenPosAppendReq);
            ModificationRequests.Add(screenPosAppendReq);
            PauseMenuManager.RegisterModification([1, 1], screenPosSpinInitHook);
            ModificationRequests.Add(screenPosSpinInitHook);
            PauseMenuManager.RegisterModification([1, 1], screenPosOptionYHook);
            ModificationRequests.Add(screenPosOptionYHook);

            if (includeRandomizer)
            {
                var screenPosOptionXHook = new OptionXHookRequest((baseParam, _, _) =>
                {
                    OpeningRandomizerSubmenu = true;
                    GameSingletonManager.TrainingManager?.OpenMenu(app.training.TrainingManager.MenuType.SPINLIST,
                        baseParam);
                    GameSingletonManager.TrainingManager?.RequestSE(
                        app.training.TrainingManager.SETriggerType.DECIDE_OPTION,
                        0);

                    return false;
                });

                var centerScreenInputGuideHook =
                    new CustomInputGuideHookRequest(app.InputAssign.Digital.Id.UITrainingOptionX);
                var rightScreenInputGuideHook =
                    new CustomInputGuideHookRequest(app.InputAssign.Digital.Id.UITrainingOptionX);
                var leftScreenInputGuideHook =
                    new CustomInputGuideHookRequest(app.InputAssign.Digital.Id.UITrainingOptionX);

                var centerScreenSubmenuReq =
                    new PauseMenuAppendElementsRequest(
                        [.. CreateScreenPositionRandomizerSubmenuElements().Select(e => (-1, e))]);
                var rightScreenSubmenuReq =
                    new PauseMenuAppendElementsRequest(
                        [.. CreateScreenPositionRandomizerSubmenuElements().Select(e => (-1, e))]);
                var leftScreenSubmenuReq =
                    new PauseMenuAppendElementsRequest(
                        [.. CreateScreenPositionRandomizerSubmenuElements().Select(e => (-1, e))]);

                var sideOptionXHook = new OptionXHookRequest((baseParam, _, _) =>
                {
                    OpeningRandomizerSubmenu = true;
                    GameSingletonManager.TrainingManager?.OpenMenu(app.training.TrainingManager.MenuType.SPINLIST,
                        baseParam);
                    GameSingletonManager.TrainingManager?.RequestSE(
                        app.training.TrainingManager.SETriggerType.DECIDE_OPTION,
                        0);

                    return false;
                });

                var side0InputGuideHook = new CustomInputGuideHookRequest(app.InputAssign.Digital.Id.UITrainingOptionX);
                var side1InputGuideHook = new CustomInputGuideHookRequest(app.InputAssign.Digital.Id.UITrainingOptionX);

                var side0SubmenuReq =
                    new PauseMenuAppendElementsRequest([(-1, CreateSideRandomizerSubmenuElement())]);
                var side1SubmenuReq =
                    new PauseMenuAppendElementsRequest([(-1, CreateSideRandomizerSubmenuElement())]);

                PauseMenuManager.RegisterModification([1, 1, 0], centerScreenInputGuideHook);
                ModificationRequests.Add(centerScreenInputGuideHook);
                PauseMenuManager.RegisterModification([1, 1, 1], rightScreenInputGuideHook);
                ModificationRequests.Add(rightScreenInputGuideHook);
                PauseMenuManager.RegisterModification([1, 1, 2], leftScreenInputGuideHook);
                ModificationRequests.Add(leftScreenInputGuideHook);

                PauseMenuManager.RegisterModification([1, 1, 0], centerScreenSubmenuReq);
                ModificationRequests.Add(centerScreenSubmenuReq);
                PauseMenuManager.RegisterModification([1, 1, 1], rightScreenSubmenuReq);
                ModificationRequests.Add(rightScreenSubmenuReq);
                PauseMenuManager.RegisterModification([1, 1, 2], leftScreenSubmenuReq);
                ModificationRequests.Add(leftScreenSubmenuReq);

                PauseMenuManager.RegisterModification([1, 1], screenPosOptionXHook);
                ModificationRequests.Add(screenPosOptionXHook);

                PauseMenuManager.RegisterModification([1, 2, 0], side0InputGuideHook);
                ModificationRequests.Add(side0InputGuideHook);
                PauseMenuManager.RegisterModification([1, 2, 1], side1InputGuideHook);
                ModificationRequests.Add(side1InputGuideHook);

                PauseMenuManager.RegisterModification([1, 2, 0], side0SubmenuReq);
                ModificationRequests.Add(side0SubmenuReq);
                PauseMenuManager.RegisterModification([1, 2, 1], side1SubmenuReq);
                ModificationRequests.Add(side1SubmenuReq);

                PauseMenuManager.RegisterModification([1, 2], sideOptionXHook);
                ModificationRequests.Add(sideOptionXHook);
            }
        }
        catch (Exception e)
        {
            API.LogError($"Positional settings initialization failed: {e.Message}");
        }
    }

    protected override void OnRandomizerEnabledChanged(bool enabled)
    {
        if (!_isInitialized) return;
        Unload();
        Init();
    }

    public override void Unload()
    {
        if (!_isInitialized) return;
        _isInitialized = false;
        OpeningRandomizerSubmenu = false;
        IsRandomizedEnabled = false;
        _relativeRandomizerDependentNodes.Clear();
        _screenRandomizerDependentNodes.Clear();
        RelativePresetMessages.Clear();
        _relativePresetBaseTranslations = null;
        _lastPresetLabelBounds = null;
        _lastShortcutUse = null;
        base.Unload();
    }

    public override System.Collections.Generic.IReadOnlyList<UICustomElementRequestNode> CreateSettingsUINodes(
        bool isParentEnabled)
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");

        var spinner = new UICustomElementRequestNode(
            SHORTCUT_DOUBLE_PRESS_RESET_SPINNER,
            new SpinnerInitializer(
                CustomMessage.FromKey("PositionalShortcutDoublePressResetTitle"),
                CustomMessage.FromKey("PositionalShortcutDoublePressResetDescription"),
                isParentEnabled));

        spinner.AddHook(new SpinBoxHookRequest(_ =>
            _config.ShortcutDoublePressResetsRelativePosition
                ? SHORTCUT_DOUBLE_PRESS_RESET_ON
                : SHORTCUT_DOUBLE_PRESS_RESET_OFF));

        var disableItem = new UICustomElementRequestNode(
            SHORTCUT_DOUBLE_PRESS_RESET_OFF,
            new SpinnerItemTextInitializer(CustomMessage.FromKey("OptionDisabled")));
        disableItem.AddHook(new FunctionHookRequest((_, _, _) =>
        {
            _config.ShortcutDoublePressResetsRelativePosition = false;
            _lastShortcutUse = null;
            ModConfig.Save();
            return false;
        }));

        var enableItem = new UICustomElementRequestNode(
            SHORTCUT_DOUBLE_PRESS_RESET_ON,
            new SpinnerItemTextInitializer(CustomMessage.FromKey("OptionEnabledAccent")));
        enableItem.AddHook(new FunctionHookRequest((_, _, _) =>
        {
            _config.ShortcutDoublePressResetsRelativePosition = true;
            _lastShortcutUse = null;
            ModConfig.Save();
            return false;
        }));

        spinner.AddChildren([disableItem, enableItem]);
        return [spinner];
    }

    private UICustomElementRequestNode CreateSideRandomizerSubmenuElement()
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");

        var submenuEnable = new UICustomElementRequestNode(SIDE_SUBMENU_ENABLE_RANDOMIZER,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("SideRandomizeTitle"),
                CustomMessage.FromKey("SideRandomizeDescription"),
                (0, 1)));

        submenuEnable.AddHook(new SubMenuSpinnerHookRequest(
            () => EnabledSideRandomizer ? 1 : 0,
            val => val == 1 ? ("Enabled", true) : ("Disabled", false),
            null,
            () => !OpeningRandomizerSubmenu));

        submenuEnable.AddHook(new FunctionHookRequest((_, _, val) =>
        {
            EnabledSideRandomizer = val == 1;
            return false;
        }));

        return submenuEnable;
    }

    private List<UICustomElementRequestNode> CreateScreenPositionRandomizerSubmenuElements()
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");

        var submenuEnable = new UICustomElementRequestNode(SCREEN_POS_SUBMENU_ENABLE_RANDOMIZER,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("RandomizerEnableTitle"),
                CustomMessage.FromKey("ScreenPositionRandomizeDescription"),
                (0, 1)));

        submenuEnable.AddHook(new SubMenuSpinnerHookRequest(
            () => EnabledScreenPositionRandomizer ? 1 : 0,
            val => val == 1 ? ("Enabled", true) : ("Disabled", false),
            null,
            () => !OpeningRandomizerSubmenu));

        var submenuMode = new UICustomElementRequestNode(SCREEN_POS_SUBMENU_RANDOMIZER_MODE,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("RandomizerModeTitle"),
                CustomMessage.FromKey("ScreenPositionRandomizerModeDescription"),
                (0, 1),
                EnabledScreenPositionRandomizer));

        submenuMode.AddHook(new SubMenuSpinnerHookRequest(
            () => _config.ScreenRandomizerUsePresets ? 0 : 1,
            val => val == 0 ? ("Preset", false) : ("Units", false),
            null,
            () => !OpeningRandomizerSubmenu));

        submenuMode.AddHook(new FunctionHookRequest((baseParam, _, val) =>
        {
            _config.ScreenRandomizerUsePresets = val == 0;
            (baseParam as IObject)?.Call("UpdateList()");
            return false;
        }));

        var submenuUpperBound = new UICustomElementRequestNode(SCREEN_POS_SUBMENU_UPPER_BOUND,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("UpperBoundTitle"),
                CustomMessage.FromKey("ScreenPositionUpperBoundDescription"),
                (MinScreenPos, MaxScreenPos),
                EnabledScreenPositionRandomizer));

        submenuUpperBound.AddHook(new SubMenuSpinnerHookRequest(
            () => _config.ScreenRandomizerUsePresets ? _config.ScreenUpperBoundPreset : _config.ScreenUpperBoundUnits,
            val => _config.ScreenRandomizerUsePresets
                ? (ScreenPresetOptions[Math.Clamp(val, 0, ScreenPresetOptions.Length - 1)].Name, false)
                : (FormatUnits(val), false),
            () => _config.ScreenRandomizerUsePresets
                ? (_config.ScreenLowerBoundPreset, ScreenPresetOptions.Length - 1)
                : (_config.ScreenLowerBoundUnits, MaxScreenPos),
            () => !OpeningRandomizerSubmenu));

        submenuUpperBound.AddHook(new FunctionHookRequest((_, _, val) =>
        {
            if (_config.ScreenRandomizerUsePresets)
            {
                _config.ScreenUpperBoundPreset = Math.Clamp(val, 0, ScreenPresetOptions.Length - 1);
                SyncScreenUnitsFromPresets();
            }
            else
            {
                _config.ScreenUpperBoundUnits = val;
                SyncScreenPresetsFromUnits();
            }

            return false;
        }));

        var submenuLowerBound = new UICustomElementRequestNode(SCREEN_POS_SUBMENU_LOWER_BOUND,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("LowerBoundTitle"),
                CustomMessage.FromKey("ScreenPositionLowerBoundDescription"),
                (MinScreenPos, MaxScreenPos),
                EnabledScreenPositionRandomizer));

        submenuLowerBound.AddHook(new SubMenuSpinnerHookRequest(
            () => _config.ScreenRandomizerUsePresets ? _config.ScreenLowerBoundPreset : _config.ScreenLowerBoundUnits,
            val => _config.ScreenRandomizerUsePresets
                ? (ScreenPresetOptions[Math.Clamp(val, 0, ScreenPresetOptions.Length - 1)].Name, false)
                : (FormatUnits(val), false),
            () => _config.ScreenRandomizerUsePresets
                ? (0, _config.ScreenUpperBoundPreset)
                : (MinScreenPos, _config.ScreenUpperBoundUnits),
            () => !OpeningRandomizerSubmenu));

        submenuLowerBound.AddHook(new FunctionHookRequest((_, _, val) =>
        {
            if (_config.ScreenRandomizerUsePresets)
            {
                _config.ScreenLowerBoundPreset = Math.Clamp(val, 0, ScreenPresetOptions.Length - 1);
                SyncScreenUnitsFromPresets();
            }
            else
            {
                _config.ScreenLowerBoundUnits = val;
                SyncScreenPresetsFromUnits();
            }

            return false;
        }));

        _screenRandomizerDependentNodes.Add(submenuMode);
        _screenRandomizerDependentNodes.Add(submenuUpperBound);
        _screenRandomizerDependentNodes.Add(submenuLowerBound);

        submenuEnable.AddHook(new FunctionHookRequest((baseParam, _, val) =>
        {
            var enabled = val == 1;
            EnabledScreenPositionRandomizer = enabled;
            foreach (var node in _screenRandomizerDependentNodes)
                node.GetBuiltElement().IsEnabled = enabled;

            (baseParam as IObject)?.Call("UpdateList()");

            return false;
        }));

        return [submenuEnable, submenuMode, submenuUpperBound, submenuLowerBound];
    }

    private List<UICustomElementRequestNode> CreateRelativePositionRandomizerSubmenuElements()
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");

        var submenuEnable = new UICustomElementRequestNode(RELATIVE_POS_SUBMENU_ENABLE_RANDOMIZER,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("RandomizerEnableTitle"),
                CustomMessage.FromKey("RelativePositionRandomizeDescription"),
                (0, 1)));

        submenuEnable.AddHook(new SubMenuSpinnerHookRequest(
            () => EnabledRelativePositionRandomizer ? 1 : 0,
            val => val == 1 ? ("Enabled", true) : ("Disabled", false),
            null,
            () => !OpeningRandomizerSubmenu));

        var submenuMode = new UICustomElementRequestNode(RELATIVE_POS_SUBMENU_RANDOMIZER_MODE,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("RandomizerModeTitle"),
                CustomMessage.FromKey("RelativePositionRandomizerModeDescription"),
                (0, 1),
                EnabledRelativePositionRandomizer));

        submenuMode.AddHook(new SubMenuSpinnerHookRequest(
            () => _config.RelativeRandomizerUsePresets ? 0 : 1,
            val => val == 0 ? ("Preset", false) : ("Units", false),
            null,
            () => !OpeningRandomizerSubmenu));

        submenuMode.AddHook(new FunctionHookRequest((baseParam, _, val) =>
        {
            _config.RelativeRandomizerUsePresets = val == 0;
            (baseParam as IObject)?.Call("UpdateList()");
            return false;
        }));

        var submenuUpperBound = new UICustomElementRequestNode(RELATIVE_POS_SUBMENU_UPPER_BOUND,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("UpperBoundTitle"),
                CustomMessage.FromKey("RelativePositionUpperBoundDescription"),
                (DefaultMinRelativeDistance, DefaultMaxRelativeDistance),
                EnabledRelativePositionRandomizer));

        submenuUpperBound.AddHook(new SubMenuSpinnerHookRequest(
            () =>
            {
                if (_config.RelativeRandomizerUsePresets) return _config.RelativeUpperBoundPreset;

                var (minDist, maxDist, _) = GetRelativeDistanceMetrics();
                return GetResolvedRelativeRandomizerBounds(minDist, maxDist).Upper;
            },
            val => _config.RelativeRandomizerUsePresets
                ? (FormatRelativePreset(val), false)
                : (FormatUnits(val), false),
            () =>
            {
                if (_config.RelativeRandomizerUsePresets)
                    return (_config.RelativeLowerBoundPreset, RelativePresetOptions.Length - 1);

                var (minDist, maxDist, _) = GetRelativeDistanceMetrics();
                var (lower, _) = GetResolvedRelativeRandomizerBounds(minDist, maxDist);
                return (lower, maxDist);
            },
            () => !OpeningRandomizerSubmenu));

        submenuUpperBound.AddHook(new FunctionHookRequest((_, _, val) =>
        {
            if (_config.RelativeRandomizerUsePresets)
            {
                _config.RelativeUpperBoundPreset = Math.Clamp(val, 0, RelativePresetOptions.Length - 1);
                SyncRelativeUnitsFromPresets();
            }
            else
            {
                var (minDist, _, _) = GetRelativeDistanceMetrics();
                _config.RelativeUpperBoundEdgeGap =
                    Math.Max(Math.Max(0, _config.RelativeLowerBoundEdgeGap), val - minDist);
                SyncRelativePresetsFromUnits();
            }

            return false;
        }));

        var submenuLowerBound = new UICustomElementRequestNode(RELATIVE_POS_SUBMENU_LOWER_BOUND,
            new SubMenuSpinnerInitializer(
                CustomMessage.FromKey("LowerBoundTitle"),
                CustomMessage.FromKey("RelativePositionLowerBoundDescription"),
                (DefaultMinRelativeDistance, DefaultMaxRelativeDistance),
                EnabledRelativePositionRandomizer));

        submenuLowerBound.AddHook(new SubMenuSpinnerHookRequest(
            () =>
            {
                if (_config.RelativeRandomizerUsePresets) return _config.RelativeLowerBoundPreset;

                var (minDist, maxDist, _) = GetRelativeDistanceMetrics();
                return GetResolvedRelativeRandomizerBounds(minDist, maxDist).Lower;
            },
            val => _config.RelativeRandomizerUsePresets
                ? (FormatRelativePreset(val), false)
                : (FormatUnits(val), false),
            () =>
            {
                if (_config.RelativeRandomizerUsePresets)
                    return (0, _config.RelativeUpperBoundPreset);

                var (minDist, maxDist, _) = GetRelativeDistanceMetrics();
                var (_, upper) = GetResolvedRelativeRandomizerBounds(minDist, maxDist);
                return (minDist, upper);
            },
            () => !OpeningRandomizerSubmenu));

        submenuLowerBound.AddHook(new FunctionHookRequest((_, _, val) =>
        {
            if (_config.RelativeRandomizerUsePresets)
            {
                _config.RelativeLowerBoundPreset = Math.Clamp(val, 0, RelativePresetOptions.Length - 1);
                SyncRelativeUnitsFromPresets();
            }
            else
            {
                var (minDist, _, _) = GetRelativeDistanceMetrics();
                _config.RelativeLowerBoundEdgeGap = Math.Max(0, val - minDist);
                if (_config.RelativeUpperBoundEdgeGap < _config.RelativeLowerBoundEdgeGap)
                    _config.RelativeUpperBoundEdgeGap = _config.RelativeLowerBoundEdgeGap;
                SyncRelativePresetsFromUnits();
            }

            return false;
        }));

        _relativeRandomizerDependentNodes.Add(submenuMode);
        _relativeRandomizerDependentNodes.Add(submenuUpperBound);
        _relativeRandomizerDependentNodes.Add(submenuLowerBound);

        submenuEnable.AddHook(new FunctionHookRequest((baseParam, _, val) =>
        {
            var enabled = val == 1;
            EnabledRelativePositionRandomizer = enabled;
            foreach (var node in _relativeRandomizerDependentNodes)
                node.GetBuiltElement().IsEnabled = enabled;

            (baseParam as IObject)?.Call("UpdateList()");

            return false;
        }));

        return [submenuEnable, submenuMode, submenuUpperBound, submenuLowerBound];
    }

    private List<(int, UICustomElementRequestNode)> CreateScreenPositionSpinnerItems()
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");
        var newElements = new List<(int, UICustomElementRequestNode)>();

        // After ReorderRequest([2, 0, 1]), the existing elements in [1, 1] are:
        // index 0: Left, index 1: Center, index 2: Right
        var screenOptionData =
            new (Guid functionId, string localizationKey, ScreenPositionType screenPos, int attachToIndex)[]
            {
                (SCREEN_POS_17, "ScreenPositionLeft17", ScreenPositionType.Pos17, 3),
                (SCREEN_POS_33, "ScreenPositionCenterLeft33", ScreenPositionType.Pos33, 3),
                (SCREEN_POS_67, "ScreenPositionCenterRight67", ScreenPositionType.Pos67, 1),
                (SCREEN_POS_83, "ScreenPositionRight83", ScreenPositionType.Pos83, 1)
            };

        foreach (var (functionId, localizationKey, screenPos, attachToIndex) in screenOptionData)
        {
            var newElement = new UICustomElementRequestNode(functionId,
                new SpinnerItemTextInitializer(CustomMessage.FromKey(localizationKey)));

            newElement.AddHook(new FunctionHookRequest((_, _, _) =>
            {
                CurrentScreenPosition = screenPos;
                SetPositioningData();
                return false;
            }));

            newElements.Add((attachToIndex, newElement));
        }

        // Custom screen position element (appended after Right, which is at index 2 before appends)
        {
            var customScreenElement = new UICustomElementRequestNode(SCREEN_POS_CUSTOM,
                new SpinnerItemTextInitializer(CustomMessage.FromKey("ScreenPositionCustomTitle"),
                    app.InputAssign.Digital.Id.UITrainingOptionY));

            customScreenElement.AddHook(new FunctionHookRequest((_, _, _) =>
            {
                CurrentScreenPosition = ScreenPositionType.CustomPosition;
                SetPositioningData();
                return false;
            }));

            var submenuCustom = new UICustomElementRequestNode(SCREEN_POS_SUBMENU_CUSTOM,
                new SubMenuSpinnerInitializer(
                    CustomMessage.FromKey("ScreenPositionCustomTitle"),
                    CustomMessage.FromKey("ScreenPositionCustomDescription"),
                    (MinScreenPos, MaxScreenPos)));

            submenuCustom.AddHook(new SubMenuSpinnerHookRequest(
                () => _config.CustomScreenPosition,
                val => (FormatUnits(val), false),
                null,
                () => OpeningRandomizerSubmenu
            ));

            submenuCustom.AddHook(new FunctionHookRequest((_, _, value) =>
            {
                _config.CustomScreenPosition = value;
                SetPositioningData();
                return false;
            }));

            customScreenElement.AddChildren([submenuCustom]);
            newElements.Add((2, customScreenElement));
        }

        if (IsRandomizerFeatureEnabled)
            foreach (var (_, element) in newElements)
            {
                element.AddHook(new CustomInputGuideHookRequest(app.InputAssign.Digital.Id.UITrainingOptionX));
                element.AddChildren([.. CreateScreenPositionRandomizerSubmenuElements()]);
            }

        return newElements;
    }

    private List<UICustomElementRequestNode> CreateRelativeSpinnerItems()
    {
        using var _ = LocalizationManager.UseFileScope("TrainingModePlus");
        var newElements = new List<UICustomElementRequestNode>();
        RelativePresetMessages.Clear();

        var (minDist, maxDist, totalOffset) = GetRelativeDistanceMetrics();
        _lastPresetLabelBounds = (minDist, maxDist, totalOffset);

        var speedOptionData =
            new (Guid functionId, string localizationKey, string fallbackName, RelativePositionType relativePos)[]
            {
                (RELATIVE_POS_POINT_BLANK, "RelativePositionPointBlank", "Point Blank", RelativePositionType.PointBlank),
                (RELATIVE_POS_CLOSE_RANGE, "RelativePositionCloseRange", "Close Range", RelativePositionType.CloseRange),
                (RELATIVE_POS_MID_RANGE, "RelativePositionMidRange", "Mid Range", RelativePositionType.MidRange),
                (RELATIVE_POS_FAR_RANGE, "RelativePositionFarRange", "Far Range", RelativePositionType.FarRange),
                (RELATIVE_POS_THROW_TECH, "RelativePositionThrowTech", "Throw Tech Distance", RelativePositionType.ThrowTech),
                (RELATIVE_POS_ROUNDSTART, "RelativePositionRoundstart", "Roundstart Distance", RelativePositionType.Roundstart),
                (RELATIVE_POS_ZONING, "RelativePositionZoningRange", "Zoning Range", RelativePositionType.ZoningRange),
                (RELATIVE_POS_MAX_RANGE, "RelativePositionMaxRange", "Max Range", RelativePositionType.MaxRange)
            };

        foreach (var (functionId, localizationKey, fallbackName, relativePos) in speedOptionData)
        {
            var message = CustomMessage.FromKey(localizationKey);
            ApplyFormattedRelativePresetMessage(
                message,
                localizationKey,
                fallbackName,
                relativePos.ResolveValue(minDist, maxDist, totalOffset));
            RelativePresetMessages.Add((localizationKey, fallbackName, relativePos, message));

            var newElement = new UICustomElementRequestNode(
                functionId,
                new SpinnerItemTextInitializer(message));

            newElement.AddHook(new FunctionHookRequest((_, _, _) =>
            {
                CurrentRelativePosition = relativePos;
                SetPositioningData();
                return false;
            }));

            newElements.Add(newElement);
        }

        // custom distance element stuff
        {
            var customDistanceElement = new UICustomElementRequestNode(RELATIVE_POS_CUSTOM,
                new SpinnerItemTextInitializer(CustomMessage.FromKey("RelativePositionCustomTitle"),
                    app.InputAssign.Digital.Id.UITrainingOptionY));

            customDistanceElement.AddHook(new FunctionHookRequest((_, _, _) =>
            {
                CurrentRelativePosition = RelativePositionType.CustomRange;
                SetPositioningData();
                return false;
            }));

            var submenuCustom = new UICustomElementRequestNode(RELATIVE_POS_SUBMENU_CUSTOM,
                new SubMenuSpinnerInitializer(
                    CustomMessage.FromKey("RelativePositionCustomTitle"),
                    CustomMessage.FromKey("RelativePositionCustomDescription"),
                    (DefaultMinRelativeDistance, DefaultMaxRelativeDistance)));

            submenuCustom.AddHook(new SubMenuSpinnerHookRequest(
                () =>
                {
                    var (currMin, currMax, _) = GetRelativeDistanceMetrics();
                    _config.CustomRelativePosValue = Math.Clamp(_config.CustomRelativePosValue, currMin, currMax);
                    return _config.CustomRelativePosValue;
                },
                val => (FormatUnits(val), false),
                () =>
                {
                    var (currMin, currMax, _) = GetRelativeDistanceMetrics();
                    return (currMin, currMax);
                },
                () => OpeningRandomizerSubmenu
            ));

            submenuCustom.AddHook(new FunctionHookRequest((_, _, value) =>
            {
                _config.CustomRelativePosValue = value;
                SetPositioningData();
                return false;
            }));


            customDistanceElement.AddChildren([submenuCustom]);
            newElements.Add(customDistanceElement);
        }

        // construct all the in common submenus
        if (IsRandomizerFeatureEnabled)
            foreach (var element in newElements)
            {
                // input guide thing
                element.AddHook(new CustomInputGuideHookRequest(app.InputAssign.Digital.Id.UITrainingOptionX));
                element.AddChildren([.. CreateRelativePositionRandomizerSubmenuElements()]);
            }

        return newElements;
    }

    private static TrainingFuncOrGuid GetCurrentRelativePosition(app.training.UIFlowTrainingMenu.Param _)
    {
        // here we get the current positional values, and set it based on that.
        var tm = GameSingletonManager.TrainingManager!;
        var (minDist, maxDist, totalOffset) = GetRelativeDistanceMetrics();
        RefreshRelativePresetMessages(minDist, maxDist, totalOffset);

        var positionSetting = tm._tData.SelectMenu.StartLocation;
        switch (positionSetting)
        {
            case app.EConfigInitLayout.CENTER:
                CurrentScreenPosition = ScreenPositionType.Center;
                CurrentRelativePosition = RelativePositionType.Roundstart;
                return RELATIVE_POS_ROUNDSTART;
            case app.EConfigInitLayout.RIGHT:
                CurrentScreenPosition = ScreenPositionType.Right;
                CurrentRelativePosition = RelativePositionType.PointBlank;
                return RELATIVE_POS_POINT_BLANK;
            case app.EConfigInitLayout.LEFT:
                CurrentScreenPosition = ScreenPositionType.Left;
                CurrentRelativePosition = RelativePositionType.PointBlank;
                return RELATIVE_POS_POINT_BLANK;
            case app.EConfigInitLayout.MANUAL:
                // here we need to check what the current offset between the manual positions are
                var p1Pos = tm._tData.SelectMenu.PlayerDatas[0].ManualPosX;
                var p2Pos = tm._tData.SelectMenu.PlayerDatas[1].ManualPosX;
                var relativePos = Math.Clamp(p2Pos - p1Pos - totalOffset, minDist, maxDist);
                var type = _config.RelativePositionIsPreset
                    ? RelativePositionType.FromValue(relativePos, minDist, maxDist, totalOffset)
                    : RelativePositionType.CustomRange;
                if (type == RelativePositionType.CustomRange) _config.CustomRelativePosValue = relativePos;
                CurrentRelativePosition = type;
                return type.GuidValue;
        }

        throw new UnreachableException("positionSetting should never be MAX");
    }

    private static TrainingFuncOrGuid GetCurrentScreenPosition(app.training.UIFlowTrainingMenu.Param _)
    {
        var tm = GameSingletonManager.TrainingManager!;
        var positionSetting = tm._tData.SelectMenu.StartLocation;

        switch (positionSetting)
        {
            case app.EConfigInitLayout.CENTER:
                CurrentScreenPosition = ScreenPositionType.Center;
                CurrentRelativePosition = RelativePositionType.Roundstart;
                return app.training.TrainingFuncType.ENV_POSITION_TYPE_0;
            case app.EConfigInitLayout.RIGHT:
                CurrentScreenPosition = ScreenPositionType.Right;
                CurrentRelativePosition = RelativePositionType.PointBlank;
                return app.training.TrainingFuncType.ENV_POSITION_TYPE_1;
            case app.EConfigInitLayout.LEFT:
                CurrentScreenPosition = ScreenPositionType.Left;
                CurrentRelativePosition = RelativePositionType.PointBlank;
                return app.training.TrainingFuncType.ENV_POSITION_TYPE_2;
            case app.EConfigInitLayout.MANUAL:
                var p1Pos = tm._tData.SelectMenu.PlayerDatas[0].ManualPosX;
                var p2Pos = tm._tData.SelectMenu.PlayerDatas[1].ManualPosX;
                var midPointPos = (p1Pos + p2Pos) / 2;

                if (!_config.ScreenPositionIsPreset)
                {
                    if (p1Pos > MinScreenPos && p2Pos < MaxScreenPos)
                        _config.CustomScreenPosition = midPointPos;
                    CurrentScreenPosition = ScreenPositionType.CustomPosition;
                }
                else if (p1Pos <= MinScreenPos)
                {
                    CurrentScreenPosition = _config.ScreenPositionIsCorner
                        ? ScreenPositionType.Left
                        : ScreenPositionType.Pos17;
                }
                else if (p2Pos >= MaxScreenPos)
                {
                    CurrentScreenPosition = _config.ScreenPositionIsCorner
                        ? ScreenPositionType.Right
                        : ScreenPositionType.Pos83;
                }
                else
                {
                    CurrentScreenPosition = ScreenPositionType.FromMidpoint(midPointPos);
                }

                return CurrentScreenPosition.GuidValue;
        }

        throw new UnreachableException("positionSetting should never be MAX");
    }

    private static void SetPositioningData()
    {
        // do stuff here
        var tm = GameSingletonManager.TrainingManager!;

        _config.RelativePositionIsPreset = CurrentRelativePosition != RelativePositionType.CustomRange;
        _config.ScreenPositionIsPreset = CurrentScreenPosition != ScreenPositionType.CustomPosition;
        _config.ScreenPositionIsCorner = CurrentScreenPosition == ScreenPositionType.Left ||
                                         CurrentScreenPosition == ScreenPositionType.Right;

        // here we check if we should change anything first 
        var tmMenuFunc = tm.MenuFunc;
        if (CurrentScreenPosition == ScreenPositionType.Center &&
            CurrentRelativePosition == RelativePositionType.Roundstart)
        {
            tmMenuFunc.ChangeStartLocationType(app.EConfigInitLayout.CENTER);
        }
        else if (CurrentRelativePosition == RelativePositionType.PointBlank &&
                 CurrentScreenPosition == ScreenPositionType.Right)
        {
            tmMenuFunc.ChangeStartLocationType(app.EConfigInitLayout.RIGHT);
        }
        else if (CurrentRelativePosition == RelativePositionType.PointBlank &&
                 CurrentScreenPosition == ScreenPositionType.Left)
        {
            tmMenuFunc.ChangeStartLocationType(app.EConfigInitLayout.LEFT);
        }
        else
        {
            // in this case we know it must use custom logic
            tmMenuFunc.ChangeStartLocationType(app.EConfigInitLayout.MANUAL);

            var (minDist, maxDist, totalOffset) = GetRelativeDistanceMetrics();
            var relDist = Math.Clamp(CurrentRelativePosition.ResolveValue(minDist, maxDist, totalOffset), minDist,
                maxDist);
            var manualDist = relDist + totalOffset;

            if (CurrentScreenPosition == ScreenPositionType.Right)
            {
                tmMenuFunc.SetManualLocation(0, MaxScreenPos - manualDist);
                tmMenuFunc.SetManualLocation(1, MaxScreenPos);
            }
            else if (CurrentScreenPosition == ScreenPositionType.Left)
            {
                tmMenuFunc.SetManualLocation(0, MinScreenPos);
                tmMenuFunc.SetManualLocation(1, MinScreenPos + manualDist);
            }
            else
            {
                var anchor = CurrentScreenPosition.Value;
                var p1Pos = anchor - manualDist / 2 - manualDist % 2;
                var p2Pos = anchor + manualDist / 2;

                if (p1Pos < MinScreenPos)
                {
                    p1Pos = MinScreenPos;
                    p2Pos = MinScreenPos + manualDist;
                }
                else if (p2Pos > MaxScreenPos)
                {
                    p2Pos = MaxScreenPos;
                    p1Pos = MaxScreenPos - manualDist;
                }

                tmMenuFunc.SetManualLocation(0, p1Pos);
                tmMenuFunc.SetManualLocation(1, p2Pos);
            }
        }
    }

    public override void Randomize()
    {
        if (!_isInitialized || !IsRandomizerFeatureEnabled) return;

        var tm = GameSingletonManager.TrainingManager!;

        if (EnabledSideRandomizer)
            tm.MenuFunc.ChangeSide(Random.Shared.Next(2) == 1);

        if (!EnabledRelativePositionRandomizer && !EnabledScreenPositionRandomizer) return;

        if (EnabledRelativePositionRandomizer)
        {
            if (_config.RelativeRandomizerUsePresets)
            {
                var lower = Math.Clamp(_config.RelativeLowerBoundPreset, 0, RelativePresetOptions.Length - 1);
                var upper = Math.Clamp(_config.RelativeUpperBoundPreset, lower, RelativePresetOptions.Length - 1);
                var index = Random.Shared.Next(lower, upper + 1);
                CurrentRelativePosition = RelativePresetOptions[index].Type;
            }
            else
            {
                var (minDist, maxDist, _) = GetRelativeDistanceMetrics();
                var (lower, upper) = GetResolvedRelativeRandomizerBounds(minDist, maxDist);
                _config.CustomRelativePosValue = Random.Shared.Next(lower, upper + 1);
                CurrentRelativePosition = RelativePositionType.CustomRange;
            }
        }

        if (EnabledScreenPositionRandomizer)
        {
            if (_config.ScreenRandomizerUsePresets)
            {
                var lower = Math.Clamp(_config.ScreenLowerBoundPreset, 0, ScreenPresetOptions.Length - 1);
                var upper = Math.Clamp(_config.ScreenUpperBoundPreset, lower, ScreenPresetOptions.Length - 1);
                var index = Random.Shared.Next(lower, upper + 1);
                CurrentScreenPosition = ScreenPresetOptions[index].Type;
            }
            else
            {
                var lower = Math.Clamp(_config.ScreenLowerBoundUnits, MinScreenPos, MaxScreenPos);
                var upper = Math.Clamp(_config.ScreenUpperBoundUnits, lower, MaxScreenPos);
                _config.CustomScreenPosition = Random.Shared.Next(lower, upper + 1);
                CurrentScreenPosition = ScreenPositionType.CustomPosition;
            }
        }

        SetPositioningData();
    }


    public readonly record struct RelativePositionType
    {
        private readonly bool _isFixedOriginDistance;
        private readonly int _offsetValue;

        private RelativePositionType(int offsetValue, Guid guidValue, bool isFixedOriginDistance = false)
        {
            _offsetValue = offsetValue;
            GuidValue = guidValue;
            _isFixedOriginDistance = isFixedOriginDistance;
        }

        public int Value
        {
            get
            {
                var (minDist, maxDist, totalOffset) = GetRelativeDistanceMetrics();
                return ResolveValue(minDist, maxDist, totalOffset);
            }
        }

        public Guid GuidValue { get; }

        // Predefined edge-gap presets (added to minDist) and fixed origin-distance presets (minus totalOffset)
        public static RelativePositionType PointBlank => new(0, RELATIVE_POS_POINT_BLANK);
        public static RelativePositionType CloseRange => new(40, RELATIVE_POS_CLOSE_RANGE);
        public static RelativePositionType MidRange => new(100, RELATIVE_POS_MID_RANGE);
        public static RelativePositionType FarRange => new(140, RELATIVE_POS_FAR_RANGE);
        public static RelativePositionType ThrowTech => new(282, RELATIVE_POS_THROW_TECH, true);
        public static RelativePositionType Roundstart => new(300, RELATIVE_POS_ROUNDSTART, true);
        public static RelativePositionType ZoningRange => new(330, RELATIVE_POS_ZONING);
        public static RelativePositionType MaxRange => new(0, RELATIVE_POS_MAX_RANGE);

        // Automatically pulls the value from your config object
        public static RelativePositionType CustomRange =>
            new(0, RELATIVE_POS_CUSTOM);

        public int ResolveValue(int minDist, int maxDist, int totalOffset)
        {
            if (GuidValue == RELATIVE_POS_CUSTOM) return _config.CustomRelativePosValue;
            if (GuidValue == RELATIVE_POS_MAX_RANGE) return maxDist;
            if (_isFixedOriginDistance) return Math.Clamp(_offsetValue - totalOffset, minDist, maxDist);
            return Math.Clamp(minDist + _offsetValue, minDist, maxDist);
        }

        public static RelativePositionType FromValue(int value, int minDist, int maxDist, int totalOffset)
        {
            if (value == maxDist) return MaxRange;
            if (value == ThrowTech.ResolveValue(minDist, maxDist, totalOffset)) return ThrowTech;
            if (value == Roundstart.ResolveValue(minDist, maxDist, totalOffset)) return Roundstart;

            var offset = value - minDist;
            return offset switch
            {
                0 => PointBlank,
                40 => CloseRange,
                100 => MidRange,
                140 => FarRange,
                330 => ZoningRange,
                _ => CustomRange
            };
        }
    }

    public readonly record struct ScreenPositionType
    {
        private const int StageWidth = MaxScreenPos - MinScreenPos;
        private const int SlotWidth = StageWidth / 6;
        private readonly app.training.TrainingFuncType? _funcType;
        private readonly Guid _guidValue;

        private ScreenPositionType(int value, app.training.TrainingFuncType funcType)
        {
            Value = value;
            _funcType = funcType;
            _guidValue = Guid.Empty;
        }

        private ScreenPositionType(int value, Guid guidValue)
        {
            Value = value;
            _funcType = null;
            _guidValue = guidValue;
        }

        public int Value => _guidValue == SCREEN_POS_CUSTOM ? _config.CustomScreenPosition : field;

        public TrainingFuncOrGuid GuidValue =>
            _funcType.HasValue ? _funcType.Value : _guidValue;

        // Predefined fixed ranges
        public static ScreenPositionType Center =>
            new(0, app.training.TrainingFuncType.ENV_POSITION_TYPE_0);

        public static ScreenPositionType Right =>
            new(MaxScreenPos, app.training.TrainingFuncType.ENV_POSITION_TYPE_1);

        public static ScreenPositionType Left =>
            new(MinScreenPos, app.training.TrainingFuncType.ENV_POSITION_TYPE_2);

        public static ScreenPositionType Pos17 =>
            new(MinScreenPos + SlotWidth, SCREEN_POS_17);

        public static ScreenPositionType Pos33 =>
            new(MinScreenPos + 2 * SlotWidth, SCREEN_POS_33);

        public static ScreenPositionType Pos67 =>
            new(MaxScreenPos - 2 * SlotWidth, SCREEN_POS_67);

        public static ScreenPositionType Pos83 =>
            new(MaxScreenPos - SlotWidth, SCREEN_POS_83);

        public static ScreenPositionType CustomPosition =>
            new(0, SCREEN_POS_CUSTOM);

        public static ScreenPositionType FromMidpoint(int midPointPos)
        {
            if (Math.Abs(midPointPos - Center.Value) <= 1) return Center;
            if (Math.Abs(midPointPos - Pos17.Value) <= 1) return Pos17;
            if (Math.Abs(midPointPos - Pos33.Value) <= 1) return Pos33;
            if (Math.Abs(midPointPos - Pos67.Value) <= 1) return Pos67;
            if (Math.Abs(midPointPos - Pos83.Value) <= 1) return Pos83;

            _config.CustomScreenPosition = midPointPos;
            return CustomPosition;
        }
    }

    [JsonSourceGenerationOptions(
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip)]
    [JsonSerializable(typeof(Config))]
    private partial class PositionalSettingsConfigJsonContext : JsonSerializerContext;

    private class Config
    {
        // randomizer stuff
        public bool EnabledRelativePositionRandomizer { get; set; }
        public bool RelativeRandomizerUsePresets { get; set; } = true;
        public int RelativeLowerBoundPreset { get; set; }
        public int RelativeUpperBoundPreset { get; set; } = RelativePresetOptions.Length - 1;
        public int RelativeLowerBoundEdgeGap { get; set; }
        public int RelativeUpperBoundEdgeGap { get; set; } = DefaultMaxRelativeDistance - DefaultMinRelativeDistance;

        public bool EnabledScreenPositionRandomizer { get; set; }
        public bool ScreenRandomizerUsePresets { get; set; } = true;
        public int ScreenLowerBoundPreset { get; set; }
        public int ScreenUpperBoundPreset { get; set; } = ScreenPresetOptions.Length - 1;
        public int ScreenLowerBoundUnits { get; set; } = MinScreenPos;
        public int ScreenUpperBoundUnits { get; set; } = MaxScreenPos;

        public bool EnabledSideRandomizer { get; set; }

        // positional settings

        // since the positional parameter settings get preserved by the game, I only
        // need to remember if it is a custom value, or a preset. (to properly Init the spinner)
        public bool RelativePositionIsPreset { get; set; } = true;

        public int CustomRelativePosValue { get; set; } = 300;

        // screen position setting
        public bool ScreenPositionIsPreset { get; set; } = true;

        // differentiates between Left/Right (corner) and Pos17/Pos83 when hitting the stage boundary
        public bool ScreenPositionIsCorner { get; set; }

        public int CustomScreenPosition { get; set; }

        public bool ShortcutDoublePressResetsRelativePosition { get; set; } = true;
    }
}