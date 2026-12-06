"""Pull the blight art (4.40, Higgsfield) into the mod.

Generated 6 Dec 2026 as four sprite sheets (the fourth for the mountain blights), sliced and keyed, packed into one zip on Higgsfield's file storage:
  Textures/Things/Building: the four hearts, containment chamber, desk, pylon, analysis bank, permafrost,
    weeping idol, living wall, snare vines
  Textures/Things/Item: the four cores, rustbloom alloy, knotweed shoots; Equipment: rust caster, cryo rifle,
    frost grenades
  Textures/Things/Projectile/HP_FrostGrenade, Textures/Things/Plant/HP_Knotweed and HP_TameKnotweed
  Mountain blights: HP_CrystalHeart, HP_MagmaHeart, HP_CrystalGrowth, HP_MagmaFlow, HP_CrystalLamp,
    HP_GeothermalTap (Building); HP_CrystalCore, HP_MagmaCore, HP_CrystalShards (Item)

Until this runs, the repo carries flat placeholder sprites (gen_blight_textures.py) under the same names; the
blight stain overlays are drawn by that script and aren't in the zip. Run from anywhere:
python Source/tools/fetch_blight_art.py
It checks the zip's hash, overwrites the placeholder PNGs and swaps each placeholder .wav for the .ogg.
Commit the result.
"""
import hashlib
import io
import os
import sys
import urllib.request
import zipfile

URL = "https://d2ol7oe51mr4n9.cloudfront.net/user_3LvvG7LFkCqxoLayPAS5HuAf6k9/22310984-de24-4763-bd9b-27297c0d5306.zip"
SHA256 = "e0c9252e0e9d0eec1b6781593332aaab27dce9f2f01675e91e07ec9f130460c2"
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def main():
    data = urllib.request.urlopen(URL, timeout=60).read()
    digest = hashlib.sha256(data).hexdigest()
    if digest != SHA256:
        sys.exit("Hash mismatch: got %s, expected %s. Not touching anything." % (digest, SHA256))
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        for name in z.namelist():
            if name.endswith("/"):
                continue
            target = os.path.join(ROOT, *name.split("/"))
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with open(target, "wb") as f:
                f.write(z.read(name))
            print("wrote", name)
            if name.endswith(".ogg"):
                wav = target[:-4] + ".wav"
                if os.path.exists(wav):
                    os.remove(wav)
                    print("removed placeholder", os.path.relpath(wav, ROOT))


if __name__ == "__main__":
    main()
