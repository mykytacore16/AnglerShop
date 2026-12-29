using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace AnglerShop
{
	/// <summary>Rules and prices of the two tabs that depend on what the player has already caught or received.</summary>
	public static class CollectionTabs
	{
		private const int FoodFishPrice = 5 * Prices.Silver;
		private const int UsefulFishPrice = 1 * Prices.Gold;

		// Caught often and good only for cooking, or a cheap throwable
		private static readonly HashSet<int> CheapCatches = new()
		{
			ItemID.Bass, ItemID.Trout, ItemID.Salmon, ItemID.AtlanticCod, ItemID.Tuna, ItemID.RedSnapper, ItemID.NeonTetra,
			ItemID.Shrimp, ItemID.Flounder, ItemID.RockLobster, ItemID.BombFish, ItemID.FrostDaggerfish
		};

		private static readonly HashSet<int> Junk = new() { ItemID.OldShoe, ItemID.FishingSeaweed, ItemID.TinCan, ItemID.JojaCola };

		/// <summary>Everything useful from the game's own fishing pools. Used for characters that fished before the mod.</summary>
		public static readonly HashSet<int> VanillaCatches = new(CheapCatches)
		{
			ItemID.ArmoredCavefish, ItemID.Damselfish, ItemID.CrimsonTigerfish, ItemID.FrostMinnow, ItemID.PrincessFish, ItemID.GoldenCarp,
			ItemID.SpecularFish, ItemID.Prismite, ItemID.VariegatedLardfish, ItemID.FlarefinKoi, ItemID.DoubleCod, ItemID.Honeyfin,
			ItemID.Obsidifish, ItemID.ChaosFish, ItemID.Ebonkoi, ItemID.Hemopiranha, ItemID.Rockfish, ItemID.Stinkfish,
			ItemID.PurpleClubberfish, ItemID.ObsidianSwordfish, ItemID.Swordfish, ItemID.ReaverShark, ItemID.SawtoothShark, ItemID.ZephyrFish,
			ItemID.FrogLeg, ItemID.ScalyTruffle, ItemID.BlueJellyfish, ItemID.GreenJellyfish, ItemID.PinkJellyfish, ItemID.CrystalSerpent,
			ItemID.Toxikarp, ItemID.Bladetongue, ItemID.BalloonPufferfish, ItemID.Oyster, ItemID.DreadoftheRedSea, ItemID.LadyOfTheLake
		};

		public static readonly (int quests, int type)[] FixedRewards =
		{
			(5, ItemID.FuzzyCarrot), (10, ItemID.AnglerHat), (15, ItemID.AnglerVest), (20, ItemID.AnglerPants),
			(25, ItemID.BottomlessBucket), (30, ItemID.GoldenFishingRod)
		};

		public static readonly Dictionary<int, int> VanillaRewardPrices = PriceList(
			(1, new int[] { ItemID.FishingPotion, ItemID.SonarPotion, ItemID.CratePotion }),
			(2, new int[]
			{
				ItemID.LifePreserver, ItemID.ShipsWheel, ItemID.CompassRose, ItemID.WallAnchor, ItemID.PillaginMePixels, ItemID.TreasureMap,
				ItemID.GoldfishTrophy, ItemID.BunnyfishTrophy, ItemID.SwordfishTrophy, ItemID.SharkteethTrophy, ItemID.SeaweedPlanter,
				ItemID.NotSoLostInParadise, ItemID.Crustography, ItemID.Fangs, ItemID.WhatLurksBelow, ItemID.CouchGag, ItemID.SilentFish, ItemID.TheDuke
			}),
			(3, new int[]
			{
				ItemID.SeashellHairpin, ItemID.MermaidAdornment, ItemID.MermaidTail,
				ItemID.FishCostumeMask, ItemID.FishCostumeShirt, ItemID.FishCostumeFinskirt
			}),
			(5, new int[] { ItemID.ShipInABottle, ItemID.FishMinecart, ItemID.AnglerHat, ItemID.AnglerVest, ItemID.AnglerPants, ItemID.FishingBobber }),
			(10, new int[]
			{
				ItemID.HighTestFishingLine, ItemID.AnglerEarring, ItemID.TackleBox, ItemID.FishermansGuide, ItemID.WeatherRadio, ItemID.Sextant,
				ItemID.FishHook, ItemID.FuzzyCarrot
			}),
			(15, new int[] { ItemID.GoldenBugNet }),
			(25, new int[] { ItemID.BottomlessBucket, ItemID.SuperAbsorbantSponge, ItemID.BottomlessHoneyBucket, ItemID.HoneyAbsorbantSponge }),
			(35, new int[] { ItemID.FinWings, ItemID.HotlineFishingHook }),
			(50, new int[] { ItemID.GoldenFishingRod }));

		private static readonly Dictionary<int, int> fishPrices = new();

		public static bool IsCatchForSale(int type)
		{
			Item item = ContentSamples.ItemsByType[type];
			// Quest fish are left out on purpose: buying them would finish the daily quests without fishing
			return !item.IsAir && !Junk.Contains(type) && item.rare != ItemRarityID.Gray && !item.questItem
				&& !Main.anglerQuestItemNetIDs.Contains(type) && !Catalog.IsCrate(type) && !Catalog.IsBait(type) && !item.IsACoin;
		}

		public static bool IsRewardForSale(int type)
		{
			Item item = ContentSamples.ItemsByType[type];
			return !item.IsAir && !item.IsACoin && item.bait == 0 && !Catalog.IsCrate(type);
		}

		public static int RewardPrice(int type)
		{
			if (VanillaRewardPrices.TryGetValue(type, out int price))
				return Prices.Safe(price, Prices.Resale(type));
			int rarity = Math.Clamp(ContentSamples.ItemsByType[type].rare, 1, 10);
			return Prices.Safe(rarity * 5 * Prices.Gold, Prices.Resale(type));
		}

		public static int FishPrice(int type)
		{
			if (!fishPrices.TryGetValue(type, out int price))
				fishPrices[type] = price = Prices.SafeFish(IsCheap(type) ? FoodFishPrice : UsefulFishPrice, Math.Max(Prices.Resale(type), CookedPrice(type)));
			return price;
		}

		public static void Clear() => fishPrices.Clear();

		private static bool IsCheap(int type)
		{
			if (type < ItemID.Count)
				return CheapCatches.Contains(type);
			Item item = ContentSamples.ItemsByType[type];
			bool hasUse = item.damage > 0 || item.accessory || item.defense > 0 || item.mountType > -1 || item.createTile > -1
				|| (item.buffType > 0 && !ItemID.Sets.IsFood[type]);
			return !hasUse && RecipesWith(type).All(r => ItemID.Sets.IsFood[r.createItem.type]);
		}

		// A fish may be worth more after the cooking pot
		private static double CookedPrice(int type) => RecipesWith(type)
			.Where(r => ItemID.Sets.IsFood[r.createItem.type] && r.requiredItem.Count == 1)
			.Select(r => Prices.SellPrice(r.createItem.type) * r.createItem.stack / r.requiredItem[0].stack)
			.DefaultIfEmpty().Max();

		private static IEnumerable<Recipe> RecipesWith(int type) =>
			Main.recipe.Take(Recipe.numRecipes).Where(r => !r.Disabled && r.requiredItem.Any(i => i.type == type));

		private static Dictionary<int, int> PriceList(params (int gold, int[] types)[] groups) =>
			groups.SelectMany(g => g.types.Select(type => (type, price: g.gold * Prices.Gold))).ToDictionary(p => p.type, p => p.price);
	}
}
