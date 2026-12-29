using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace AnglerShop
{
	/// <summary>Builds a fishing spot once, at the cursor.</summary>
	public class PocketPond : ModItem
	{
		public override LocalizedText Tooltip => base.Tooltip.WithFormatArgs(PondPlan.SizeText(ocean: false), PondPlan.SizeText(ocean: true));

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

		public override void SetDefaults()
		{
			Item.width = 32;
			Item.height = 32;
			Item.maxStack = Item.CommonMaxStack;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.useTime = Item.useAnimation = 30;
			Item.consumable = true;
			Item.rare = ItemRarityID.Orange;
			Item.value = Item.buyPrice(gold: 20);
		}

		public static PondPlan PlanAtCursor(Player player) => new(Main.MouseWorld.ToTileCoordinates(), player.direction);

		public override bool CanUseItem(Player player)
		{
			if (player.whoAmI != Main.myPlayer)
				return true;
			string problem = PlanAtCursor(player).FindProblem(player);
			if (problem == null)
				return true;
			CombatText.NewText(player.Hitbox, Color.OrangeRed, Language.GetTextValue(problem));
			return false;
		}

		public override bool? UseItem(Player player)
		{
			if (player.whoAmI != Main.myPlayer)
				return true;
			PondPlan plan = PlanAtCursor(player);
			if (Main.netMode == NetmodeID.SinglePlayer)
				plan.Build();
			else
			{
				ModPacket packet = Mod.GetPacket();
				packet.Write((short)plan.Anchor.X);
				packet.Write((short)plan.Anchor.Y);
				packet.Write((sbyte)plan.Direction);
				packet.Send();
			}
			SoundEngine.PlaySound(SoundID.Splash, player.Center);
			return true;
		}

		internal static void HandleBuildRequest(BinaryReader reader, int whoAmI)
		{
			var anchor = new Point(reader.ReadInt16(), reader.ReadInt16());
			int direction = reader.ReadSByte();
			if (Main.netMode != NetmodeID.Server)
				return;
			Player player = Main.player[whoAmI];
			var plan = new PondPlan(anchor, direction);
			if (Vector2.Distance(player.Center, anchor.ToWorldCoordinates()) < 200 * 16 && plan.FindProblem(player) == null)
				plan.Build();
			else // someone changed the place at the same moment: give the item back
				Item.NewItem(new EntitySource_Misc("AnglerShop"), player.Hitbox, ModContent.ItemType<PocketPond>());
		}
	}

	/// <summary>The place, the size and the building of one pond. The anchor is the edge of the deck next to the water.</summary>
	public class PondPlan
	{
		private const int DeckLength = 8;
		private const int AirHeight = 10;
		private const int WorldMargin = 42;

		public readonly Point Anchor;
		public readonly int Direction;
		private readonly int width;
		private readonly int depth;
		private readonly bool lava;

		public PondPlan(Point anchor, int direction)
		{
			Anchor = anchor;
			Direction = direction < 0 ? -1 : 1;
			(width, depth) = PoolSize(ocean: anchor.X < 380 || anchor.X > Main.maxTilesX - 380);
			// Water evaporates in the Underworld, and the fish of the Underworld live in lava anyway
			lava = anchor.Y + depth > Main.UnderworldLayer;
		}

		// The game gives full fishing power from 300 tiles of water. Ocean fish need the edge of the world and more than 1000.
		// One spare row on top: a bobber may rest one tile below the surface.
		private static (int width, int depth) PoolSize(bool ocean) => ocean ? (52, 21) : (34, 10);

		/// <summary>Width and height of the whole place, for the item's tooltip.</summary>
		public static string SizeText(bool ocean)
		{
			(int width, int depth) = PoolSize(ocean);
			return $"{DeckLength + width + 1}x{AirHeight + depth + 1}";
		}

		public int LiquidTiles => width * depth;
		public bool Lava => lava;

		/// <summary>The tile that does not let the pond be built, after <see cref="FindProblem"/>.</summary>
		public Point? Obstacle { get; private set; }

		/// <summary>The bounds of everything that is changed. The ground under the deck is inside them but is not touched, see <see cref="IsChanged"/>.</summary>
		public Rectangle Area => Columns(-DeckLength + 1, width + 1, Anchor.Y - AirHeight, AirHeight + depth + 1);
		/// <summary>The free space above the deck and the water.</summary>
		public Rectangle Air => Columns(-DeckLength + 1, width + 1, Anchor.Y - AirHeight, AirHeight);
		public Rectangle Basin => Columns(0, width + 1, Anchor.Y, depth + 1);
		public Rectangle Liquid => Columns(1, width, Anchor.Y, depth);
		public Rectangle Deck => Columns(-DeckLength + 1, 0, Anchor.Y, 1);

		// Columns are counted from the anchor towards the water
		private Rectangle Columns(int from, int to, int top, int height)
		{
			int left = Direction > 0 ? Anchor.X + from : Anchor.X - to;
			return new Rectangle(left, top, to - from + 1, height);
		}

		private bool IsChanged(int x, int y) => Air.Contains(x, y) || Deck.Contains(x, y) || Basin.Contains(x, y);

		private bool IsBlock(int x, int y) => (Deck.Contains(x, y) || Basin.Contains(x, y)) && !Liquid.Contains(x, y);

		// Liquid that touches the free space from outside would flow in, and lava with water would turn into obsidian
		private static bool NeedsPlug(int x, int y) => Main.tile[x, y].LiquidAmount > 0 && !WorldGen.SolidTile(x, y);

		private IEnumerable<Point> AroundAir()
		{
			Rectangle air = Air;
			for (int x = air.Left - 1; x <= air.Right; x++)
				yield return new Point(x, air.Top - 1);
			for (int y = air.Top; y < air.Bottom; y++)
			{
				yield return new Point(air.Left - 1, y);
				yield return new Point(air.Right, y);
			}
		}

		/// <summary>The localization key of the reason why the pond cannot be built here, or null.</summary>
		public string FindProblem(Player builder)
		{
			Rectangle area = Area;
			if (area.Left < WorldMargin || area.Right > Main.maxTilesX - WorldMargin || area.Top < WorldMargin || area.Bottom > Main.maxTilesY - WorldMargin)
				return "Mods.AnglerShop.Pond.WorldEdge";
			for (int x = area.Left; x < area.Right; x++)
				for (int y = area.Top; y < area.Bottom; y++)
					if (IsChanged(x, y) && IsProtected(x, y, builder))
						return Blocked(x, y);
			foreach (Point p in AroundAir())
				if ((p.Y < area.Top || NeedsPlug(p.X, p.Y)) && IsProtected(p.X, p.Y, builder)) // also what stands on the place from above
					return Blocked(p.X, p.Y);
			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead)
					continue;
				Point topLeft = player.TopLeft.ToTileCoordinates();
				Point bottomRight = (player.BottomRight - Vector2.One).ToTileCoordinates();
				for (int x = topLeft.X; x <= bottomRight.X; x++)
					for (int y = topLeft.Y; y <= bottomRight.Y; y++)
						if (IsBlock(x, y) || Liquid.Contains(x, y))
							return "Mods.AnglerShop.Pond.PlayerInTheWay";
			}
			return null;
		}

		private string Blocked(int x, int y)
		{
			Obstacle = new Point(x, y);
			return "Mods.AnglerShop.Pond.Protected";
		}

		// Only what cannot be broken stops the pond. Every other block, also from other mods, is simply replaced.
		private static bool IsProtected(int x, int y, Player builder)
		{
			Tile tile = Main.tile[x, y];
			if (!tile.HasTile)
				return false;
			int type = tile.TileType;
			if (Main.tileContainer[type] || TileID.Sets.BasicChest[type] || TileID.Sets.BasicDresser[type])
				return true;
			if (TileID.Sets.IsATreeTrunk[type] || type is TileID.PalmTree or TileID.DemonAltar or TileID.LihzahrdAltar)
				return true;
			// Things that keep items or settings inside, like the storage of Magic Storage
			if (Main.tileFrameImportant[type] && (TileEntity.ByPosition.ContainsKey(new Point16(x, y))
				|| TileEntity.ByPosition.ContainsKey(Terraria.ObjectData.TileObjectData.TopLeft(x, y))))
				return true;
			bool modded = type >= TileID.Count, blockDamaged = false;
			if (modded && !TileLoader.CanKillTile(x, y, type, ref blockDamaged))
				return true;
			// Blocks that even bombs do not break: the player needs a pickaxe that does
			bool bombProof = Main.tileDungeon[type] || type == TileID.LihzahrdBrick || (modded && !TileLoader.CanExplode(x, y));
			return bombProof && !builder.HasEnoughPickPowerToHurtTile(x, y);
		}

		public void Build()
		{
			Rectangle area = Area, deckArea = Deck, liquid = Liquid;
			bool generating = WorldGen.gen;
			WorldGen.gen = true; // as in world generation: nothing drops, no sounds, and broken objects do not call bosses
			try
			{
				Clear(area);
			}
			finally
			{
				WorldGen.gen = generating;
			}

			ushort basin = lava ? TileID.ObsidianBrick : TileID.StoneSlab;
			ushort deck = lava ? TileID.ObsidianBrick : TileID.WoodBlock;
			for (int x = area.Left; x < area.Right; x++)
				for (int y = Anchor.Y; y < area.Bottom; y++)
				{
					Tile tile = Main.tile[x, y];
					if (liquid.Contains(x, y))
					{
						tile.LiquidType = lava ? LiquidID.Lava : LiquidID.Water;
						tile.LiquidAmount = byte.MaxValue;
					}
					else if (IsBlock(x, y))
						Place(tile, deckArea.Contains(x, y) ? deck : basin);
				}
			foreach (Point p in AroundAir())
			{
				Tile tile = Main.tile[p.X, p.Y];
				bool looseSand = p.Y < area.Top && tile.HasTile && TileID.Sets.Falling[tile.TileType];
				if (!looseSand && !NeedsPlug(p.X, p.Y))
					continue;
				if (tile.HasTile && Main.tileFrameImportant[tile.TileType])
					WorldGen.KillTile(p.X, p.Y, noItem: true);
				Place(tile, basin);
			}
			// A lamp post gives light and, unlike torches, does not change luck in any biome
			int lampX = Anchor.X - Direction * (DeckLength - 1);
			WorldGen.Place1xX(lampX, Anchor.Y - 1, TileID.Lampposts);
			WorldGen.RangeFrame(area.Left - 1, area.Top - 2, area.Right, area.Bottom);
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendTileSquare(-1, area.Left - 2, area.Top - 3, area.Width + 4, area.Height + 5);
		}

		private void Clear(Rectangle area)
		{
			// First furniture and plants, which are removed as a whole
			for (int y = area.Top; y < area.Bottom; y++)
				for (int x = area.Left; x < area.Right; x++)
					if (IsChanged(x, y) && Main.tile[x, y].HasTile && Main.tileFrameImportant[Main.tile[x, y].TileType])
						WorldGen.KillTile(x, y, noItem: true);
			for (int y = area.Top; y < area.Bottom; y++)
				for (int x = area.Left; x < area.Right; x++)
				{
					if (!IsChanged(x, y))
						continue;
					Tile tile = Main.tile[x, y];
					tile.HasTile = false;
					tile.Slope = SlopeType.Solid;
					tile.IsHalfBlock = false;
					Dry(tile);
				}
		}

		private static void Place(Tile tile, ushort type)
		{
			tile.HasTile = true;
			tile.TileType = type;
			tile.Slope = SlopeType.Solid;
			tile.IsHalfBlock = false;
			tile.IsActuated = false;
			tile.TileColor = PaintID.None;
			Dry(tile);
		}

		// The kind of liquid stays on a tile without any liquid, and fishing looks at the kind under the pond:
		// a floor where lava used to be would turn a pond of water into a lava pond
		private static void Dry(Tile tile)
		{
			tile.LiquidAmount = 0;
			tile.LiquidType = LiquidID.Water;
		}
	}

	/// <summary>Shows where the pond will be while the item is in the hand.</summary>
	public class PondPreview : ModSystem
	{
		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			int index = layers.FindIndex(l => l.Name == "Vanilla: Interface Logic 1");
			if (index >= 0)
				layers.Insert(index, new LegacyGameInterfaceLayer("AnglerShop: Pond Preview", Draw, InterfaceScaleType.Game));
		}

		private static bool Draw()
		{
			Player player = Main.LocalPlayer;
			if (player.HeldItem.type != ModContent.ItemType<PocketPond>() || player.dead || player.mouseInterface || Main.npcShop > 0)
				return true;
			PondPlan plan = PocketPond.PlanAtCursor(player);
			string problem = plan.FindProblem(player);
			bool good = problem == null;
			Color cleared = (good ? Color.White : Color.Red) * 0.12f;
			Fill(plan.Air, cleared);
			Fill(plan.Basin, cleared);
			Fill(plan.Liquid, (!good ? Color.Red : plan.Lava ? Color.OrangeRed : Color.DeepSkyBlue) * 0.35f);
			Fill(plan.Deck, (good ? Color.SandyBrown : Color.Red) * 0.7f);
			Rectangle area = plan.Area;
			Frame(area, good ? Color.LimeGreen : Color.Red);
			if (plan.Obstacle is Point obstacle)
				Fill(new Rectangle(obstacle.X, obstacle.Y, 1, 1), Color.Red);
			string text = good ? Language.GetTextValue(plan.Lava ? "Mods.AnglerShop.Pond.Lava" : "Mods.AnglerShop.Pond.Water", plan.LiquidTiles) : Language.GetTextValue(problem);
			string size = Language.GetTextValue("Mods.AnglerShop.Pond.Size", area.Width, area.Height);
			Utils.DrawBorderString(Main.spriteBatch, size + "\n" + text, Main.MouseScreen + new Vector2(18, -52), good ? Color.White : Color.OrangeRed, 0.9f);
			return true;
		}

		private static void Fill(Rectangle tiles, Color color) => DrawPixels(OnScreen(tiles), color);

		private static void Frame(Rectangle tiles, Color color)
		{
			const int line = 2;
			Rectangle r = OnScreen(tiles);
			DrawPixels(new Rectangle(r.X, r.Y, r.Width, line), color);
			DrawPixels(new Rectangle(r.X, r.Bottom - line, r.Width, line), color);
			DrawPixels(new Rectangle(r.X, r.Y, line, r.Height), color);
			DrawPixels(new Rectangle(r.Right - line, r.Y, line, r.Height), color);
		}

		private static Rectangle OnScreen(Rectangle tiles) =>
			new(tiles.X * 16 - (int)Main.screenPosition.X, tiles.Y * 16 - (int)Main.screenPosition.Y, tiles.Width * 16, tiles.Height * 16);

		private static void DrawPixels(Rectangle area, Color color) =>
			Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, new Rectangle(0, 0, 1, 1), color);
	}
}
