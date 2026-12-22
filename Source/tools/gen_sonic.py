"""Sonic instruments (ROADMAP 4.38).

Usage:  python3 Source/tools/gen_sonic.py

One row per instrument in INSTRUMENTS; writes, for each, its resonance hediff, its sonic damage def,
its note projectile, its shot sound and the weapon, plus the CE note and CE patch:
  Defs/HP_SonicInstruments.xml
  Mods/CombatExtended/Defs/HP_CE_SonicNotes.xml
  Mods/CombatExtended/Patches/HP_CE_SonicInstruments.xml
Never hand-edit those files: change the table and re-run. Shared pieces (protection stat, ear layer,
earplugs, ear defenders, the rupture wound) live in Defs/HP_Sonic.xml; the behaviour is Sonic.cs.
"""
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

# key: freq (resonance label), chain (body part defs, last = finale), build (resonance per hit),
# pulse (rupture damage per second at severity 1), break_chance (mental break per pulse once
# severity >= 0.5, None for none), filth (blood on the finale), finale (mote text), stage_cap
# (extra capacity hit while it rings), tint (note colour), weapon stats, cost, description.
INSTRUMENTS = [
    dict(key="Piccolo", label="resonant piccolo", freq="high", chain=["Ear", "Eye", "Brain"],
         build=0.15, pulse=6, break_chance=None, filth=0, finale="Shattered", stage_cap=None,
         tint=(240, 160, 240), range=22.9, warmup=1.0, cooldown=1.2, mass=0.3, work=18000,
         acc=(0.90, 0.85, 0.70, 0.45), cost={"Silver": 60, "HP_SoulEssence": 4}, ce_bulk=1, ce_range=20,
         tech="Industrial", crafting=6,
         eats="first their ears go, then their eyes, then their brain",
         desc="A silver piccolo bored out and lined with soul essence until every note it plays hangs in the air and won't leave."),
    dict(key="Violin", label="resonant violin", freq="upper", chain=["Brain"],
         build=0.13, pulse=2.5, break_chance=0.08, filth=0, finale="Unstrung", stage_cap=("Consciousness", -0.2),
         tint=(255, 220, 120), range=24.9, warmup=1.2, cooldown=1.3, mass=0.5, work=22000,
         acc=(0.85, 0.85, 0.75, 0.55), cost={"WoodLog": 30, "Silver": 20, "HP_SoulEssence": 5}, ce_bulk=2, ce_range=22,
         tech="Industrial", crafting=7,
         eats="it saws at their nerves until their mind gives way and they break, then it takes the brain",
         desc="A violin strung with gut cured in soul essence. It doesn't play a tune so much as a nerve."),
    dict(key="Guitar", label="resonant guitar", freq="mid", chain=["Lung"],
         build=0.15, pulse=6, break_chance=None, filth=2, finale="Breathless", stage_cap=("Breathing", -0.2),
         tint=(255, 140, 90), range=20.9, warmup=1.1, cooldown=1.2, mass=2.5, work=20000,
         acc=(0.85, 0.80, 0.65, 0.40), cost={"WoodLog": 40, "Steel": 20, "HP_SoulEssence": 5}, ce_bulk=6, ce_range=18,
         tech="Industrial", crafting=6,
         eats="the chord settles in their chest and tears their lungs apart",
         desc="A steel-strung guitar with a soul-lined body. Every chord carries further than it should and lands in the chest."),
    dict(key="Drums", label="resonant war drum", freq="low", chain=["Heart"],
         build=0.2, pulse=4, break_chance=None, filth=2, finale="Stopped", stage_cap=("BloodPumping", -0.2),
         tint=(230, 70, 70), range=17.9, warmup=1.4, cooldown=1.0, mass=6, work=24000,
         cone=35, acc=(0.80, 0.75, 0.60, 0.35), cost={"WoodLog": 50, "Leather_Plain": 30, "HP_SoulEssence": 6}, ce_bulk=12, ce_range=16,
         tech="Industrial", crafting=6,
         eats="the beat drags their heart out of rhythm until it stops",
         desc="A deep war drum skinned with soul-cured hide. Its beat gets into the blood and the heart starts following it."),
    dict(key="Tuba", label="resonant tuba", freq="subsonic", chain=["Skull", "Head"],
         build=0.12, pulse=8, break_chance=None, filth=8, finale="Burst", stage_cap=("Consciousness", -0.15),
         tint=(140, 120, 255), range=14.9, warmup=1.8, cooldown=1.6, mass=9, work=30000,
         cone=28, acc=(0.85, 0.75, 0.50, 0.25), cost={"Steel": 60, "Silver": 40, "HP_SoulEssence": 8}, ce_bulk=16, ce_range=13,
         tech="Industrial", crafting=8,
         eats="the pressure builds inside their skull until it cracks, and then their head bursts",
         desc="A brass tuba coiled around a core of soul essence. Its lowest note is below hearing and goes straight into the bone."),
    dict(key="Trombone", label="resonant trombone", freq="sliding", chain=["Ear", "Brain"],
         build=0.25, pulse=5, break_chance=None, filth=0, finale="Wah wah", stage_cap=("Moving", -0.3),
         tint=(255, 200, 80), range=39.9, warmup=2.4, cooldown=2.0, mass=4, work=26000,
         acc=(0.60, 0.75, 0.85, 0.85), cost={"Steel": 50, "Silver": 30, "HP_SoulEssence": 6}, ce_bulk=10, ce_range=38,
         tech="Industrial", crafting=7, kill_sound=True,
         eats="the slide finds the note that sits in their inner ear: they stagger, slow and fall over, then the brain goes",
         desc="A brass trombone with a slide that never quite stops moving. It's the band's marksman: slow to aim, and heard from further away than anything else on the field."),
]


def fmt(x):
    return ("%.3f" % x).rstrip("0").rstrip(".")


def vanilla(i):
    k, lab, col = i["key"], i["label"], "(%d, %d, %d)" % i["tint"]
    chain = "\n".join("          <li>%s</li>" % c for c in i["chain"])
    extra = ""
    if i["break_chance"]:
        extra += "\n        <mentalBreakChance>%s</mentalBreakChance>\n        <mentalState>Wander_Psychotic</mentalState>" % fmt(i["break_chance"])
    if i.get("kill_sound"):
        extra += "\n        <killSound>HP_Kill_%s</killSound>" % k
    if i["filth"]:
        extra += "\n        <finaleFilth>%d</finaleFilth>" % i["filth"]
    cap2 = ""
    cap3 = ""
    if i["stage_cap"]:
        c, v = i["stage_cap"]
        cap2 = "\n          <li>\n            <capacity>%s</capacity>\n            <offset>%s</offset>\n          </li>" % (c, fmt(v / 2))
        cap3 = "\n          <li>\n            <capacity>%s</capacity>\n            <offset>%s</offset>\n          </li>" % (c, fmt(v))
    cost = "\n".join("      <%s>%d</%s>" % (a, n, a) for a, n in i["cost"].items())
    a = i["acc"]
    # The big instruments push a wall of sound: hostiles this many degrees either side of the target are hit too.
    cone = "\n        <coneAngle>%d</coneAngle>" % i["cone"] if i.get("cone") else ""
    kill_def = ""
    if i.get("kill_sound"):
        kill_def = f"""
  <SoundDef>
    <defName>HP_Kill_{k}</defName>
    <context>MapOnly</context>
    <maxSimultaneous>2</maxSimultaneous>
    <subSounds>
      <li>
        <grains>
          <li Class="AudioGrain_Clip">
            <clipPath>HP/{k}Kill</clipPath>
          </li>
        </grains>
        <volumeRange>34~38</volumeRange>
        <distRange>20~60</distRange>
      </li>
    </subSounds>
  </SoundDef>
"""
    return f"""
  <!-- ===== {lab} ({i['freq']}: {', '.join(i['chain'])}) ===== -->

  <HediffDef>
    <defName>HP_Resonance_{k}</defName>
    <hediffClass>HediffWithComps</hediffClass>
    <label>{i['freq']} resonance</label>
    <description>A note from a {lab} has taken hold inside them and keeps ringing louder. While someone keeps playing at them, {i['eats']}. It fades if the playing stops.</description>
    <defaultLabelColor>{tuple(round(c / 255, 2) for c in i['tint'])}</defaultLabelColor>
    <isBad>true</isBad>
    <initialSeverity>0.001</initialSeverity>
    <maxSeverity>3</maxSeverity>
    <everCurableByItem>false</everCurableByItem>
    <comps>
      <li Class="HollowPawns.HediffCompProperties_Resonance">
        <chain>
{chain}
        </chain>
        <damagePerPulse>{fmt(i['pulse'])}</damagePerPulse>
        <finaleText>{i['finale']}</finaleText>{extra}
      </li>
    </comps>
    <stages>
      <li>
        <label>ringing</label>
        <painOffset>0.05</painOffset>
      </li>
      <li>
        <minSeverity>0.5</minSeverity>
        <label>shrieking</label>
        <painOffset>0.15</painOffset>
        <capMods>
          <li>
            <capacity>Consciousness</capacity>
            <offset>-0.1</offset>
          </li>{cap2}
        </capMods>
      </li>
      <li>
        <minSeverity>1.2</minSeverity>
        <label>unbearable</label>
        <painOffset>0.3</painOffset>
        <capMods>
          <li>
            <capacity>Moving</capacity>
            <offset>-0.15</offset>
          </li>{cap3}
        </capMods>
      </li>
    </stages>
  </HediffDef>

  <DamageDef>
    <defName>HP_Sonic_{k}</defName>
    <label>{i['freq']} note</label>
    <workerClass>HollowPawns.DamageWorker_Sonic</workerClass>
    <externalViolence>true</externalViolence>
    <isRanged>true</isRanged>
    <harmsHealth>false</harmsHealth>
    <makesBlood>false</makesBlood>
    <deathMessage>{{0}} was shaken apart by a {lab}.</deathMessage>
    <defaultDamage>1</defaultDamage>
    <modExtensions>
      <li Class="HollowPawns.SonicExtension">
        <resonance>HP_Resonance_{k}</resonance>
        <buildPerHit>{fmt(i['build'])}</buildPerHit>{cone}
      </li>
    </modExtensions>
  </DamageDef>

  <ThingDef ParentName="BaseBullet">
    <defName>HP_Note_{k}</defName>
    <label>{i['freq']} note</label>
    <graphicData>
      <texPath>Things/Projectile/HP_SonicNote</texPath>
      <graphicClass>Graphic_Single</graphicClass>
      <shaderType>TransparentPostLight</shaderType>
      <color>{col}</color>
      <drawSize>(0.9, 0.9)</drawSize>
    </graphicData>
    <projectile>
      <damageDef>HP_Sonic_{k}</damageDef>
      <damageAmountBase>1</damageAmountBase>
      <stoppingPower>0</stoppingPower>
      <speed>70</speed>
    </projectile>
  </ThingDef>

  <SoundDef>
    <defName>HP_Shot_{k}</defName>
    <context>MapOnly</context>
    <maxSimultaneous>4</maxSimultaneous>
    <subSounds>
      <li>
        <grains>
          <li Class="AudioGrain_Clip">
            <clipPath>HP/{k}</clipPath>
          </li>
        </grains>
        <volumeRange>30~38</volumeRange>
        <pitchRange>0.94~1.08</pitchRange>
        <distRange>15~45</distRange>
      </li>
    </subSounds>
  </SoundDef>

{kill_def}
  <ThingDef ParentName="BaseHumanMakeableGun">
    <defName>HP_{k}</defName>
    <label>{lab}</label>
    <description>{i['desc']} Played at someone, the note takes hold inside them and keeps ringing louder: {i['eats']}. Armour does nothing.\\n\\nThe better the instrument and the better the player's Artistic skill, the faster it works. In the hands of a true master a legendary one kills with a single note. Anyone deaf before the first note is immune; earplugs and ear defenders slow it down.</description>
    <graphicData>
      <texPath>Things/Item/Equipment/HP_{k}</texPath>
      <graphicClass>Graphic_Single</graphicClass>
    </graphicData>
    <soundInteract>Interact_Rifle</soundInteract>
    <techLevel>{i['tech']}</techLevel>
    <weaponTags Inherit="False">
      <li>HP_SonicWeapon</li>
    </weaponTags>
    <tradeTags Inherit="False">
      <li>HP_SoulWeapon</li>
    </tradeTags>
    <statBases>
      <WorkToMake>{i['work']}</WorkToMake>
      <Mass>{fmt(i['mass'])}</Mass>
      <AccuracyTouch>{a[0]:.2f}</AccuracyTouch>
      <AccuracyShort>{a[1]:.2f}</AccuracyShort>
      <AccuracyMedium>{a[2]:.2f}</AccuracyMedium>
      <AccuracyLong>{a[3]:.2f}</AccuracyLong>
      <RangedWeapon_Cooldown>{fmt(i['cooldown'])}</RangedWeapon_Cooldown>
    </statBases>
    <costList>
{cost}
    </costList>
    <recipeMaker>
      <researchPrerequisite>HP_SoulWeaponry</researchPrerequisite>
      <skillRequirements>
        <Crafting>{i['crafting']}</Crafting>
      </skillRequirements>
      <recipeUsers Inherit="False">
        <li>FueledSmithy</li>
        <li>ElectricSmithy</li>
      </recipeUsers>
    </recipeMaker>
    <verbs>
      <li>
        <verbClass>Verb_Shoot</verbClass>
        <hasStandardCommand>true</hasStandardCommand>
        <defaultProjectile>HP_Note_{k}</defaultProjectile>
        <warmupTime>{fmt(i['warmup'])}</warmupTime>
        <range>{fmt(i['range'])}</range>
        <burstShotCount>1</burstShotCount>
        <soundCast>HP_Shot_{k}</soundCast>
        <muzzleFlashScale>0</muzzleFlashScale>
      </li>
    </verbs>
    <tools>
      <li>
        <label>body</label>
        <capacities><li>Blunt</li></capacities>
        <power>{fmt(4 + i['mass'])}</power>
        <cooldownTime>1.8</cooldownTime>
      </li>
    </tools>
  </ThingDef>
"""


def ce_note(i):
    k = i["key"]
    return f"""
  <ThingDef ParentName="BaseBulletCE">
    <defName>HP_CE_Note_{k}</defName>
    <label>{i['freq']} note</label>
    <graphicData>
      <texPath>Things/Projectile/HP_SonicNote</texPath>
      <graphicClass>Graphic_Single</graphicClass>
      <shaderType>TransparentPostLight</shaderType>
      <color>({i['tint'][0]}, {i['tint'][1]}, {i['tint'][2]})</color>
      <drawSize>(0.9, 0.9)</drawSize>
    </graphicData>
    <projectile Class="CombatExtended.ProjectilePropertiesCE">
      <damageDef>HP_Sonic_{k}</damageDef>
      <damageAmountBase>1</damageAmountBase>
      <speed>70</speed>
      <armorPenetrationSharp>0</armorPenetrationSharp>
      <armorPenetrationBlunt>0</armorPenetrationBlunt>
    </projectile>
  </ThingDef>
"""


def ce_patch(i):
    k = i["key"]
    cost = "\n".join("      <%s>%d</%s>" % (a, n, a) for a, n in i["cost"].items())
    return f"""
  <!-- {i['label']}: no AmmoUser, so it never needs reloading. -->
  <Operation Class="CombatExtended.PatchOperationMakeGunCECompatible">
    <defName>HP_{k}</defName>
    <statBases>
      <Mass>{fmt(i['mass'])}</Mass>
      <RangedWeapon_Cooldown>{fmt(i['cooldown'] * 0.7)}</RangedWeapon_Cooldown>
      <SightsEfficiency>0.8</SightsEfficiency>
      <ShotSpread>0.1</ShotSpread>
      <SwayFactor>{fmt(1 + i['mass'] / 6)}</SwayFactor>
      <Bulk>{i['ce_bulk']}</Bulk>
      <WorkToMake>{i['work']}</WorkToMake>
    </statBases>
    <costList>
{cost}
    </costList>
    <Properties>
      <verbClass>CombatExtended.Verb_ShootCE</verbClass>
      <hasStandardCommand>true</hasStandardCommand>
      <defaultProjectile>HP_CE_Note_{k}</defaultProjectile>
      <warmupTime>{fmt(i['warmup'])}</warmupTime>
      <range>{i['ce_range']}</range>
      <soundCast>HP_Shot_{k}</soundCast>
      <muzzleFlashScale>0</muzzleFlashScale>
    </Properties>
    <FireModes />
    <weaponTags>
      <li>HP_SonicWeapon</li>
    </weaponTags>
    <researchPrerequisite>HP_SoulWeaponry</researchPrerequisite>
  </Operation>

  <Operation Class="PatchOperationReplace">
    <xpath>Defs/ThingDef[defName="HP_{k}"]/tools</xpath>
    <value>
      <tools>
        <li Class="CombatExtended.ToolCE">
          <label>body</label>
          <capacities>
            <li>Blunt</li>
          </capacities>
          <power>{fmt(3 + i['mass'])}</power>
          <cooldownTime>1.6</cooldownTime>
          <armorPenetrationBlunt>{fmt(0.5 + i['mass'] / 4)}</armorPenetrationBlunt>
        </li>
      </tools>
    </value>
  </Operation>
"""


HEAD = '<?xml version="1.0" encoding="utf-8"?>\n<%s>\n\n  <!-- GENERATED by Source/tools/gen_sonic.py: edit the table there, not this file. -->\n'


def write(rel, root, body):
    path = os.path.join(ROOT, rel)
    with open(path, "w", encoding="utf-8") as f:
        f.write(HEAD % root + body + "\n</%s>\n" % root)
    print("wrote", rel)


if __name__ == "__main__":
    write("Defs/HP_SonicInstruments.xml", "Defs", "".join(vanilla(i) for i in INSTRUMENTS))
    write("Mods/CombatExtended/Defs/HP_CE_SonicNotes.xml", "Defs", "".join(ce_note(i) for i in INSTRUMENTS))
    write("Mods/CombatExtended/Patches/HP_CE_SonicInstruments.xml", "Patch", "".join(ce_patch(i) for i in INSTRUMENTS))
