using System;
using System.IO;
using Terraria.ID;
using Terraria.ModLoader;

namespace AnglerShop
{
	public class AnglerShop : Mod
	{
		public static AnglerShop Instance => ModContent.GetInstance<AnglerShop>();

		public override void PostSetupContent()
		{
			// Better Dialogue draws its own chat buttons and shows "Shop" only for the NPCs on its list
			if (!ModLoader.TryGetMod("BetterDialogue", out Mod betterDialogue))
				return;
			try
			{
				Type api = betterDialogue.Code.GetType("BetterDialogue.BetterDialogue");
				api.GetMethod("RegisterShoppableNPC").Invoke(null, new object[] { (int)NPCID.Angler });
			}
			catch (Exception e)
			{
				Logger.Warn("Could not add the Shop button to Better Dialogue", e);
			}
		}

		public override void HandlePacket(BinaryReader reader, int whoAmI) => PocketPond.HandleBuildRequest(reader, whoAmI);
	}
}
