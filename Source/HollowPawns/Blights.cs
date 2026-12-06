using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace HollowPawns
{
    /// <summary>The four blights (4.40). Corruption reuses the corruption grid (4.28) instead of a grid of its own.</summary>
    public enum BlightKind
    {
        Knotweed,
        Rust,
        Corruption,
        Chill,
        Crystal,
        Magma,
    }

    /// <summary>On a heart's ThingDef: what it is and how it behaves.</summary>
    public class BlightExtension : DefModExtension
    {
        public BlightKind kind;

        /// <summary>Most cells one heart can hold (before the mod setting's factor).</summary>
        public int maxCells = 400;

        /// <summary>New cells a day at spread speed 1.</summary>
        public float spreadsPerDay = 40f;

        /// <summary>Damage the heart takes is multiplied by this: rust is very hard to kill.</summary>
        public float damageTakenFactor = 1f;

        /// <summary>Share of max hit points the heart regrows a day.</summary>
        public float regenPerDay;

        /// <summary>What it drops when killed (not for weak lab outbreaks).</summary>
        public ThingDef core;
    }

    /// <summary>On a blight incident: which heart it plants.</summary>
    public class BlightIncidentExtension : DefModExtension
    {
        public ThingDef heart;
    }

    /// <summary>
    /// A blight's heart: the only thing that does any work. On its rare tick it spreads into a few cells on the
    /// edge of its own patch and works a small sample of the cells it holds. Blight cells never tick.
    /// Killing it drops its core and the patch slowly dies back.
    /// </summary>
    public class Building_BlightHeart : Building
    {
        /// <summary>Cells this heart holds, its own cell first. Saved.</summary>
        public List<IntVec3> cells = new List<IntVec3>();

        /// <summary>A small outbreak from a lab accident (4.40): spreads, but drops no core.</summary>
        public bool weak;

        /// <summary>Demons a corruption heart has spat out and that are still about.</summary>
        private List<Pawn> spawned = new List<Pawn>();

        private float spreadDebt;

        public BlightExtension Ext => def.GetModExtension<BlightExtension>();

        public BlightKind Kind => Ext?.kind ?? BlightKind.Knotweed;

        public int MaxCells
        {
            get
            {
                float f = HollowPawnsMod.Settings?.blightMaxSize ?? 1f;
                return Mathf.Max(8, Mathf.RoundToInt((Ext?.maxCells ?? 400) * f * (weak ? 0.25f : 1f)));
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            Blights.For(map)?.Register(this);
            if (!respawningAfterLoad && cells.Count == 0)
            {
                foreach (IntVec3 c in GenRadial.RadialCellsAround(Position, 1.5f, true))
                {
                    if (Blights.CanTake(Kind, c, map, fromHeart: true))
                    {
                        Take(c);
                    }
                }
            }
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            Map map = Map;
            Blights.For(map)?.Deregister(this);
            base.DeSpawn(mode);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            Map map = Map;
            IntVec3 pos = Position;
            bool killed = mode == DestroyMode.KillFinalize;
            if (Spawned)
            {
                // The patch dies back slowly once its heart is gone.
                Blights.For(map)?.Orphan(Kind, cells);
            }
            base.Destroy(mode);
            if (killed && map != null)
            {
                FleckMaker.ThrowSmoke(pos.ToVector3Shifted(), map, 3f);
                if (Kind == BlightKind.Crystal)
                {
                    Blights.FreeEncased(map);
                }
                if (!weak && Ext?.core != null)
                {
                    Thing core = ThingMaker.MakeThing(Ext.core);
                    GenPlace.TryPlaceThing(core, pos, map, ThingPlaceMode.Near);
                    Find.LetterStack.ReceiveLetter("Heart destroyed: " + core.LabelCap,
                        "The " + def.label + " is dead and the blight around it will die back.\n\nIt left behind its " + core.LabelNoCount
                        + ". Destroy it for a small reward, or study it in a containment chamber to unlock what it can teach. Studying is long and dangerous.",
                        LetterDefOf.PositiveEvent, core);
                }
            }
        }

        public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            base.PreApplyDamage(ref dinfo, out absorbed);
            if (!absorbed && Kind == BlightKind.Magma && (dinfo.Def == DamageDefOf.Flame || dinfo.Def == DamageDefOf.Burn))
            {
                absorbed = true;
                return;
            }
            float f = Ext?.damageTakenFactor ?? 1f;
            if (!absorbed && f != 1f)
            {
                dinfo.SetAmount(dinfo.Amount * f);
            }
        }

        public void Take(IntVec3 c)
        {
            Blights.For(Map)?.Set(Kind, c, true);
            cells.Add(c);
        }

        public void Lose(IntVec3 c)
        {
            Blights.For(Map)?.Set(Kind, c, false);
            cells.Remove(c);
        }

        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned)
            {
                return;
            }
            BlightExtension ext = Ext;
            if (ext == null)
            {
                return;
            }
            // Regrowth.
            if (ext.regenPerDay > 0f && HitPoints < MaxHitPoints)
            {
                HitPoints = Mathf.Min(MaxHitPoints, HitPoints + Mathf.CeilToInt(MaxHitPoints * ext.regenPerDay * GenTicks.TickRareInterval / GenDate.TicksPerDay));
            }
            // Spread: a few new cells on the edge, never more than the cap.
            float speed = HollowPawnsMod.Settings?.blightSpreadSpeed ?? 1f;
            spreadDebt += ext.spreadsPerDay * speed * (weak ? 0.5f : 1f) * GenTicks.TickRareInterval / GenDate.TicksPerDay;
            int tries = 0;
            while (spreadDebt >= 1f && tries < 8)
            {
                spreadDebt -= 1f;
                tries++;
                TrySpread();
            }
            Work();
        }

        private void TrySpread()
        {
            if (cells.Count == 0 || cells.Count >= MaxCells)
            {
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                IntVec3 from = cells.RandomElement();
                IntVec3 to = from + GenAdj.CardinalDirections.RandomElement();
                if (Kind == BlightKind.Crystal && Blights.TryEncase(to, Map))
                {
                    return;
                }
                if (Kind == BlightKind.Magma && Blights.TryMelt(to, Map))
                {
                    return;
                }
                if (Blights.CanTake(Kind, to, Map, fromHeart: false))
                {
                    Take(to);
                    return;
                }
            }
        }

        /// <summary>Works a small sample of this heart's cells: the blight's effect, and cells lost to fire, heat or cleansing.</summary>
        private void Work()
        {
            Map map = Map;
            int n = Mathf.Min(cells.Count, 12);
            for (int k = 0; k < n; k++)
            {
                IntVec3 c = cells.RandomElement();
                if (c == Position)
                {
                    continue;
                }
                if (!Blights.Holds(Kind, c, map) || Blights.Cleared(Kind, c, map))
                {
                    Lose(c);
                    continue;
                }
                if (Kind == BlightKind.Magma && Blights.MagmaCools(c, map))
                {
                    // Cold enough to harden: the flow becomes open ground again.
                    Lose(c);
                    FleckMaker.ThrowSmoke(c.ToVector3Shifted(), map, 1f);
                    continue;
                }
                switch (Kind)
                {
                    case BlightKind.Knotweed:
                        Blights.WorkKnotweed(c, map, cells.Count >= MaxCells / 2);
                        break;
                    case BlightKind.Rust:
                        Blights.WorkRust(c, map, this);
                        break;
                    case BlightKind.Corruption:
                        Corruption.Spill(c, map, 8, 0.9f);
                        break;
                    case BlightKind.Chill:
                        Blights.WorkChill(c, map);
                        break;
                    case BlightKind.Magma:
                        Blights.WorkMagma(c, map);
                        break;
                }
            }
            if (Kind == BlightKind.Corruption)
            {
                SpawnPass();
            }
        }

        /// <summary>A corruption heart opens small tears in its ground; what comes out attacks anything nearby.</summary>
        private void SpawnPass()
        {
            spawned.RemoveAll(p => p == null || p.Dead || !p.Spawned || p.Map != Map);
            int cap = 1 + cells.Count / 60;
            if (spawned.Count >= cap || !Rand.MTBEventOccurs(weak ? 3f : 1.5f, GenDate.TicksPerDay, GenTicks.TickRareInterval))
            {
                return;
            }
            Pawn p = Blights.MakeBlightSpawn();
            if (p == null)
            {
                // No demon faction or kind (shouldn't happen): the ground convulses instead.
                IntVec3 c = cells.RandomElement();
                GenExplosion.DoExplosion(c, Map, 2.9f, HP_DefOf.HP_SoulBurst, null);
                return;
            }
            IntVec3 cell = cells.InRandomOrder().FirstOrDefault(x => DemonArrival.GoodCell(x, Map));
            if (!cell.IsValid)
            {
                return;
            }
            DemonArrival.Emerge(p, cell, Map, 20);
            p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, forced: true, transitionSilently: true);
            spawned.Add(p);
            Messages.Message("Something has torn its way out of the corrupted ground.", p, MessageTypeDefOf.ThreatSmall);
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            if (!s.NullOrEmpty())
            {
                s += "\n";
            }
            s += "Blighted cells: " + cells.Count + " / " + MaxCells;
            if (weak)
            {
                s += "\nA small outbreak: it will leave no core.";
            }
            return s;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref cells, "blightCells", LookMode.Value);
            Scribe_Values.Look(ref weak, "weak");
            Scribe_Values.Look(ref spreadDebt, "spreadDebt");
            Scribe_Collections.Look(ref spawned, "spawned", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                cells = cells ?? new List<IntVec3>();
                spawned = spawned ?? new List<Pawn>();
                spawned.RemoveAll(p => p == null);
            }
        }

        [DebugAction("Hollow Pawns", "Spawn knotweed heart", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugKnotweed() => DebugSpawn("HP_KnotweedHeart");

        [DebugAction("Hollow Pawns", "Spawn rust heart", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugRust() => DebugSpawn("HP_RustHeart");

        [DebugAction("Hollow Pawns", "Spawn corruption heart", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugCorruption() => DebugSpawn("HP_CorruptionHeart");

        [DebugAction("Hollow Pawns", "Spawn chill heart", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugChill() => DebugSpawn("HP_ChillHeart");

        [DebugAction("Hollow Pawns", "Spawn crystal heart", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugCrystal() => DebugSpawn("HP_CrystalHeart");

        [DebugAction("Hollow Pawns", "Spawn magma heart", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugMagma() => DebugSpawn("HP_MagmaHeart");

        private static void DebugSpawn(string defName)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (d != null && UI.MouseCell().InBounds(Find.CurrentMap))
            {
                GenSpawn.Spawn(ThingMaker.MakeThing(d), UI.MouseCell(), Find.CurrentMap);
            }
        }
    }

    /// <summary>
    /// Every blight on a map: a byte grid per kind (corruption uses its own grid from 4.28), the hearts that are
    /// alive, cells dying back after their heart was killed, the heat sources that push chill back, and the
    /// slow passes for blight gear (rustbloom alloy, living walls). Draws nothing itself: SectionLayer_Blights does.
    /// </summary>
    public class MapComponent_Blights : MapComponent
    {
        private byte[] knotweed;
        private byte[] rust;
        private byte[] chill;

        private List<IntVec3> dying = new List<IntVec3>();
        private List<BlightKind> dyingKind = new List<BlightKind>();

        private readonly List<Building_BlightHeart> hearts = new List<Building_BlightHeart>();
        private readonly List<Thing> heatSources = new List<Thing>();
        private readonly HashSet<IntVec3> dirtySections = new HashSet<IntVec3>();

        public MapComponent_Blights(Map map) : base(map)
        {
        }

        public IReadOnlyList<Building_BlightHeart> Hearts => hearts;

        private byte[] Grid(BlightKind kind)
        {
            int n = map.cellIndices.NumGridCells;
            switch (kind)
            {
                case BlightKind.Knotweed:
                    return knotweed ?? (knotweed = new byte[n]);
                case BlightKind.Rust:
                    return rust ?? (rust = new byte[n]);
                case BlightKind.Chill:
                    return chill ?? (chill = new byte[n]);
                default:
                    return null;
            }
        }

        public bool Has(BlightKind kind, IntVec3 c)
        {
            if (!c.InBounds(map))
            {
                return false;
            }
            if (kind == BlightKind.Corruption)
            {
                return Corruption.At(c, map) >= Blights.CorruptionHeld;
            }
            ThingDef cellDef = Blights.CellThing(kind);
            if (cellDef != null)
            {
                return c.GetFirstThing(map, cellDef) != null;
            }
            return Grid(kind)[map.cellIndices.CellToIndex(c)] > 0;
        }

        public bool Any(IntVec3 c)
        {
            int i = map.cellIndices.CellToIndex(c);
            return Grid(BlightKind.Knotweed)[i] > 0 || Grid(BlightKind.Rust)[i] > 0 || Grid(BlightKind.Chill)[i] > 0;
        }

        public void Set(BlightKind kind, IntVec3 c, bool on)
        {
            if (!c.InBounds(map))
            {
                return;
            }
            if (kind == BlightKind.Corruption)
            {
                if (on)
                {
                    Corruption.For(map)?.Add(c, 120);
                }
                return;
            }
            ThingDef cellDef = Blights.CellThing(kind);
            if (cellDef != null)
            {
                Thing existing = c.GetFirstThing(map, cellDef);
                if (on && existing == null)
                {
                    Blights.SpawnCellThing(kind, cellDef, c, map);
                }
                else if (!on && existing != null)
                {
                    existing.Destroy();
                }
                return;
            }
            byte[] g = Grid(kind);
            int i = map.cellIndices.CellToIndex(c);
            byte v = on ? (byte)255 : (byte)0;
            if (g[i] != v)
            {
                g[i] = v;
                dirtySections.Add(new IntVec3(c.x / 17, 0, c.z / 17));
            }
        }

        public void Register(Building_BlightHeart h)
        {
            if (!hearts.Contains(h))
            {
                hearts.Add(h);
            }
        }

        public void Deregister(Building_BlightHeart h) => hearts.Remove(h);

        /// <summary>Hands a dead heart's cells over to die back a few at a time. Corruption stays: it has to be cleansed.</summary>
        public void Orphan(BlightKind kind, List<IntVec3> cells)
        {
            // Corruption has to be cleansed and crystal mined out: neither dies back by itself.
            if (kind == BlightKind.Corruption || kind == BlightKind.Crystal)
            {
                return;
            }
            foreach (IntVec3 c in cells)
            {
                dying.Add(c);
                dyingKind.Add(kind);
            }
        }

        public override void MapComponentTick()
        {
            int tick = Find.TickManager.TicksGame + map.uniqueID * 13;
            if (tick % GenTicks.TickRareInterval == 0)
            {
                DieBack();
                if (hearts.Any(h => h.Kind == BlightKind.Chill))
                {
                    HeatPass();
                }
            }
            if (tick % GenTicks.TickLongInterval == 0)
            {
                RefreshHeatSources();
                BlightGear.LongPass(map);
            }
        }

        private void DieBack()
        {
            for (int k = 0; k < 10 && dying.Count > 0; k++)
            {
                int i = dying.Count - 1;
                IntVec3 c = dying[i];
                BlightKind kind = dyingKind[i];
                dying.RemoveAt(i);
                dyingKind.RemoveAt(i);
                if (!hearts.Any(h => h.Kind == kind && h.cells.Contains(c)))
                {
                    Set(kind, c, false);
                }
            }
        }

        private void RefreshHeatSources()
        {
            heatSources.Clear();
            foreach (Building b in map.listerBuildings.allBuildingsColonist)
            {
                if (b is Building_Heater || b.TryGetComp<CompHeatPusher>() != null)
                {
                    heatSources.Add(b);
                }
            }
        }

        /// <summary>Heat holds chill back: every lit or powered heat source clears chill in a ring around it.</summary>
        private void HeatPass()
        {
            byte[] g = Grid(BlightKind.Chill);
            for (int i = heatSources.Count - 1; i >= 0; i--)
            {
                Thing t = heatSources[i];
                if (t == null || !t.Spawned || t.Map != map)
                {
                    heatSources.RemoveAt(i);
                    continue;
                }
                float r = Blights.HeatRadius(t);
                if (r <= 0f)
                {
                    continue;
                }
                foreach (IntVec3 c in GenRadial.RadialCellsAround(t.Position, r, true))
                {
                    if (c.InBounds(map) && g[map.cellIndices.CellToIndex(c)] > 0)
                    {
                        Set(BlightKind.Chill, c, false);
                    }
                }
            }
            foreach (Thing fire in map.listerThings.ThingsOfDef(ThingDefOf.Fire))
            {
                foreach (IntVec3 c in GenRadial.RadialCellsAround(fire.Position, 1.9f, true))
                {
                    if (c.InBounds(map) && g[map.cellIndices.CellToIndex(c)] > 0)
                    {
                        Set(BlightKind.Chill, c, false);
                    }
                }
            }
        }

        public override void MapComponentUpdate()
        {
            if (dirtySections.Count == 0)
            {
                return;
            }
            foreach (IntVec3 s in dirtySections)
            {
                BlightDrawing.Regenerate(map, new IntVec3(s.x * 17, 0, s.z * 17));
            }
            dirtySections.Clear();
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            RefreshHeatSources();
        }

        public override void ExposeData()
        {
            byte[] k = Grid(BlightKind.Knotweed);
            byte[] r = Grid(BlightKind.Rust);
            byte[] ch = Grid(BlightKind.Chill);
            DataExposeUtility.LookByteArray(ref k, "blightKnotweed");
            DataExposeUtility.LookByteArray(ref r, "blightRust");
            DataExposeUtility.LookByteArray(ref ch, "blightChill");
            knotweed = k;
            rust = r;
            chill = ch;
            Scribe_Collections.Look(ref dying, "blightDying", LookMode.Value);
            Scribe_Collections.Look(ref dyingKind, "blightDyingKind", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                int n = map.cellIndices.NumGridCells;
                if (knotweed == null || knotweed.Length != n)
                {
                    knotweed = new byte[n];
                }
                if (rust == null || rust.Length != n)
                {
                    rust = new byte[n];
                }
                if (chill == null || chill.Length != n)
                {
                    chill = new byte[n];
                }
                dying = dying ?? new List<IntVec3>();
                dyingKind = dyingKind ?? new List<BlightKind>();
                if (dying.Count != dyingKind.Count)
                {
                    dying.Clear();
                    dyingKind.Clear();
                }
            }
        }
    }

    public static class Blights
    {
        /// <summary>Corruption at or above this counts as held by a corruption heart; cleansed below it, the cell is lost.</summary>
        public const byte CorruptionHeld = 60;

        public static MapComponent_Blights For(Map map) => map?.GetComponent<MapComponent_Blights>();

        public static bool Holds(BlightKind kind, IntVec3 c, Map map) => For(map)?.Has(kind, c) ?? false;

        public static bool Enabled(BlightKind kind)
        {
            HollowPawnsSettings s = HollowPawnsMod.Settings;
            if (s == null)
            {
                return true;
            }
            switch (kind)
            {
                case BlightKind.Knotweed:
                    return s.blightKnotweed;
                case BlightKind.Rust:
                    return s.blightRust;
                case BlightKind.Corruption:
                    return s.blightCorruption;
                case BlightKind.Crystal:
                    return s.blightCrystal;
                case BlightKind.Magma:
                    return s.blightMagma;
                default:
                    return s.blightChill;
            }
        }

        /// <summary>Paved and stone floors: knotweed can't root in them.</summary>
        public static bool Paved(TerrainDef t)
        {
            if (t == null)
            {
                return false;
            }
            string n = t.defName;
            return n.Contains("Paved") || n.Contains("Concrete") || n.Contains("Tile") || n.Contains("Flagstone") || n.Contains("Sterile") || n.Contains("Metal");
        }

        public static bool CanTake(BlightKind kind, IntVec3 c, Map map, bool fromHeart)
        {
            if (!c.InBounds(map) || Holds(kind, c, map))
            {
                return false;
            }
            TerrainDef terrain = c.GetTerrain(map);
            if (terrain == null || terrain.IsWater)
            {
                return false;
            }
            Building edifice = c.GetEdifice(map);
            if (edifice is Building_BlightHeart)
            {
                return fromHeart;
            }
            switch (kind)
            {
                case BlightKind.Knotweed:
                    // Roots in soil and soft floors, never through paving or into walls.
                    return !c.Impassable(map) && !Paved(terrain) && !Fire(c, map);
                case BlightKind.Rust:
                    if (c.Impassable(map))
                    {
                        // Creeps into built walls slowly; never into natural rock.
                        return edifice != null && edifice.def.building != null && !edifice.def.building.isNaturalRock && Rand.Chance(0.15f);
                    }
                    return true;
                case BlightKind.Corruption:
                    return !c.Impassable(map) && !Ghosts.Warded(c, map);
                case BlightKind.Chill:
                    return !c.Impassable(map) && !Warm(c, map);
                case BlightKind.Crystal:
                    // Only open ground under the mountain; never through walls, never onto someone.
                    return UnderMountain(c, map) && !c.Impassable(map) && edifice == null && c.GetFirstPawn(map) == null;
                case BlightKind.Magma:
                    // Open ground under rock (melted walls open up for it: TryMelt); never into natural rock.
                    return UnderRock(c, map) && !c.Impassable(map) && edifice == null && !MagmaCools(c, map);
            }
            return false;
        }

        /// <summary>Lost to its counter: fire for knotweed, heat for chill, cleansing for corruption. Rust has none here.</summary>
        public static bool Cleared(BlightKind kind, IntVec3 c, Map map)
        {
            switch (kind)
            {
                case BlightKind.Knotweed:
                    return Fire(c, map);
                case BlightKind.Chill:
                    return Fire(c, map);
                default:
                    return false;
            }
        }

        private static bool Fire(IntVec3 c, Map map) => c.GetFirstThing(map, ThingDefOf.Fire) != null;

        /// <summary>Under overhead mountain (thick rock roof).</summary>
        public static bool UnderMountain(IntVec3 c, Map map)
        {
            RoofDef roof = c.GetRoof(map);
            return roof != null && roof.isThickRoof;
        }

        /// <summary>Under any natural rock roof, thick or thin.</summary>
        public static bool UnderRock(IntVec3 c, Map map)
        {
            RoofDef roof = c.GetRoof(map);
            return roof != null && roof.isNatural;
        }

        public static bool IsMountainKind(BlightKind k) => k == BlightKind.Crystal || k == BlightKind.Magma;

        /// <summary>The building that is a cell of this blight, for blights that block the way; null for stains.</summary>
        public static ThingDef CellThing(BlightKind kind)
        {
            switch (kind)
            {
                case BlightKind.Crystal:
                    return BlightDefOf.HP_CrystalGrowth;
                case BlightKind.Magma:
                    return BlightDefOf.HP_MagmaFlow;
                default:
                    return null;
            }
        }

        public static void SpawnCellThing(BlightKind kind, ThingDef def, IntVec3 c, Map map)
        {
            if (kind == BlightKind.Magma)
            {
                // Magma destroys what lies in its way and burns whoever stands there.
                List<Thing> things = c.GetThingList(map);
                for (int i = things.Count - 1; i >= 0; i--)
                {
                    Thing t = things[i];
                    if (t is Pawn p)
                    {
                        p.TakeDamage(new DamageInfo(DamageDefOf.Flame, 15f));
                    }
                    else if (t.def.category == ThingCategory.Item || t.def.category == ThingCategory.Plant || t.def.category == ThingCategory.Filth)
                    {
                        t.Destroy();
                    }
                }
            }
            GenSpawn.Spawn(ThingMaker.MakeThing(def), c, map, WipeMode.VanishOrMoveAside);
        }

        /// <summary>Crystal growing into someone encases them instead of taking the cell.</summary>
        public static bool TryEncase(IntVec3 c, Map map)
        {
            if (!c.InBounds(map) || !UnderMountain(c, map))
            {
                return false;
            }
            Pawn p = c.GetFirstPawn(map);
            if (p == null || p.Dead || p.health.hediffSet.HasHediff(BlightDefOf.HP_Encased))
            {
                return false;
            }
            p.health.AddHediff(BlightDefOf.HP_Encased);
            Messages.Message(p.LabelShort + " has been encased in crystal. Get them to a bed and chip them free before it crushes them.", p, MessageTypeDefOf.ThreatSmall);
            return true;
        }

        public static void FreeEncased(Map map)
        {
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                Hediff h = p.health?.hediffSet.GetFirstHediffOfDef(BlightDefOf.HP_Encased);
                if (h != null)
                {
                    p.health.RemoveHediff(h);
                }
            }
        }

        /// <summary>Magma reaching a built wall melts it a bit at a time; once it falls, the magma flows in.</summary>
        public static bool TryMelt(IntVec3 c, Map map)
        {
            if (!c.InBounds(map) || !UnderRock(c, map))
            {
                return false;
            }
            Building b = c.GetEdifice(map);
            if (b == null || b is Building_BlightHeart || b.def == BlightDefOf.HP_MagmaFlow || b.def.building == null
                || b.def.building.isNaturalRock || b.def.building.isResourceRock)
            {
                return false;
            }
            b.TakeDamage(new DamageInfo(DamageDefOf.Flame, 40f));
            FleckMaker.ThrowFireGlow(c.ToVector3Shifted(), map, 1f);
            return true;
        }

        /// <summary>Magma hardens where it's cold: a room below 10°C (coolers, permafrost, a chill blight).</summary>
        public static bool MagmaCools(IntVec3 c, Map map)
        {
            Room room = c.GetRoom(map);
            return room != null && !room.PsychologicallyOutdoors && room.Temperature < 10f;
        }

        public static void WorkMagma(IntVec3 c, Map map)
        {
            Room room = c.GetRoom(map);
            if (room != null && !room.PsychologicallyOutdoors)
            {
                GenTemperature.PushHeat(c, map, 40f);
            }
            IntVec3 adj = c + GenAdj.AdjacentCells.RandomElement();
            if (adj.InBounds(map) && Rand.Chance(0.15f))
            {
                FireUtility.TryStartFireIn(adj, map, 0.4f, null);
            }
        }

        private static bool Warm(IntVec3 c, Map map)
        {
            Room room = c.GetRoom(map);
            return room != null && !room.PsychologicallyOutdoors && room.Temperature > 18f;
        }

        public static float HeatRadius(Thing t)
        {
            if (t is Building_Heater)
            {
                CompPowerTrader power = t.TryGetComp<CompPowerTrader>();
                return power == null || power.PowerOn ? 5.9f : 0f;
            }
            CompHeatPusher pusher = t.TryGetComp<CompHeatPusher>();
            if (pusher == null || !pusher.ShouldPushHeatNow || pusher.Props.heatPerSecond <= 0f)
            {
                return 0f;
            }
            // Torches are small; campfires and braziers bigger.
            return pusher.Props.heatPerSecond >= 15f ? 4.9f : 2.9f;
        }

        public static void WorkKnotweed(IntVec3 c, Map map, bool overgrown)
        {
            Plant plant = c.GetPlant(map);
            if (plant != null && plant.def != BlightDefOf.HP_Knotweed && plant.def != BlightDefOf.HP_TameKnotweed)
            {
                plant.Kill();
                plant = null;
            }
            if (plant == null && c.GetEdifice(map) == null && map.fertilityGrid.FertilityAt(c) > 0f && Rand.Chance(0.4f))
            {
                Plant weed = (Plant)ThingMaker.MakeThing(BlightDefOf.HP_Knotweed);
                weed.Growth = 0.15f;
                GenSpawn.Spawn(weed, c, map);
            }
            if (!overgrown)
            {
                return;
            }
            // An overgrown patch pushes into furniture and cracks the walls around it.
            Building b = c.GetEdifice(map);
            if (b != null && !(b is Building_BlightHeart) && Rand.Chance(0.3f))
            {
                b.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, 4));
            }
            IntVec3 adj = c + GenAdj.CardinalDirections.RandomElement();
            if (adj.InBounds(map))
            {
                Building wall = adj.GetEdifice(map);
                if (wall != null && wall.def.passability == Traversability.Impassable && wall.def.building != null && !wall.def.building.isNaturalRock
                    && !(wall is Building_BlightHeart) && Rand.Chance(0.25f))
                {
                    wall.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, 3));
                }
            }
        }

        public static void WorkRust(IntVec3 c, Map map, Building_BlightHeart heart)
        {
            List<Thing> things = c.GetThingList(map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                Thing t = things[i];
                if (t == heart)
                {
                    continue;
                }
                if (t is Building b && b.def.useHitPoints)
                {
                    bool metal = IsMetal(b);
                    b.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, metal ? 8 : 3));
                }
                else if (t is Pawn p && !p.Dead && Rand.Chance(0.25f))
                {
                    // Rust bites: shallow cuts that can turn.
                    p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 2f));
                }
            }
        }

        public static bool IsMetal(Thing t)
        {
            if (t.Stuff?.stuffProps?.categories != null && t.Stuff.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic))
            {
                return true;
            }
            return t.def.stuffProps?.categories != null && t.def.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic)
                || (t.def.costList != null && t.def.costList.Any(x => x.thingDef == ThingDefOf.Steel || x.thingDef == ThingDefOf.Plasteel));
        }

        public static void WorkChill(IntVec3 c, Map map)
        {
            List<Thing> things = c.GetThingList(map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                Thing t = things[i];
                if (t is Pawn p && !p.Dead)
                {
                    HealthUtility.AdjustSeverity(p, HediffDefOf.Hypothermia, 0.04f);
                }
                else if (t is Plant plant && Rand.Chance(0.3f))
                {
                    plant.Kill();
                }
            }
            Room room = c.GetRoom(map);
            if (room != null && !room.PsychologicallyOutdoors)
            {
                GenTemperature.PushHeat(c, map, -20f);
            }
        }

        /// <summary>A demon for a corruption heart to spit out (with demon blood instead of the xenotype when Biotech is off).</summary>
        public static Pawn MakeBlightSpawn()
        {
            if (HP_DefOf.HP_Demons == null)
            {
                return null;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(Rand.Chance(0.7f) ? "HP_DemonThrall" : "HP_DemonReaver");
            Faction faction = Find.FactionManager.FirstFactionOfDef(HP_DefOf.HP_Demons);
            if (kind == null)
            {
                return null;
            }
            return PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
        }
    }

    /// <summary>Plants a blight heart somewhere away from the edge and away from home.</summary>
    public class IncidentWorker_BlightHeart : IncidentWorker
    {
        private ThingDef Heart => def.GetModExtension<BlightIncidentExtension>()?.heart;

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            ThingDef heart = Heart;
            BlightExtension ext = heart?.GetModExtension<BlightExtension>();
            if (ext == null || !Blights.Enabled(ext.kind) || !(parms.target is Map map))
            {
                return false;
            }
            MapComponent_Blights comp = Blights.For(map);
            if (Blights.IsMountainKind(ext.kind) && DugIn(map) < 10)
            {
                // Only for colonies that have actually dug into the mountain.
                return false;
            }
            return comp != null && !comp.Hearts.Any(h => h.def == heart && !h.weak) && TryFindCell(map, ext.kind, out _);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            BlightKind kind = Heart?.GetModExtension<BlightExtension>()?.kind ?? BlightKind.Knotweed;
            if (Heart == null || !TryFindCell(map, kind, out IntVec3 cell))
            {
                return false;
            }
            Thing heart = GenSpawn.Spawn(ThingMaker.MakeThing(Heart), cell, map);
            FleckMaker.ThrowDustPuff(cell, map, 3f);
            SendStandardLetter(def.letterLabel, def.letterText, def.letterDef, parms, new LookTargets(heart));
            return true;
        }

        /// <summary>Anywhere on the map, edges included, but never within the mod setting's distance (default 25) of a colony building.</summary>
        /// <summary>How many colony buildings sit under overhead mountain.</summary>
        private static int DugIn(Map map) => map.listerBuildings.allBuildingsColonist.Count(b => Blights.UnderMountain(b.Position, map));

        /// <summary>The more of the base is under the mountain, the likelier the mountain blights.</summary>
        public override float BaseChanceThisGame
        {
            get
            {
                float c = base.BaseChanceThisGame;
                BlightKind kind = Heart?.GetModExtension<BlightExtension>()?.kind ?? BlightKind.Knotweed;
                if (!Blights.IsMountainKind(kind) || Find.CurrentMap == null)
                {
                    return c;
                }
                return c * Mathf.Clamp(DugIn(Find.CurrentMap) / 60f, 0.2f, 2f);
            }
        }

        private static bool TryFindCell(Map map, BlightKind kind, out IntVec3 cell)
        {
            int min = HollowPawnsMod.Settings?.blightMinDistance ?? 25;
            int minSq = min * min;
            List<IntVec3> buildings = map.listerBuildings.allBuildingsColonist.Select(b => b.Position).ToList();
            if (Blights.IsMountainKind(kind))
            {
                // Under thick mountain roof, in open ground (dug rooms or natural caves, fogged or not).
                // Same distance from buildings if possible; failing that, at least 10 cells.
                Predicate<IntVec3> under = c => Blights.UnderMountain(c, map) && c.Standable(map) && c.GetEdifice(map) == null;
                int nearSq = 10 * 10;
                return CellFinderLoose.TryFindRandomNotEdgeCellWith(3, c => under(c) && !buildings.Any(b => (b - c).LengthHorizontalSquared < minSq), map, out cell)
                       || CellFinderLoose.TryFindRandomNotEdgeCellWith(3, c => under(c) && !buildings.Any(b => (b - c).LengthHorizontalSquared < nearSq), map, out cell);
            }
            Predicate<IntVec3> open = c => c.Standable(map) && !c.Fogged(map) && !c.Roofed(map) && c.GetEdifice(map) == null && !c.GetTerrain(map).IsWater;
            if (CellFinderLoose.TryFindRandomNotEdgeCellWith(3, c => open(c) && !buildings.Any(b => (b - c).LengthHorizontalSquared < minSq), map, out cell))
            {
                return true;
            }
            // No room that far out (a big base on a small map): fall back to the no-build strip along the map edge,
            // where there can never be colony buildings.
            return CellFinderLoose.TryFindRandomNotEdgeCellWith(3, c => open(c) && c.InNoBuildEdgeArea(map), map, out cell);
        }
    }

    /// <summary>
    /// Draws blight stains over whatever stands on a cell, vanilla or modded walls alike, as one baked mesh per map
    /// section. Rebuilt only when a cell in its section changes. Corruption shows through its own overlay (4.28).
    /// </summary>
    public class SectionLayer_Blights : SectionLayer
    {
        private static Material[] knotweed;
        private static Material[] rust;
        private static Material[] chill;

        public SectionLayer_Blights(Section section) : base(section)
        {
        }

        private static Material[] Mats(string path)
        {
            return new[]
            {
                MaterialPool.MatFrom(path + "A", ShaderDatabase.Transparent),
                MaterialPool.MatFrom(path + "B", ShaderDatabase.Transparent),
            };
        }

        public override void Regenerate()
        {
            ClearSubMeshes(MeshParts.All);
            MapComponent_Blights comp = Blights.For(Map);
            if (comp == null)
            {
                return;
            }
            knotweed = knotweed ?? Mats("Things/Blight/HP_KnotweedStain");
            rust = rust ?? Mats("Things/Blight/HP_RustStain");
            chill = chill ?? Mats("Things/Blight/HP_ChillStain");
            float y = AltitudeLayer.BuildingOnTop.AltitudeFor();
            foreach (IntVec3 c in section.CellRect)
            {
                if (!c.InBounds(Map) || !comp.Any(c))
                {
                    continue;
                }
                int hash = c.GetHashCode();
                float rot = (hash & 3) * 90f;
                Vector3 centre = c.ToVector3Shifted();
                centre.y = y;
                if (comp.Has(BlightKind.Rust, c))
                {
                    Printer_Plane.PrintPlane(this, centre, new Vector2(1.15f, 1.15f), rust[(hash >> 2) & 1], rot);
                }
                if (comp.Has(BlightKind.Knotweed, c))
                {
                    centre.y += 0.001f;
                    Printer_Plane.PrintPlane(this, centre, new Vector2(1.15f, 1.15f), knotweed[(hash >> 3) & 1], rot);
                }
                if (comp.Has(BlightKind.Chill, c))
                {
                    centre.y += 0.001f;
                    Printer_Plane.PrintPlane(this, centre, new Vector2(1.15f, 1.15f), chill[(hash >> 4) & 1], rot);
                }
            }
            FinalizeMesh(MeshParts.All);
        }
    }

    /// <summary>Rebuilds the blight layer of one map section, found by reflection so it works whether or not the game exposes it.</summary>
    public static class BlightDrawing
    {
        private static readonly System.Reflection.MethodInfo SectionAt = AccessTools.Method(typeof(MapDrawer), "SectionAt", new[] { typeof(IntVec3) });
        private static readonly System.Reflection.MethodInfo GetLayer = AccessTools.Method(typeof(Section), "GetLayer", new[] { typeof(Type) });
        private static readonly System.Reflection.FieldInfo Layers = AccessTools.Field(typeof(Section), "layers");

        public static void Regenerate(Map map, IntVec3 cell)
        {
            if (map?.mapDrawer == null || !cell.InBounds(map) || SectionAt == null)
            {
                return;
            }
            if (!(SectionAt.Invoke(map.mapDrawer, new object[] { cell }) is Section section))
            {
                return;
            }
            SectionLayer layer = GetLayer?.Invoke(section, new object[] { typeof(SectionLayer_Blights) }) as SectionLayer;
            if (layer == null && Layers?.GetValue(section) is List<SectionLayer> layers)
            {
                layer = layers.FirstOrDefault(l => l is SectionLayer_Blights);
            }
            layer?.Regenerate();
        }
    }

    [DefOf]
    public static class BlightDefOf
    {
        public static ThingDef HP_Knotweed;
        public static ThingDef HP_TameKnotweed;
        public static ThingDef HP_RustAlloy;
        public static ThingDef HP_LivingWall;
        public static ThingDef HP_ContainmentChamber;
        public static ThingDef HP_ContainmentDesk;
        public static ThingDef HP_FieldPylon;
        public static ThingDef HP_CoreComputer;
        public static JobDef HP_StudyCore;
        public static HediffDef HP_Rooted;
        public static HediffDef HP_Encased;
        public static ThingDef HP_CrystalGrowth;
        public static ThingDef HP_MagmaFlow;

        static BlightDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(BlightDefOf));
        }
    }
}
