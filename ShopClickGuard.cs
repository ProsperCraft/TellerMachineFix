using Commercially.Common.Blocks.BlockEntityBehaviors;
using Commercially.Common.ModSystems;
using Commercially.Common.Util;
using Commercially.Vinconomy.GUI.Tabs;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace TellerMachineFix;

// The meal stall shows its owner's tab to everyone, and a shop disconnects whoever clicks an item slot of a
// stall they do not own. So an ordinary customer was thrown out for a click. Now the tab is for the owner,
// as on every other stall, and a click that still arrives is refused without disconnecting anyone.
public static class ShopClickGuard
{
    private const int OpenPacket = 1000; // This number and lower open the stall's own storage or move items in it.
    private const int ResyncMs = 200;

    public static readonly (string Name, Action<Harmony> Install)[] Patches =
    [
        ("meal stall owner tab", h => h.Patch(Method(typeof(MealShopOwnerTab), nameof(MealShopOwnerTab.IsVisible)), postfix: new HarmonyMethod(typeof(ShopClickGuard), nameof(OwnerOnly)))),
        ("clicks on other players' stalls", h => h.Patch(Method(typeof(BEBehaviorOwnableContainer), nameof(BEBehaviorOwnableContainer.OnReceivedClientPacket)), prefix: new HarmonyMethod(typeof(ShopClickGuard), nameof(Allowed)))),
    ];

    private static readonly System.Func<BEBehaviorOwnableContainer, IPlayer, bool> CanAccess =
        AccessTools.MethodDelegate<System.Func<BEBehaviorOwnableContainer, IPlayer, bool>>(Method(typeof(BEBehaviorOwnableContainer), "CanAccess"));
    private static readonly HashSet<(string, BlockEntity)> Waiting = [];

    private static System.Reflection.MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    public static void OwnerOnly(MealShopOwnerTab __instance, ref bool __result) =>
        __result = __result && CommUtils.IsLocalPlayerOwner(__instance.BlockEntity, __instance.ClientApi);

    public static bool Allowed(BEBehaviorOwnableContainer __instance, IPlayer player, int packetid)
    {
        if (packetid > OpenPacket || player is not IServerPlayer clicker || CanAccess(__instance, player)) return true;
        var stall = __instance.Blockentity;
        // The player's game has already shown the item moving. Send back how things really are, once per burst of clicks.
        if (Waiting.Add((clicker.PlayerUID, stall)))
            stall.Api.Event.RegisterCallback(_ => Undo(clicker, stall, packetid), ResyncMs);
        return false;
    }

    private static void Undo(IServerPlayer clicker, BlockEntity stall, int packetid)
    {
        Waiting.Remove((clicker.PlayerUID, stall));
        stall.Api.Logger.Notification("[Teller Machine Fix] Refused a click by {0} on {1} at {2}: not their stall (packet {3}).", clicker.PlayerName, stall.Block?.Code, stall.Pos, packetid);
        if (clicker.ConnectionState != EnumClientState.Playing) return;
        stall.MarkDirty(true);
        clicker.BroadcastPlayerData(true);
        CommerciallyModSystem.PrintClientMessage(clicker, "vinconomy:doesnt-own");
    }
}
