using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace AnglerShop
{
	/// <summary>One tab of the Angler's shop. Goods that do not fit on one page go to the next one.</summary>
	public class AnglerTab : AbstractNPCShop
	{
		public new record Entry(Item Item, IEnumerable<Condition> Conditions) : AbstractNPCShop.Entry
		{
			public bool Available => Conditions.All(c => c.IsMet());
		}

		/// <summary>The last slot of the shop window stays free for items sold by the player.</summary>
		public const int PageSize = Chest.maxItems - 1;

		private readonly Func<IEnumerable<Entry>> goods;

		public AnglerTab(string name, Func<IEnumerable<Entry>> goods) : base(NPCID.Angler, name) => this.goods = goods;

		public override IEnumerable<AbstractNPCShop.Entry> ActiveEntries => goods();

		public override void FillShop(ICollection<Item> items, NPC npc)
		{
			foreach (Entry entry in goods().Where(e => e.Available))
				items.Add(entry.Item.Clone());
		}

		public override void FillShop(Item[] items, NPC npc, out bool overflow)
		{
			overflow = false;
			var all = new List<Item>();
			FillShop(all, npc);
			ShopTabs.PageCount = Math.Max(1, (all.Count + PageSize - 1) / PageSize);
			ShopTabs.Page = Math.Clamp(ShopTabs.TakeRequestedPage(), 0, ShopTabs.PageCount - 1);
			int slot = 0;
			foreach (Item item in all.Skip(ShopTabs.Page * PageSize).Take(PageSize))
			{
				ShopTabs.RememberPrice(item);
				items[slot++] = item;
			}
		}
	}

	public class AnglerTabs : ModSystem
	{
		/// <summary>Shop names in the order of the tabs. The first one must be "Shop": that is what other mods open.</summary>
		public static readonly string[] Names = { "Shop", "Crates", "Fish", "Rewards" };

		public const int PondPrice = 20 * Prices.Gold;

		// The shop database is cleared before the recipes are made and closed after them
		public override void PostSetupRecipes()
		{
			CollectionTabs.Clear();
			Catalog.Build();
			List<AnglerTab.Entry> baits = Catalog.Baits.Select(ToEntry).ToList();
			List<AnglerTab.Entry> crates = Catalog.Crates.Select(ToEntry)
				.Prepend(Make(ModContent.ItemType<PocketPond>(), PondPrice)).ToList();

			Register(Names[0], () => baits);
			Register(Names[1], () => crates);
			Register(Names[2], () => FromPlayer(p => p.Caught, CollectionTabs.IsCatchForSale, CollectionTabs.FishPrice));
			Register(Names[3], () => FromPlayer(p => p.Rewards, CollectionTabs.IsRewardForSale, CollectionTabs.RewardPrice));
		}

		public override void Unload()
		{
			Catalog.Clear();
			CollectionTabs.Clear();
		}

		private void Register(string name, Func<IEnumerable<AnglerTab.Entry>> goods)
		{
			if (NPCShopDatabase.TryGetNPCShop(NPCShopDatabase.GetShopName(NPCID.Angler, name), out _))
				Mod.Logger.Warn($"Another mod already has the Angler's shop \"{name}\"");
			else
				new AnglerTab(name, goods).Register();
		}

		private static AnglerTab.Entry ToEntry(Catalog.Goods goods) => Make(goods.Type, goods.Price, goods.Condition);

		private static AnglerTab.Entry Make(int type, int price, params Condition[] conditions) =>
			new(new Item(type) { shopCustomPrice = price }, conditions);

		private static IEnumerable<AnglerTab.Entry> FromPlayer(Func<AnglerPlayer, IEnumerable<int>> types, Func<int, bool> forSale, Func<int, int> price)
		{
			if (Main.gameMenu || !Main.LocalPlayer.TryGetModPlayer(out AnglerPlayer player))
				return Enumerable.Empty<AnglerTab.Entry>();
			return types(player).Where(forSale).Select(type => (type, price: price(type)))
				.OrderBy(p => p.price).ThenBy(p => p.type).Select(p => Make(p.type, p.price)).ToList();
		}
	}
}
