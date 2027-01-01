# Teller Machine Fix

A small Vintage Story 1.22.8 mod for [Vinconomy](https://mods.vintagestory.at/vinconomy) 6.0.3. [Download on ModDB](https://mods.vintagestory.at/tellermachinefix).

Vinconomy teller machines stop loading the first time their area reloads after they are placed. They show nothing, and breaking one closes the game:

    System.NullReferenceException
      at Commercially.Common.Blocks.BlockEntityBehaviors.BEBehaviorOwnableReferenced.OnBlockRemoved()

While the block loads, Vinconomy counts its slots before the teller is linked to its shop register. This mod answers that early count with "no stock yet", so the block finishes loading. Machines that are already broken load again, with their price and shop link. It also makes any half-loaded shop block safe to break.

Since 1.0.1 it also fixes the meal stall: buying from one closed the buyer's game.

    System.NullReferenceException
      at Commercially.Vinconomy.GUI.Tabs.MealShopOwnerTab.UpdateNumServings()

The stall's hidden owner tab tried to update a text that was not on screen. It now only updates while it is showing.

Needed on both the server and the client.

## Test

`tests/reload.sh <new folder>` places shop blocks on a throwaway server, restarts it and checks them without the fix, with it, and with it after the broken blocks were saved again.

`tests/window.sh` sends a sale to the real meal stall window, without the fix and with it.

Made 100% with AI.
