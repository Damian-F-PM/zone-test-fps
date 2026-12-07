# Składa narzędzie rzutów do jednego folderu: dist/rzuty/ (instalacja.html z zakładką + pliki do Blendera).
# Użycie: python tools/rzuty/build.py  → tools/rzuty/dist/rzuty/
import html
import os
import shutil
import urllib.parse

TU = os.path.dirname(os.path.abspath(__file__))
CEL = os.path.join(TU, "dist", "rzuty")

kod = open(os.path.join(TU, "rzuty.js"), encoding="utf-8").read()
# bez komentarzy w całych liniach (krótsza zakładka); nowe linie zostają, więc komentarze na końcu linii nie szkodzą
kod = "\n".join(l for l in kod.splitlines() if not l.strip().startswith("//"))
zakladka = "javascript:" + urllib.parse.quote(kod, safe="")

strona = open(os.path.join(TU, "instalacja_szablon.html"), encoding="utf-8").read()
strona = strona.replace("{{ZAKLADKA}}", html.escape(zakladka, quote=True))

os.makedirs(CEL, exist_ok=True)
with open(os.path.join(CEL, "instalacja.html"), "w", encoding="utf-8") as f:
    f.write(strona)
for n in ("zrob_rzutnie.bat", "zrob_rzutnie.py", "znajdz_blender.ps1", "rzuty.js", "README.md"):
    shutil.copy2(os.path.join(TU, n), os.path.join(CEL, n))
print(CEL)
