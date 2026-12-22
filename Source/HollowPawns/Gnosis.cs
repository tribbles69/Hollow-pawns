using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using Verse.Sound;

namespace HollowPawns
{
    // ======================= Reaching gnosis (4.46) =======================
    //
    // A fourth way to end the game: you don't leave the Rim, you see through it. A vision starts it; the gate of the
    // spheres calls the rulers one at a time, when the player is ready; their seals build the Bridal Chamber; and
    // while it charges, Yaldabaoth comes himself. The names and their order are the Ophites' own, from the prayers
    // Origen quotes. Sabaoth repented, so his gate is a trial he helps with and not a fight.

    [DefOf]
    public static class HP_GnosisDefOf
    {
        public static HediffDef HP_Gnosis;
        public static HediffDef HP_ArchonNature;
        public static HediffDef HP_SabaothsShield;
        public static HediffDef HP_Veil;
        public static ResearchProjectDef HP_Awakening;
        public static ThingDef HP_SphereGate;
        public static ThingDef HP_BridalChamber;
        public static ThingDef HP_Seal_Sabaoth;
        public static PawnKindDef HP_LesserRuler;
        public static PawnKindDef HP_Archon_Yaldabaoth;
        public static FactionDef HP_Rulers;
        public static ThoughtDef HP_YouAreNothing;
        public static ThoughtDef HP_TheyWentHome;
        public static ThoughtDef HP_SparkFreed;
        public static JobDef HP_Contemplate;
        public static JobDef HP_EnterBridalChamber;
        public static AbilityDef HP_Rebuke;
        public static AbilityDef HP_Kindle;
        public static AbilityDef HP_CastVeil;
        public static SoundDef HP_ArchonArrives;

        static HP_GnosisDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_GnosisDefOf));
        }
    }

    public enum ArchonPower : byte { None, Mirror, Blink, Charm, Sun, Storm, Demiurge }

    /// <summary>On an archon's pawn kind: its trick, its seal, and what the player is told before calling it.</summary>
    public class ArchonExtension : DefModExtension
    {
        public ArchonPower power;
        public ThingDef seal;
        public string sphere;
        [MustTranslate] public string warning;
        /// <summary>Order of the gates, from the lowest sphere up.</summary>
        public int order;
        /// <summary>Colony gnosis needed before the gate will open on it.</summary>
        public float gnosisNeeded;
    }

    public class GameComponent_Gnosis : GameComponent
    {
        public const float Max = 100f;

        public bool started;
        public float gnosis;
        /// <summary>Rulers beaten (or, for Sabaoth, met), by order.</summary>
        public List<int> gates = new List<int>();
        public bool ended;

        public GameComponent_Gnosis(Game game)
        {
        }

        public static GameComponent_Gnosis Get => Current.Game?.GetComponent<GameComponent_Gnosis>();

        public void Add(float n)
        {
            if (started)
            {
                gnosis = Mathf.Clamp(gnosis + n, 0f, Max);
            }
        }

        public override void FinalizeInit()
        {
            if (Find.FactionManager != null && Find.FactionManager.FirstFactionOfDef(HP_GnosisDefOf.HP_Rulers) == null)
            {
                Find.FactionManager.Add(FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(HP_GnosisDefOf.HP_Rulers)));
            }
        }

        public override void GameComponentTick()
        {
            if (!started || ended || Find.TickManager.TicksGame % GenDate.TicksPerHour != 911 || gnosis < 15f
                || !Rand.MTBEventOccurs(Mathf.Lerp(20f, 9f, gnosis / Max), GenDate.TicksPerDay, GenDate.TicksPerHour))
            {
                return;
            }
            Map map = Find.Maps.Where(m => m.IsPlayerHome && m.mapPawns.FreeColonistsSpawnedCount > 0).RandomElementWithFallback();
            if (map != null)
            {
                Attention(map);
            }
        }

        /// <summary>They've noticed. Small tests between the gates; never a ruler you didn't call.</summary>
        private void Attention(Map map)
        {
            float r = Rand.Value;
            List<Pawn> blind = map.mapPawns.FreeColonistsSpawned.Where(p => Gnosis.Of(p) < 0.25f && SoulUtility.HasSoul(p)).ToList();
            if (r < 0.4f)
            {
                Gnosis.Wave(map, Mathf.Clamp(Mathf.RoundToInt(StorytellerUtility.DefaultThreatPointsNow(map) / 220f), 2, 18), "Lesser rulers",
                    "Something in the spheres has noticed that someone down here is awake. It has sent servants to see to it.");
            }
            else if (r < 0.7f && blind.Count > 0)
            {
                Pawn p = blind.RandomElement();
                if (p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, "a ruler looking out through their eyes", forced: true))
                {
                    Find.LetterStack.ReceiveLetter("Possession", "Something is looking out through " + p.LabelShort + "'s eyes. It can't stay long. Those who have woken a little are safe from this.", LetterDefOf.NegativeEvent, p);
                }
            }
            else
            {
                foreach (Pawn p in blind)
                {
                    p.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_GnosisDefOf.HP_YouAreNothing);
                }
                Messages.Message("A voice went through the colony tonight. Those still asleep believed it.", MessageTypeDefOf.NegativeEvent);
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref started, "started");
            Scribe_Values.Look(ref gnosis, "gnosis");
            Scribe_Values.Look(ref ended, "ended");
            Scribe_Collections.Look(ref gates, "gates", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && gates == null)
            {
                gates = new List<int>();
            }
        }
    }

    public static class Gnosis
    {
        /// <summary>Order of Sabaoth's gate, between Adonaios and Iao.</summary>
        public const int SabaothOrder = 5;
        public const float SabaothGnosis = 45f;

        /// <summary>What it takes to go through the chamber.</summary>
        public const float AscendLevel = 0.6f;

        public static float Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediffOfDef(HP_GnosisDefOf.HP_Gnosis)?.Severity ?? 0f;

        /// <summary>Raises a pawn's gnosis. Only souls can wake, so never children, thralls or anything without one.</summary>
        public static void Raise(Pawn p, float n)
        {
            if (!SoulUtility.HasSoul(p) || SoulUtility.IsCorrupted(p) || n <= 0f)
            {
                return;
            }
            HealthUtility.AdjustSeverity(p, HP_GnosisDefOf.HP_Gnosis, n);
            GrantPowers(p);
        }

        /// <summary>One gift for the second seal, the fourth and the sixth, to anyone awake enough to use it.</summary>
        public static void GrantPowers(Pawn p)
        {
            GameComponent_Gnosis g = GameComponent_Gnosis.Get;
            if (g == null || p.abilities == null || Of(p) < 0.4f)
            {
                return;
            }
            void Give(int seals, AbilityDef def)
            {
                if (g.gates.Count >= seals && p.abilities.GetAbility(def) == null)
                {
                    p.abilities.GainAbility(def);
                    Messages.Message(p.LabelShort + " has learned to " + def.label + ".", p, MessageTypeDefOf.PositiveEvent);
                }
            }
            Give(2, HP_GnosisDefOf.HP_Rebuke);
            Give(4, HP_GnosisDefOf.HP_Kindle);
            Give(6, HP_GnosisDefOf.HP_CastVeil);
        }

        /// <summary>Every soul rendered is a spark shut in; every soul bound, one shut in somewhere you can see it.</summary>
        public static void Notify(HistoryEventDef def)
        {
            if (def == HP_DefOf.HP_SoulTaken)
            {
                GameComponent_Gnosis.Get?.Add(-3f);
            }
            else if (def == HP_DefOf.HP_CleansingRiteDone)
            {
                GameComponent_Gnosis.Get?.Add(1f);
            }
        }

        public static List<PawnKindDef> Archons() => DefDatabase<PawnKindDef>.AllDefs.Where(k => k.HasModExtension<ArchonExtension>())
            .OrderBy(k => k.GetModExtension<ArchonExtension>().order).ToList();

        public static bool IsRuler(Pawn p) => p?.Faction != null && p.Faction.def == HP_GnosisDefOf.HP_Rulers;

        public static Faction Rulers => Find.FactionManager.FirstFactionOfDef(HP_GnosisDefOf.HP_Rulers);

        /// <summary>Lesser rulers walk in from the edge and come straight for the colony.</summary>
        public static void Wave(Map map, int count, string title, string text)
        {
            if (Rulers == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, 0.2f))
            {
                return;
            }
            var pawns = new List<Pawn>();
            for (int i = 0; i < count; i++)
            {
                Pawn p = PawnGenerator.GeneratePawn(HP_GnosisDefOf.HP_LesserRuler, Rulers);
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 8), map);
                pawns.Add(p);
            }
            Assault(map, pawns);
            Find.LetterStack.ReceiveLetter(title, text, LetterDefOf.ThreatBig, pawns);
        }

        public static void Assault(Map map, List<Pawn> pawns) =>
            LordMaker.MakeNewLord(Rulers, new LordJob_AssaultColony(Rulers, false, false, false, false, false, false, false), map, pawns);

        public static Pawn Call(PawnKindDef kind, Map map, IntVec3 near)
        {
            Pawn p = PawnGenerator.GeneratePawn(kind, Rulers);
            if (!CellFinder.TryFindRandomReachableNearbyCell(near, map, 26f, TraverseParms.For(TraverseMode.PassDoors),
                c => c.Standable(map) && c.DistanceTo(near) > 14f && !c.Roofed(map), null, out IntVec3 cell))
            {
                RCellFinder.TryFindRandomPawnEntryCell(out cell, map, 0.2f);
            }
            GenSpawn.Spawn(p, cell, map);
            FleckMaker.ThrowLightningGlow(p.DrawPos, map, 6f);
            HP_GnosisDefOf.HP_ArchonArrives.PlayOneShot(p);
            Assault(map, new List<Pawn> { p });
            return p;
        }
    }

    // ----------------------- The vision -----------------------

    public class IncidentWorker_GnosisVision : IncidentWorker
    {
        private static Pawn Dreamer(Map map) => map.mapPawns.FreeColonistsSpawned
            .Where(p => SoulUtility.HasSoul(p) && !SoulUtility.IsCorrupted(p) && !p.InMentalState && Corruption.At(p.Position, map) < 40).RandomElementWithFallback();

        protected override bool CanFireNowSub(IncidentParms parms) =>
            base.CanFireNowSub(parms) && parms.target is Map map && GameComponent_Gnosis.Get is GameComponent_Gnosis g && !g.started && Dreamer(map) != null;

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Pawn p = Dreamer((Map)parms.target);
            GameComponent_Gnosis g = GameComponent_Gnosis.Get;
            if (p == null || g == null)
            {
                return false;
            }
            g.started = true;
            g.gnosis = 10f;
            Gnosis.Raise(p, 0.3f);
            if (!HP_GnosisDefOf.HP_Awakening.IsFinished)
            {
                Find.ResearchManager.FinishProject(HP_GnosisDefOf.HP_Awakening);
            }
            Find.LetterStack.ReceiveLetter("The vision",
                p.LabelShort + " woke before dawn and couldn't be talked out of it.\n\n"
                + "The Rim is a made thing, they say, and made badly, by something that thinks it is the only god there is. It has six others under it, one to a sphere, and they keep the gates. The machines people call archotechs are only what their work looks like from below. And there is a spark in every one of us that was never theirs.\n\n"
                + "There's a way up. It goes through all of them.\n\n"
                + "New research is open: the seven spheres. Contemplation, freed souls and clean ground raise gnosis. Taking souls lowers it.",
                LetterDefOf.PositiveEvent, p);
            return true;
        }
    }

    // ----------------------- The gate of the spheres -----------------------

    public class Building_SphereGate : Building
    {
        /// <summary>The next gate in order, or -1 when only Yaldabaoth is left (he comes to the chamber).</summary>
        private static int NextOrder(GameComponent_Gnosis g)
        {
            for (int i = 1; i <= 6; i++)
            {
                if (!g.gates.Contains(i))
                {
                    return i;
                }
            }
            return -1;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gz in base.GetGizmos())
            {
                yield return gz;
            }
            GameComponent_Gnosis g = GameComponent_Gnosis.Get;
            if (g == null || !g.started)
            {
                yield break;
            }
            int next = NextOrder(g);
            if (next < 0)
            {
                yield break;
            }
            bool sabaoth = next == Gnosis.SabaothOrder;
            PawnKindDef kind = sabaoth ? null : Gnosis.Archons().FirstOrDefault(k => k.GetModExtension<ArchonExtension>().order == next);
            ArchonExtension ext = kind?.GetModExtension<ArchonExtension>();
            float need = sabaoth ? Gnosis.SabaothGnosis : ext?.gnosisNeeded ?? 999f;
            var cmd = new Command_Action
            {
                defaultLabel = sabaoth ? "Speak to Sabaoth" : "Call " + (kind?.LabelCap.ToString() ?? "?"),
                defaultDesc = sabaoth
                    ? "The fifth gate. Sabaoth saw what his father was and turned away from him. He won't fight you. He will ask whether you know what you're doing, and if the colony's gnosis is high enough he'll believe you, give you his seal, and stand with you at the end."
                    : "Open gate " + next + (ext == null ? "" : ", the sphere of " + ext.sphere) + ".\n\n" + ext?.warning + "\n\nHe comes at once, close by. Be ready.",
                icon = ContentFinder<Texture2D>.Get("UI/Icons/HP_Spheres"),
                action = () =>
                {
                    if (sabaoth)
                    {
                        MeetSabaoth(g);
                        return;
                    }
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("Call " + kind.LabelCap + " now?\n\n" + ext.warning, () =>
                    {
                        Pawn a = Gnosis.Call(kind, Map, Position);
                        Find.LetterStack.ReceiveLetter(kind.LabelCap, kind.LabelCap + ", who keeps the gate of " + ext.sphere + ", has come down to ask who called.\n\n" + ext.warning, LetterDefOf.ThreatBig, a);
                    }, destructive: true));
                },
            };
            if (g.gnosis < need)
            {
                cmd.Disable("Needs " + need.ToString("0") + " colony gnosis (now " + g.gnosis.ToString("0") + ").");
            }
            else if (Map.mapPawns.AllPawnsSpawned.Any(p => Gnosis.IsRuler(p) && !p.Dead))
            {
                cmd.Disable("There's a ruler here already.");
            }
            yield return cmd;
            if (DebugSettings.ShowDevGizmos)
            {
                yield return new Command_Action { defaultLabel = "DEV: gnosis +20", action = () => g.Add(20f) };
            }
        }

        private void MeetSabaoth(GameComponent_Gnosis g)
        {
            g.gates.Add(Gnosis.SabaothOrder);
            Thing seal = ThingMaker.MakeThing(HP_GnosisDefOf.HP_Seal_Sabaoth);
            GenPlace.TryPlaceThing(seal, Position, Map, ThingPlaceMode.Near);
            FleckMaker.ThrowLightningGlow(DrawPos, Map, 5f);
            foreach (Pawn p in Map.mapPawns.FreeColonistsSpawned)
            {
                Gnosis.Raise(p, 0.05f);
            }
            Find.LetterStack.ReceiveLetter("Sabaoth", "He came without any noise and sat down by the gate like a tired man.\n\nHe asked if you knew whose world this was. He asked if you knew what it would cost. Then he put his seal on the ground and said that he had been a king here once, and had been ashamed ever since his sister showed him the light, and that when his father comes for you he will not be on his father's side.",
                LetterDefOf.PositiveEvent, seal);
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            GameComponent_Gnosis g = GameComponent_Gnosis.Get;
            string line = g == null || !g.started ? "Nobody here knows what it's for yet."
                : "Colony gnosis: " + g.gnosis.ToString("0") + " / 100. Gates open: " + g.gates.Count + " of 7."
                + (Corruption.At(Position, Map) > 40 ? "\nThe ground here is corrupted. Nothing can be heard through it." : "");
            return s.NullOrEmpty() ? line : s + "\n" + line;
        }

        public bool Usable => GameComponent_Gnosis.Get is GameComponent_Gnosis g && g.started && Corruption.At(Position, Map) <= 40;

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(selPawn))
            {
                yield return o;
            }
            if (!SoulUtility.HasSoul(selPawn))
            {
                yield break;
            }
            if (!Usable)
            {
                yield return new FloatMenuOption("Contemplate (not possible here yet)", null);
            }
            else if (Contemplation.CellFor(selPawn, this, out IntVec3 cell))
            {
                yield return new FloatMenuOption("Contemplate", () => selPawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(HP_GnosisDefOf.HP_Contemplate, this, cell), JobTag.Misc));
            }
        }
    }

    public static class Contemplation
    {
        public static bool CellFor(Pawn p, Building gate, out IntVec3 cell) =>
            CellFinder.TryFindRandomReachableNearbyCell(gate.Position, gate.Map, 4.9f, TraverseParms.For(p),
                c => c.Standable(gate.Map) && !gate.OccupiedRect().Contains(c) && !c.IsForbidden(p) && p.CanReserve(c), null, out cell);
    }

    /// <summary>Those already waking go to the gate in their own time; it counts as recreation.</summary>
    public class JoyGiver_Contemplate : JoyGiver
    {
        public override Job TryGiveJob(Pawn pawn)
        {
            if (!SoulUtility.HasSoul(pawn) || SoulUtility.IsCorrupted(pawn))
            {
                return null;
            }
            foreach (Building b in pawn.Map.listerBuildings.AllBuildingsColonistOfDef(HP_GnosisDefOf.HP_SphereGate))
            {
                if (((Building_SphereGate)b).Usable && !b.IsForbidden(pawn) && Contemplation.CellFor(pawn, b, out IntVec3 cell))
                {
                    return JobMaker.MakeJob(def.jobDef, b, cell);
                }
            }
            return null;
        }
    }

    public class JobDriver_Contemplate : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => !((Building_SphereGate)job.targetA.Thing).Usable);
            yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);
            Toil sit = ToilMaker.MakeToil("HP_Contemplate");
            sit.tickIntervalAction = delta =>
            {
                pawn.rotationTracker.FaceTarget(job.targetA);
                if (pawn.IsHashIntervalTick(250, delta))
                {
                    // About 0.02 an hour: twenty-odd hours at the gate to be ready for the chamber.
                    Gnosis.Raise(pawn, 0.002f);
                    GameComponent_Gnosis.Get?.Add(0.025f);
                }
                // Ordered contemplation runs its course even when they've had all the recreation they need.
                JoyUtility.JoyTickCheckEnd(pawn, delta, job.playerForced ? JoyTickFullJoyAction.None : JoyTickFullJoyAction.EndJob, 1f, null);
            };
            sit.handlingFacing = true;
            sit.defaultCompleteMode = ToilCompleteMode.Delay;
            sit.defaultDuration = job.def.joyDuration;
            yield return sit;
        }
    }

    /// <summary>Colonists' souls in bottles can be let go: the best thing you can do for them, and for the colony.</summary>
    [HarmonyPatch(typeof(CompSoulVessel), nameof(CompSoulVessel.CompGetGizmosExtra))]
    public static class Patch_Vessel_SetFree
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> gizmos, CompSoulVessel __instance)
        {
            foreach (Gizmo g in gizmos)
            {
                yield return g;
            }
            GameComponent_Gnosis gn = GameComponent_Gnosis.Get;
            if (gn == null || !gn.started || __instance.victimName.NullOrEmpty() || !__instance.parent.Spawned)
            {
                yield break;
            }
            float gain = 3f + (int)__instance.grade;
            yield return new Command_Action
            {
                defaultLabel = "Set free",
                defaultDesc = "Open the vessel and let " + __instance.victimName + " go home. No essence. Raises the colony's gnosis by " + gain.ToString("0") + ".",
                icon = ContentFinder<Texture2D>.Get("UI/Icons/HP_Spheres"),
                action = () =>
                {
                    Thing v = __instance.parent;
                    Map map = v.Map;
                    FleckMaker.ThrowLightningGlow(v.DrawPos, map, 2f);
                    HP_DefOf.HP_SoulRelease.PlayOneShot(new TargetInfo(v.Position, map));
                    gn.Add(gain);
                    foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.Where(p => p.Position.InHorDistOf(v.Position, 12f)))
                    {
                        p.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_GnosisDefOf.HP_SparkFreed);
                        Gnosis.Raise(p, 0.02f);
                    }
                    Messages.Message(__instance.victimName + " has gone home.", new TargetInfo(v.Position, map), MessageTypeDefOf.PositiveEvent);
                    v.Destroy();
                },
            };
        }
    }

    // ----------------------- The rulers -----------------------

    public class CompProperties_Archon : CompProperties
    {
        public CompProperties_Archon()
        {
            compClass = typeof(CompArchon);
        }
    }

    /// <summary>
    /// A ruler's body and its one trick. The few there ever are each check once a second. The asleep barely hurt
    /// them; the awake hurt them properly.
    /// </summary>
    public class CompArchon : ThingComp
    {
        private int lastMeleedTick = -9999;
        private int phase;

        private static readonly Color Ink = new Color(0.95f, 0.85f, 0.45f);

        private Pawn Me => (Pawn)parent;

        private ArchonExtension Ext => Me.kindDef.GetModExtension<ArchonExtension>();

        private ArchonPower Power => Ext?.power ?? ArchonPower.None;

        /// <summary>Horaios: ten seconds bright, ten seconds dull.</summary>
        private bool Mirrored => Power == ArchonPower.Mirror && Find.TickManager.TicksGame / 600 % 2 == 0;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!Me.health.hediffSet.HasHediff(HP_GnosisDefOf.HP_ArchonNature))
            {
                Me.health.AddHediff(HP_GnosisDefOf.HP_ArchonNature);
            }
        }

        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            base.PostPreApplyDamage(ref dinfo, out absorbed);
            if (Power == ArchonPower.None || !(dinfo.Instigator is Pawn by) || by.Faction == Me.Faction)
            {
                return;
            }
            float g = Gnosis.Of(by);
            dinfo.SetAmount(dinfo.Amount * (0.6f + g));
            bool ranged = dinfo.Weapon != null && dinfo.Weapon.IsRangedWeapon;
            if (!ranged)
            {
                lastMeleedTick = Find.TickManager.TicksGame;
            }
            if (ranged && Mirrored && by.Spawned)
            {
                absorbed = true;
                FleckMaker.ThrowLightningGlow(Me.DrawPos, Me.Map, 1.5f);
                by.TakeDamage(new DamageInfo(dinfo.Def, dinfo.Amount * 0.5f, dinfo.ArmorPenetrationInt, -1f, Me));
            }
        }

        private List<Pawn> Foes(float radius) => Me.Map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && !p.Downed && p.HostileTo(Me)
            && p.Position.InHorDistOf(Me.Position, radius)).ToList();

        private bool Every(int seconds) => Find.TickManager.TicksGame / 60 % seconds == 0;

        public override void CompTickInterval(int delta)
        {
            Pawn me = Me;
            if (Power == ArchonPower.None || !me.IsHashIntervalTick(60, delta) || !me.Spawned || me.Downed || me.Dead)
            {
                return;
            }
            switch (Power)
            {
                case ArchonPower.Mirror:
                    if (Find.TickManager.TicksGame % 600 < 60)
                    {
                        MoteMaker.ThrowText(me.DrawPos, me.Map, Mirrored ? "The moon turns its face" : "The light goes dull", Ink, 3f);
                    }
                    break;
                case ArchonPower.Blink:
                    if (Every(8))
                    {
                        Blink();
                    }
                    break;
                case ArchonPower.Charm:
                    if (Every(14))
                    {
                        Charm();
                    }
                    break;
                case ArchonPower.Sun:
                    GenTemperature.PushHeat(me.Position, me.Map, 60f);
                    if (Every(4))
                    {
                        foreach (IntVec3 c in GenRadial.RadialCellsAround(me.Position, 5.9f, false).InRandomOrder().Take(5))
                        {
                            if (c.InBounds(me.Map))
                            {
                                FireUtility.TryStartFireIn(c, me.Map, 0.4f, me);
                            }
                        }
                    }
                    break;
                case ArchonPower.Storm:
                    if (Find.TickManager.TicksGame - lastMeleedTick > 300)
                    {
                        // Left alone, he puts himself back together. Someone has to stay in his face.
                        Mend(12f);
                    }
                    if (Every(7))
                    {
                        Pawn t = Foes(40f).Where(p => !p.Position.Roofed(me.Map)).RandomElementWithFallback();
                        if (t != null)
                        {
                            me.Map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningStrike(me.Map, t.Position + GenRadial.RadialPattern[Rand.Range(0, 9)]));
                        }
                    }
                    break;
                case ArchonPower.Demiurge:
                    Demiurge();
                    break;
            }
        }

        private void Mend(float amount)
        {
            Hediff_Injury worst = Me.health.hediffSet.hediffs.OfType<Hediff_Injury>().OrderByDescending(h => h.Severity).FirstOrDefault();
            worst?.Heal(amount);
        }

        private void Blink()
        {
            Pawn me = Me;
            Pawn t = Foes(45f).RandomElementWithFallback();
            if (t == null || !CellFinder.TryFindRandomCellNear(t.Position, me.Map, 2, c => c.Standable(me.Map) && c.GetFirstPawn(me.Map) == null, out IntVec3 cell))
            {
                return;
            }
            FleckMaker.ThrowSmoke(me.DrawPos, me.Map, 2f);
            me.Position = cell;
            me.Notify_Teleported(true, false);
            FleckMaker.ThrowLightningGlow(me.DrawPos, me.Map, 2f);
        }

        private void Charm()
        {
            Pawn t = Foes(22f).Where(p => p.IsColonist && !p.InMentalState && Gnosis.Of(p) < 0.5f && GenSight.LineOfSight(Me.Position, p.Position, Me.Map)).RandomElementWithFallback();
            if (t != null && t.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "Astaphaios", forced: true))
            {
                t.MentalState.forceRecoverAfterTicks = 900;
                MoteMaker.ThrowText(t.DrawPos, t.Map, "Charmed", Ink, 3f);
            }
        }

        private void Demiurge()
        {
            Pawn me = Me;
            float hp = me.health.summaryHealth.SummaryHealthPercent;
            if ((phase == 0 && hp < 0.7f) || (phase == 1 && hp < 0.4f))
            {
                phase++;
                var pawns = new List<Pawn>();
                for (int i = 0; i < 4 + 2 * phase; i++)
                {
                    Pawn p = PawnGenerator.GeneratePawn(HP_GnosisDefOf.HP_LesserRuler, me.Faction);
                    GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(me.Position, me.Map, 6), me.Map);
                    pawns.Add(p);
                }
                Gnosis.Assault(me.Map, pawns);
                Messages.Message(phase == 1 ? "\"I am God,\" he says, \"and there is no other.\" His servants come up out of the ground around him."
                    : "He says it again. He doesn't sound as sure.", me, MessageTypeDefOf.ThreatBig);
            }
            if (Every(16))
            {
                MoteMaker.ThrowText(me.DrawPos, me.Map, "YOU ARE NOTHING", Ink, 4f);
                foreach (Pawn p in Foes(28f))
                {
                    if (p.RaceProps.Humanlike && Gnosis.Of(p) < 0.4f)
                    {
                        p.stances?.stunner?.StunFor(150, me, false);
                    }
                }
            }
        }

        public override void Notify_Killed(Map prevMap, DamageInfo? dinfo = null)
        {
            base.Notify_Killed(prevMap, dinfo);
            ArchonExtension ext = Ext;
            GameComponent_Gnosis g = GameComponent_Gnosis.Get;
            if (ext == null || g == null || prevMap == null)
            {
                return;
            }
            if (!g.gates.Contains(ext.order))
            {
                g.gates.Add(ext.order);
            }
            IntVec3 cell = parent.PositionHeld;
            if (ext.seal != null)
            {
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(ext.seal), cell, prevMap, ThingPlaceMode.Near);
            }
            foreach (Pawn p in prevMap.mapPawns.FreeColonistsSpawned)
            {
                Gnosis.Raise(p, 0.05f);
            }
            g.Add(5f);
            Find.LetterStack.ReceiveLetter(Me.kindDef.LabelCap + " has fallen",
                ext.order == 7 ? "He looked surprised. The lion's face went slack and the serpent went still, and for a moment there was nothing above the colony but sky.\n\nThe last gate is open."
                    : "The gate of " + ext.sphere + " stands open, and nobody is keeping it. " + Me.kindDef.LabelCap + "'s seal lies where he fell.",
                LetterDefOf.PositiveEvent, new TargetInfo(cell, prevMap));
        }

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref phase, "archonPhase");
        }
    }

    // ----------------------- The Bridal Chamber -----------------------

    /// <summary>
    /// The end of it. Built from the six lower seals, then fifteen days of light gathering while everything that
    /// doesn't want it to happen arrives. When Yaldabaoth is down and the light is full, whoever is inside goes home.
    /// </summary>
    public class Building_BridalChamber : Building, IThingHolder
    {
        public const int ChargeDays = 15;
        public const int KingArrivesDay = 12;

        private bool charging;
        private int chargeTicks;
        private int nextWaveTick;
        private bool kingCame;
        private ThingOwner<Pawn> inside;

        public Building_BridalChamber()
        {
            inside = new ThingOwner<Pawn>(this, false, LookMode.Deep) { dontTickContents = true };
        }

        public ThingOwner GetDirectlyHeldThings() => inside;

        public void GetChildHolders(List<IThingHolder> outChildren) => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, inside);

        private static bool KingDown => GameComponent_Gnosis.Get?.gates.Contains(7) ?? false;

        private bool Full => chargeTicks >= ChargeDays * GenDate.TicksPerDay;

        public bool Ready => Full && KingDown;

        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned || !charging || Ready)
            {
                return;
            }
            if (!Full)
            {
                chargeTicks += GenTicks.TickRareInterval;
            }
            int now = Find.TickManager.TicksGame;
            if (now >= nextWaveTick && !KingDown)
            {
                nextWaveTick = now + Mathf.RoundToInt(Rand.Range(2.2f, 3.2f) * GenDate.TicksPerDay);
                float day = chargeTicks / (float)GenDate.TicksPerDay;
                int n = Mathf.Clamp(Mathf.RoundToInt(StorytellerUtility.DefaultThreatPointsNow(Map) / 180f * (0.6f + day / ChargeDays)), 3, 30);
                Gnosis.Wave(Map, n, "They've come for the chamber", "The light in the chamber can be seen from a long way up. The lesser rulers have been told to put it out.");
            }
            if (!kingCame && chargeTicks >= KingArrivesDay * GenDate.TicksPerDay)
            {
                kingCame = true;
                KingComes();
            }
            if (Ready)
            {
                Find.LetterStack.ReceiveLetter("The chamber is ready", "The light is full, and nobody is left to put it out. Send in whoever is ready to go, then open the way.", LetterDefOf.PositiveEvent, this);
            }
        }

        private void KingComes()
        {
            Pawn king = Gnosis.Call(HP_GnosisDefOf.HP_Archon_Yaldabaoth, Map, Position);
            ArchonExtension ext = king.kindDef.GetModExtension<ArchonExtension>();
            bool helped = GameComponent_Gnosis.Get.gates.Contains(Gnosis.SabaothOrder);
            if (helped)
            {
                foreach (Pawn p in Map.mapPawns.FreeColonistsSpawned)
                {
                    p.health.AddHediff(HP_GnosisDefOf.HP_SabaothsShield);
                }
            }
            Find.LetterStack.ReceiveLetter("Yaldabaoth", "The face of a lion, the body of a serpent, eyes like lightning. He made this place, and he has come down to see who is trying to leave it.\n\n" + ext.warning
                + (helped ? "\n\nSabaoth keeps his word. Your people feel someone standing in front of them." : ""), LetterDefOf.ThreatBig, king);
        }

        // ---------- going in ----------

        public bool CanEnter(Pawn p, out string why)
        {
            why = !SoulUtility.HasSoul(p) ? "no soul" : !Ready ? "not ready yet"
                : Gnosis.Of(p) < Gnosis.AscendLevel ? "needs " + Gnosis.AscendLevel.ToStringPercent() + " gnosis, has " + Gnosis.Of(p).ToStringPercent() : null;
            return why == null;
        }

        public void Enter(Pawn p)
        {
            if (!CanEnter(p, out _))
            {
                return;
            }
            p.DeSpawn();
            inside.TryAdd(p);
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(selPawn))
            {
                yield return o;
            }
            if (!CanEnter(selPawn, out string why))
            {
                yield return new FloatMenuOption("Enter the Bridal Chamber (" + why + ")", null);
            }
            else
            {
                yield return new FloatMenuOption("Enter the Bridal Chamber", () => selPawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(HP_GnosisDefOf.HP_EnterBridalChamber, this), JobTag.Misc));
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            if (!charging)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Kindle the light",
                    defaultDesc = "Start the chamber. It takes " + ChargeDays + " days, needs no power, and can't be stopped. Lesser rulers will attack every two or three days, and on day " + KingArrivesDay + " Yaldabaoth comes in person.",
                    icon = ContentFinder<Texture2D>.Get("UI/Icons/HP_Spheres"),
                    action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("Start the light? There's no putting it out again. They will come for it, and on the twelfth day he will.", () =>
                    {
                        charging = true;
                        nextWaveTick = Find.TickManager.TicksGame + GenDate.TicksPerDay * 2;
                    }, destructive: true)),
                };
            }
            if (inside.Count > 0)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Come back out",
                    defaultDesc = "Everyone inside steps out again.",
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PodEject"),
                    action = () => inside.TryDropAll(InteractionCell, Map, ThingPlaceMode.Near),
                };
                yield return new Command_Action
                {
                    defaultLabel = "Open the way",
                    defaultDesc = inside.InnerListForReading.Select(p => p.LabelShort).ToCommaList(true) + " will leave the world and not come back. Everyone else stays, and the colony goes on.",
                    icon = ContentFinder<Texture2D>.Get("UI/Icons/HP_Spheres"),
                    action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        inside.InnerListForReading.Select(p => p.LabelShort).ToCommaList(true) + " will go home. Everyone still outside stays.\n\nOpen the way?", Ascend, destructive: true)),
                };
            }
            if (DebugSettings.ShowDevGizmos && charging)
            {
                yield return new Command_Action { defaultLabel = "DEV: +3 days", action = () => chargeTicks += 3 * GenDate.TicksPerDay };
            }
        }

        private void Ascend()
        {
            List<Pawn> going = inside.InnerListForReading.ToList();
            if (going.Count == 0)
            {
                return;
            }
            Map map = Map;
            GameComponent_Gnosis.Get.ended = true;
            string names = going.Select(p => "   " + p.LabelCap).ToLineList();
            string credits = GameVictoryUtility.MakeEndCredits(
                "They didn't leave the Rim. They saw through it.\n\nSeven gates stood open and there was nobody left to ask them for a password. The light in the chamber got brighter until it stopped being in the chamber.",
                "It was like waking up in a house where someone has been waiting for you, and has kept the lamp lit, and isn't angry that you were so long.\n\nBehind them the world went on being made, badly, by someone who believed he was alone. But there was a hole in it now, and light coming in.",
                names, "GameOverColonistsEscaped", going);
            foreach (Pawn p in going)
            {
                inside.Remove(p);
                p.Destroy();
            }
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
            {
                p.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_GnosisDefOf.HP_TheyWentHome);
                Gnosis.Raise(p, 0.1f);
            }
            GameVictoryUtility.ShowCredits(credits, SongDefOf.EndCreditsSong, false, 3f);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            if (Spawned && inside.Count > 0)
            {
                inside.TryDropAll(Position, Map, ThingPlaceMode.Near);
            }
            base.Destroy(mode);
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string line = !charging ? "Dark. Kindle it when you're ready to be found."
                : Ready ? "Ready." : Full ? "Full. He's still out there." : "Light: day " + (chargeTicks / (float)GenDate.TicksPerDay).ToString("0.0") + " of " + ChargeDays + ".";
            if (inside.Count > 0)
            {
                line += "\nInside: " + inside.InnerListForReading.Select(p => p.LabelShort).ToCommaList(true) + ".";
            }
            return s.NullOrEmpty() ? line : s + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref charging, "charging");
            Scribe_Values.Look(ref chargeTicks, "chargeTicks");
            Scribe_Values.Look(ref nextWaveTick, "nextWaveTick");
            Scribe_Values.Look(ref kingCame, "kingCame");
            Scribe_Deep.Look(ref inside, "inside", this);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                inside = inside ?? new ThingOwner<Pawn>(this, false, LookMode.Deep);
                inside.dontTickContents = true;
            }
        }
    }

    public class JobDriver_EnterBridalChamber : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
            yield return Toils_General.Wait(120, TargetIndex.A);
            Toil enter = ToilMaker.MakeToil("HP_EnterChamber");
            enter.initAction = () => ((Building_BridalChamber)job.targetA.Thing).Enter(pawn);
            enter.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return enter;
        }
    }

    // ----------------------- Gifts -----------------------

    public enum GnosticGift : byte { Rebuke, Kindle, Veil }

    public class CompProperties_GnosticGift : CompProperties_AbilityEffect
    {
        public GnosticGift gift;

        public CompProperties_GnosticGift()
        {
            compClass = typeof(CompAbilityEffect_GnosticGift);
        }
    }

    public class CompAbilityEffect_GnosticGift : CompAbilityEffect
    {
        private CompProperties_GnosticGift Gift => (CompProperties_GnosticGift)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Pawn t = target.Pawn;
            if (t == null)
            {
                return;
            }
            FleckMaker.ThrowLightningGlow(t.DrawPos, caster.Map, 2f);
            switch (Gift.gift)
            {
                case GnosticGift.Rebuke:
                    bool theirs = Gnosis.IsRuler(t) || SoulUtility.IsCorrupted(t) || Ghosts.IsGhost(t);
                    t.stances?.stunner?.StunFor(theirs ? 360 : 120, caster, false);
                    if (theirs)
                    {
                        t.TakeDamage(new DamageInfo(DamageDefOf.Burn, 25f, 999f, -1f, caster));
                    }
                    break;
                case GnosticGift.Kindle:
                    t.MentalState?.RecoverFromState();
                    Corruption.Cleanse(t, 0.15f);
                    Gnosis.Raise(t, 0.03f);
                    break;
                case GnosticGift.Veil:
                    t.health.AddHediff(HP_GnosisDefOf.HP_Veil);
                    break;
            }
        }
    }
}
