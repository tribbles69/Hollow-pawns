using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace HollowPawns
{
    // ======================= Peebo, the homunculus (4.42 D) =======================
    //
    // An alembic is a small bench: the maker works a bill (essence and a little of their own blood), then the
    // flask grows the peebo by itself on the rare tick. A peebo is an animal race with a short think tree of
    // its own: eat, haul, clean, carry cores to the containment chamber. It bonds to its maker, so the game's own
    // bonded-animal thoughts do the grieving.

    [DefOf]
    public static class HP_PeeboDefOf
    {
        public static ThingDef HP_Peebo;
        public static ThingDef HP_Alembic;
        public static PawnKindDef HP_PeeboKind;
        public static PawnKindDef HP_BadPeeboKind;
        public static ThoughtDef HP_FedItAPeebo;
        public static SoundDef HP_PeeboBark;

        static HP_PeeboDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_PeeboDefOf));
        }
    }

    public class Building_Alembic : Building_WorkTable, IBillGiver
    {
        public const int GrowTicks = GenDate.TicksPerDay * 3;

        /// <summary>Ground this corrupted under the flask spoils what grows in it.</summary>
        public const byte SpoilLevel = 80;

        private int growTicksLeft = -1;
        private Pawn maker;

        public bool Growing => growTicksLeft > 0;

        public static int Count(Map map) => map.mapPawns.AllPawnsSpawned.Count(p => p.def == HP_PeeboDefOf.HP_Peebo && p.Faction == Faction.OfPlayer);

        private static bool AtCap(Map map)
        {
            int growing = map.listerBuildings.AllBuildingsColonistOfDef(HP_PeeboDefOf.HP_Alembic).OfType<Building_Alembic>().Count(a => a.Growing);
            return Count(map) + growing >= HollowPawnsMod.Settings.peeboCap;
        }

        // The bill system asks through the interface, so the flask can refuse work while something is in it.
        bool IBillGiver.CurrentlyUsableForBills() => !Growing && !AtCap(Map) && CurrentlyUsableForBills();

        bool IBillGiver.UsableForBillsAfterFueling() => !Growing && !AtCap(Map) && UsableForBillsAfterFueling();

        public void Begin(Pawn by)
        {
            maker = by;
            growTicksLeft = GrowTicks;
        }

        public override void TickRare()
        {
            base.TickRare();
            if (!Growing)
            {
                return;
            }
            growTicksLeft -= GenTicks.TickRareInterval;
            if (growTicksLeft <= 0)
            {
                growTicksLeft = -1;
                Hatch();
            }
        }

        private void Hatch()
        {
            bool bad = Corruption.At(Position, Map) >= SpoilLevel;
            IntVec3 cell = InteractionCell.Standable(Map) ? InteractionCell : Position;
            Pawn peebo = PawnGenerator.GeneratePawn(bad ? HP_PeeboDefOf.HP_BadPeeboKind : HP_PeeboDefOf.HP_PeeboKind, bad ? null : Faction.OfPlayer);
            GenSpawn.Spawn(peebo, cell, Map);
            if (bad)
            {
                peebo.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, forced: true);
                Find.LetterStack.ReceiveLetter("Bad peebo", "The ground under the alembic is corrupted, and it got into the flask. What climbed out says \"peebo\", but it doesn't mean it nicely.",
                    LetterDefOf.ThreatSmall, peebo);
            }
            else
            {
                peebo.Name = new NameSingle("Peebo");
                if (maker != null && !maker.Dead && maker.relations != null)
                {
                    peebo.relations.AddDirectRelation(PawnRelationDefOf.Bond, maker);
                }
                Messages.Message("A peebo has climbed out of the alembic.", peebo, MessageTypeDefOf.PositiveEvent);
            }
            CompPeebo.Speak(peebo);
            maker = null;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            if (DebugSettings.ShowDevGizmos)
            {
                yield return new Command_Action { defaultLabel = "DEV: hatch now", action = () => growTicksLeft = 1 };
            }
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string line = Growing ? "Something small is growing: " + growTicksLeft.ToStringTicksToPeriod() + " left."
                : AtCap(Map) ? "No more peebos: the limit is " + HollowPawnsMod.Settings.peeboCap + " (mod options)." : null;
            if (Corruption.At(Position, Map) >= SpoilLevel)
            {
                line = (line == null ? "" : line + "\n") + "The ground here is corrupted. Whatever grows will be wrong.";
            }
            return line == null ? s : s.NullOrEmpty() ? line : s + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref growTicksLeft, "growTicksLeft", -1);
            Scribe_References.Look(ref maker, "maker");
        }
    }

    /// <summary>The bill's last step: a cut thumb over the flask, and it starts to grow.</summary>
    public class RecipeWorker_StartPeebo : RecipeWorker
    {
        public override void Notify_IterationCompleted(Pawn billDoer, List<Thing> ingredients)
        {
            base.Notify_IterationCompleted(billDoer, ingredients);
            if (billDoer == null)
            {
                return;
            }
            HealthUtility.AdjustSeverity(billDoer, HediffDefOf.BloodLoss, 0.06f);
            (billDoer.CurJob?.GetTarget(TargetIndex.A).Thing as Building_Alembic)?.Begin(billDoer);
        }
    }

    public class CompProperties_Peebo : CompProperties
    {
        public CompProperties_Peebo()
        {
            compClass = typeof(CompPeebo);
        }
    }

    /// <summary>What a peebo says, and the button nobody should press. One hashed check every in-game hour.</summary>
    public class CompPeebo : ThingComp
    {
        private static readonly Color Ink = new Color(0.95f, 0.9f, 0.75f);

        private Pawn Pawn => (Pawn)parent;

        public static void Speak(Pawn p)
        {
            if (p.Spawned)
            {
                MoteMaker.ThrowText(p.DrawPos + new Vector3(0f, 0f, 0.5f), p.Map, p.InMentalState ? "PEEBO!" : "Peebo.", Ink);
                HP_PeeboDefOf.HP_PeeboBark.PlayOneShot(p);
            }
        }

        public override void CompTickInterval(int delta)
        {
            if (Pawn.IsHashIntervalTick(GenDate.TicksPerHour, delta) && Pawn.Awake() && !Pawn.Downed && Rand.Chance(0.25f))
            {
                Speak(Pawn);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (Pawn.Faction != Faction.OfPlayer || !Pawn.Spawned)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = "Render peebo",
                defaultDesc = "Boil the peebo back down. Gives one soul essence, half of what it cost. Everyone will know.",
                icon = ReapersMark.MarkIcon,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("It's looking at you. \"Peebo?\"\n\nRender it?", Render, destructive: true)),
            };
        }

        private void Render()
        {
            Pawn p = Pawn;
            if (!p.Spawned)
            {
                return;
            }
            Map map = p.Map;
            IntVec3 cell = p.Position;
            Speak(p);
            p.Destroy();
            SoulUtility.DropEssence(cell, map, 1);
            foreach (Pawn c in map.mapPawns.FreeColonistsSpawned)
            {
                c.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_PeeboDefOf.HP_FedItAPeebo);
            }
        }
    }

    /// <summary>Carries a blight core to an empty containment chamber (4.40): the one errand a peebo is proud of.</summary>
    public class JobGiver_PeeboFetchCore : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            foreach (Building b in pawn.Map.listerBuildings.AllBuildingsColonistOfDef(BlightDefOf.HP_ContainmentChamber))
            {
                CompRefuelable fuel = b.GetComp<CompRefuelable>();
                if (fuel != null && !fuel.HasFuel && fuel.allowAutoRefuel && RefuelWorkGiverUtility.CanRefuel(pawn, b))
                {
                    return RefuelWorkGiverUtility.RefuelJob(pawn, b);
                }
            }
            return null;
        }
    }

    /// <summary>Cleans the nearest filth in the home area.</summary>
    public class JobGiver_PeeboClean : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            List<Thing> filth = pawn.Map.listerFilthInHomeArea.FilthInHomeArea;
            if (filth.Count == 0)
            {
                return null;
            }
            Thing t = GenClosest.ClosestThing_Global_Reachable(pawn.Position, pawn.Map, filth, PathEndMode.Touch, TraverseParms.For(pawn), 40f,
                f => f is Filth && !f.IsForbidden(pawn) && pawn.CanReserve(f));
            if (t == null)
            {
                return null;
            }
            Job job = JobMaker.MakeJob(JobDefOf.Clean);
            job.AddQueuedTarget(TargetIndex.A, t);
            return job;
        }
    }
}
