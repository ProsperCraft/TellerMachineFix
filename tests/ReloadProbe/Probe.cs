using HarmonyLib;
using Commercially.Common.ModSystems;
using Commercially.Common.Blocks.BlockEntities;
using Commercially.Common.Interfaces;
using Commercially.Common.Blocks.BlockEntityBehaviors;
using Commercially.Vinconomy.Inventory;
using Commercially.Vinconomy.Inventory.StallSlots;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

// Test only. First start: places shop blocks and stops. Second start: checks and breaks them.
public class ReloadProbe : ModSystem
{
    ICoreServerAPI api; string marker; BlockPos p;
    static readonly string[] Names = ["register", "teller", "linked teller", "linked crate"];
    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;
    public static bool Skip() => false;
    void Say(string s) => api.Logger.Notification("[PROBE] " + s);
    BlockPos At(int i) => p.AddCopy(i * 2, 0, 0);

    public override void StartServerSide(ICoreServerAPI a)
    {
        // The made-up owner is not a player the server knows, so skip the notice that would go to them.
        new Harmony("reloadprobe").Patch(AccessTools.Method(typeof(CommerciallyModSystem), "BroadcastOwnableUpdate"), prefix: new HarmonyMethod(typeof(ReloadProbe), nameof(Skip)));
        api = a; marker = Path.Combine(GamePaths.DataPath, "placed.txt");
        a.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () => a.Event.RegisterCallback(_ =>
        {
            try
            {
                var s = a.World.DefaultSpawnPosition.AsBlockPos; p = new BlockPos(s.X / 32 * 32 + 8, 150, s.Z / 32 * 32 + 8);
                if (!File.Exists(marker)) Place(); else if (File.Exists(marker + ".resave")) Resave(); else Check();
            }
            catch (Exception e) { Say("PROBE FAILED " + e); }
            a.Event.RegisterCallback(_ => a.Server.ShutDown(), 500);
        }, 1500));
    }

    static VinconBaseInventory Inv(BlockEntity be) => be?.Behaviors.OfType<IInventoryProvider>().FirstOrDefault()?.Inventory as VinconBaseInventory;

    void Place()
    {
        string[] codes = ["vinconomy:shopregister", "vinconomy:autoteller", "vinconomy:autoteller", "vinconomy:purchasestall"];
        for (int i = 0; i < codes.Length; i++)
        {
            var block = api.World.Blocks.First(b => b.Code != null && b.EntityClass != null && b.Code.ToString().StartsWith(codes[i]));
            var stack = new ItemStack(block); stack.Attributes.SetString("OwnerUID", "probe"); stack.Attributes.SetString("OwnerName", "Probe");
            api.World.BlockAccessor.SetBlock(block.BlockId, At(i), stack);
        }
        long id = api.World.BlockAccessor.GetBlockEntity(At(0)).GetBehavior<IOwnableReference>().ID;
        for (int i = 1; i < 4; i++)
        {
            var be = api.World.BlockAccessor.GetBlockEntity(At(i)); var inv = Inv(be);
            if (i > 1) be.GetBehavior<BEBehaviorOwnableChild>().SetParent(id);
            if (inv.GetStall(0) is PurchaseStallSlot c) c.RegisterFallback = true;
            ((ItemSlot)inv.GetStall(0).Currency).Itemstack = new ItemStack(api.World.GetItem(new AssetLocation("game:gear-rusty")), 7);
            be.MarkDirty(true); api.World.BlockAccessor.GetChunkAtBlockPos(At(i)).MarkModified();
        }
        File.WriteAllText(marker, "x"); Say("placed, register id " + id);
    }

    // Saves the blocks again in whatever state they loaded, as the live server does with a broken teller.
    void Resave()
    {
        for (int i = 0; i < 4; i++) { api.World.BlockAccessor.GetBlockEntity(At(i))?.MarkDirty(true); api.World.BlockAccessor.GetChunkAtBlockPos(At(i)).MarkModified(); }
        File.Delete(marker + ".resave"); Say("saved again");
    }

    void Check()
    {
        for (int i = 3; i >= 0; i--) // The register goes last.
        {
            var be = api.World.BlockAccessor.GetBlockEntity(At(i)) as BECommercialBase; var inv = Inv(be); string slots, broke = "ok";
            try { slots = inv == null ? "-" : $"{inv.Count} slots, all readable {Enumerable.Range(0, inv.Count).All(n => { _ = inv[n]; return true; })}, price {(i == 0 ? "-" : ((ItemSlot)inv.GetStall(0).Currency).Itemstack?.ToString())}"; }
            catch (Exception e) { slots = e.GetType().Name; }
            bool works = be?.Ownable != null && be.InteractionManager != null && be.GUIManager != null;
            var parent = "-"; string fallback = inv != null && i == 3 ? $", fallback {((PurchaseStallSlot)inv.GetStall(0)).RegisterFallback}" : ""; try { if (i > 1) parent = (be.GetBehavior<BEBehaviorOwnableChild>().GetParent() != null).ToString(); } catch (Exception e) { parent = e.GetType().Name; }
            try { api.World.BlockAccessor.SetBlock(0, At(i)); } catch (Exception e) { broke = e.GetType().Name + " " + e.StackTrace?.Split('\n')[0].Trim(); }
            Say($"{Names[i]}: loaded {works}, linked {parent}, {slots}{fallback}; remove: {broke}, gone {api.World.BlockAccessor.GetBlock(At(i)).Id == 0}");
        }
    }
}
