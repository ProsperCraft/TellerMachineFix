using Commercially.Common.Blocks.BlockEntityBehaviors;
using Commercially.Common.ModSystems;
using Commercially.Vinconomy.Inventory;
using Commercially.Vinconomy.Inventory.StallSlots;
using HarmonyLib;
using Vintagestory.API.Common;

namespace TellerMachineFix;

// Vinconomy 6.0.3 counts a stall's slots while the block is still loading. A teller machine then asks
// for its shop register, which is linked a step later. The error stops the block halfway: it stays blank
// and has no mod system when it is broken.
public static class ShopLoadGuard
{
    public static readonly (string Name, Action<Harmony> Install)[] Patches =
    [
        ("teller machines", h => h.Patch(Method(typeof(TellerStallSlot), nameof(TellerStallSlot.GetStockSlots)), prefix: Mine(nameof(TellerSlots)))),
        ("breaking half-loaded shop blocks", h => h.Patch(Method(typeof(BEBehaviorOwnableReferenced), nameof(BEBehaviorOwnableReferenced.OnBlockRemoved)), prefix: Mine(nameof(Removed)))),
    ];

    private static readonly System.Reflection.FieldInfo ModSystemField = AccessTools.Field(typeof(BEBehaviorOwnable), "ModSystem")
        ?? throw new MissingFieldException("BEBehaviorOwnable.ModSystem");

    private static System.Reflection.MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Mine(string name) => new(typeof(ShopLoadGuard), name);

    // The register link works once the stall behavior itself has been initialized.
    public static bool Linked(VinconBaseInventory? inventory) =>
        inventory?.StallComponent?.Ownable is BlockEntityBehavior { Api: not null };

    // Until then a teller has no stock of its own to show: its goods are in the register.
    public static bool TellerSlots(TellerStallSlot __instance, ref ItemSlot[] __result)
    {
        if (Linked(__instance.Inventory)) return true;
        __result = [];
        return false;
    }

    // A block that failed to load for any other reason must still be removable.
    public static bool Removed(BEBehaviorOwnableReferenced __instance)
    {
        if (ModSystemField.GetValue(__instance) != null) return true;
        var system = __instance.Blockentity?.Api?.ModLoader.GetModSystem<CommerciallyModSystem>();
        if (system == null) return false;
        ModSystemField.SetValue(__instance, system);
        return true;
    }
}
