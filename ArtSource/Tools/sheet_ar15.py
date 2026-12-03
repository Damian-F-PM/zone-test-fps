"""Plansza komponentów AR-15 z osobnych podglądów (ArtSource/Gear/AR15/*.png) - dla Blendera bez PIL.
Uruchom: python sheet_ar15.py <katalog ArtSource/Gear>"""
import os, sys
from PIL import Image, ImageDraw, ImageFont


def sheet(rows, out, label_h=22):
    """Wiersze [(tytuł, [ścieżki])] w jedną planszę PNG z podpisami (jak psx_common.sheet)."""
    font = ImageFont.load_default()
    for path in ('C:/Windows/Fonts/arial.ttf', '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'):
        if os.path.exists(path):
            font = ImageFont.truetype(path, 15)
            break
    imgs = [[Image.open(p).convert('RGB') for p in ps] for _, ps in rows]
    w = max(sum(i.width for i in r) for r in imgs)
    h = sum(max(i.height for i in r) + label_h for r in imgs)
    img = Image.new('RGB', (w, h), (255, 255, 255))
    dr = ImageDraw.Draw(img)
    y = 0
    for (title, _), r in zip(rows, imgs):
        dr.text((6, y + 4), title, fill=(0, 0, 0), font=font)
        x = 0
        for i in r:
            img.paste(i, (x, y + label_h))
            x += i.width
        y += max(i.height for i in r) + label_h
    img.save(out)


GEAR = sys.argv[1]
ROWS = [
    ('Komory i rączki przeładowania', ['AR15_Lower', 'AR15_Upper_A1', 'AR15_Upper_A2', 'AR15_Upper_Flattop', 'AR15_ChargingHandle', 'AR15_ChargingHandle_Ext']),
    ('Lufy i podstawa muszki', ['AR15_Barrel_115', 'AR15_Barrel_145', 'AR15_Barrel_20', 'AR15_FrontSightBase']),
    ('Łoża', ['AR15_Handguard_Carbine', 'AR15_Handguard_Triangle', 'AR15_Handguard_Rifle', 'AR15_Handguard_RIS']),
    ('Rury bufora, kolby, chwyty', ['AR15_BufferTube_Carbine', 'AR15_BufferTube_Rifle', 'AR15_Stock_A2', 'AR15_Stock_CAR15', 'AR15_Stock_M4', 'AR15_Grip_A1', 'AR15_Grip_A2']),
    ('Urządzenia wylotowe', ['AR15_Muzzle_A2', 'AR15_Muzzle_Moderator', 'Muzzle_Brake', 'Suppressor_556']),
    ('Celowniki, chwyt przedni, magazynki', ['AR15_Sight_CarryHandle', 'AR15_Sight_RedDot', 'AR15_Sight_BUIS', 'AR15_Foregrip', 'Mag_STANAG30', 'Mag_STANAG20']),
]
sheet([(t, [os.path.join(GEAR, 'AR15', n + '.png') for n in names]) for t, names in ROWS], os.path.join(GEAR, 'Weapons_AR15_Parts.png'))
print('ok')
