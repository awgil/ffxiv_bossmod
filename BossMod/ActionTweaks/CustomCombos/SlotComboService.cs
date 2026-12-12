using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Microsoft.Extensions.Hosting;
using System.Threading;
using System.Threading.Tasks;
using CSActionType = FFXIVClientStructs.FFXIV.Client.Game.ActionType;

namespace BossMod.ActionTweaks.CustomCombos;

public sealed unsafe class SlotComboService(WorldState ws, AutorotationSuggestions suggestions, ConfigRoot configRoot) : IHostedService, IDisposable
{
    public readonly record struct Resolved(uint Action, Actor? Target);

    private readonly CustomComboConfig _config = configRoot.Get<CustomComboConfig>();
    private readonly ActionTweaksConfig _tweaksConfig = configRoot.Get<ActionTweaksConfig>();
    private Func<AIHints, Func<ActionID, bool>, ActionQueue.Entry> _recommend = (_, _) => default;
    private readonly HashSet<string> _wantedPresets = [];
    private Dictionary<nint, uint> _modifiedSlots = []; // k: slot override, v: action shown

#nullable disable
    private HookAddress<RaptureHotbarModule.Delegates.ExecuteSlot> _executeSlotHook;
    private HookAddress<RaptureHotbarModule.Delegates.PopulateIntermediateFromSlot> _populateIntermediateHook;
#nullable restore
    private EventSubscription? _configSubscription;

    public bool Enabled => _config.Enabled;

    Task IHostedService.StartAsync(CancellationToken cancellationToken)
    {
        if (_config.Slots.RemoveAll(s => s.Preset.Length == 0) > 0)
            _config.Modified.Fire();

        _executeSlotHook = (int)Service.ClientState.ClientLanguage == 4
            ? new("E9 ?? ?? ?? ?? 73 25", ExecuteSlotDetour, _config.Enabled) // on CN, ExecuteSlot resolves to ExecuteSlotById for some stupid reason
            : new(RaptureHotbarModule.Addresses.ExecuteSlot, ExecuteSlotDetour, _config.Enabled);
        _populateIntermediateHook = new(RaptureHotbarModule.Addresses.PopulateIntermediateFromSlot, PopulateIntermediateDetour, _config.Enabled);
        _configSubscription = _config.Modified.Subscribe(() => _executeSlotHook.Enabled = _populateIntermediateHook.Enabled = _config.Enabled);
        return Task.CompletedTask;
    }

    Task IHostedService.StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        _configSubscription?.Dispose();
        SyncIcons(false);
        _executeSlotHook?.Dispose();
        _populateIntermediateHook?.Dispose();
    }

    // best action of autorot's queue that passes the filter
    public void Connect(Func<AIHints, Func<ActionID, bool>, ActionQueue.Entry> recommend) => _recommend = recommend;

    // presets bound to slots of the hotbars that are currently loaded
    public HashSet<string> WantedPresets()
    {
        _wantedPresets.Clear();
        var m = RaptureHotbarModule.Instance();
        if (_config.Enabled && ComboHotbarService.IsReady(m))
            foreach (var s in ActiveSlots(m))
                if (s.Preset.Length > 0)
                    _wantedPresets.Add(s.Preset);
        return _wantedPresets;
    }

    public void Update() => SyncIcons(_config.Enabled);

    public SlotCombo? Find(RaptureHotbarModule* m, uint bar, uint slot)
        => ComboHotbarService.IsReady(m) && bar < m->Hotbars.Length ? _config.Find(ComboHotbarService.EffectiveJob(m, bar), bar, slot) : null;

    // what the slot should use right now; 0 if it should work as usual
    public Resolved Resolve(SlotCombo combo)
    {
        var player = ws.Party.Player();
        if (player == null || !combo.Enabled)
            return default;

        if (suggestions.HintsFor(combo.Preset) is { } hints)
        {
            var rec = _recommend(hints, a => combo.Actions.Count == 0 || combo.Actions.Contains(CustomComboData.Canonical(a.ID)));
            if (rec.Action)
                return new(rec.Action.ID, rec.Target);
        }

        // preset wants something else, continue native combo if possible
        if (ws.Client.ComboState.Remaining > 0)
        {
            var last = ws.Client.ComboState.Action;
            foreach (var a in combo.Actions)
                if (CustomComboData.ContinuesCombo(last, a) && (ActionDefinitions.Instance[new(ActionType.Spell, a)]?.IsUnlocked(ws, player) ?? true))
                    return new(a, null);
        }
        return default;
    }

    private List<SlotCombo> ActiveSlots(RaptureHotbarModule* m)
    {
        List<SlotCombo> res = [];
        foreach (var s in _config.Slots)
            if (s.Enabled && s.Bar < m->Hotbars.Length && s.Slot < ComboHotbarService.NumSlots(m, s.Bar) && s.Job == ComboHotbarService.EffectiveJob(m, s.Bar))
                res.Add(s);
        return res;
    }

    private void SyncIcons(bool wantIcons)
    {
        if (!wantIcons && _modifiedSlots.Count == 0)
            return;
        var m = RaptureHotbarModule.Instance();
        if (m == null)
            return;

        Dictionary<nint, uint> modified = [];
        if (wantIcons && ComboHotbarService.IsReady(m))
        {
            foreach (var combo in ActiveSlots(m))
            {
                var res = Resolve(combo);
                if (res.Action == 0)
                    continue;
                var slot = m->Hotbars[(int)combo.Bar].GetHotbarSlot(combo.Slot);
                var desired = ActionManager.Instance()->GetAdjustedActionId(res.Action);
                if (slot->ApparentActionId != desired || slot->ApparentSlotType != RaptureHotbarModule.HotbarSlotType.Action || slot->ApparentActionMode != HotbarSlotApparentActionMode.None)
                {
                    slot->ApparentSlotType = RaptureHotbarModule.HotbarSlotType.Action;
                    slot->ApparentActionId = desired;
                    slot->ApparentActionMode = HotbarSlotApparentActionMode.None; // otherwise game resolves it again every frame
                    slot->LoadIconId();
                }
                modified[(nint)slot] = desired;
            }
        }

        foreach (var key in _modifiedSlots.Keys)
        {
            if (modified.ContainsKey(key))
                continue;

            // need to reinit
            var slot = (RaptureHotbarModule.HotbarSlot*)key;
            var (type, id) = (slot->CommandType, slot->CommandId);
            slot->Clear();
            slot->Set(type, id);
        }
        _modifiedSlots = modified;
    }

    // to make the tooltip match the replaced action
    private bool PopulateIntermediateDetour(RaptureHotbarModule* self, RaptureHotbarModule.HotbarSlot* slot, RaptureHotbarModule.HotbarUIIntermediate* intermediate)
    {
        var res = _populateIntermediateHook.Original(self, slot, intermediate);
        if (_modifiedSlots.TryGetValue((nint)slot, out var action) && intermediate->Type == RaptureHotbarModule.HotbarUIIntermediate.SlotType.Action)
            intermediate->ActionId = action;
        return res;
    }

    private byte ExecuteSlotDetour(RaptureHotbarModule* self, RaptureHotbarModule.HotbarSlot* slot)
    {
        if (_config.Enabled && FindSlot(self, slot) is { } pos && Find(self, pos.Bar, pos.Slot) is { } combo && Resolve(combo) is { Action: not 0 } res)
        {
            ActionManager.Instance()->UseAction(CSActionType.Action, res.Action, GetTarget(res));
            return 1;
        }
        return _executeSlotHook.Original(self, slot);
    }

    private ulong GetTarget(Resolved res)
    {
        var primary = TargetSystem.Instance()->Target;
        var primaryId = primary != null ? primary->GetGameObjectId().Id : 0xE0000000;
        if (res.Target == null || res.Target.InstanceID == primaryId)
            return primaryId;
        if (_tweaksConfig.PreferMouseover)
        {
            var mouseover = PronounModule.Instance()->UiMouseOverTarget;
            if (mouseover != null && ActionManager.CanUseActionOnTarget(ActionManager.Instance()->GetAdjustedActionId(res.Action), mouseover))
                return mouseover->GetGameObjectId().Id;
        }
        return res.Target.InstanceID;
    }

    private static (uint Bar, uint Slot)? FindSlot(RaptureHotbarModule* m, RaptureHotbarModule.HotbarSlot* slot)
    {
        for (var bar = 0u; bar < m->Hotbars.Length; ++bar)
            for (var i = 0u; i < m->Hotbars[(int)bar].Slots.Length; ++i)
                if (m->Hotbars[(int)bar].GetHotbarSlot(i) == slot)
                    return (bar, i);
        return null;
    }
}
