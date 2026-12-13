"""Nethermost boot splash: the title's logo (TitleLogo.cs: Cinzel Decorative Bold in hud_logo.gdshader's gold metal, a black
drop, a soft gold glow, the ◆ between fading hairlines) centred on a transparent canvas the window's shape (1600×900,
drawn at 2×); project.godot's boot_splash/bg_color fills behind it. Run: python3 art/splash/make_splash.py game/splash.png
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(HERE, "../../game/Assets/Fonts/CinzelDecorative-Bold.ttf")
OUT = sys.argv[1]

SCALE = 2                       # drawn at 2× for high-density screens; the splash scales it to the window
W, H = 1600 * SCALE, 900 * SCALE
# TitleLogo's numbers at its FullSize (112 at the 1280×800 reference), here at the 1600×900 viewport (×900/800)
K = 900 / 800 * SCALE
SIZE = round(112 * K)
TRACKING = 0.04
DROP = 3 * K
GLOW_REACH, GLOW_TALL = 48 * K, 0.5
GLOW_ALPHA, GLOW_MID_AT, GLOW_MID_ALPHA = 0.17, 0.55, 0.17 * 0.4
RULE_GAP, RULE_LENGTH, RULE_SPACE, PIP = 18 * K, 158 * K, 14 * K, 17 * K
LINE = 1 * SCALE

GOLD = np.array([0.96, 0.82, 0.48])      # HudTheme.GoldAccent
IVORY = np.array([1.0, 0.97, 0.82])
BRONZE = np.array([0.52, 0.29, 0.10])
BRONZE_MID = np.array([0.56, 0.43, 0.24])  # HudTheme.BronzeMid


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


font = ImageFont.truetype(FONT, SIZE)
ascent, descent = font.getmetrics()
spacing = round(TRACKING * SIZE)
word = "Nethermost"
advances = [font.getlength(c) + spacing for c in word]
box_w, box_h = sum(advances), ascent + descent
left = (W - box_w) / 2
em_top_in_line = (ascent + descent - SIZE) / 2
rule_y_in_logo = box_h - em_top_in_line + RULE_GAP  # TitleLogo: the gap is from the em box's foot
logo_h = rule_y_in_logo + PIP
line_top = (H - logo_h) / 2
em_top, em_bottom = line_top + em_top_in_line, line_top + em_top_in_line + SIZE


def letters(dy=0.0):
    m = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(m)
    x = left
    for c, adv in zip(word, advances):
        d.text((x, line_top + dy), c, font=font, fill=255, anchor="la")
        x += adv
    return np.asarray(m, dtype=np.float32) / 255.0


ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
rgb = np.zeros((H, W, 3), np.float32)
alpha = np.zeros((H, W), np.float32)


def over(color, a):
    global rgb, alpha
    a = np.clip(a, 0, 1)
    out_a = a + alpha * (1 - a)
    safe = np.where(out_a > 0, out_a, 1)[..., None]
    rgb = (np.broadcast_to(color, rgb.shape) * a[..., None] + rgb * (alpha * (1 - a))[..., None]) / safe
    alpha = out_a


# the glow: a radial ellipse over the word's box and its reach
cx, cy = W / 2, line_top + box_h / 2
rx, ry = box_w / 2 + GLOW_REACH, box_h / 2 + GLOW_REACH * GLOW_TALL
r = np.sqrt(((xs - cx) / rx) ** 2 + ((ys - cy) / ry) ** 2)
glow = np.interp(r, [0, GLOW_MID_AT, 1], [GLOW_ALPHA, GLOW_MID_ALPHA, 0])
over(GOLD, glow)

# the black drop
over(np.zeros(3), letters(round(DROP)))

# the gold metal (hud_logo.gdshader)
mask = letters()
p_y = (ys - em_top) / (em_bottom - em_top)
p_x = (xs - left) / (em_bottom - em_top)
h = (p_y + 0.026 * np.sin(3.2 * p_x))[..., None]
c = GOLD + (IVORY - GOLD) * smooth(0.12, 0.42, h)
c = c + (BRONZE - c) * smooth(0.36, 0.61, h)
c = c + (GOLD - c) * smooth(0.61, 0.88, h)
lip = SCALE  # the shader steps one atlas pixel
dx, dy = int(round(0.65 * lip)), int(round(1.15 * lip))
above = np.roll(np.roll(mask, dy, 0), dx, 1)
below = np.roll(np.roll(mask, -dy, 0), -dx, 1)
c = c + (IVORY - c) * (1 - above)[..., None]
c = c * (0.62 + 0.38 * below)[..., None]
rgb = rgb * (1 - mask[..., None]) + c * mask[..., None]
alpha = mask + alpha * (1 - mask)

# the ◆ between two hairlines fading outwards
ry_ = line_top + rule_y_in_logo + PIP / 2
pip_half = PIP * 0.32
dist = np.abs(xs - W / 2)
inner = pip_half + RULE_SPACE
on_line = np.clip(1 - np.abs(ys - ry_) / (LINE / 2 + 0.5), 0, 1)
fade = np.clip((inner + RULE_LENGTH - dist) / RULE_LENGTH, 0, 1) * (dist >= inner)
over(BRONZE_MID, on_line * fade)
over(GOLD, np.clip((pip_half - (dist + np.abs(ys - ry_))) / 1.5, 0, 1))

img = np.dstack([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)])
Image.fromarray((img * 255).astype(np.uint8), "RGBA").save(OUT, optimize=True)
print(OUT)
