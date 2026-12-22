using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace HollowPawns
{
    // ===================== Sonic weapons (ROADMAP 4.38) =====================
    // A sonic hit does no wound. It adds resonance (one hediff per frequency) to the target; while
    // someone keeps playing at them, the resonance pulses once a second and tears through that
    // frequency's chain of body parts. Armour is never consulted. Quality and the player's Artistic
    // skill set how fast it builds; a Legendary instrument in the hands of an Artistic 20 player
    // finishes the chain at once. Deaf before the first note = immune. Earplugs and ear defenders
    // cut the buildup through the HP_SonicProtection stat.

    /// <summary>On a sonic DamageDef: which resonance it builds and how much per hit, before modifiers.</summary>
    public class SonicExtension : DefModExtension
    {
        public HediffDef resonance;
        /// <summary>Resonance per hit at Normal quality with an Artistic 8 player and no protection.</summary>
        public float buildPerHit = 0.15f;
        /// <summary>Artistic experience the player gets per hit.</summary>
        public float artisticXpPerHit = 25f;
        /// <summary>Half-angle in degrees of the wall of sound behind the note: hostiles inside it are struck too. 0: only the target.</summary>
        public float coneAngle;
        /// <summary>How hard the rest of the cone is hit, against the target.</summary>
        public float coneFactor = 0.5f;
    }

    /// <summary>The impact: adds resonance and nothing else. Never touches armour, never hurts buildings.</summary>
    public class DamageWorker_Sonic : DamageWorker
    {
        public override DamageResult Apply(DamageInfo dinfo, Thing victim)
        {
            DamageResult result = new DamageResult();
            if (victim is Pawn pawn && !pawn.Dead)
            {
                SonicExtension ext = def.GetModExtension<SonicExtension>();
                if (ext?.resonance != null)
                {
                    SonicUtility.Strike(pawn, dinfo.Instigator as Pawn, ext);
                    if (ext.coneAngle > 0f && dinfo.Instigator != null && dinfo.Instigator.Spawned && victim.Spawned)
                    {
                        SonicUtility.Cone(dinfo.Instigator, victim.Position, ext, victim.Position.DistanceTo(dinfo.Instigator.Position) + 3f, pawn);
                    }
                }
            }
            return result;
        }
    }

    public static class SonicUtility
    {
        public static readonly Color SonicTextColor = new Color(0.95f, 0.6f, 0.95f);

        /// <summary>How much faster each quality builds resonance than Normal.</summary>
        public static float QualityFactor(QualityCategory q)
        {
            switch (q)
            {
                case QualityCategory.Awful: return 0.2f;
                case QualityCategory.Poor: return 0.5f;
                case QualityCategory.Normal: return 1f;
                case QualityCategory.Good: return 1.4f;
                case QualityCategory.Excellent: return 2f;
                case QualityCategory.Masterwork: return 3f;
                case QualityCategory.Legendary: return 4.5f;
                default: return 1f;
            }
        }

        /// <summary>0.4 at Artistic 0, 0.88 at 8, 1.6 at 20. Non-humans play at Artistic 5.</summary>
        public static float SkillFactor(int artistic) => 0.4f + 0.06f * artistic;

        // ---------- harmonics: a band is worse than its parts ----------

        /// <summary>Who has been playing at whom lately: victim ID → player ID → tick. Forgotten after five seconds.</summary>
        private static readonly Dictionary<int, Dictionary<int, int>> playing = new Dictionary<int, Dictionary<int, int>>();

        public const int HarmonyTicks = 300;

        /// <summary>Each extra player on the same target adds 35% to everyone's note.</summary>
        private static float Harmony(Pawn victim, Pawn player)
        {
            if (player == null)
            {
                return 1f;
            }
            int now = Find.TickManager.TicksGame;
            if (playing.Count > 200)
            {
                playing.Clear();
            }
            if (!playing.TryGetValue(victim.thingIDNumber, out Dictionary<int, int> band))
            {
                playing[victim.thingIDNumber] = band = new Dictionary<int, int>();
            }
            band[player.thingIDNumber] = now;
            int n = 0;
            foreach (int tick in band.Values)
            {
                if (now - tick <= HarmonyTicks && now >= tick)
                {
                    n++;
                }
            }
            return 1f + 0.35f * (n - 1);
        }

        private static readonly List<Pawn> coneHits = new List<Pawn>();

        /// <summary>Strikes every hostile in a cone from the player through a cell. Walls stop it.</summary>
        public static void Cone(Thing from, IntVec3 through, SonicExtension ext, float range, Pawn except = null, float factor = -1f)
        {
            Map map = from.Map;
            float angle = (through - from.Position).AngleFlat;
            coneHits.Clear();
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (p != except && p != from && !p.Dead && p.HostileTo(from) && p.Position.InHorDistOf(from.Position, range)
                    && Mathf.Abs(Mathf.DeltaAngle(angle, (p.Position - from.Position).AngleFlat)) <= (ext.coneAngle > 0f ? ext.coneAngle : 25f)
                    && GenSight.LineOfSight(from.Position, p.Position, map))
                {
                    coneHits.Add(p);
                }
            }
            foreach (Pawn p in coneHits)
            {
                Strike(p, from as Pawn, ext, factor > 0f ? factor : ext.coneFactor);
            }
            coneHits.Clear();
        }

        public static void Strike(Pawn victim, Pawn player, SonicExtension ext, float factor = 1f)
        {
            Hediff resonance = victim.health.hediffSet.GetFirstHediffOfDef(ext.resonance);
            // Resonance can't take hold in someone who can't hear the opening note. Once it has,
            // losing the ears doesn't save them.
            if (resonance == null && victim.health.capacities.GetLevel(PawnCapacityDefOf.Hearing) <= 0.05f)
            {
                if (victim.Spawned)
                {
                    MoteMaker.ThrowText(victim.DrawPos, victim.Map, "Deaf", SonicTextColor);
                }
                return;
            }

            QualityCategory quality = QualityCategory.Normal;
            if (player?.equipment?.Primary != null)
            {
                player.equipment.Primary.TryGetQuality(out quality);
            }
            int artistic = player?.skills?.GetSkill(SkillDefOf.Artistic) is SkillRecord skill && !skill.TotallyDisabled ? skill.Level : 5;
            if (player?.skills != null)
            {
                player.skills.Learn(SkillDefOf.Artistic, ext.artisticXpPerHit);
            }

            HediffComp_Resonance comp;
            if (resonance == null)
            {
                resonance = HediffMaker.MakeHediff(ext.resonance, victim);
                resonance.Severity = 0.001f;
                victim.health.AddHediff(resonance);
            }
            comp = resonance.TryGetComp<HediffComp_Resonance>();
            if (comp == null)
            {
                return;
            }
            comp.Hit(player);

            if (factor >= 1f && quality == QualityCategory.Legendary && artistic >= 20)
            {
                comp.Finale();
                return;
            }

            float protection = Mathf.Clamp01(victim.GetStatValue(HP_DefOf.HP_SonicProtection));
            float build = ext.buildPerHit * QualityFactor(quality) * SkillFactor(artistic) * (1f - protection) * factor * Harmony(victim, player);
            resonance.Severity = Mathf.Min(resonance.Severity + build, resonance.def.maxSeverity);
        }
    }

    /// <summary>
    /// The chain this frequency eats, in order, and how hard it bites. The last part is the finale:
    /// what a Legendary player takes at once (brain for the piccolo, head for the tuba).
    /// </summary>
    public class HediffCompProperties_Resonance : HediffCompProperties
    {
        public List<BodyPartDef> chain = new List<BodyPartDef>();
        /// <summary>Rupture damage per one-second pulse at severity 1.</summary>
        public float damagePerPulse = 6f;
        /// <summary>Severity lost per second once nobody is playing at them.</summary>
        public float fadePerSecond = 0.15f;
        /// <summary>Ticks after the last hit before it starts to fade.</summary>
        public int holdTicks = 150;
        /// <summary>Blood sprayed when the finale part goes (the tuba's head burst).</summary>
        public int finaleFilth = 0;
        public string finaleText = "Shattered";
        /// <summary>Chance per pulse, once severity reaches 0.5, of driving them into mentalState (the violin).</summary>
        public float mentalBreakChance = 0f;
        public MentalStateDef mentalState;
        /// <summary>Played where they fall when this resonance kills them (the trombone's "wah wah wah wahhh").</summary>
        public SoundDef killSound;

        public HediffCompProperties_Resonance()
        {
            compClass = typeof(HediffComp_Resonance);
        }
    }

    public class HediffComp_Resonance : HediffComp
    {
        private Pawn player;
        private int lastHitTick = -99999;

        private HediffCompProperties_Resonance Props => (HediffCompProperties_Resonance)props;

        public void Hit(Pawn by)
        {
            if (by != null)
            {
                player = by;
            }
            lastHitTick = Find.TickManager.TicksGame;
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (!Pawn.IsHashIntervalTick(60, delta) || Pawn.Dead)
            {
                return;
            }
            if (Find.TickManager.TicksGame - lastHitTick > Props.holdTicks)
            {
                // Nobody's playing: it fades, and the tracker removes it at zero.
                severityAdjustment -= Props.fadePerSecond;
                return;
            }
            if (Props.mentalState != null && parent.Severity >= 0.5f && !Pawn.InMentalState && !Pawn.Downed
                && Rand.Chance(Props.mentalBreakChance))
            {
                Pawn.mindState?.mentalStateHandler?.TryStartMentalState(Props.mentalState, "the " + parent.def.label);
            }
            BodyPartRecord part = NextPart();
            if (part == null)
            {
                return;
            }
            float amount = Props.damagePerPulse * parent.Severity;
            if (amount >= 0.5f)
            {
                Rupture(part, amount);
            }
        }

        /// <summary>The first part of the chain the pawn still has. Null once the chain is eaten.</summary>
        private BodyPartRecord NextPart()
        {
            foreach (BodyPartDef def in Props.chain)
            {
                foreach (BodyPartRecord part in Pawn.health.hediffSet.GetNotMissingParts())
                {
                    if (part.def == def)
                    {
                        return part;
                    }
                }
            }
            return null;
        }

        private void Rupture(BodyPartRecord part, float amount)
        {
            DamageInfo dinfo = new DamageInfo(HP_DefOf.HP_SonicRupture, amount, 999f, -1f, player, part);
            Map map = Pawn.MapHeld;
            IntVec3 pos = Pawn.PositionHeld;
            bool wasDead = Pawn.Dead;
            Pawn.TakeDamage(dinfo);
            if (!wasDead && Pawn.Dead && Props.killSound != null && map != null)
            {
                Props.killSound.PlayOneShot(new TargetInfo(pos, map));
            }
        }

        /// <summary>The last part of the chain goes at once.</summary>
        public void Finale()
        {
            if (Props.chain.NullOrEmpty())
            {
                return;
            }
            BodyPartDef last = Props.chain[Props.chain.Count - 1];
            BodyPartRecord part = null;
            foreach (BodyPartRecord p in Pawn.health.hediffSet.GetNotMissingParts())
            {
                if (p.def == last)
                {
                    part = p;
                    break;
                }
            }
            if (part == null)
            {
                return;
            }
            Map map = Pawn.MapHeld;
            IntVec3 pos = Pawn.PositionHeld;
            if (Pawn.Spawned)
            {
                MoteMaker.ThrowText(Pawn.DrawPos, map, Props.finaleText, SonicUtility.SonicTextColor);
            }
            Rupture(part, 9999f);
            if (Pawn.Dead && map != null && SoulUtility.HasSoul(Pawn))
            {
                // Taken apart so completely that the soul comes loose with everything else.
                SoulUtility.ReapDead(Pawn);
                Corruption.Spill(pos, map, 15, 1.9f);
            }
            if (map != null && Props.finaleFilth > 0 && Pawn.RaceProps.BloodDef != null)
            {
                FilthMaker.TryMakeFilth(pos, map, Pawn.RaceProps.BloodDef, Props.finaleFilth);
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref player, "player");
            Scribe_Values.Look(ref lastHitTick, "lastHitTick", -99999);
        }
    }

    // ----------------------- The rest of the band -----------------------

    public class CompProperties_SonicScream : CompProperties_AbilityEffect
    {
        public DamageDef note;
        public float range = 13.9f;
        /// <summary>One scream is worth this many ordinary notes.</summary>
        public float strength = 3f;

        public CompProperties_SonicScream()
        {
            compClass = typeof(CompAbilityEffect_SonicScream);
        }
    }

    /// <summary>The resonant throat: one breath, everyone in front.</summary>
    public class CompAbilityEffect_SonicScream : CompAbilityEffect
    {
        private CompProperties_SonicScream Scream => (CompProperties_SonicScream)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            SonicExtension ext = Scream.note?.GetModExtension<SonicExtension>();
            if (ext != null)
            {
                FleckMaker.ThrowLightningGlow(caster.DrawPos, caster.Map, 1.5f);
                SonicUtility.Cone(caster, target.Cell, ext, Scream.range, null, Scream.strength);
            }
        }
    }

    /// <summary>
    /// Holy water in a shell (4.34). Cleanses the ground it lands on, burns demons, ghosts and anyone deep in corruption,
    /// and gets everyone else wet.
    /// </summary>
    public class DamageWorker_Holy : DamageWorker
    {
        public override void ExplosionStart(Explosion explosion, List<IntVec3> cellsToAffect)
        {
            base.ExplosionStart(explosion, cellsToAffect);
            Corruption.Spill(explosion.Position, explosion.Map, -160, explosion.radius + 1f);
        }

        public override DamageResult Apply(DamageInfo dinfo, Thing victim)
        {
            var result = new DamageResult();
            if (!(victim is Pawn p) || p.Dead)
            {
                return result;
            }
            float taint = SoulUtility.IsCorrupted(p) || Ghosts.IsGhost(p) || Gnosis.IsRuler(p) ? 1f
                : p.health.hediffSet.GetFirstHediffOfDef(HP_DefOf.HP_SoulCorruption)?.Severity ?? 0f;
            if (taint >= 0.4f)
            {
                p.TakeDamage(new DamageInfo(DamageDefOf.Burn, dinfo.Amount * taint, 999f, -1f, dinfo.Instigator));
                p.stances?.stunner?.StunFor(120, dinfo.Instigator, false);
            }
            if (!p.Dead)
            {
                Corruption.Cleanse(p, 0.15f);
            }
            return result;
        }
    }
}
