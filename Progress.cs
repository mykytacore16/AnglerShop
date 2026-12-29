using System;
using System.Linq;
using Terraria;
using Terraria.Localization;

namespace AnglerShop
{
	/// <summary>Steps of the game at which the Angler gets new goods, in order.</summary>
	public enum Stage
	{
		Start, KingSlime, EyeOfCthulhu, EvilBoss, QueenBee, Skeletron,
		WallOfFlesh, QueenSlime, AnyMech, AllMechs, Plantera, Golem, DukeFishron, MoonLord
	}

	public static class Progress
	{
		// Bosses that the game cannot be continued without. Beating one of them also opens the goods of the optional
		// bosses before it, so a player who skipped King Slime does not stay without his goods forever.
		private static readonly Stage[] Milestones =
		{
			Stage.EvilBoss, Stage.Skeletron, Stage.WallOfFlesh, Stage.AnyMech, Stage.AllMechs, Stage.Plantera, Stage.Golem, Stage.MoonLord
		};

		private static bool Beaten(Stage stage) => stage switch
		{
			Stage.Start => true,
			Stage.KingSlime => NPC.downedSlimeKing,
			Stage.EyeOfCthulhu => NPC.downedBoss1,
			Stage.EvilBoss => NPC.downedBoss2,
			Stage.QueenBee => NPC.downedQueenBee,
			Stage.Skeletron => NPC.downedBoss3,
			Stage.WallOfFlesh => Main.hardMode,
			Stage.QueenSlime => NPC.downedQueenSlime,
			Stage.AnyMech => NPC.downedMechBossAny,
			Stage.AllMechs => NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3,
			Stage.Plantera => NPC.downedPlantBoss,
			Stage.Golem => NPC.downedGolemBoss,
			Stage.DukeFishron => NPC.downedFishron,
			Stage.MoonLord => NPC.downedMoonlord,
			_ => throw new ArgumentOutOfRangeException(nameof(stage))
		};

		public static bool Reached(Stage stage) => Beaten(stage) || Milestones.Any(m => m > stage && Beaten(m));

		public static LocalizedText Name(Stage stage) => AnglerShop.Instance.GetLocalization("Stages." + stage);

		public static Condition ConditionFor(Stage stage) =>
			new(AnglerShop.Instance.GetLocalization("StageCondition").WithFormatArgs(Name(stage)), () => Reached(stage));
	}
}
