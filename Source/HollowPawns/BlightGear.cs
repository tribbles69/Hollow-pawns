using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace HollowPawns
{
    /// <summary>What studied cores unlock (4.40) and the slow passes that run them.</summary>
    public static class BlightGear
    {
        /// <summary>
        /// Every long tick, from MapComponent_Blights: rustbloom alloy eats metal stored next to it, and living
        /// walls regrow. Walks only those two defs' lists.
        /// </summary>
        public static void LongPass(Map map)
        {
            if (BlightDefOf.HP_RustAlloy != null)
            {
                foreach (Thing alloy in map.listerThings.ThingsOfDef(BlightDefOf.HP_RustAlloy).ToList())
                {
                    if (!alloy.Spawned)
                    {
                        continue;
                    }
                    foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(alloy))
                    {
                        if (!c.InBounds(map))
                        {
                            continue;
                        }
                        List<Thing> things = c.GetThingList(map);
                        for (int i = things.Count - 1; i >= 0; i--)
                        {
                            Thing t = things[i];
                            if (t.def.category == ThingCategory.Item && t.def != BlightDefOf.HP_RustAlloy && t.def.useHitPoints && Blights.IsMetal(t))
                            {
                                t.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, 1));
                            }
                        }
                    }
                }
            }
            if (BlightDefOf.HP_LivingWall != null)
            {
                foreach (Thing wall in map.listerThings.ThingsOfDef(BlightDefOf.HP_LivingWall))
                {
                    if (wall.HitPoints < wall.MaxHitPoints && !wall.IsBurning())
                    {
                        wall.HitPoints = Mathf.Min(wall.MaxHitPoints, wall.HitPoints + Mathf.CeilToInt(wall.MaxHitPoints * 0.1f));
                    }
                }
            }
        }
    }

    /// <summary>Corrosive hits: a normal wound, and everything the target wears is eaten a little.</summary>
    public class DamageWorker_Corrode : DamageWorker_AddInjury
    {
        public override DamageResult Apply(DamageInfo dinfo, Thing thing)
        {
            DamageResult result = base.Apply(dinfo, thing);
            if (thing is Pawn p && p.apparel != null)
            {
                foreach (Apparel a in p.apparel.WornApparel.ToList())
                {
                    a.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, Mathf.Max(2f, dinfo.Amount * 0.6f)));
                }
            }
            else if (thing is Building b && Blights.IsMetal(b))
            {
                b.TakeDamage(new DamageInfo(DamageDefOf.Deterioration, dinfo.Amount));
            }
            return result;
        }
    }

    /// <summary>Snare vines: a trap floor that roots whoever springs it in place for a while. Stays after springing.</summary>
    public class Building_SnareVines : Building_Trap
    {
        protected override void SpringSub(Pawn p)
        {
            if (p == null)
            {
                return;
            }
            p.health.AddHediff(BlightDefOf.HP_Rooted);
            FleckMaker.ThrowDustPuff(Position, Map, 1f);
        }
    }

    public class CompProperties_WeepingIdol : CompProperties
    {
        /// <summary>Days per soul essence it drips.</summary>
        public float daysPerEssence = 2f;

        /// <summary>Corruption spilled around it each rare tick.</summary>
        public int spill = 3;

        public float radius = 3.9f;

        public CompProperties_WeepingIdol()
        {
            compClass = typeof(CompWeepingIdol);
        }
    }

    /// <summary>The weeping idol: power with no fuel (its power comp), a slow drip of soul essence, and corruption all round it.</summary>
    public class CompWeepingIdol : ThingComp
    {
        private int ticks;

        public CompProperties_WeepingIdol Props => (CompProperties_WeepingIdol)props;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned)
            {
                return;
            }
            Corruption.Spill(parent.Position, parent.Map, Props.spill, Props.radius);
            ticks += GenTicks.TickRareInterval;
            if (ticks >= Props.daysPerEssence * GenDate.TicksPerDay)
            {
                ticks = 0;
                Thing e = ThingMaker.MakeThing(HP_DefOf.HP_SoulEssence);
                GenPlace.TryPlaceThing(e, parent.Position, parent.Map, ThingPlaceMode.Near);
            }
        }

        public override string CompInspectStringExtra() =>
            "Next tear of essence in " + ((Props.daysPerEssence * GenDate.TicksPerDay - ticks) / (float)GenDate.TicksPerDay).ToString("0.0") + " days.";

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref ticks, "idolTicks");
        }
    }
}
