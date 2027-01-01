using System.Reflection;
using Commercially.Common.GUI;
using Commercially.Vinconomy.GUI.Tabs;
using HarmonyLib;
using Vintagestory.API.Client;

namespace TellerMachineFix;

// A shop window prepares all its tabs, for buyers too. The meal stall's owner tab then listens for stock
// changes even when another tab is showing, or after the window was closed, and writes the new number of
// servings into a text that is not there. So the first bowl sold closed the buyer's game.
public static class ShopWindowGuard
{
    public static readonly (string Name, Action<Harmony> Install)[] Patches =
    [
        ("meal stall windows", h => h.Patch(Target, prefix: new HarmonyMethod(typeof(ShopWindowGuard), nameof(OwnerTabShowing)))),
    ];

    private static MethodInfo Target => AccessTools.DeclaredMethod(typeof(MealShopOwnerTab), "OnUpdateContents")
        ?? throw new MissingMethodException(nameof(MealShopOwnerTab), "OnUpdateContents");

    // Skipping is safe: the tab reads the stock again each time it is shown.
    public static bool OwnerTabShowing(ModularTab __instance) =>
        __instance.Gui is not GuiDialog dialog ? Has(__instance.Gui?.Composer) : dialog.IsOpened() && Has(dialog.SingleComposer);

    private static bool Has(GuiComposer? composer) => composer?.GetElement("numServings") != null;
}
