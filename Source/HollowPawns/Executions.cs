using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace HollowPawns
{
    // ======================= Executions (4.45) =======================
    //
    // Four devices, all built on the grim-industry pod: the prisoner is held by the device, not lying in a bed (a bed
    // out in the open isn't a prison cell, so wardens would keep carrying them back indoors). The device draws them,
    // upright, and does the bookkeeping on its own rare tick. Marked through the Reaper's Mark, so adults only.

    [DefOf]
    public static class HP_ExecutionDefOf
    {
        public static HediffDef HP_Crucified;
        public static HediffDef HP_Shaken;
        public static HediffDef Bruise;
        public static ThoughtDef HP_GoodExecution;
        public static ThoughtDef HP_WitnessedExecution;
        public static ThoughtDef HP_WitnessedCrucifixion;
        public static ThoughtDef HP_Humiliated;
        public static ThoughtDef HP_PeltedSomeone;
        public static JobDef HP_PeltPrisoner;
        public static ThingDef HP_Gallows;
        public static ThingDef HP_Stocks;
        public static ThingDef HP_Cross;
        public static SoundDef HP_BladeFall;
        public static SoundDef HP_TrapDoor;

        static HP_ExecutionDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_ExecutionDefOf));
        }
    }

    public abstract class Building_ExecutionDevice : Building_GrimPod
    {
        public override WorkTypeDef LoaderWork => WorkTypeDefOf.Warden;

        protected abstract SoulFate Fate { get; }

        /// <summary>Where the prisoner is drawn, from the middle of the device.</summary>
        protected virtual Vector3 PawnOffset => new Vector3(0f, 0.05f, 0.15f);

        public override bool CanHold(Pawn p) => p != null && !p.Dead && p.IsPrisonerOfColony && SoulUtility.IsAdultHuman(p) && !SoulUtility.IsSoulLocked(p);

        public override Pawn NextCandidate(Pawn worker) => Map.mapPawns.PrisonersOfColonySpawned
            .Where(p => SoulUtility.GetFate(p) == Fate && CanHold(p))
            .OrderBy(p => p.Position.DistanceToSquared(Position)).FirstOrDefault();

        protected override void OnLoaded(Pawn p) => SoulUtility.ClearFate(p);

        /// <summary>The warden who brought them, or the nearest colonist if they've already wandered off.</summary>
        protected Pawn Executioner()
        {
            List<Pawn> c = Map.mapPawns.FreeColonistsSpawned;
            return c.FirstOrDefault(x => x.CurJobDef == HP_GrimDefOf.HP_LoadIntoPod && x.CurJob.targetB.Thing == this)
                ?? c.Where(x => !x.Downed).OrderBy(x => x.Position.DistanceToSquared(Position)).FirstOrDefault();
        }

        protected virtual Pawn Shown => Occupant;

        public override void DynamicDrawPhaseAt(DrawPhase phase, Vector3 drawLoc, bool flip = false)
        {
            base.DynamicDrawPhaseAt(phase, drawLoc, flip);
            Pawn p = Shown;
            if (p != null)
            {
                // Facing out, head up, whatever state they're in.
                p.Drawer.renderer.wiggler.SetToCustomRotation(0f);
                p.Drawer.renderer.DynamicDrawPhaseAt(phase, drawLoc + PawnOffset, Rot4.South, true);
            }
        }

        /// <summary>Everyone who can see it. Bloodthirsty and cold-hearted people enjoy it; the rest carry it home.</summary>
        protected void Witness(Pawn victim, bool slow)
        {
            foreach (Pawn c in Map.mapPawns.FreeColonistsSpawned)
            {
                MemoryThoughtHandler m = c.needs?.mood?.thoughts?.memories;
                if (m == null || !c.Awake() || !c.Position.InHorDistOf(Position, 14.9f) || !GenSight.LineOfSight(c.Position, Position, Map))
                {
                    continue;
                }
                bool likes = c.story?.traits != null && (c.story.traits.HasTrait(TraitDefOf.Bloodlust) || c.story.traits.HasTrait(TraitDefOf.Psychopath));
                m.TryGainMemory(likes || Avenger(c, victim) ? HP_ExecutionDefOf.HP_GoodExecution
                    : slow ? HP_ExecutionDefOf.HP_WitnessedCrucifixion : HP_ExecutionDefOf.HP_WitnessedExecution);
            }
        }

        private bool Avenger(Pawn c, Pawn victim)
        {
            Hediff_BloodDebt debt = BloodDebts.DebtOn(victim);
            return debt != null && BloodDebts.AvengersOnMap(debt, Map).Contains(c);
        }

        /// <summary>The game's own execution thoughts, history event (for ideoligions) and goodwill.</summary>
        protected void Settle(Pawn victim, Pawn executioner, bool humane)
        {
            Hediff_BloodDebt debt = BloodDebts.DebtOn(victim);
            if (debt != null)
            {
                foreach (Pawn a in BloodDebts.AvengersOnMap(debt, Map))
                {
                    a.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_DefOf.HP_AvengedMemory);
                }
            }
            Faith.Tracker?.AddBlood(humane ? 5f : 10f);
            if (executioner != null)
            {
                ThoughtUtility.GiveThoughtsForPawnExecuted(victim, executioner, humane ? PawnExecutionKind.GenericHumane : PawnExecutionKind.GenericBrutal);
                TaleRecorder.RecordTale(TaleDefOf.ExecutedPrisoner, executioner, victim);
            }
            Faction home = victim.HomeFaction;
            if (home != null && home != Faction.OfPlayer && !home.HostileTo(Faction.OfPlayer))
            {
                home.TryAffectGoodwillWith(Faction.OfPlayer, humane ? -30 : -50, true, true, HistoryEventDefOf.MemberKilled);
            }
        }
    }

    /// <summary>A quick one: strapped in, a moment for the crowd, then it's done.</summary>
    public abstract class Building_FastExecution : Building_ExecutionDevice
    {
        /// <summary>From strapped in to the end: about twenty seconds at normal speed.</summary>
        public const int PauseTicks = 1000;

        private int ticksLeft;

        protected override void OnLoaded(Pawn p)
        {
            base.OnLoaded(p);
            ticksLeft = PauseTicks;
        }

        public override void TickRare()
        {
            base.TickRare();
            Pawn p = Occupant;
            if (p == null)
            {
                return;
            }
            ticksLeft -= GenTicks.TickRareInterval;
            if (ticksLeft <= 0)
            {
                Pawn executioner = Executioner();
                Witness(p, false);
                DropOccupant();
                Carry(p, executioner);
                Settle(p, executioner, true);
            }
        }

        protected abstract void Carry(Pawn victim, Pawn executioner);

        public override string GetInspectString()
        {
            string b = base.GetInspectString();
            string line = Occupant != null ? "Waiting: " + Occupant.LabelShort : IdleLine;
            return line == null ? b : b.NullOrEmpty() ? line : b + "\n" + line;
        }

        protected virtual string IdleLine => "Empty. Mark a prisoner for it and a warden will bring them.";

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ticksLeft, "ticksLeft");
        }
    }

    public class Building_Guillotine : Building_FastExecution
    {
        protected override SoulFate Fate => SoulFate.Guillotine;

        protected override void Carry(Pawn victim, Pawn executioner)
        {
            HP_ExecutionDefOf.HP_BladeFall.PlayOneShot(new TargetInfo(Position, Map));
            BodyPartRecord neck = victim.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def.defName == "Neck")
                ?? victim.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Head);
            FilthMaker.TryMakeFilth(InteractionCellOrPosition, Map, ThingDefOf.Filth_Blood, victim.LabelShort, 4);
            if (neck != null)
            {
                victim.TakeDamage(new DamageInfo(DamageDefOf.ExecutionCut, 9999f, 999f, -1f, executioner, neck, instigatorGuilty: false));
            }
            if (!victim.Dead)
            {
                victim.Kill(null);
            }
        }
    }

    /// <summary>Hangs them and leaves them up. The body is a warning until it's cut down or falls down.</summary>
    public class Building_Gallows : Building_FastExecution
    {
        public const float FallsAfterDays = 15f;
        public const float WarningRadius = 12.9f;

        private int hungTicks;

        protected override SoulFate Fate => SoulFate.Gallows;

        public Corpse Hanged => ContainedThing as Corpse;

        protected override Pawn Shown => Occupant ?? Hanged?.InnerPawn;

        protected override Vector3 PawnOffset => new Vector3(0f, 0.05f, Hanged != null ? 0.3f : 0.15f);

        protected override string IdleLine => Hanged == null ? base.IdleLine
            : Hanged.InnerPawn.LabelShort + " has been up for " + hungTicks.ToStringTicksToPeriod() + ". Raiders who see it lose their nerve.";

        protected override void Carry(Pawn victim, Pawn executioner)
        {
            HP_ExecutionDefOf.HP_TrapDoor.PlayOneShot(new TargetInfo(Position, Map));
            victim.Kill(null);
            Corpse body = victim.Corpse;
            if (body != null)
            {
                if (body.Spawned)
                {
                    body.DeSpawn();
                }
                innerContainer.TryAdd(body);
                hungTicks = 0;
            }
        }

        public override void TickRare()
        {
            base.TickRare();
            Corpse body = Hanged;
            if (body == null)
            {
                return;
            }
            hungTicks += GenTicks.TickRareInterval;
            if (hungTicks > FallsAfterDays * GenDate.TicksPerDay)
            {
                Messages.Message("What was left of " + body.InnerPawn.LabelShort + " has fallen off the gallows.", this, MessageTypeDefOf.NeutralEvent, historical: false);
                CutDown();
                return;
            }
            foreach (IAttackTarget t in Map.attackTargetsCache.TargetsHostileToColony)
            {
                if (t.Thing is Pawn p && p.Spawned && !p.Downed && p.RaceProps.Humanlike && !SoulUtility.IsSoulless(p) && !SoulUtility.IsCorrupted(p)
                    && p.Position.InHorDistOf(Position, WarningRadius) && !p.health.hediffSet.HasHediff(HP_ExecutionDefOf.HP_Shaken)
                    && GenSight.LineOfSight(p.Position, Position, Map))
                {
                    shaken.Add(p);
                }
            }
            // Out of the loop: running away changes the list being walked.
            foreach (Pawn p in shaken)
            {
                p.health.AddHediff(HP_ExecutionDefOf.HP_Shaken);
                if (Rand.Chance(0.06f))
                {
                    p.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.PanicFlee, "the hanged");
                }
            }
            shaken.Clear();
        }

        private static readonly List<Pawn> shaken = new List<Pawn>();

        private void CutDown()
        {
            Corpse body = Hanged;
            if (body == null)
            {
                return;
            }
            CompRottable rot = body.TryGetComp<CompRottable>();
            if (rot != null)
            {
                // Nothing inside a device ticks, so the time it spent up is put back on now.
                rot.RotProgress += hungTicks;
            }
            innerContainer.TryDrop(body, InteractionCellOrPosition, Map, ThingPlaceMode.Near, out Thing _);
            hungTicks = 0;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            if (Hanged != null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Cut down",
                    defaultDesc = "Bring the body down. It has been rotting up there the whole time.",
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PodEject"),
                    action = CutDown,
                };
            }
        }

        public override void EjectContents()
        {
            if (Hanged != null)
            {
                CutDown();
                return;
            }
            base.EjectContents();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref hungTicks, "hungTicks");
        }
    }

    /// <summary>
    /// Two or three days, faster in bad weather. Taking them down early leaves them alive and wrecked. On corrupted
    /// ground, the soul starts to come loose before they do: a little essence twice a day.
    /// </summary>
    public class Building_Cross : Building_ExecutionDevice
    {
        private float leak;

        protected override SoulFate Fate => SoulFate.Crucifixion;

        protected override Vector3 PawnOffset => new Vector3(0f, 0.05f, 0.45f);

        private float PerDay(Pawn p)
        {
            float t = AmbientTemperature;
            float rate = 0.4f;
            if (t < p.GetStatValue(StatDefOf.ComfyTemperatureMin) || t > p.GetStatValue(StatDefOf.ComfyTemperatureMax))
            {
                rate *= 1.4f;
            }
            if (!Position.Roofed(Map) && Map.weatherManager.RainRate > 0.1f)
            {
                rate *= 1.2f;
            }
            return rate;
        }

        protected override void OnLoaded(Pawn p)
        {
            base.OnLoaded(p);
            leak = 0f;
            HealthUtility.AdjustSeverity(p, HP_ExecutionDefOf.HP_Crucified, 0.05f);
            Witness(p, true);
        }

        public override void TickRare()
        {
            base.TickRare();
            Pawn p = Occupant;
            if (p == null)
            {
                return;
            }
            float day = GenTicks.TickRareInterval / (float)GenDate.TicksPerDay;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(HP_ExecutionDefOf.HP_Crucified);
            if (h == null)
            {
                h = p.health.AddHediff(HP_ExecutionDefOf.HP_Crucified);
            }
            if (Corruption.At(Position, Map) > 40 && SoulUtility.HasSoul(p))
            {
                leak += day * 2f;
                if (leak >= 1f)
                {
                    leak -= 1f;
                    SoulUtility.DropEssence(InteractionCellOrPosition, Map, 1, SoulUtility.EssenceDefAt(p, Position, Map));
                }
            }
            float next = h.Severity + PerDay(p) * day;
            if (next < 0.99f)
            {
                h.Severity = next;
                return;
            }
            Pawn executioner = Executioner();
            DropOccupant();
            if (!p.Dead)
            {
                p.Kill(null, h);
            }
            Settle(p, executioner, false);
            Messages.Message(p.LabelShort + " has died on the cross.", new TargetInfo(Position, Map), MessageTypeDefOf.NeutralEvent);
        }

        public override void EjectContents()
        {
            Pawn p = Occupant;
            base.EjectContents();
            if (p == null || p.Dead)
            {
                return;
            }
            foreach (BodyPartRecord hand in p.health.hediffSet.GetNotMissingParts().Where(x => x.def == BodyPartDefOf.Hand).ToList())
            {
                var wound = (Hediff_Injury)HediffMaker.MakeHediff(HediffDefOf.Cut, p, hand);
                wound.Severity = 3f;
                p.health.AddHediff(wound, hand);
                HediffComp_GetsPermanent perm = wound.TryGetComp<HediffComp_GetsPermanent>();
                if (perm != null && Rand.Chance(0.5f))
                {
                    perm.IsPermanent = true;
                }
            }
        }

        public override string GetInspectString()
        {
            string b = base.GetInspectString();
            Pawn p = Occupant;
            float left = p == null ? 0f : (1f - (p.health.hediffSet.GetFirstHediffOfDef(HP_ExecutionDefOf.HP_Crucified)?.Severity ?? 0f)) / PerDay(p);
            string line = p == null ? "Empty. Mark a prisoner for it and a warden will bring them." : p.LabelShort + ": about " + left.ToString("0.0") + " days left.";
            return b.NullOrEmpty() ? line : b + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref leak, "leak");
        }
    }

    /// <summary>Two days of being laughed at. Nobody dies. Resistance and will wear down, faster when people throw things.</summary>
    public class Building_Stocks : Building_ExecutionDevice
    {
        public const int StayTicks = GenDate.TicksPerDay * 2;
        public const float ResistancePerDay = 5f;
        public const float WillPerDay = 0.8f;

        private int ticksLeft;

        protected override SoulFate Fate => SoulFate.Stocks;

        protected override void OnLoaded(Pawn p)
        {
            base.OnLoaded(p);
            ticksLeft = StayTicks;
        }

        private static void Wear(Pawn p, float resistance, float will)
        {
            if (p.guest != null)
            {
                p.guest.resistance = Mathf.Max(0f, p.guest.resistance - resistance);
                p.guest.will = Mathf.Max(0f, p.guest.will - will);
            }
        }

        public override void TickRare()
        {
            base.TickRare();
            Pawn p = Occupant;
            if (p == null)
            {
                return;
            }
            float day = GenTicks.TickRareInterval / (float)GenDate.TicksPerDay;
            Wear(p, ResistancePerDay * day, WillPerDay * day);
            ticksLeft -= GenTicks.TickRareInterval;
            if (ticksLeft <= 0)
            {
                EjectContents();
                Messages.Message(p.LabelShort + " has been let out of the stocks.", p, MessageTypeDefOf.NeutralEvent, historical: false);
            }
        }

        /// <summary>Something soft, usually. Sometimes not.</summary>
        public void Pelt(Pawn by)
        {
            Pawn p = Occupant;
            if (p == null)
            {
                return;
            }
            Wear(p, 0.15f, 0.02f);
            MoteMaker.ThrowText(DrawPos + new Vector3(0f, 0f, 0.6f), Map, Rand.Element("Splat", "Thwack", "Boo!", "Splat"), 1.5f);
            FilthMaker.TryMakeFilth(InteractionCellOrPosition, Map, ThingDefOf.Filth_Trash);
            if (Rand.Chance(0.12f))
            {
                BodyPartRecord part = p.health.hediffSet.GetNotMissingParts().Where(x => x.def == BodyPartDefOf.Head || x.def == BodyPartDefOf.Torso || x.def == BodyPartDefOf.Arm)
                    .RandomElementWithFallback();
                if (part != null)
                {
                    // A bruise, never the thing that kills them.
                    Hediff bruise = HediffMaker.MakeHediff(HP_ExecutionDefOf.Bruise, p, part);
                    bruise.Severity = Rand.Range(1f, 2f);
                    if (p.health.hediffSet.GetPartHealth(part) > bruise.Severity + 5f)
                    {
                        p.health.AddHediff(bruise, part);
                    }
                }
            }
        }

        public override void EjectContents()
        {
            Pawn p = Occupant;
            base.EjectContents();
            if (p != null && !p.Dead)
            {
                p.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_ExecutionDefOf.HP_Humiliated);
            }
        }

        public override string GetInspectString()
        {
            string b = base.GetInspectString();
            Pawn p = Occupant;
            string line = p == null ? "Empty. Mark a prisoner for it and a warden will bring them."
                : p.LabelShort + ": " + ticksLeft.ToStringTicksToPeriod() + " left. Resistance " + p.guest.resistance.ToString("0.0") + ", will " + p.guest.will.ToString("0.0") + ".";
            return b.NullOrEmpty() ? line : b + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ticksLeft, "ticksLeft");
        }
    }

    // ----------------------- Pelting, for fun -----------------------

    public class JoyGiver_PeltPrisoner : JoyGiver
    {
        public override float GetChance(Pawn pawn)
        {
            if (pawn.story?.traits != null && pawn.story.traits.HasTrait(TraitDefOf.Kind))
            {
                return 0f;
            }
            return base.GetChance(pawn);
        }

        public override Job TryGiveJob(Pawn pawn)
        {
            foreach (Building b in pawn.Map.listerBuildings.AllBuildingsColonistOfDef(HP_ExecutionDefOf.HP_Stocks))
            {
                if (((Building_GrimPod)b).Occupant == null || b.IsForbidden(pawn) || !pawn.CanReserve(b, 4, 0))
                {
                    continue;
                }
                if (CellFinder.TryFindRandomReachableNearbyCell(b.Position, pawn.Map, 5f, TraverseParms.For(pawn),
                    c => c.Standable(pawn.Map) && c.DistanceTo(b.Position) >= 2.5f && pawn.CanReserve(c) && !c.IsForbidden(pawn)
                         && GenSight.LineOfSight(c, b.Position, pawn.Map), null, out IntVec3 cell))
                {
                    return JobMaker.MakeJob(def.jobDef, b, cell);
                }
            }
            return null;
        }
    }

    public class JobDriver_PeltPrisoner : JobDriver
    {
        private Building_Stocks Stocks => job.targetA.Thing as Building_Stocks;

        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA, job, 4, 0, null, errorOnFailed) && pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => Stocks?.Occupant == null);
            yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);
            Toil pelt = ToilMaker.MakeToil("HP_Pelt");
            pelt.initAction = () => pawn.rotationTracker.FaceTarget(job.targetA);
            pelt.tickIntervalAction = delta =>
            {
                pawn.rotationTracker.FaceTarget(job.targetA);
                if (pawn.IsHashIntervalTick(240, delta))
                {
                    Stocks?.Pelt(pawn);
                }
                JoyUtility.JoyTickCheckEnd(pawn, delta, JoyTickFullJoyAction.EndJob, 1f, null);
            };
            pelt.handlingFacing = true;
            pelt.defaultCompleteMode = ToilCompleteMode.Delay;
            pelt.defaultDuration = job.def.joyDuration;
            pelt.AddFinishAction(() => pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_ExecutionDefOf.HP_PeltedSomeone));
            yield return pelt;
        }
    }

    /// <summary>Walking past the gallows or the cross while there's someone on it.</summary>
    public class ThoughtWorker_SeesTheHanged : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned || !p.IsColonist)
            {
                return ThoughtState.Inactive;
            }
            foreach (Building b in p.Map.listerBuildings.AllBuildingsColonistOfDef(HP_ExecutionDefOf.HP_Gallows))
            {
                if (((Building_Gallows)b).Hanged != null && p.Position.InHorDistOf(b.Position, 9.9f))
                {
                    return ThoughtState.ActiveAtStage(0);
                }
            }
            foreach (Building b in p.Map.listerBuildings.AllBuildingsColonistOfDef(HP_ExecutionDefOf.HP_Cross))
            {
                if (((Building_GrimPod)b).HasAnyContents && p.Position.InHorDistOf(b.Position, 9.9f))
                {
                    return ThoughtState.ActiveAtStage(1);
                }
            }
            return ThoughtState.Inactive;
        }
    }
}
