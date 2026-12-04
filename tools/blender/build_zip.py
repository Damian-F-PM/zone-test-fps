# Pakuje dodatek do instalacji w Blenderze (Preferencje → Get Extensions → ▾ → Install from Disk).
# Użycie: python tools/blender/build_zip.py  → tools/blender/dist/strefa_cad-<wersja>.zip
import os
import re
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "strefa_cad")
version = re.search(r'^version = "(.+)"', open(os.path.join(SRC, "blender_manifest.toml"), encoding="utf-8").read(), re.M).group(1)
os.makedirs(os.path.join(HERE, "dist"), exist_ok=True)
out = os.path.join(HERE, "dist", f"strefa_cad-{version}.zip")
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for name in sorted(os.listdir(SRC)):
        if name.endswith((".py", ".toml")):
            z.write(os.path.join(SRC, name), name)  # manifest w katalogu głównym archiwum
print(out)
