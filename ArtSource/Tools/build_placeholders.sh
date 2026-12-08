#!/usr/bin/env bash
# Przebudowa wszystkich placeholderów z Blendera (ciało, plecaki, ubrania i kamizelki, narzędzia) i ich podglądów.
# Użycie:  ArtSource/Tools/build_placeholders.sh [python_z_bpy]
#   python_z_bpy: interpreter z modułem bpy (domyślnie: python3), np. venv z `pip install bpy` (Python 3.11).
#   Z Blenderem zamiast modułu: BLENDER=/ścieżka/blender ArtSource/Tools/build_placeholders.sh
# Wynik: FBX w Assets/Strefa/Art/..., pliki .blend i podglądy PNG w ArtSource/.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
TOOLS="$ROOT/ArtSource/Tools"
PY="${1:-python3}"
BODY="$ROOT/ArtSource/Characters/BaseBody_Fitted.blend"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

run() {  # run <skrypt> <argumenty...>
  if [ -n "${BLENDER:-}" ]; then "$BLENDER" -b --factory-startup -P "$TOOLS/$1" -- "${@:2}"
  else "$PY" -I "$TOOLS/$1" "${@:2}"; fi
}

# Ciało gracza z MPFB (MakeHuman, CC0) na szkielecie manekina: BaseBody.fbx i BaseBody_Fitted.blend.
run fit_mpfb_body.py "$ROOT/ArtSource/Characters/MPFB_Body.blend" "$TMP/body"
cp "$TMP/body/BaseBody.fbx" "$ROOT/Assets/Strefa/Art/Characters/BaseBody/BaseBody.fbx"
cp "$TMP/body/BaseBody_Fitted.blend" "$BODY"

# Ubrania i kamizelki (skórowane na szkielecie BaseBody).
run make_wearables.py "$BODY" "$ROOT/Assets/Strefa/Art/Characters/Wearables" "$ROOT/ArtSource/Characters"
run preview_wearables.py "$ROOT/ArtSource/Characters/Wearables.blend" "$ROOT/ArtSource/Characters/Wearables_Preview.png"

# Plecaki (sztywne, pivot = kość Chest); szelki prowadzone po ciele.
run make_backpacks.py "$TMP/packs" "$BODY"
cp "$TMP"/packs/Backpack_*.fbx "$ROOT/Assets/Strefa/Art/Gear/Backpacks/"
cp "$TMP/packs/Backpacks.blend" "$ROOT/ArtSource/Gear/Backpacks.blend"
run preview_gear.py "$ROOT/ArtSource/Gear/Backpacks.blend" "$ROOT/ArtSource/Characters/Wearables.blend" "$ROOT/ArtSource/Gear/Backpacks_Preview.png"

# Narzędzia (pivot = chwyt w dłoni, narzędzie wzdłuż +Z).
run make_tools.py "$ROOT/Assets/Strefa/Art/Gear/Tools" "$TMP/tools"
cp "$TMP/tools/Tools.blend" "$ROOT/ArtSource/Gear/Tools.blend"
cp "$TMP/tools/Tools_Preview.png" "$ROOT/ArtSource/Gear/Tools_Preview.png"

rm -rf "$ROOT/ArtSource/Characters/_tmp_preview" "$ROOT/ArtSource/Gear/_tmp_preview"
echo "Gotowe. W Unity: Strefa → Zbuduj scenę testową (przepina ubrania na manekina i zapisuje prefaby w Generated/Wearables)."
