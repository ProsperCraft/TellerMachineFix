using Commercially.Common.Blocks.BlockEntities;
using Commercially.Common.Blocks.BlockEntityBehaviors;
using Commercially.Common.Interfaces;
using Commercially.Common.ModSystems;
using Commercially.Vinconomy.Inventory;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

// Test only. Sends item clicks to every kind of stall, as its owner and as a customer, and writes down what the server does.
public class ClickProbe : ModSystem
{
    ICoreServerAPI api; static string who; static readonly List<string> seen = [];
    static readonly Type Player = AccessTools.TypeByName("Vintagestory.Server.ServerPlayer");
    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;
    public override double ExecuteOrder() => 2;
    void Say(string s) => api.Logger.Notification("[PROBE] " + s);

    public static bool Skip() => false;
    public static bool Uid(ref string __result) { __result = who; return false; }
    public static bool Name(ref string __result) { __result = "Probe"; return false; }
    public static bool State(ref EnumClientState __result) { __result = EnumClientState.Playing; return false; }
    public static bool Creative(ref bool __result) { __result = who == "admin"; return false; }
    public static bool Kick() { seen.Add("KICKED"); return false; }
    public static bool Resent(bool sendInventory) { seen.Add(sendInventory ? "items resent" : "resent without items"); return false; }
    public static bool Told(string message) { seen.Add("told " + message); return false; }
    public static bool Handled() { seen.Add("handled"); return false; }

    public override void StartServerSide(ICoreServerAPI a)
    {
        api = a; var h = new Harmony("clickprobe");
        void P(System.Reflection.MethodBase m, string n) => h.Patch(m, prefix: new HarmonyMethod(typeof(ClickProbe), n));
        P(AccessTools.Method(typeof(CommerciallyModSystem), "BroadcastOwnableUpdate"), nameof(Skip));
        P(AccessTools.Method(typeof(CommerciallyModSystem), "DisconnectWithReason"), nameof(Kick));
        P(AccessTools.Method(typeof(CommerciallyModSystem), "PrintClientMessage"), nameof(Told));
        P(AccessTools.Method(typeof(Commercially.Common.Util.CommUtils), "IsCreativePlayer"), nameof(Creative));
        P(AccessTools.PropertyGetter(Player, "PlayerUID"), nameof(Uid)); P(AccessTools.PropertyGetter(Player, "PlayerName"), nameof(Name));
        P(AccessTools.PropertyGetter(Player, "ConnectionState"), nameof(State)); P(AccessTools.Method(Player, "BroadcastPlayerData"), nameof(Resent));
        P(AccessTools.Method(AccessTools.TypeByName("Vintagestory.Common.InventoryNetworkUtil"), "HandleClientPacket", [typeof(IPlayer), typeof(int), typeof(byte[])]), nameof(Handled));
        a.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () => a.Event.RegisterCallback(_ => Next(Cases().GetEnumerator()), 1500));
    }

    IEnumerable<(string, BECommercialBase, string, int, int)> Cases()
    {
        var s = api.World.DefaultSpawnPosition.AsBlockPos; int n = 0;
        foreach (var block in api.World.Blocks.Where(b => b?.Code?.Domain == "vinconomy" && b.BlockEntityBehaviors?.Any(x => x.Name == "Commercially.GuiManager") == true).GroupBy(b => b.FirstCodePart()).Select(g => g.First()).ToArray())
        {
            var pos = new BlockPos(s.X / 32 * 32 + 4 + n % 8 * 3, 150 + n / 8 * 3, s.Z / 32 * 32 + 8); n++;
            var stack = new ItemStack(block); stack.Attributes.SetString("OwnerUID", "owner"); stack.Attributes.SetString("OwnerName", "Owner");
            api.World.BlockAccessor.SetBlock(block.BlockId, pos, stack);
            if (api.World.BlockAccessor.GetBlockEntity(pos) is not BECommercialBase be || !be.Behaviors.Any(b => b is BEBehaviorOwnableContainer)) continue;
            yield return (block.FirstCodePart(), be, "customer", 7, 3); // three quick clicks
            yield return (block.FirstCodePart(), be, "owner", 7, 1);
            yield return (block.FirstCodePart(), be, "admin", 7, 1);
        }
    }

    void Next(IEnumerator<(string, BECommercialBase, string, int, int)> e)
    {
        try
        {
            if (!e.MoveNext()) { Say("DONE"); api.Event.RegisterCallback(_ => api.Server.ShutDown(), 300); return; }
            var (name, be, uid, packet, times) = e.Current; who = uid; seen.Clear();
            var p = (IPlayer)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(Player);
            var box = be.Behaviors.OfType<BEBehaviorOwnableContainer>().First();
            for (int i = 0; i < times; i++) try { box.OnReceivedClientPacket(p, packet, []); } catch (Exception x) { seen.Add(x.GetType().Name); }
            api.Event.RegisterCallback(_ => { Say($"{name} {uid} x{times}: {string.Join(", ", seen)}"); Next(e); }, 300);
        }
        catch (Exception x) { Say("PROBE FAILED " + x); api.Server.ShutDown(); }
    }
}
