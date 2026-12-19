using androLib.Common.Utility;
using androLib;
using androLib.Items;
using MonoMod.Cil;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static Terraria.ID.ContentSamples.CreativeHelper;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria;
using Microsoft.Xna.Framework;
using androLib.ModIntegration;
using Terraria.GameContent.LootSimulation;
using androLib.Common.Globals;
using androLib.UI;
using Terraria.Audio;
using static androLib.Items.IBagModItem;

namespace VacuumBags.Items
{
	[Autoload(false)]
	public class TrashCan : BagModItem_VB {
		public static IBagModItem Instance {
			get {
				if (instance == null)
					instance = new TrashCan();

				return instance;
			}
		}
		private static IBagModItem instance;
		public override string Texture => (GetType().Namespace + ".Sprites." + Name).Replace('.', '/');
		public override void Load() {
			StoragePlayer.OnAndroLibClientConfigChangedInGame += () => {
				blacklist = null;
			};
		}
		public override void SetDefaults() {
			Item.maxStack = 1;
			Item.value = 100000;
			Item.rare = ItemRarityID.Blue;
			Item.width = 24;
			Item.height = 32;
		}
		public override int GetBagType() => ModContent.ItemType<TrashCan>();
		public override void AddRecipes() {
			CreateRecipe()
			.AddTile(TileID.Anvils)
			.AddIngredient(ItemID.TrashCan, 1)
			.Register();

			Recipe.Create(ItemID.TrashCan)
			.AddTile(TileID.Anvils)
			.AddIngredient(Type, 1)
			.Register();
		}
		public SortedSet<int> Blacklist {
			get {
				if (blacklist == null) {
					blacklist = new() {
						ModContent.ItemType<TrashCan>(),
						ItemID.CopperCoin,
						ItemID.SilverCoin,
						ItemID.GoldCoin,
						ItemID.PlatinumCoin,
					};

					blacklist.UnionWith(StorageManager.GetPlayerBlackListSortedSet(BagStorageID));
				}

				return blacklist;
			}
		}
		private static SortedSet<int> blacklist = null;

		public override void UpdateAllowedList(int item, bool add) {
			if (add) {
				Blacklist.Remove(item);
			}
			else {
				Blacklist.Add(item);
			}
		}

		public override int DefaultBagSize => 200;
		public override Color PanelColor => new(100, 100, 116, androLib.Common.Configs.ConfigValues.UIAlpha);
		public override Color ScrollBarColor => new(40, 40, 50, androLib.Common.Configs.ConfigValues.UIAlpha);
		public override Color ButtonHoverColor => new(140, 140, 162, androLib.Common.Configs.ConfigValues.UIAlpha);
		public override bool? CanVacuum => null;
		public override bool BlackListOnly => true;
		public override void RegisterWithAndroLib(Mod mod) {
			base.RegisterWithAndroLib(mod);

			StorageManager.AddBagUIEdit(BagStorageID, (BagUI bagUI) => {
				bagUI.MyButtonProperties.RemoveAt(bagUI.depositAllUIIndex);
				bagUI.AddButton(ClearTrash, () => StorageTextID.ClearTrash.ToString().Lang(AndroMod.ModName, L_ID1.StorageText));
			});
		}
		public override bool ItemAllowedToBeStored(Item item) => !Blacklist.Contains(item.type) && CanTrash(item);
		public override Func<Item, bool> CanVacuumItemFunc => (item) => {
			return ((IBagModItem)this).BagContainsItem(item);
		};
		public static void ClearTrash(BagUI bagUI) {
			if (Main.netMode == NetmodeID.Server || bagUI != StorageManager.BagUIs[Instance.BagStorageID])
				return;

			long earned = 0;
			int sold = 0, kept = 0;
			foreach (Item item in bagUI.MyInventory) {
				if (item.NullOrAir() || item.favorited)
					continue;

				if (TryTrashItem(item, out long price)) {
					sold++;
					earned += price;
				}
				else {
					kept++;
				}
			}

			if (sold > 0) {
				SoundEngine.PlaySound(SoundID.Coins);
				Recipe.FindRecipes(true);
			}

			Main.NewText(TrashSaleUI.Text("Result", sold, TrashSaleUI.Money(earned), kept));
		}

		public static readonly Item[] trashInventory = Array.Empty<Item>();
		private static bool CanTrash(Item item) => !item.favorited && PlayerLoader.CanSellItem(Main.LocalPlayer, null, trashInventory, item);

		// Match Player.SellItem: round each unit before multiplying and honor shop buyback.
		internal static long SalePrice(Item item) {
			if (item.NullOrAir() || !CanTrash(item))
				return 0;

			Main.LocalPlayer.GetItemExpectedPrice(item, out long value, out long buyPrice);
			if (value <= 0)
				return 0;

			long unit = Math.Max(1L, value / 5);
			int buyback = Math.Clamp(Main.shopSellbackHelper.GetAmount(item), 0, item.stack);
			return unit * (item.stack - buyback) + buyPrice * buyback;
		}

		private static bool TryTrashItem(Item item, out long price) {
			price = SalePrice(item);
			Player player = Main.LocalPlayer;
			if (price <= 0 || !player.SellItem(item))
				return false;

			PlayerLoader.PostSellItem(player, null, trashInventory, item);
			item.TurnToAir();
			return true;
		}
		private static bool[] itemTracker = null;
		private static SortedSet<int> itemsAlreadyFound = new();
		public static void TrashCheck() {
			if (Main.netMode == NetmodeID.Server)
				return;

			if (!StorageManager.HasRequiredItemToUseStorageFromBagTypeSlow(Main.LocalPlayer, ModContent.ItemType<TrashCan>()))
				return;

			Item[] inv = StorageManager.GetItems(Instance.BagStorageID);
			if (itemTracker == null || itemTracker.Length != inv.Length)
				itemTracker = new bool[inv.Length];

			bool doTrash = false;
			for (int i = 0; i < inv.Length; i++) {
				Item item = inv[i];
				if (item.NullOrAir()) {
					if (itemTracker[i]) {
						itemTracker[i] = false;
						doTrash = true;
					}
				}
				else {
					if (!itemTracker[i]) {
						itemTracker[i] = true;
						if (!itemsAlreadyFound.Add(item.type))
							doTrash = true;
					}
				}
			}

			if (doTrash) {
				bool sold = false;
				itemsAlreadyFound.Clear();
				for (int i = 0; i < inv.Length; i++) {
					ref Item item = ref inv[i];
					if (item.NullOrAir())
						continue;

					if (!itemsAlreadyFound.Add(item.type)) {
						if (TryTrashItem(item, out _)) {
							itemTracker[i] = false;
							sold = true;
						}
					}
				}
				if (sold) {
					SoundEngine.PlaySound(SoundID.CoinPickup);
					Recipe.FindRecipes(true);
				}
			}
		}

		#region AndroModItem attributes that you don't need.

		public override string LocalizationTooltip =>
			$"Used to automatically sell items.\n" +
			$"When in your inventory, the contents of the bag are available for crafting.\n" +
			$"Right click to open the bag.\n" +
			$"Automatically sells duplicate stacks, keeping the first stack of each type.\n" +
			$"Hover over an item or the sell button to preview prices. Favorites and failed sales stay in the trash can.";
		public override string Artist => "@kingjoshington";
		public override string Designer => "andro951";

		#endregion
	}
}
