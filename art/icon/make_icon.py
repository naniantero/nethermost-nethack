"""Nethermost app icon variants: the logo's N (Cinzel Decorative Bold) in the logo's gold metal (hud_logo.gdshader).
Picked 2026-12-12: A (A-plain.png) is game/icon.png. Run: python3 art/icon/make_icon.py <out dir>
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

import os
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/Assets/Fonts/CinzelDecorative-Bold.ttf")
S = 1024
OUT = sys.argv[1]

GOLD = np.array([0.96, 0.82, 0.48])
IVORY = np.array([1.0, 0.97, 0.82])
BRONZE = np.array([0.52, 0.29, 0.10])
BRONZE_MID = (0.56, 0.43, 0.24)
BG = np.array([0.065, 0.052, 0.042])
DEEP = np.array([0.03, 0.024, 0.018])


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def fit(width, ch="N", font=FONT):
    l, t, r, b = ImageFont.truetype(font, 1000).getbbox(ch)
    return int(1000 * width / (r - l))


def glyph_mask(ch, size, center, font=FONT):
    f = ImageFont.truetype(font, size)
    m = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(m)
    l, t, r, b = d.textbbox((0, 0), ch, font=f)
    x = center[0] - (l + r) / 2
    y = center[1] - (t + b) / 2
    d.text((x, y), ch, font=f, fill=255)
    return np.asarray(m, dtype=np.float32) / 255.0, (y + t, y + b), (x + l, x + r)


def metal(mask, top, bottom, left, right, lip):
    """The logo shader: vertical gold-ivory-bronze-gold, a catch light on each stroke's upper lip."""
    ys, xs = np.mgrid[0:S, 0:S].astype(np.float32)
    em = bottom - top
    px = (xs - left) / em
    h = (ys - top) / em + 0.026 * np.sin(3.2 * px)
    h = h[..., None]
    c = GOLD + (IVORY - GOLD) * smooth(0.12, 0.42, h)
    c = c + (BRONZE - c) * smooth(0.36, 0.61, h)
    c = c + (GOLD - c) * smooth(0.61, 0.88, h)
    dx, dy = int(round(0.65 * lip)), int(round(1.15 * lip))
    above = np.roll(np.roll(mask, dy, 0), dx, 1)
    below = np.roll(np.roll(mask, -dy, 0), -dx, 1)
    c = c + (IVORY - c) * (1 - above)[..., None]
    c = c * (0.62 + 0.38 * below)[..., None]
    return c


def radial(center, radius):
    ys, xs = np.mgrid[0:S, 0:S].astype(np.float32)
    d = np.sqrt((xs - center[0]) ** 2 + (ys - center[1]) ** 2) / radius
    return np.clip(d, 0, 1)


def blur(a, r):
    im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r)), dtype=np.float32) / 255.0


def over(base, color, alpha):
    a = np.clip(alpha, 0, 1)[..., None]
    return base * (1 - a) + np.asarray(color) * a


def background(vignette=True):
    img = np.ones((S, S, 3), np.float32) * BG
    if vignette:
        d = radial((S / 2, S * 0.46), S * 0.75)
        img = img * (1 - d[..., None]) + DEEP * d[..., None]
    return img


def letter(img, size, center, glow=0.20, glow_r=70, drop=14, lip=5):
    mask, (top, bottom), (left, right) = glyph_mask("N", size, center)
    img = over(img, GOLD, blur(mask, glow_r) * glow * 2.2)
    shadow = np.roll(mask, drop, 0)
    img = over(img, (0, 0, 0), blur(shadow, 6) * 0.9)
    # the em box the shader spans: the letter's own height, as the cap height
    img = over(img, 0, 0) if False else img
    m = metal(mask, top, bottom, left, right, lip)
    return img * (1 - mask[..., None]) + m * mask[..., None], (top, bottom)


def hairlines(img, y, half, gap, pip, thick=3):
    ys, xs = np.mgrid[0:S, 0:S].astype(np.float32)
    cx = S / 2
    on_y = np.clip(1 - np.abs(ys - y) / (thick / 2), 0, 1)
    dist = np.abs(xs - cx)
    fade = np.clip(1 - (dist - gap) / half, 0, 1) * (dist > gap)
    img = over(img, BRONZE_MID, on_y * fade)
    # the ◆
    dia = np.clip((pip - (np.abs(xs - cx) + np.abs(ys - y))) / 1.5, 0, 1)
    return over(img, GOLD, dia)


def frame(img, inset, width, radius):
    m = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(m)
    d.rounded_rectangle([inset, inset, S - inset, S - inset], radius=radius, outline=255, width=width)
    outer = np.asarray(m, dtype=np.float32) / 255.0
    m2 = Image.new("L", (S, S), 0)
    ImageDraw.Draw(m2).rounded_rectangle([inset + width + 10, inset + width + 10, S - inset - width - 10, S - inset - width - 10],
                                         radius=max(0, radius - width - 10), outline=255, width=2)
    inner = np.asarray(m2, dtype=np.float32) / 255.0
    ys = np.mgrid[0:S, 0:S][0].astype(np.float32) / S
    bronze = np.array(BRONZE_MID)[None, None] * (1.25 - 0.55 * ys[..., None])
    img = img * (1 - outer[..., None]) + np.clip(bronze, 0, 1) * outer[..., None]
    return over(img, BRONZE_MID, inner * 0.7)


def save(img, name):
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGB").save(f"{OUT}/{name}.png")


# A: the N alone, big, on obsidian
img, _ = letter(background(), fit(0.80 * S), (S / 2, S / 2))
save(img, "A-plain")

# B: the N over the logo's ◆ hairlines
img, (top, bottom) = letter(background(), fit(0.72 * S), (S / 2, S / 2 - 50))
img = hairlines(img, bottom + 90, 300, 50, 26)
save(img, "B-hairlines")

# C: the N in a bronze frame
img, _ = letter(background(), fit(0.86 * S), (S / 2, S / 2), lip=4)
img = frame(img, 150, 12, 90)
save(img, "C-frame")

# D: the N lit from a pit of glow below (descent)
bg = background(vignette=False)
d = radial((S / 2, S * 1.05), S * 0.85)
bg = over(bg, BRONZE, (1 - d) ** 2 * 0.55)
img, _ = letter(bg, fit(0.80 * S), (S / 2, S / 2), glow=0.12)
save(img, "D-underglow")
