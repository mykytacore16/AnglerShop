using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace AnglerShop
{
	/// <summary>The Shop button in the Angler's chat, the column of tabs to the right of his shop, and the exact refund of bought goods.</summary>
	public class ShopTabs : ModSystem
	{
		// The shop window of the game: 10x4 slots of 42 pixels from (73, invBottom), the word "Shop" at x = 504.
		// The tabs stick out from under its right edge like bookmarks out of a book, one next to every row of slots.
		private const int TabX = 492;
		private const float RowStep = 56 * 0.755f;
		private const int GameTextX = 504;
		private const int TextShift = 54;

		// A tab is as wide as its icon with the same space on both sides, and sticks out further under the cursor and when selected
		private const int Padding = 9;
		private const int HoveredExtra = 4;
		private const int SelectedExtra = 8;

		// The shape of the rounded right side of a shop slot, in rows from its top: the tab starts right under the frame of the slot,
		// so there is neither a gap at the corners nor a tab shining through the half transparent slot.
		private static readonly (int row, int rows, int under)[] SlotEdge =
		{
			(0, 1, 7), (1, 2, 4), (3, 3, 2), (6, 27, 1), (33, 3, 2), (36, 2, 4), (38, 1, 7), (39, 1, 4)
		};

		private static readonly string[] TabTextures = { "Bait", "Crates", "Fish", "Rewards" };
		private static Asset<Texture2D>[] tabs, icons;
		private static Asset<Texture2D> arrow;
		private static readonly float[] widths = new float[4];
		private static int lastHovered = -1;

		public static int Page { get; internal set; }
		public static int PageCount { get; internal set; } = 1;

		private static int requestedPage;
		private static int current = -1;
		private static readonly Dictionary<int, int> priceByType = new();

		private static bool AnglerShopOpen => current >= 0 && Main.playerInventory && Main.npcShop > 0 && Main.LocalPlayer.TalkNPC?.type == NPCID.Angler;

		public override void Load()
		{
			On_Player.GetItemExpectedPrice += RefundWhatWasPaid;
			if (Main.dedServ)
				return;
			On_Main.DrawNPCChatButtons += AddShopButton;
			On_ItemSlot.DrawSavings += MoveSavings;
			On_Utils.DrawBorderStringFourWay += MoveShopTitle;
			tabs = TabTextures.Select(name => Mod.Assets.Request<Texture2D>("Assets/Tab" + name)).ToArray();
			icons = TabTextures.Select(name => Mod.Assets.Request<Texture2D>("Assets/Icon" + name)).ToArray();
			arrow = Mod.Assets.Request<Texture2D>("Assets/PageArrow");
		}

		public override void Unload()
		{
			current = -1;
			priceByType.Clear();
			tabs = icons = null;
			arrow = null;
		}

		public override void OnWorldUnload() => current = -1;

		internal static int TakeRequestedPage()
		{
			int page = requestedPage;
			requestedPage = 0;
			return page;
		}

		internal static bool IsSold(int type) => priceByType.ContainsKey(type);

		internal static int PriceOf(int type) => priceByType[type];

		internal static void RememberPrice(Item item) => priceByType[item.type] = item.shopCustomPrice ?? item.value;

		internal static void OnShopFilled(NPC npc, string shopName)
		{
			current = Array.FindIndex(AnglerTabs.Names, name => NPCShopDatabase.GetShopName(npc.type, name) == shopName);
			// The Angler asks exactly the price of the list: his happiness does not change it
			if (current >= 0 && Main.LocalPlayer.TalkNPC == npc)
				Main.LocalPlayer.currentShoppingSettings.PriceAdjustment = 1;
		}

		internal static void Open(NPC npc, int tab, int page = 0)
		{
			requestedPage = page;
			Main.playerInventory = true;
			Main.stackSplit = 9999;
			Main.npcChatText = "";
			Main.SetNPCShopIndex(1);
			Main.instance.shop[Main.npcShop].SetupShop(NPCShopDatabase.GetShopName(npc.type, AnglerTabs.Names[tab]), npc);
			SoundEngine.PlaySound(SoundID.MenuTick);
		}

		// Things bought a moment ago are taken back for the price that was paid. The game would use the item's own value instead,
		// and for many fish that is far more than they cost here.
		private static void RefundWhatWasPaid(On_Player.orig_GetItemExpectedPrice orig, Player self, Item item, out long selling, out long buying)
		{
			orig(self, item, out selling, out buying);
			if (!Main.dedServ && self.whoAmI == Main.myPlayer && !item.isAShopItem && AnglerShopOpen && Main.shopSellbackHelper.GetAmount(item) > 0
				&& priceByType.TryGetValue(item.type, out int price))
				buying = self.discountAvailable ? (int)(price * 0.8f) : price;
		}

		private static void AddShopButton(On_Main.orig_DrawNPCChatButtons orig, int superColor, Color chatColor, int numLines, string focusText, string focusText3)
		{
			if (string.IsNullOrEmpty(focusText3) && Main.LocalPlayer.TalkNPC?.type == NPCID.Angler)
				focusText3 = Lang.inter[28].Value;
			orig(superColor, chatColor, numLines, focusText, focusText3);
		}

		// The word "Shop" and the money kept in the bank are right of the shop, where the tabs are now
		private static void MoveShopTitle(On_Utils.orig_DrawBorderStringFourWay orig, SpriteBatch sb, DynamicSpriteFont font, string text, float x, float y,
			Color textColor, Color borderColor, Vector2 origin, float scale)
		{
			if (x == GameTextX && y == Main.instance.invBottom && AnglerShopOpen)
				x += TextShift;
			orig(sb, font, text, x, y, textColor, borderColor, origin, scale);
		}

		private static void MoveSavings(On_ItemSlot.orig_DrawSavings orig, SpriteBatch sb, float shopx, float shopy, bool horizontal)
		{
			if (AnglerShopOpen && !horizontal)
				shopx += TextShift;
			orig(sb, shopx, shopy, horizontal);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			int index = layers.FindIndex(l => l.Name == "Vanilla: Inventory");
			if (index < 0)
				return;
			layers.Insert(index + 1, new LegacyGameInterfaceLayer("AnglerShop: Tabs", DrawTabs, InterfaceScaleType.UI));
			layers.Insert(index, new LegacyGameInterfaceLayer("AnglerShop: Bookmarks", DrawBookmarks, InterfaceScaleType.UI)); // under the slots
		}

		private static int TabY(int tab) => Main.instance.invBottom + (int)(tab * RowStep);

		private static bool DrawBookmarks()
		{
			if (!AnglerShopOpen || Main.recBigList)
				return true;
			for (int tab = 0; tab < tabs.Length; tab++)
				DrawBookmark(tab, TabY(tab));
			return true;
		}

		private static void DrawBookmark(int tab, int y)
		{
			Texture2D texture = tabs[tab].Value, icon = icons[tab].Value;
			bool selected = tab == current, hovered = tab == lastHovered;
			int usual = icon.Width + Padding * 2;
			float target = usual + (selected ? SelectedExtra : hovered ? HoveredExtra : 0);
			widths[tab] = widths[tab] < usual ? target : MathHelper.Lerp(widths[tab], target, 0.25f);
			int width = (int)Math.Round(widths[tab] / 2) * 2; // whole pixels of the picture, which are 2x2 on the screen

			// Only the end of the bookmark is visible, the rest is still under the page
			Color color = selected ? Color.White : hovered ? new Color(235, 235, 235) : new Color(205, 205, 210);
			foreach ((int row, int rows, int under) in SlotEdge)
			{
				int visible = width + under;
				Main.spriteBatch.Draw(texture, new Vector2(TabX - under, y + row), new Rectangle(texture.Width - visible, row, visible, rows), color);
			}
			Main.spriteBatch.Draw(icon, new Vector2(TabX + (width - icon.Width) / 2 - 1, y + (texture.Height - icon.Height) / 2), color);
		}

		private static bool DrawTabs()
		{
			if (!AnglerShopOpen || Main.recBigList)
				return true;
			int hoveredTab = -1;
			for (int tab = 0; tab < tabs.Length; tab++)
				if (Hovered(new Rectangle(TabX, TabY(tab), Math.Max(icons[tab].Width() + Padding * 2, (int)widths[tab]), tabs[tab].Height())))
					hoveredTab = tab;
			if (hoveredTab != lastHovered && hoveredTab >= 0 && hoveredTab != current)
				SoundEngine.PlaySound(SoundID.MenuTick);
			lastHovered = hoveredTab;
			if (hoveredTab >= 0)
			{
				Main.instance.MouseText(Tooltip(hoveredTab));
				if (Clicked() && hoveredTab != current)
				{
					Open(Main.LocalPlayer.TalkNPC, hoveredTab);
					return true;
				}
			}
			if (PageCount > 1)
				DrawPages(new Vector2(GameTextX + TextShift, TabY(3) + 8));
			return true;
		}

		private static void DrawPages(Vector2 position)
		{
			string text = $"{Page + 1}/{PageCount}";
			int textWidth = (int)FontAssets.MouseText.Value.MeasureString(text).X;
			int step = DrawArrow(position, -1) + DrawArrow(position + new Vector2(arrow.Width() + textWidth + 12, 0), 1);
			Utils.DrawBorderString(Main.spriteBatch, text, position + new Vector2(arrow.Width() + 6, -3), Color.White);
			if (step != 0)
				Open(Main.LocalPlayer.TalkNPC, current, (Page + step + PageCount) % PageCount);
		}

		/// <returns>The direction if the arrow was clicked, otherwise 0.</returns>
		private static int DrawArrow(Vector2 position, int direction)
		{
			var area = new Rectangle((int)position.X, (int)position.Y, arrow.Width(), arrow.Height());
			var clickable = area;
			clickable.Inflate(3, 5);
			bool hovered = Hovered(clickable);
			Main.spriteBatch.Draw(arrow.Value, area, null, hovered ? Color.White : new Color(200, 200, 200), 0f, Vector2.Zero,
				direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
			if (!hovered)
				return 0;
			Main.instance.MouseText(Text(direction < 0 ? "PreviousPage" : "NextPage"));
			return Clicked() ? direction : 0;
		}

		private static string Tooltip(int tab)
		{
			string name = Text("Tabs." + AnglerTabs.Names[tab]);
			List<Catalog.Goods> goods = tab switch { 0 => Catalog.Baits, 1 => Catalog.Crates, _ => null };
			Stage? next = goods?.Where(g => !Progress.Reached(g.Stage)).Select(g => (Stage?)g.Stage).Min();
			return next == null ? name : name + "\n" + Language.GetTextValue("Mods.AnglerShop.NextGoods", Progress.Name(next.Value));
		}

		private static string Text(string key) => Language.GetTextValue("Mods.AnglerShop." + key);

		private static bool Hovered(Rectangle area)
		{
			if (!area.Contains(Main.mouseX, Main.mouseY) || Terraria.GameInput.PlayerInput.IgnoreMouseInterface)
				return false;
			Main.LocalPlayer.mouseInterface = true;
			return true;
		}

		private static bool Clicked()
		{
			if (!Main.mouseLeft || !Main.mouseLeftRelease)
				return false;
			Main.mouseLeftRelease = false;
			return true;
		}
	}

	public class AnglerNPC : GlobalNPC
	{
		public override bool AppliesToEntity(NPC npc, bool lateInstantiation) => npc.type == NPCID.Angler;

		public override void OnChatButtonClicked(NPC npc, bool firstButton)
		{
			if (!firstButton)
				ShopTabs.Open(npc, 0);
		}

		public override void ModifyActiveShop(NPC npc, string shopName, Item[] items) => ShopTabs.OnShopFilled(npc, shopName);
	}
}
