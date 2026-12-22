using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace HollowPawns
{
    // ======================= Balti House (4.43) =======================
    // Crops, spice, dishes and the tandoor are XML. Here: how hot a pawn likes it, naan with a curry, and
    // curry night. Nothing ticks.

    [DefOf]
    public static class HP_BaltiDefOf
    {
        public static ThoughtDef HP_LovelyCurry;
        public static ThoughtDef HP_TooHot;
        public static ThoughtDef HP_NaanWithCurry;
        public static HistoryEventDef HP_AteCurry;

        static HP_BaltiDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_BaltiDefOf));
        }
    }

    /// <summary>On a dish that counts towards curry night.</summary>
    public class CurryExtension : DefModExtension
    {
    }

    public static class Balti
    {
        /// <summary>
        /// Whether this pawn can take the heat. Worked out from their ID, so it never changes and never needs
        /// saving: about two in three like it.
        /// </summary>
        public static bool LikesHeat(Pawn p) => Rand.ChanceSeeded(0.65f, Gen.HashCombineInt(p.thingIDNumber, 71993));

        public static bool IsCurry(ThingDef d) => d.HasModExtension<CurryExtension>();
    }

    public class IngestionOutcomeDoer_Curry : IngestionOutcomeDoer
    {
        protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
        {
            if (!pawn.RaceProps.Humanlike)
            {
                return;
            }
            pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(Balti.LikesHeat(pawn) ? HP_BaltiDefOf.HP_LovelyCurry : HP_BaltiDefOf.HP_TooHot);
            // The spice precepts (Mods/Ideology) listen for this.
            CorruptionCult.Record(HP_BaltiDefOf.HP_AteCurry, pawn);
        }
    }

    /// <summary>Naan on its own is bread. Naan on the same day as a curry is the point of the exercise.</summary>
    public class IngestionOutcomeDoer_Naan : IngestionOutcomeDoer
    {
        protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
        {
            MemoryThoughtHandler m = pawn.needs?.mood?.thoughts?.memories;
            if (m != null && (m.GetFirstMemoryOfDef(HP_BaltiDefOf.HP_LovelyCurry) != null || m.GetFirstMemoryOfDef(HP_BaltiDefOf.HP_TooHot) != null))
            {
                m.TryGainMemory(HP_BaltiDefOf.HP_NaanWithCurry);
            }
        }
    }

    /// <summary>Curry night: a party that only happens when there are enough curries on the map to feed it.</summary>
    public class GatheringWorker_CurryNight : GatheringWorker_Party
    {
        public const int CurriesNeeded = 8;

        public override bool CanExecute(Map map, Pawn organizer = null)
        {
            return map != null && CountCurries(map) >= CurriesNeeded && base.CanExecute(map, organizer);
        }

        private static List<ThingDef> curries;

        private static int CountCurries(Map map)
        {
            curries = curries ?? DefDatabase<ThingDef>.AllDefs.Where(Balti.IsCurry).ToList();
            int n = 0;
            foreach (ThingDef d in curries)
            {
                foreach (Thing t in map.listerThings.ThingsOfDef(d))
                {
                    if (!t.IsForbidden(Faction.OfPlayer))
                    {
                        n += t.stackCount;
                    }
                }
            }
            return n;
        }

        protected override LordJob CreateLordJob(IntVec3 spot, Pawn organizer) => new LordJob_Joinable_Party(spot, organizer, def);
    }
}
