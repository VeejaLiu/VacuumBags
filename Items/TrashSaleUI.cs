#nullable enable
using System.Collections.Generic;
using androLib;
using androLib.UI;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace VacuumBags.Items;

public sealed class TrashSaleUI : ModSystem {
	internal static string Text(string key, params object[] args) =>
		Language.GetTextValue("Mods.VacuumBags.TrashSale." + key, args);

	internal static string Money(long amount) => amount > 0 ? Main.ValueToCoins(amount) : Text("Zero");

	// The switcher can display the trash inventory inside another bag's window.
	internal static BagUI? HoveredWindow() {
		if (Main.gameMenu || !Main.playerInventory || !MasterUIManager.NoPanelBeingDragged)
			return null;

		foreach (var window in StorageManager.BagUIs) {
			if (window.Hovering && window.DisplayBagUI && window.StorageID == TrashCan.Instance.BagStorageID)
				return window;
		}
		return null;
	}

	public override void PostDrawInterface(SpriteBatch spriteBatch) {
		var window = HoveredWindow();
		if (window == null)
			return;

		int index = window.DisplayedAllButtonProperties.FindIndex(button => button.OnClicked == TrashCan.ClearTrash);
		if (index < 0 || !MasterUIManager.HovingUIByID(MasterUIManager.GetUI_ID(BagUI.Bag_UI_ID.BagButtons + index, window.RegisteredUI_ID)))
			return;

		long total = 0;
		int stacks = 0, favorites = 0, blocked = 0;
		foreach (var item in window.Inventory) {
			if (item == null || item.IsAir)
				continue;
			if (item.favorited) {
				favorites++;
				continue;
			}

			long price = TrashCan.SalePrice(item);
			if (price <= 0) {
				blocked++;
				continue;
			}
			stacks++;
			total += price;
		}

		Main.hoverItemName = Text("Preview", stacks, Money(total), favorites, blocked);
	}
}

public sealed class TrashSaleTooltip : GlobalItem {
	public override void ModifyTooltips(Item item, List<TooltipLine> tooltips) {
		var window = TrashSaleUI.HoveredWindow();
		if (window == null || !MasterUIManager.HovingUIByID(MasterUIManager.GetUI_ID(BagUI.Bag_UI_ID.BagItemSlot, window.RegisteredUI_ID)))
			return;

		long price = TrashCan.SalePrice(item);
		string label = item.favorited ? TrashSaleUI.Text("Favorite")
			: price <= 0 ? TrashSaleUI.Text("Unsellable")
			: TrashSaleUI.Text("Price", TrashSaleUI.Money(price));
		tooltips.Add(new TooltipLine(Mod, "TrashSalePrice", label));
	}
}
