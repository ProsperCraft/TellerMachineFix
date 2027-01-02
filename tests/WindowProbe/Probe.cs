// Sends a stock change to the real meal stall owner tab, as a sale does, without and with the fix. No game window needed.
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Commercially.Common.GUI;
using Commercially.Vinconomy.GUI.Tabs;
using Commercially.Vinconomy.Interfaces;
using Commercially.Vinconomy.Inventory.StallSlots;
using HarmonyLib;
using TellerMachineFix;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

string vs = Environment.GetEnvironmentVariable("VINTAGE_STORY"), shop = Environment.GetEnvironmentVariable("SHOP_MODS");
AssemblyLoadContext.Default.Resolving += (c, n) => new[] { vs, vs + "/Lib", vs + "/Mods", shop + "/vinconomy", shop + "/commercially" }
    .Select(d => $"{d}/{n.Name}.dll").Where(File.Exists).Select(c.LoadFromAssemblyPath).FirstOrDefault();
return Run.All();

public class Stall : DispatchProxy
{
    protected override object Invoke(MethodInfo m, object[] a) => RuntimeHelpers.GetUninitializedObject(typeof(MealStallSlot));
}

static class Run
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static object Raw(Type t) => RuntimeHelpers.GetUninitializedObject(t);

    static string Sale(bool ownerTabShowing, bool open)
    {
        var composer = (GuiComposer)Raw(typeof(GuiComposer));
        foreach (var f in new[] { "staticElements", "interactiveElements" })
        {
            var d = (IDictionary)new Dictionary<string, GuiElement>();
            if (ownerTabShowing && f == "interactiveElements") d["numServings"] = Raw(typeof(GuiElementDynamicText));
            typeof(GuiComposer).GetField(f, Any).SetValue(composer, d);
        }
        composer.Composed = true;
        var gui = (GUIModularBlockEntity)Raw(typeof(GUIModularBlockEntity));
        gui.Composers = new GuiDialog.DlgComposers(gui);
        gui.SingleComposer = composer;
        typeof(GuiDialog).GetField("opened", Any).SetValue(gui, open);
        var tab = new MealShopOwnerTab { Gui = gui };
        typeof(MealShopOwnerTab).GetField("StallProvider", Any).SetValue(tab, DispatchProxy.Create<IStallInventoryProvider, Stall>());
        typeof(MealShopOwnerTab).GetField("ProductInv", Any).SetValue(tab, new DummyInventory(null, 8));
        try { typeof(MealShopOwnerTab).GetMethod("OnUpdateContents", Any).Invoke(tab, [null, 0, null, 0, null]); return "ok"; }
        catch (TargetInvocationException e)
        {
            // An empty text element cannot draw here. Getting that far means the servings were being written.
            if (e.InnerException.StackTrace.Contains("SetNewText")) return "servings written";
            return e.InnerException.GetType().Name + " " + e.InnerException.StackTrace.Split('\n')[0].Trim().Split(" in ")[0];
        }
    }

    public static int All()
    {
        int bad = 0;
        void Check(string what, string got, System.Func<string, bool> want) { bool ok = want(got); if (!ok) bad++; Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}: {got}"); }
        bool Crash(string s) => s.StartsWith("NullReferenceException") && s.Contains("MealShopOwnerTab.UpdateNumServings");
        Check("without fix, buyer tab showing", Sale(false, true), Crash);
        Check("without fix, window closed on buyer tab", Sale(false, false), Crash);
        Check("without fix, owner tab showing", Sale(true, true), s => s == "servings written");
        var h = new Harmony("probe");
        foreach (var (_, install) in TellerMachineFix.ShopWindowGuard.Patches) install(h);
        Check("with fix, buyer tab showing", Sale(false, true), s => s == "ok");
        Check("with fix, window closed on buyer tab", Sale(false, false), s => s == "ok");
        Check("with fix, window closed on owner tab", Sale(true, false), s => s == "ok");
        Check("with fix, owner tab showing", Sale(true, true), s => s == "servings written");
        // Who sees the owner tab. Ownership itself is the shop mod's own check, answered here.
        var own = new Harmony("owner"); own.Patch(AccessTools.Method(typeof(Commercially.Common.Util.CommUtils), "IsLocalPlayerOwner"), prefix: new HarmonyMethod(typeof(Run), nameof(Owner)));
        string Seen(bool mine) { owner = mine; return new MealShopOwnerTab().IsVisible() ? "shown" : "hidden"; }
        Check("without fix, owner tab for a customer", Seen(false), s => s == "shown");
        ShopClickGuard.Patches[0].Install(h);
        Check("with fix, owner tab for a customer", Seen(false), s => s == "hidden");
        Check("with fix, owner tab for the owner", Seen(true), s => s == "shown");
        return bad;
    }
    static bool owner;
    public static bool Owner(ref bool __result) { __result = owner; return false; }
}
