using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace AnglerShop
{
	/// <summary>Baits and crates: what is sold, after which boss and for how much. Built once after all mods are loaded.</summary>
	public static class Catalog
	{
		public record Goods(int Type, int Price, Stage Stage, Condition Condition);

		public static List<Goods> Baits { get; private set; } = new();
		public static List<Goods> Crates { get; private set; } = new();

		// Every step of a ladder costs the same amount more than the one before it.
		private const int BaitStep = 20 * Prices.Silver;
		private const int CrateStep = 4 * Prices.Gold;
		private const int TruffleWormPrice = 20 * Prices.Gold;

		private static readonly Stage[] BaitLadder =
		{
			Stage.Start, Stage.KingSlime, Stage.EyeOfCthulhu, Stage.EvilBoss, Stage.QueenBee, Stage.Skeletron,
			Stage.WallOfFlesh, Stage.AnyMech, Stage.AllMechs, Stage.Plantera, Stage.Golem, Stage.MoonLord
		};

		private static readonly Stage[] CrateLadder =
		{
			Stage.Start, Stage.KingSlime, Stage.EyeOfCthulhu, Stage.EvilBoss, Stage.QueenBee, Stage.Skeletron,
			Stage.WallOfFlesh, Stage.QueenSlime, Stage.AnyMech, Stage.AllMechs, Stage.Plantera, Stage.MoonLord
		};

		private static readonly Dictionary<Stage, int[]> VanillaBaits = new()
		{
			// bait power 5-10
			[Stage.Start] = new int[] { ItemID.MonarchButterfly, ItemID.SulphurButterfly, ItemID.Snail, ItemID.Grasshopper, ItemID.Stinkbug },
			// 10-15
			[Stage.KingSlime] = new int[] { ItemID.ApprenticeBait, ItemID.Scorpion, ItemID.BlackScorpion, ItemID.ZebraSwallowtailButterfly, ItemID.Grubby },
			// 17-22
			[Stage.EyeOfCthulhu] = new int[]
			{
				ItemID.LadyBug, ItemID.WaterStrider, ItemID.Firefly, ItemID.UlyssesButterfly, ItemID.BlackDragonfly, ItemID.BlueDragonfly,
				ItemID.GreenDragonfly, ItemID.OrangeDragonfly, ItemID.RedDragonfly, ItemID.YellowDragonfly, ItemID.Maggot
			},
			// 25
			[Stage.EvilBoss] = new int[] { ItemID.Worm, ItemID.Sluggy, ItemID.JuliaButterfly, ItemID.GlowingSnail },
			// 30
			[Stage.QueenBee] = new int[] { ItemID.JourneymanBait, ItemID.RedAdmiralButterfly },
			// 35, and the first bait for lava
			[Stage.Skeletron] = new int[] { ItemID.EnchantedNightcrawler, ItemID.HellButterfly },
			[Stage.WallOfFlesh] = new int[] { ItemID.LightningBug, ItemID.PurpleEmperorButterfly, ItemID.Lavafly },
			// 40, and the best bait for lava
			[Stage.AnyMech] = new int[] { ItemID.Buggy, ItemID.MagmaSnail },
			// 50
			[Stage.AllMechs] = new int[] { ItemID.MasterBait },
			[Stage.Plantera] = new int[] { ItemID.TreeNymphButterfly }
		};

		private static readonly Dictionary<Stage, int[]> VanillaCrates = new()
		{
			[Stage.Start] = new int[] { ItemID.WoodenCrate },
			[Stage.KingSlime] = new int[] { ItemID.IronCrate },
			[Stage.EyeOfCthulhu] = new int[] { ItemID.OceanCrate, ItemID.FloatingIslandFishingCrate, ItemID.FrozenCrate, ItemID.OasisCrate },
			[Stage.EvilBoss] = new int[] { ItemID.CorruptFishingCrate, ItemID.CrimsonFishingCrate },
			[Stage.QueenBee] = new int[] { ItemID.JungleFishingCrate },
			[Stage.Skeletron] = new int[] { ItemID.GoldenCrate, ItemID.DungeonFishingCrate, ItemID.LavaCrate },
			// from here on only in Hardmode
			[Stage.WallOfFlesh] = new int[] { ItemID.WoodenCrateHard, ItemID.HallowedFishingCrate },
			[Stage.QueenSlime] = new int[]
			{
				ItemID.IronCrateHard, ItemID.OceanCrateHard, ItemID.FloatingIslandFishingCrateHard, ItemID.FrozenCrateHard, ItemID.OasisCrateHard
			},
			[Stage.AnyMech] = new int[] { ItemID.CorruptFishingCrateHard, ItemID.CrimsonFishingCrateHard, ItemID.HallowedFishingCrateHard },
			[Stage.AllMechs] = new int[] { ItemID.GoldenCrateHard, ItemID.LavaCrateHard },
			[Stage.Plantera] = new int[] { ItemID.JungleFishingCrateHard, ItemID.DungeonFishingCrateHard }
		};

		// Calamity tells about its bosses, so its goods open after the boss of the same place. The stage sets the price,
		// and beating a later vanilla boss opens them as well.
		private static readonly Dictionary<string, (Stage stage, string boss)> CalamityGoods = new()
		{
			["CalamityMod/SulphurousCrate"] = (Stage.EyeOfCthulhu, "desertscourge"),
			["CalamityMod/EutrophicCrate"] = (Stage.EyeOfCthulhu, "desertscourge"),
			["CalamityMod/SlagCrate"] = (Stage.Skeletron, "slimegod"),
			["CalamityMod/MonolithCrate"] = (Stage.WallOfFlesh, null),
			["CalamityMod/PrismCrate"] = (Stage.QueenSlime, "hmclam"),
			["CalamityMod/HydrothermalCrate"] = (Stage.AnyMech, "aquaticscourge"),
			["CalamityMod/BrimstoneCrate"] = (Stage.AllMechs, "brimstoneelemental"),
			["CalamityMod/AstralCrate"] = (Stage.Plantera, "astrumaureus"),
			["CalamityMod/BloodwormItem"] = (Stage.MoonLord, "oldduke")
		};

		// They count as bait but are boss and event summons that Fargo's own NPCs sell under their own conditions.
		private static readonly HashSet<string> NotForSale = new() { "Fargowiltas/HemoclawCrab", "Fargowiltas/SuspiciousLookingLure" };

		public static bool IsBait(int type) => Baits.Any(g => g.Type == type);

		public static bool IsCrate(int type) => ItemID.Sets.IsFishingCrate[type] || ItemID.Sets.IsFishingCrateHardmode[type];

		public static void Build()
		{
			Baits = new List<Goods>();
			Crates = new List<Goods>();
			foreach ((Stage stage, int[] types) in VanillaBaits)
				foreach (int type in types)
					Add(Baits, type, stage);
			Baits.Add(new Goods(ItemID.TruffleWorm, TruffleWormPrice, Stage.DukeFishron, Progress.ConditionFor(Stage.DukeFishron)));
			foreach ((Stage stage, int[] types) in VanillaCrates)
				foreach (int type in types)
					Add(Crates, type, stage);

			for (int type = ItemID.Count; type < ItemLoader.ItemCount; type++)
			{
				Item item = ContentSamples.ItemsByType[type];
				if (NotForSale.Contains(item.ModItem.FullName) || item.questItem || ItemID.Sets.Deprecated[type])
					continue;
				if (IsCrate(type))
				{
					if (CanBeOpened(item))
						Add(Crates, type, CrateStage(item));
				}
				else if (item.bait > 0 && (!IsGoldenCritter(item) || CalamityGoods.ContainsKey(item.ModItem.FullName)))
					Add(Baits, type, BaitStage(item));
			}
			Baits = Sort(Baits);
			Crates = Sort(Crates);
		}

		public static void Clear()
		{
			Baits = new List<Goods>();
			Crates = new List<Goods>();
		}

		private static List<Goods> Sort(List<Goods> list) =>
			list.OrderBy(g => g.Price).ThenBy(g => ContentSamples.ItemsByType[g.Type].bait).ThenBy(g => g.Type).ToList();

		private static void Add(List<Goods> list, int type, Stage stage)
		{
			Condition condition = null;
			if (CalamityGoods.TryGetValue(ItemID.Search.GetName(type), out (Stage stage, string boss) special))
			{
				stage = special.stage;
				if (special.boss != null)
					condition = CalamityCondition(special.boss, stage);
			}
			int wanted = ReferenceEquals(list, Baits) ? Step(BaitLadder, stage, BaitStep) : Step(CrateLadder, stage, CrateStep);
			list.Add(new Goods(type, Prices.Safe(wanted, Prices.Resale(type)), stage, condition ?? Progress.ConditionFor(stage)));
		}

		private static int Step(Stage[] ladder, Stage stage, int step) => (Array.IndexOf(ladder, stage) + 1) * step;

		private static Condition CalamityCondition(string boss, Stage stage)
		{
			ModLoader.TryGetMod("CalamityMod", out Mod calamity);
			return new Condition(AnglerShop.Instance.GetLocalization("CalamityCondition"),
				() => (stage < Stage.MoonLord && Progress.Reached(stage + 1)) || calamity.Call("GetBossDowned", boss) is true);
		}

		// Some mods mark decorative crates as fishing crates too: those have nothing inside
		private static bool CanBeOpened(Item item)
		{
			if (Main.ItemDropsDB.GetRulesForItemID(item.type).Any())
				return true;
			return Overrides(item, nameof(ModItem.CanRightClick)) && Overrides(item, nameof(ModItem.RightClick));
		}

		private static bool Overrides(Item item, string method) => item.ModItem.GetType().GetMethod(method).DeclaringType != typeof(ModItem);

		// Modded relatives of the golden worm and the golden butterfly are trophies, not bait
		private static bool IsGoldenCritter(Item item) => item.makeNPC > 0 && item.value >= Item.sellPrice(gold: 5);

		private static Stage BaitStage(Item item)
		{
			Stage stage = item.bait switch
			{
				<= 10 => Stage.Start,
				<= 16 => Stage.KingSlime,
				<= 22 => Stage.EyeOfCthulhu,
				<= 27 => Stage.EvilBoss,
				<= 32 => Stage.QueenBee,
				<= 37 => Stage.Skeletron,
				<= 42 => Stage.AnyMech,
				<= 47 => Stage.AllMechs,
				<= 50 => Stage.Plantera,
				<= 75 => Stage.Golem,
				_ => Stage.MoonLord
			};
			return ItemID.Sets.IsLavaBait[item.type] && stage < Stage.Skeletron ? Stage.Skeletron : stage;
		}

		private static Stage CrateStage(Item item)
		{
			if (!ItemID.Sets.IsFishingCrateHardmode[item.type])
				return item.rare <= ItemRarityID.Blue ? Stage.KingSlime : Stage.EvilBoss;
			return item.rare switch
			{
				< ItemRarityID.Lime => Stage.AnyMech,
				<= ItemRarityID.Cyan => Stage.Plantera,
				_ => Stage.MoonLord
			};
		}
	}
}
