using HarmonyLib;
using UnityEngine;
using Verse;

namespace HollowPawns
{
    public class HollowPawnsSettings : ModSettings
    {
        /// <summary>Chance a neglected, ensouled corpse rises as a ghost (4.8). Rolled once per corpse.</summary>
        public float ghostChance = 0.01f;

        /// <summary>Thralls use the lean HP_Thrall think tree (4.26). Off falls back to the full humanlike tree.</summary>
        public bool leanThrallBrain = true;

        /// <summary>Blights (4.40): each can be switched off, and spread speed and patch size scaled.</summary>
        public bool blightKnotweed = true;
        public bool blightRust = true;
        public bool blightCorruption = true;
        public bool blightChill = true;
        public bool blightCrystal = true;
        public bool blightMagma = true;
        public float blightSpreadSpeed = 1f;
        public float blightMaxSize = 1f;

        /// <summary>Hearts never surface within this many cells of a colony building.</summary>
        public int blightMinDistance = 25;

        /// <summary>Everyday mishaps (4.44): scales every roll. 0 turns them off.</summary>
        public float mishapFactor = 1f;

        /// <summary>Most peebos a colony can have on one map (4.42 D).</summary>
        public int peeboCap = 10;

        /// <summary>Faith with teeth (4.47): the parts that can cost you colonists.</summary>
        public bool holyWar = true;
        public bool schism;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref mishapFactor, "mishapFactor", 1f);
            Scribe_Values.Look(ref peeboCap, "peeboCap", 10);
            Scribe_Values.Look(ref holyWar, "holyWar", true);
            Scribe_Values.Look(ref schism, "schism");
            Scribe_Values.Look(ref ghostChance, "ghostChance", 0.01f);
            Scribe_Values.Look(ref leanThrallBrain, "leanThrallBrain", true);
            Scribe_Values.Look(ref blightKnotweed, "blightKnotweed", true);
            Scribe_Values.Look(ref blightRust, "blightRust", true);
            Scribe_Values.Look(ref blightCorruption, "blightCorruption", true);
            Scribe_Values.Look(ref blightChill, "blightChill", true);
            Scribe_Values.Look(ref blightCrystal, "blightCrystal", true);
            Scribe_Values.Look(ref blightMagma, "blightMagma", true);
            Scribe_Values.Look(ref blightSpreadSpeed, "blightSpreadSpeed", 1f);
            Scribe_Values.Look(ref blightMaxSize, "blightMaxSize", 1f);
            Scribe_Values.Look(ref blightMinDistance, "blightMinDistance", 25);
        }
    }

    public class HollowPawnsMod : Mod
    {
        public static HollowPawnsSettings Settings;

        private static Vector2 scroll;
        private static float viewHeight = 900f;

        public HollowPawnsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<HollowPawnsSettings>();
            new Harmony("aaronclews.hollowpawns").PatchAll();
        }

        public override string SettingsCategory() => "Hollow Pawns";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            var view = new Rect(0f, 0f, inRect.width - 20f, Mathf.Max(viewHeight, inRect.height));
            Widgets.BeginScrollView(inRect, ref scroll, view);
            // One long column: without this, Listing_Standard wraps into a second one off to the right.
            list.maxOneColumn = true;
            list.Begin(view);
            list.Label("Ghost chance per neglected corpse: " + (Settings.ghostChance * 100f).ToString("0.#") + "%",
                tooltip: "Each adult corpse that still has its soul and has lain unharvested for about a day rolls this once. Default 1%.");
            Settings.ghostChance = Mathf.Round(list.Slider(Settings.ghostChance, 0f, 0.2f) * 1000f) / 1000f;
            list.Gap();
            list.CheckboxLabeled("Lean thrall brain", ref Settings.leanThrallBrain,
                "Thralls think with a cut-down think tree: no recreation, socialising or styling; idle thralls stand down at muster spots. Much cheaper for big thrall bases. Turn off if thralls misbehave.");
            list.GapLine();
            list.Label("Blights: creeping spreads that grow from a heart. Off stops new hearts; ones already on the map carry on.");
            list.CheckboxLabeled("Knotweed", ref Settings.blightKnotweed);
            list.CheckboxLabeled("Rust", ref Settings.blightRust);
            list.CheckboxLabeled("Corruption blight", ref Settings.blightCorruption);
            list.CheckboxLabeled("Chill", ref Settings.blightChill);
            list.CheckboxLabeled("Crystal (mountain bases)", ref Settings.blightCrystal);
            list.CheckboxLabeled("Magma (mountain bases)", ref Settings.blightMagma);
            list.Label("Blight spread speed: x" + Settings.blightSpreadSpeed.ToString("0.0#"));
            Settings.blightSpreadSpeed = Mathf.Round(list.Slider(Settings.blightSpreadSpeed, 0.25f, 3f) * 20f) / 20f;
            list.Label("Blight max size: x" + Settings.blightMaxSize.ToString("0.0#"));
            Settings.blightMaxSize = Mathf.Round(list.Slider(Settings.blightMaxSize, 0.25f, 3f) * 20f) / 20f;
            list.Label("Blight hearts surface at least " + Settings.blightMinDistance + " cells from your buildings",
                tooltip: "Hearts can come up anywhere on the map, edges included, but never closer than this to anything you've built. Default 25.");
            Settings.blightMinDistance = Mathf.RoundToInt(list.Slider(Settings.blightMinDistance, 0f, 60f));
            list.GapLine();
            list.Label("Everyday mishaps: x" + Settings.mishapFactor.ToString("0.#") + (Settings.mishapFactor <= 0f ? " (off)" : ""),
                tooltip: "Rolled ankles, funny bones, stubbed toes. Very rare at x1: most colonists go a year or more between them. 0 turns them off.");
            Settings.mishapFactor = Mathf.Round(list.Slider(Settings.mishapFactor, 0f, 20f) * 2f) / 2f;
            list.Label("Most peebos per map: " + Settings.peeboCap);
            Settings.peeboCap = Mathf.RoundToInt(list.Slider(Settings.peeboCap, 0f, 40f));
            list.GapLine();
            list.CheckboxLabeled("Holy war (Ideology)", ref Settings.holyWar,
                "Other faiths send missionaries, who wear down your colonists' certainty while they stay.");
            list.CheckboxLabeled("Heresy and schism (Ideology)", ref Settings.schism,
                "Doubters can turn to another faith, win others over, and finally leave with a share of your goods. Off by default: it can cost you half a colony.");
            viewHeight = list.CurHeight + 20f;
            list.End();
            Widgets.EndScrollView();
        }
    }
}
