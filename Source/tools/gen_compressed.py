"""Þjappa: compressed material tiers (ROADMAP 4.39).

Usage:  python3 Source/tools/gen_compressed.py <RimWorld Data dir>

Clones each base material from the game's own XML into tiers II-IV (100 of one tier = 1 of the next),
and writes the compress and decompress recipes for the Þjappa compactor. Output:
Defs/HP_Compressed.xml. Never hand-edit that file: change the tables here and re-run.

Per tier above the base (k = 1, 2, 3):
  - market value and mass x100^k (a unit really is 100^k of the base: no free money, no free hauling);
  - stuff armour powers x1.5^k, sharp/blunt damage multipliers x1.4^k, hit point factor x2^k
    (buffed 5 Dec 2026: tier IV has to feel worth a million steel);
  - never deep-drilled, never generated (commonality 0), never stocked by traders (Sellable only),
    never smeltable (so looted or scrapped tier gear can't be smelted into a fortune).
"""
import copy
import os
import sys
import xml.etree.ElementTree as ET

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Defs", "HP_Compressed.xml")

RATIO = 100
ARMOUR = 1.5      # per tier, compounding
DAMAGE = 1.4
HITPOINTS = 2.0
TIERS = [2, 3, 4]
NUMERALS = {2: "II", 3: "III", 4: "IV"}

# base defName -> per-tier tint (r, g, b) applied to the item and to things made from it
BASES = {
    "Steel": {2: (150, 165, 190), 3: (105, 110, 150), 4: (90, 70, 120)},
    "Plasteel": {2: (170, 215, 225), 3: (120, 180, 210), 4: (110, 130, 200)},
    "WoodLog": {2: (190, 160, 125), 3: (150, 115, 85), 4: (110, 80, 60)},
    "Cloth": {2: (215, 215, 230), 3: (185, 185, 215), 4: (160, 150, 205)},
}

ARMOUR_STATS = ["StuffPower_Armor_Sharp", "StuffPower_Armor_Blunt", "StuffPower_Armor_Heat"]
DAMAGE_STATS = ["SharpDamageMultiplier", "BluntDamageMultiplier"]
DROP_TAGS = ["deepCommonality", "deepCountPerPortion", "deepLumpSizeRange", "allowedArchonexusCount",
             "tradeTags", "thingSetMakerTags", "smeltProducts", "butcherProducts"]

RESEARCH = {2: "HP_Compression", 3: "HP_DeepCompression", 4: "HP_DeepCompression"}
WORK = {2: 600, 3: 1800, 4: 5400}


def defname(base, tier):
    return base if tier == 1 else "HP_%s_%s" % (base, NUMERALS[tier])


def fmt(x):
    return ("%.4f" % x).rstrip("0").rstrip(".")


def load_bases(data):
    found = {}
    for d, _, files in os.walk(data):
        for f in files:
            if not f.endswith(".xml"):
                continue
            try:
                root = ET.parse(os.path.join(d, f)).getroot()
            except ET.ParseError:
                continue
            for el in root.findall("ThingDef"):
                dn = el.findtext("defName")
                if dn in BASES:
                    found[dn] = el
    missing = set(BASES) - set(found)
    if missing:
        sys.exit("not found in game data: %s" % ", ".join(sorted(missing)))
    return found


def set_text(parent, tag, text):
    el = parent.find(tag)
    if el is None:
        el = ET.SubElement(parent, tag)
    el.text = text
    return el


def scale(parent, tag, factor):
    el = parent.find(tag)
    if el is not None and el.text:
        el.text = fmt(float(el.text) * factor)


def make_tier(src, base, tier):
    k = tier - 1
    el = copy.deepcopy(src)
    for tag in DROP_TAGS:
        for x in el.findall(tag):
            el.remove(x)
    label = src.findtext("label")
    set_text(el, "defName", defname(base, tier))
    set_text(el, "label", "%s %s" % (label, NUMERALS[tier]))
    set_text(el, "description", "%s, compressed %s: one unit holds %s %s. Things made from it are tougher and hit harder. "
             "Made and broken back down at a Þjappa compactor." % (label.capitalize(), {1: "once", 2: "twice", 3: "three times"}[k],
                                                                  "{:,}".format(RATIO ** k), label))
    gd = el.find("graphicData")
    if gd is not None:
        set_text(gd, "color", "(%d, %d, %d)" % BASES[base][tier])
    sb = el.find("statBases")
    if sb is not None:
        scale(sb, "MarketValue", RATIO ** k)
        scale(sb, "Mass", RATIO ** k)
        for s in ARMOUR_STATS:
            scale(sb, s, ARMOUR ** k)
        for s in DAMAGE_STATS:
            scale(sb, s, DAMAGE ** k)
    set_text(el, "smeltable", "false")
    set_text(el, "tradeability", "Sellable")
    set_text(el, "generateCommonality", "0")
    sp = el.find("stuffProps")
    if sp is not None:
        set_text(sp, "commonality", "0")
        set_text(sp, "color", "(%d, %d, %d)" % BASES[base][tier])
        set_text(sp, "canSuggestUseDefaultStuff", "false")
        sf = sp.find("statFactors")
        if sf is None:
            sf = ET.SubElement(sp, "statFactors")
        if sf.find("MaxHitPoints") is None:
            # an absent factor means x1 (cloth): add it so the tier bonus still applies
            ET.SubElement(sf, "MaxHitPoints").text = "1"
        scale(sf, "MaxHitPoints", HITPOINTS ** k)
    return el


def recipe(defn, label, desc, job, src, src_count, product, product_count, tier):
    r = ET.Element("RecipeDef")
    ET.SubElement(r, "defName").text = defn
    ET.SubElement(r, "label").text = label
    ET.SubElement(r, "description").text = desc
    ET.SubElement(r, "jobString").text = job
    ET.SubElement(r, "workAmount").text = str(WORK[tier])
    ET.SubElement(r, "workSpeedStat").text = "GeneralLaborSpeed"
    ET.SubElement(r, "effectWorking").text = "Smith"
    ET.SubElement(r, "soundWorking").text = "Recipe_Smith"
    ing = ET.SubElement(ET.SubElement(r, "ingredients"), "li")
    ET.SubElement(ET.SubElement(ET.SubElement(ing, "filter"), "thingDefs"), "li").text = src
    ET.SubElement(ing, "count").text = str(src_count)
    ET.SubElement(ET.SubElement(ET.SubElement(r, "fixedIngredientFilter"), "thingDefs"), "li").text = src
    ET.SubElement(ET.SubElement(r, "products"), product).text = str(product_count)
    ET.SubElement(ET.SubElement(r, "recipeUsers"), "li").text = "HP_Compactor"
    ET.SubElement(r, "researchPrerequisite").text = RESEARCH[tier]
    return r


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    bases = load_bases(sys.argv[1])
    root = ET.Element("Defs")
    root.append(ET.Comment(" GENERATED by Source/tools/gen_compressed.py from the game's own defs: edit the tables there, not this file. "))
    for base in BASES:
        src = bases[base]
        label = src.findtext("label")
        root.append(ET.Comment(" ===== %s ===== " % label))
        for tier in TIERS:
            root.append(make_tier(src, base, tier))
        for tier in TIERS:
            lo, hi = defname(base, tier - 1), defname(base, tier)
            lo_label = label if tier == 2 else "%s %s" % (label, NUMERALS[tier - 1])
            hi_label = "%s %s" % (label, NUMERALS[tier])
            root.append(recipe("HP_Compress_%s_%s" % (base, NUMERALS[tier]), "compress %s into %s" % (lo_label, hi_label),
                               "Press %d %s into one %s." % (RATIO, lo_label, hi_label), "Compressing %s." % lo_label,
                               lo, RATIO, hi, 1, tier))
            root.append(recipe("HP_Decompress_%s_%s" % (base, NUMERALS[tier]), "break %s into %s" % (hi_label, lo_label),
                               "Break one %s back down into %d %s." % (hi_label, RATIO, lo_label), "Breaking down %s." % hi_label,
                               hi, 1, lo, RATIO, tier))
    ET.indent(root, "  ")
    with open(OUT, "w", encoding="utf-8") as f:
        f.write('<?xml version="1.0" encoding="utf-8"?>\n')
        f.write(ET.tostring(root, encoding="unicode"))
        f.write("\n")
    print("wrote", os.path.relpath(OUT, ROOT))


if __name__ == "__main__":
    main()
