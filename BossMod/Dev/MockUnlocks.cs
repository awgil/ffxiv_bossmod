#if DEBUG
using DalaMock.Core.Mocks.DalamudServices;
using Dalamud.Plugin.Services;

namespace BossMod.Dev;

// in dalamock, everything is locked by default; replays don't contain quest state, so assume that player has unlocked all actions and traits
public static class MockUnlocks
{
    public static void UnlockAll(IUnlockState state, Lumina.GameData data)
    {
        if (state is not MockUnlockState mock)
            throw new ArgumentException($"Expected mock unlock state, got {state.GetType()}", nameof(state));

        mock.UnlockLinks.UnionWith(data.GetExcelSheet<Lumina.Excel.Sheets.Action>()!.Select(a => a.UnlockLink.RowId));
        mock.UnlockLinks.UnionWith(data.GetExcelSheet<Lumina.Excel.Sheets.Trait>()!.Select(t => t.Quest.RowId));
    }
}
#endif
