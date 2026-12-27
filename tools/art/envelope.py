"""The card pack's manila envelope (2026-12-27), rendered as paper: fibres,
folds, soft shadows, a waxed string round two fibre buttons.

    python envelope.py OUT_DIR

Writes the layers Envelope (web/src/dicekingdom/envelope.tsx) stacks, all
540 px wide on the same canvas, so an opening can move them apart:
  env-back   540x720  the inside, seen above the front's edge
  env-front  540x720  the front
  env-button  80x80   its button, centred 205 px down
  env-flap   540x300  the flap folded down, with its button and its shadow
  env-open   540x250  the flap folded up (its inside; the foot is the fold)
  env-string 540x400  the string, on its own, tied in a figure of eight
  env-ink    256x256  a worn-ink mask for whatever's stamped on it
Needs numpy, opencv, Pillow (~/.devtools/imgtools).
"""
import sys

import cv2
import numpy as np
from PIL import Image

W, H = 540, 720
S = 2  # drawn at twice the size
R = np.random.default_rng(11)


def noise(h, w, sx, sy=None):
    n = cv2.GaussianBlur(R.normal(size=(h, w)).astype(np.float32), (0, 0), sigmaX=sx, sigmaY=sy or sx)
    return (n - n.mean()) / n.std()


def paper(h, w, base):
    """Manila: a buff ground, mottled, with short fibres lying every way."""
    v = noise(h, w, 1.1) * 2.4 + noise(h, w, 5) * 2.0 + noise(h, w, 90) * 4.5
    fibres = np.zeros((h, w), np.float32)
    for _ in range(h * w // 900):
        x, y, a, l = R.integers(w), R.integers(h), R.uniform(0, np.pi), R.uniform(8, 34)
        bend = R.uniform(-0.5, 0.5)
        pts = [(x + np.cos(a + bend * t) * l * t, y + np.sin(a + bend * t) * l * t) for t in np.linspace(0, 1, 5)]
        cv2.polylines(fibres, [np.array(pts, np.int32)], False, float(R.choice([-1, 1, -1.5])), 1, cv2.LINE_AA)
    v += cv2.GaussianBlur(fibres, (0, 0), 0.7) * 9
    out = np.stack([base[0] + v, base[1] + v * 1.02, base[2] + v * 1.15], 2)
    for _ in range(int(h * w / 60000)):  # flecks of bark
        x, y = R.integers(w), R.integers(h)
        cv2.ellipse(out, (int(x), int(y)), (int(R.uniform(1, 4)), 1), R.uniform(0, 180), 0, 360, [c * 0.72 for c in base], -1, cv2.LINE_AA)
    return out


def poly(h, w, pts, rough=0.5):
    """A filled shape's coverage, its edge not quite straight."""
    m = np.zeros((h, w), np.float32)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 1.0, cv2.LINE_AA)
    yy, xx = np.mgrid[:h, :w].astype(np.float32)
    m = cv2.remap(m, xx + noise(h, w, 26).astype(np.float32) * rough, yy + noise(h, w, 26).astype(np.float32) * rough, cv2.INTER_LINEAR)
    return m


def soft(m, s, dy=0, dx=0):
    return cv2.GaussianBlur(np.roll(np.roll(m, dy, 0), dx, 1), (0, 0), s)


def shade(img, amount):
    return img * (1 + amount[..., None])


def edge(img, m, strength=0.22):
    """The sheet's own thickness: lit along the top left, dark at the lower right."""
    gx, gy = cv2.Sobel(cv2.GaussianBlur(m, (0, 0), 2.2), cv2.CV_32F, 1, 0), cv2.Sobel(cv2.GaussianBlur(m, (0, 0), 2.2), cv2.CV_32F, 0, 1)
    return shade(img, np.clip((gx + gy) * strength, -0.35, 0.16))


def save(path, rgb, alpha, q=82):
    a = (np.clip(alpha, 0, 1) * 255).astype(np.uint8)
    im = Image.fromarray(np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), a]), "RGBA")
    im.resize((im.width // S, im.height // S), Image.LANCZOS).save(path, quality=q, method=6)


def button(rgb, alpha, cx, cy, r=33):
    """A pressed-fibre button with a brass eyelet, and its shadow."""
    h, w = alpha.shape
    d = np.zeros((h, w), np.float32)
    cv2.circle(d, (cx, cy), r, 1.0, -1, cv2.LINE_AA)
    sh = soft(d, 5, 7, 3) * 0.5
    rgb = rgb * (1 - sh[..., None])
    alpha = np.maximum(alpha, sh * 0.8)
    face = paper(h, w, (150, 44, 30))
    yy, xx = np.mgrid[:h, :w]
    rr = np.hypot(xx - cx, yy - cy)
    face = shade(face, np.clip((cx - xx + cy - yy) / (r * 7), -0.18, 0.18) - 0.22 * (np.abs(rr - r * 0.86) < 2.4))
    rgb = rgb * (1 - d[..., None]) + face * d[..., None]
    e = np.zeros((h, w), np.float32)
    cv2.circle(e, (cx, cy), 10, 1.0, -1, cv2.LINE_AA)
    brass = np.stack([np.full((h, w), c, np.float32) for c in (196, 156, 84)], 2)
    brass = shade(brass, np.clip((cx - xx + cy - yy) / 26, -0.5, 0.45))
    rgb = rgb * (1 - e[..., None]) + brass * e[..., None]
    hole = np.zeros((h, w), np.float32)
    cv2.circle(hole, (cx, cy), 4, 1.0, -1, cv2.LINE_AA)
    return rgb * (1 - 0.8 * hole[..., None]), np.maximum(alpha, d)


def main(out):
    h, w = H * S, W * S
    manila = (221, 186, 124)
    yy, xx = np.mgrid[:h, :w].astype(np.float32)
    m = 10  # margin for rough edges

    # the front
    body = poly(h, w, [(m, m), (w - m, m), (w - m, h - 26), (w - 26, h - m), (26, h - m), (m, h - 26)])
    img = paper(h, w, manila)
    # its foot is folded up and glued: a wide shallow flap, felt more than seen
    foot = poly(h, w, [(m, h), (150, h - 330), (w - 150, h - 330), (w - m, h)], 0.9)
    img = shade(img, -0.24 * np.clip(soft(foot, 7, -7) - foot, 0, 1) + 0.025 * foot)
    img = shade(img, 0.10 * np.clip(foot - soft(foot, 2.5, 4), 0, 1))
    for x, s in ((64, 1), (w - 64, -1)):  # the side folds, pressed flat
        d = (xx - x) * s + noise(h, w, 60) * 1.5
        img = shade(img, -0.10 * np.exp(-((d / 5) ** 2)) + 0.05 * np.exp(-(((d - 9) / 6) ** 2)))
    for _ in range(3):  # handled
        x0, y0, a = R.uniform(0, w), R.uniform(h * 0.3, h), R.uniform(-0.6, 0.6)
        d = (xx - x0) * np.sin(a) + (yy - y0) * np.cos(a) + noise(h, w, 40) * 3
        fall = np.exp(-(((xx - x0) / (w * 0.22)) ** 2))
        img = shade(img, (-0.07 * np.exp(-((d / 3) ** 2)) + 0.06 * np.exp(-(((d - 7) / 5) ** 2))) * fall)
    img = shade(img, -0.10 * np.clip(1 - soft(body, 34) * 1.02, 0, 1) * 2 + 0.05 * (0.5 - yy / h))
    img = edge(img, body)
    save(f"{out}/env-front.webp", img, body)
    # its button, apart: 80x80, its middle 205 px down the envelope
    b, a = button(np.zeros((160, 160, 3), np.float32) + np.array([46, 26, 6]), np.zeros((160, 160), np.float32), 80, 80)
    save(f"{out}/env-button.webp", b, a, 88)

    # the inside
    inside = shade(paper(h, w, (176, 140, 84)), -0.45 * np.exp(-((yy - m) / 190.0)) - 0.12)
    save(f"{out}/env-back.webp", inside, body, 70)

    # the flap, down: its shadow falls on the front
    fh = 300 * S
    shape = [(m, m), (w - m, m), (w - 176, 318), (w - 206, 342), (206, 342), (176, 318)]
    f = poly(fh, w, shape, 0.6)
    img = paper(fh, w, (226, 192, 131))
    y2, x2 = np.mgrid[:fh, :w].astype(np.float32)
    img = shade(img, 0.13 * np.exp(-(((y2 - 20) / 13) ** 2)) - 0.12 * np.exp(-(((y2 - 44) / 16) ** 2)) - 0.05 * (y2 / 342))
    img = edge(img, f, 0.3)
    sh = soft(f, 13, 17, 5) * 0.55
    rgb = np.zeros_like(img) + np.array([46, 26, 6]) * (1 - f[..., None]) + img * f[..., None]
    a = np.maximum(f, sh * (1 - f))
    # nothing past the envelope's own sides
    a = a * np.minimum(1, body[:fh] + (y2 < 0))
    rgb, a = button(rgb, a, w // 2, 268)
    save(f"{out}/env-flap.webp", rgb, a)

    # the flap, up: its inside, a strip of dried gum
    oh = 250 * S
    o = poly(oh, w, [(x, oh - y * 1.28 + 4) for x, y in [(m, 0), (w - m, 0), (w - 176, 336), (w - 206, 360), (206, 360), (176, 336)]], 0.6)
    img = paper(oh, w, (205, 169, 108))
    y3, _ = np.mgrid[:oh, :w].astype(np.float32)
    img = shade(img, -0.28 * np.exp(-((oh - y3) / 60.0)) + 0.05 * (1 - y3 / oh))
    gum = soft(o, 3) * np.exp(-(((y3 - 100) / 34) ** 2))
    img = shade(img, 0.09 * gum)
    save(f"{out}/env-open.webp", edge(img, o, 0.3), o, 74)

    # the string: two turns round the buttons and a loose end
    sh_ = 400 * S
    c1, c2, cx, r = 268, 410, w // 2, 40
    path = []
    for turn in range(2):
        rr = r - turn * 5
        path += [(cx - rr * np.cos(t), c1 - rr * np.sin(t)) for t in np.linspace(-0.5, np.pi + 0.5, 26)]
        path += [(cx - rr * np.cos(t), c2 + rr * np.sin(t)) for t in np.linspace(-0.5, np.pi + 0.5, 26)]
    x0, y0 = path[-1]
    path += [(x0 + 90 * t + 16 * np.sin(5 * t), y0 + 30 * t + 150 * t * t) for t in np.linspace(0, 1, 22)]
    P = np.array(path)
    k = np.exp(-np.linspace(-2, 2, 7) ** 2); k /= k.sum()
    P = np.stack([np.convolve(np.pad(P[:, i], 3, "edge"), k, "valid") for i in (0, 1)], 1)
    seg = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(P, axis=0).T))])
    t = np.arange(0, seg[-1], 1.0)
    P = np.stack([np.interp(t, seg, P[:, i]) for i in (0, 1)], 1)
    rgb = np.zeros((sh_, w, 3), np.float32) + np.array([40, 22, 6])
    a = np.zeros((sh_, w), np.float32)
    shadow = np.zeros((sh_, w), np.float32)
    for x, y in P[::3]:
        cv2.circle(shadow, (int(x + 4), int(y + 7)), 5, 0.6, -1)
    a = cv2.GaussianBlur(shadow, (0, 0), 3.2)
    for i, (x, y) in enumerate(P):  # twisted: light and dark strands wind round it
        q = P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]
        q = q / (np.hypot(*q) + 1e-6)
        n = np.array([-q[1], q[0]])
        for u in np.linspace(-5, 5, 11):
            lit = 0.86 + 0.16 * np.cos((i + u * 2.0) * 2 * np.pi / 13) - 0.028 * abs(u) - 0.02 * u * np.sign(n[0] + n[1])
            px, py = int(round(x + n[0] * u)), int(round(y + n[1] * u))
            if 0 <= px < w - 1 and 0 <= py < sh_ - 1:
                rgb[py:py + 2, px:px + 2] = np.array([238, 226, 198]) * lit
                a[py:py + 2, px:px + 2] = 1
    save(f"{out}/env-string.webp", rgb, a, 86)

    # worn ink
    n = noise(512, 512, 2.2) + 0.9 * noise(512, 512, 22)
    ink = np.clip(1.15 - np.clip(n - 0.55, 0, None) * 0.9, 0.12, 1)
    save(f"{out}/env-ink.webp", np.zeros((512, 512, 3)), ink, 60)


main(sys.argv[1])
