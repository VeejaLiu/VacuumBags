using androLib;
using System;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using VacuumBags.Items;

namespace VacuumBags.ModIntegration.RegisteringStorages {
	public class TerrariaAutomationsIntegration {
		public static void Load() {
			// Resolve the optional API at runtime so local builds don't require its .tmod.
			if (!ModLoader.TryGetMod(AndroMod.terrariaAutomationsModName, out Mod automation))
				return;

			Type tileData = automation.Code.GetType("TerrariaAutomations.TileData.TA_TileData");
			MethodInfo register = tileData?.GetMethod("RegisterAdditionalPipeInventory",
				BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Func<Item[]>) }, null);
			if (register == null) {
				ModContent.GetInstance<VacuumBags>().Logger.Warn("TerrariaAutomations pipe inventory API unavailable.");
				return;
			}

			Func<Item[]> inventory = () => StorageManager.GetItems(MechanicsToolbelt.Instance.BagStorageID);
			register.Invoke(null, new object[] { inventory });
			MechanicsToolbelt.AdditonalDevWhitelistItems.Add(() => automation.Find<ModItem>("Pipe").Type);
			MechanicsToolbelt.AdditonalDevWhitelistItems.Add(() => automation.Find<ModItem>("PipeWrench").Type);
		}
	}
}
