using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace AnglerShop
{
	/// <summary>Remembers which fish this character has caught and which quest rewards it has received.</summary>
	public class AnglerPlayer : ModPlayer
	{
		// Names, not numbers: the numbers of modded items change, and a disabled mod must not erase the progress.
		private HashSet<string> caught = new();
		private HashSet<string> rewards = new();
		private bool oldProgressAdded;

		public IEnumerable<int> Caught => Existing(caught);
		public IEnumerable<int> Rewards => Existing(rewards);

		public override void Initialize()
		{
			caught = new HashSet<string>();
			rewards = new HashSet<string>();
			oldProgressAdded = false;
		}

		public override void Load()
		{
			// Not ModPlayer.AnglerQuestReward: rewards that other mods add after this one would be missed there
			MonoModHooks.Add(typeof(PlayerLoader).GetMethod(nameof(PlayerLoader.AnglerQuestReward)), RecordRewards);
		}

		private static void RecordRewards(Action<Player, float, List<Item>> orig, Player player, float rareMultiplier, List<Item> rewardItems)
		{
			try
			{
				orig(player, rareMultiplier, rewardItems);
			}
			catch (Exception e)
			{
				// Fargo's Mutant Mod 3.4.0 throws here on every quest once all of its guaranteed rewards are given (from about the
				// 45th quest). Without this the player would get no reward for the quest at all.
				AnglerShop.Instance.Logger.Warn("Another mod failed to add its quest rewards", e);
			}
			foreach (Item item in rewardItems)
				player.GetModPlayer<AnglerPlayer>().AddReward(item.type);
		}

		public override void ModifyCaughtFish(Item fish) => AddCaught(fish.type);

		public void AddCaught(int type)
		{
			if (CollectionTabs.IsCatchForSale(type))
				caught.Add(ItemID.Search.GetName(type));
		}

		public void AddReward(int type)
		{
			if (CollectionTabs.IsRewardForSale(type))
				rewards.Add(ItemID.Search.GetName(type));
		}

		public override void OnEnterWorld()
		{
			if (oldProgressAdded)
				return;
			// A character from before the mod: count the rewards every angler gets at a fixed number of quests,
			// and the fish and rewards the character has with it or in its piggy bank, safe, forge and void vault.
			oldProgressAdded = true;
			foreach ((int quests, int type) in CollectionTabs.FixedRewards)
				if (Player.anglerQuestsFinished >= quests)
					AddReward(type);
			IEnumerable<Item> owned = Player.inventory.Concat(Player.armor).Concat(Player.miscEquips)
				.Concat(Player.bank.item).Concat(Player.bank2.item).Concat(Player.bank3.item).Concat(Player.bank4.item)
				.Concat(Player.Loadouts.SelectMany(l => l.Armor));
			foreach (int type in owned.Where(i => i != null && !i.IsAir).Select(i => i.type).Distinct())
			{
				if (CollectionTabs.VanillaCatches.Contains(type))
					AddCaught(type);
				if (Player.anglerQuestsFinished > 0 && CollectionTabs.VanillaRewardPrices.ContainsKey(type))
					AddReward(type);
			}
		}

		public override void PostBuyItem(NPC vendor, Item[] shopInventory, Item item)
		{
			// Otherwise the bought item keeps the shop price as its own value until the world is left
			if (vendor.type != NPCID.Angler || !ShopTabs.IsSold(item.type))
				return;
			item.shopCustomPrice = null;
			// The game remembered one bought item with the shop price. Remember it with its own value instead,
			// so that it is still taken back; for how much is decided in ShopTabs.RefundWhatWasPaid.
			Item one = item.Clone();
			one.stack = 1;
			one.shopCustomPrice = ShopTabs.PriceOf(item.type);
			Main.shopSellbackHelper.Remove(one);
			one.shopCustomPrice = null;
			Main.shopSellbackHelper.Add(one);
		}

		public override void SaveData(TagCompound tag)
		{
			tag["caught"] = caught.ToList();
			tag["rewards"] = rewards.ToList();
			tag["oldProgressAdded"] = oldProgressAdded;
		}

		public override void LoadData(TagCompound tag)
		{
			caught = new HashSet<string>(tag.GetList<string>("caught"));
			rewards = new HashSet<string>(tag.GetList<string>("rewards"));
			oldProgressAdded = tag.GetBool("oldProgressAdded");
		}

		private static IEnumerable<int> Existing(IEnumerable<string> names)
		{
			foreach (string name in names)
				if (ItemID.Search.TryGetId(name, out int type))
					yield return type;
		}
	}
}
