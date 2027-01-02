using HarmonyLib;
using Vintagestory.API.Common;

namespace TellerMachineFix;

public sealed class FixSystem : ModSystem
{
    private const string HarmonyId = "prospercraft.tellermachinefix";
    private static readonly object Gate = new();
    private static int users; // Client and server of a single-player game share one process.
    private bool counted;

    // Before any chunk, and so any shop block, is loaded.
    public override void StartPre(ICoreAPI api)
    {
        lock (Gate)
        {
            users++;
            counted = true;
            if (users > 1) return;
            var harmony = new Harmony(HarmonyId);
            foreach (var (name, install) in ShopLoadGuard.Patches.Concat(ShopWindowGuard.Patches).Concat(ShopClickGuard.Patches))
            {
                try { install(harmony); }
                catch (Exception ex) { api.Logger.Error("[Teller Machine Fix] {0} not patched: {1}", name, ex); continue; }
                api.Logger.Notification("[Teller Machine Fix] {0} active for {1}.", Mod.Info.Version, name);
            }
        }
    }

    public override void Dispose()
    {
        lock (Gate)
        {
            if (!counted) return;
            counted = false;
            if (--users == 0) new Harmony(HarmonyId).UnpatchAll(HarmonyId);
        }
    }
}
