using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;

namespace AnglerShop
{
	/// <summary>All prices are in copper coins.</summary>
	public static class Prices
	{
		public const int Silver = 100;
		public const int Gold = 10000;

		/// <summary>
		/// The wanted price, or a higher one if the goods could be resold with a profit.
		/// Worst case: bought with the Discount Card (x0.8) and sold to the happiest NPC (/0.75), together 5/3.
		/// </summary>
		public static int Safe(int wanted, double resale)
		{
			if (resale <= wanted * 0.6)
				return wanted;
			return Math.Max(wanted, RoundUp(resale * 5 / 3));
		}

		/// <summary>Like <see cref="Safe"/>, but keeps the wanted price as long as a plain resale only returns the money.</summary>
		public static int SafeFish(int wanted, double resale) => resale <= wanted ? wanted : RoundUp(resale * 5 / 3);

		private static int RoundUp(double price)
		{
			int step = price < Gold ? 5 * Silver : 50 * Silver;
			return (int)Math.Ceiling(price / step) * step;
		}

		/// <summary>What the player gets for the item: sold as it is, or for the average contents if it can be opened.</summary>
		public static double Resale(int type)
		{
			var drops = new List<DropRateInfo>();
			foreach (IItemDropRule rule in Main.ItemDropsDB.GetRulesForItemID(type))
				rule.ReportDroprates(drops, new DropRateInfoChainFeed(1f));
			double contents = drops.Sum(d => d.dropRate * (d.stackMin + d.stackMax) / 2.0 * SellPrice(d.itemId));
			return Math.Max(SellPrice(type), contents);
		}

		public static double SellPrice(int type) => ContentSamples.ItemsByType[type].value / 5.0;
	}
}
