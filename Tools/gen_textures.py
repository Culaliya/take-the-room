#!/usr/bin/env python3
"""《退租時請把房間帶走》程序貼圖產生器。

  python3 Tools/gen_textures.py

全部輸出到 Assets/_MoveOut/Art/Textures/。固定亂數種子，重跑結果一樣。
字型來源 Tools/FontSrc（Noto Sans TC、霞鶩文楷 TC，皆 SIL OFL 1.1）。
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_MoveOut", "Art", "Textures")
FONT_HAND = os.path.join(ROOT, "Tools", "FontSrc", "LXGWWenKaiTC-Medium.ttf")
FONT_SANS = os.path.join(ROOT, "Tools", "FontSrc", "NotoSansTC-Regular.ttf")
os.makedirs(OUT, exist_ok=True)
RNG = np.random.default_rng(20261125)


def save(arr, name):
    if isinstance(arr, Image.Image):
        img = arr
    else:
        a = np.clip(arr, 0, 1)
        img = Image.fromarray((a * 255 + 0.5).astype(np.uint8))
    img.save(os.path.join(OUT, name))
    print("wrote", name, img.size)


def tile_noise(h, w, sigma, rng=RNG):
    """週期性平滑雜訊（FFT 高斯），回傳 0..1。"""
    n = rng.standard_normal((h, w))
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    g = np.exp(-2 * (math.pi ** 2) * (sigma ** 2) * (fx ** 2 + fy ** 2))
    r = np.real(np.fft.ifft2(np.fft.fft2(n) * g))
    r -= r.min()
    r /= max(r.max(), 1e-6)
    return r


def normal_from_height(hm, strength=2.0):
    dx = (np.roll(hm, -1, 1) - np.roll(hm, 1, 1)) * strength
    dy = (np.roll(hm, -1, 0) - np.roll(hm, 1, 0)) * strength
    nz = np.ones_like(hm)
    n = np.stack([-dx, dy, nz], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def hsv(h, s, v):
    import colorsys
    return np.array(colorsys.hsv_to_rgb(h, s, v))


# ---------------------------------------------------------------- 木地板
def floor_wood():
    S = 1024
    planks_x = 8  # 8 條板寬 = 1.2 m（每條 15 cm）
    img = np.zeros((S, S, 3))
    height = np.ones((S, S))
    pw = S // planks_x
    grain_base = tile_noise(S, S, 3.0)
    fine = tile_noise(S, S, 0.8)
    for i in range(planks_x):
        x0 = i * pw
        # 每條板分 2~3 段，交錯接縫
        cuts = sorted(RNG.choice(np.arange(64, S - 64, 32), size=RNG.integers(1, 3), replace=False).tolist())
        segs = [0] + cuts + [S]
        for j in range(len(segs) - 1):
            y0, y1 = segs[j], segs[j + 1]
            hue = 0.088 + RNG.uniform(-0.006, 0.006)
            sat = 0.56 + RNG.uniform(-0.04, 0.04)
            val = 0.82 + RNG.uniform(-0.045, 0.035)
            base = hsv(hue, sat, val)
            yy = np.arange(y0, y1)[:, None]
            xx = np.arange(x0, x0 + pw)[None, :]
            phase = RNG.uniform(0, 6.28)
            freq = RNG.uniform(0.09, 0.16)
            g = grain_base[y0:y1, x0:x0 + pw]
            stripes = 0.5 + 0.5 * np.sin((xx - x0) * freq * 2.2 + g * 9 + phase + np.sin(yy * 0.01 + phase) * 1.5)
            knot = 0
            if RNG.random() < 0.35:
                ky = RNG.uniform(y0 + 20, y1 - 20)
                kx = RNG.uniform(x0 + 20, x0 + pw - 20)
                d = np.sqrt(((yy - ky) / 2.2) ** 2 + (xx - kx) ** 2)
                knot = np.exp(-d / 6.0) * 0.5
            shade = 0.88 + 0.12 * stripes - 0.10 * fine[y0:y1, x0:x0 + pw] - knot * 0.6
            img[y0:y1, x0:x0 + pw] = base[None, None, :] * shade[..., None]
            # 接縫
            img[y0:y0 + 2, x0:x0 + pw] *= 0.55
            height[y0:y0 + 2, x0:x0 + pw] = 0.4
        img[:, x0:x0 + 2] *= 0.5
        height[:, x0:x0 + 2] = 0.35
    # 微微曬白（窗邊會曬到）
    img = img * (0.96 + 0.04 * tile_noise(S, S, 40)[..., None])
    save(img, "floor_wood.png")
    save(normal_from_height(height * 0.6 + grain_base * 0.08, 3.0), "floor_wood_n.png")


def tile_floor():
    """玄關門口的小磁磚（照片一左下角那種）。"""
    S = 512
    n = 8
    c = S // n
    img = np.zeros((S, S, 3))
    h = np.ones((S, S))
    for i in range(n):
        for j in range(n):
            v = 0.86 + RNG.uniform(-0.04, 0.03)
            img[i * c:(i + 1) * c, j * c:(j + 1) * c] = np.array([0.80, 0.82, 0.80]) * v
    noise = tile_noise(S, S, 1.2)
    img *= (0.95 + 0.07 * noise)[..., None]
    for k in range(n):
        img[k * c:k * c + 3, :] = [0.55, 0.55, 0.53]
        img[:, k * c:k * c + 3] = [0.55, 0.55, 0.53]
        h[k * c:k * c + 3, :] = 0.3
        h[:, k * c:k * c + 3] = 0.3
    save(img, "tile_floor.png")
    save(normal_from_height(h, 2.0), "tile_floor_n.png")


def plaster(name, base, amount=0.05, size=512):
    n1 = tile_noise(size, size, 18)
    n2 = tile_noise(size, size, 1.0)
    shade = 1.0 - amount * n1 - 0.025 * n2
    img = np.array(base)[None, None, :] * shade[..., None]
    save(img, name)


def concrete():
    S = 512
    n1 = tile_noise(S, S, 10)
    n2 = tile_noise(S, S, 1.5)
    n3 = tile_noise(S, S, 0.6)
    v = 0.58 + 0.10 * n1 - 0.08 * n2 + 0.05 * n3
    pits = (RNG.random((S, S)) > 0.997).astype(float)
    pits = np.array(Image.fromarray((pits * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))) / 255.0
    v -= pits * 0.8
    img = np.stack([v * 0.98, v * 0.97, v * 0.95], -1)
    save(img, "concrete.png")


def tape():
    W, H = 512, 96
    base = np.array([0.93, 0.64, 0.22])
    n = tile_noise(H, W, 2.0)
    crinkle = 0.5 + 0.5 * np.sin(np.arange(W)[None, :] * 0.35 + tile_noise(H, W, 6) * 8)
    shade = 0.92 + 0.08 * crinkle - 0.06 * n
    rgb = base[None, None, :] * shade[..., None]
    alpha = np.ones((H, W)) * 0.94
    # 撕邊：左右兩端鋸齒
    for y in range(H):
        l = int(6 + 5 * math.sin(y * 0.9) + RNG.integers(0, 5))
        r = int(6 + 5 * math.cos(y * 0.7) + RNG.integers(0, 5))
        alpha[y, :l] = 0
        alpha[y, W - r:] = 0
    # 上下邊微透
    alpha[:3, :] *= 0.6
    alpha[-3:, :] *= 0.6
    img = np.concatenate([rgb, alpha[..., None]], -1)
    save(img, "tape_orange.png")
    # 3D 用：沒有撕邊、左右可接
    strip = np.concatenate([rgb, np.ones((H, W, 1)) * 0.96], -1)
    strip[:2, :, 3] = 0.7
    strip[-2:, :, 3] = 0.7
    save(strip, "tape_strip.png")


def font(path, size):
    return ImageFont.truetype(path, size)


def cardboard(print_marks=True):
    S = 512
    n1 = tile_noise(S, S, 12)
    n2 = tile_noise(S, S, 0.7)
    fib = tile_noise(S, S, 0.35)
    base = np.array([0.72, 0.55, 0.36])
    shade = 0.92 + 0.08 * n1 - 0.07 * n2 - 0.05 * fib
    flute = 0.5 + 0.5 * np.sin(np.arange(S)[None, :] * (2 * math.pi / 12.8))
    shade -= 0.025 * flute
    img = base[None, None, :] * shade[..., None]
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    if print_marks:
        d = ImageDraw.Draw(im)
        ink = (58, 44, 34)
        f = font(FONT_SANS, 46)
        d.text((40, 360), "易碎", font=f, fill=ink)
        d.text((40, 420), "FRAGILE", font=font(FONT_SANS, 30), fill=ink)
        # 雙箭頭
        for k, x in enumerate((330, 410)):
            d.polygon([(x, 380), (x + 30, 420), (x + 12, 420), (x + 12, 470), (x - 12, 470), (x - 12, 420), (x - 30, 420)], fill=ink)
        d.text((300, 480), "THIS SIDE UP", font=font(FONT_SANS, 22), fill=ink)
        im = im.filter(ImageFilter.GaussianBlur(0.6))
        save(im, "cardboard_print.png")
    else:
        save(im, "cardboard.png")


def archive_label():
    W, H = 512, 320
    im = Image.new("RGBA", (W, H), (247, 243, 232, 255))
    d = ImageDraw.Draw(im)
    d.rectangle([6, 6, W - 7, H - 7], outline=(40, 40, 40, 255), width=4)
    d.text((26, 18), "封存盒", font=font(FONT_SANS, 58), fill=(30, 30, 30, 255))
    d.text((240, 34), "ROOM ARCHIVE", font=font(FONT_SANS, 26), fill=(80, 80, 80, 255))
    d.text((26, 98), "房間名稱請以門牌插入下方套袋", font=font(FONT_SANS, 22), fill=(60, 60, 60, 255))
    # 套袋虛線
    for x in range(30, W - 30, 18):
        d.line([(x, 140), (x + 9, 140)], fill=(90, 90, 90, 255), width=3)
        d.line([(x, H - 26), (x + 9, H - 26)], fill=(90, 90, 90, 255), width=3)
    for y in range(140, H - 26, 18):
        d.line([(30, y), (30, y + 9)], fill=(90, 90, 90, 255), width=3)
        d.line([(W - 30, y), (W - 30, y + 9)], fill=(90, 90, 90, 255), width=3)
    d.text((W // 2 - 70, 210), "插入門牌", font=font(FONT_SANS, 34), fill=(170, 170, 170, 255))
    save(im, "archive_label.png")


def streaks(S, rows, sigma, rng=RNG):
    """沿 y 拉長的條紋雜訊（木紋）。"""
    small = tile_noise(rows, S, sigma, rng)
    im = Image.fromarray((small * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC)
    return np.array(im).astype(float) / 255.0


def wood(name, base_hsv, grain=0.12, stripes_freq=0.06, size=512):
    S = size
    coarse = streaks(S, 12, 3.0)
    fine = streaks(S, 24, 0.7)
    warp = streaks(S, 8, 6.0)
    xx = np.arange(S)[None, :] * np.ones((S, 1))
    rings = 0.5 + 0.5 * np.sin(xx * 2 * math.pi / (S / 9) + warp * 9)
    shade = 1.0 - grain + grain * (0.55 * rings + 0.45 * coarse) - 0.07 * fine
    img = hsv(*base_hsv)[None, None, :] * shade[..., None]
    save(img, name)


def plate(label, fname):
    W, H = 640, 280
    # 舊木牌
    S = max(W, H)
    g = tile_noise(H, W, 3)
    f = tile_noise(H, W, 0.8)
    xx = np.arange(W)[None, :]
    yy = np.arange(H)[:, None]
    st = 0.5 + 0.5 * np.sin(yy * 0.11 + g * 7 + np.sin(xx * 0.01) * 1.5)
    base = hsv(0.095, 0.30, 0.86)
    shade = 0.90 + 0.10 * st - 0.08 * f
    # 四角磨白
    cx, cy = W / 2, H / 2
    edge = np.maximum(np.abs(xx - cx) / cx, np.abs(yy - cy) / cy)
    wear = np.clip((edge - 0.80) / 0.2, 0, 1) * (0.6 + 0.4 * tile_noise(H, W, 2))
    img = base[None, None, :] * shade[..., None]
    img = img * (1 - wear[..., None] * 0.25) + wear[..., None] * 0.22
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).convert("RGBA")
    d = ImageDraw.Draw(im)
    # 細框
    d.rounded_rectangle([14, 14, W - 15, H - 15], radius=18, outline=(92, 62, 38, 200), width=4)
    # 字（略為不均勻的墨色）
    fnt = font(FONT_HAND, 168)
    bbox = d.textbbox((0, 0), label, font=fnt)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    tx, ty = (W - tw) // 2 - bbox[0], (H - th) // 2 - bbox[1] - 4
    txt = Image.new("L", (W, H), 0)
    ImageDraw.Draw(txt).text((tx, ty), label, font=fnt, fill=255)
    txt = txt.filter(ImageFilter.GaussianBlur(0.8))
    ink_var = (tile_noise(H, W, 1.5) * 0.35 + 0.65)
    mask = (np.array(txt) / 255.0) * ink_var
    arr = np.array(im).astype(float) / 255.0
    ink = np.array([0.16, 0.10, 0.07])
    arr[..., :3] = arr[..., :3] * (1 - mask[..., None] * 0.92) + ink * mask[..., None] * 0.92
    # 兩個釘孔
    im = Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    for x in (44, W - 44):
        d.ellipse([x - 9, 32 - 9, x + 9, 32 + 9], fill=(70, 50, 34, 255))
        d.ellipse([x - 5, 32 - 5, x + 5, 32 + 5], fill=(150, 130, 95, 255))
    save(im, fname)


def faded_mark():
    """門牌拿掉後牆上比較白的掛痕。"""
    W, H = 256, 128
    a = np.zeros((H, W))
    yy = np.arange(H)[:, None]
    xx = np.arange(W)[None, :]
    dx = np.clip(np.minimum(xx - 10, W - 10 - xx) / 14, 0, 1)
    dy = np.clip(np.minimum(yy - 10, H - 10 - yy) / 14, 0, 1)
    a = dx * dy * (0.75 + 0.25 * tile_noise(H, W, 3))
    img = np.concatenate([np.ones((H, W, 3)) * np.array([1.0, 0.99, 0.96]), a[..., None] * 0.55], -1)
    save(img, "faded_mark.png")


def books_atlas():
    S = 512
    cols, rows = 8, 2
    cw, rh = S // cols, S // rows
    im = Image.new("RGB", (S, S))
    d = ImageDraw.Draw(im)
    palette = [(176, 58, 46), (39, 87, 140), (220, 190, 120), (60, 110, 80), (230, 225, 210), (40, 40, 48),
               (190, 120, 60), (120, 80, 140), (200, 70, 90), (90, 150, 170), (245, 205, 70), (110, 70, 50),
               (70, 70, 120), (180, 170, 150), (30, 90, 90), (210, 120, 110)]
    k = 0
    for r in range(rows):
        for c in range(cols):
            col = palette[k % len(palette)]
            x0, y0 = c * cw, r * rh
            d.rectangle([x0, y0, x0 + cw - 1, y0 + rh - 1], fill=col)
            dark = tuple(int(v * 0.6) for v in col)
            light = tuple(min(255, int(v * 1.25 + 30)) for v in col)
            # 書背帶
            for yb in (int(rh * 0.12), int(rh * 0.82)):
                d.rectangle([x0 + 4, y0 + yb, x0 + cw - 5, y0 + yb + 8], fill=dark if k % 2 else light)
            # 假字
            for i in range(5):
                yy = y0 + int(rh * 0.30) + i * 20
                w = int(cw * RNG.uniform(0.3, 0.7))
                d.rectangle([x0 + (cw - w) // 2, yy, x0 + (cw + w) // 2, yy + 8], fill=light if k % 2 == 0 else dark)
            d.line([x0, y0, x0, y0 + rh], fill=dark, width=3)
            k += 1
    im = im.filter(ImageFilter.GaussianBlur(0.5))
    save(im, "books_atlas.png")


def photo():
    W, H = 256, 320
    yy = np.linspace(0, 1, H)[:, None]
    xx = np.linspace(0, 1, W)[None, :]
    sky = np.stack([0.98 - 0.25 * yy, 0.78 - 0.30 * yy, 0.55 + 0.25 * yy], -1) * np.ones((H, W, 1))
    img = sky.copy()
    # 陽台欄杆＋盆栽剪影（之後在遊戲裡就是那個陽台）
    rail = (yy > 0.62) & (yy < 0.65)
    img[rail[:, 0]] = [0.35, 0.30, 0.28]
    for x in np.linspace(0.05, 0.95, 10):
        m = (np.abs(xx - x) < 0.008) & (yy > 0.62) & (yy < 0.86)
        img[m] = [0.35, 0.30, 0.28]
    floor = yy > 0.86
    img[floor[:, 0]] = [0.80, 0.62, 0.40]
    pot = (np.abs(xx - 0.72) < 0.08 - (yy - 0.75) * 0.1) & (yy > 0.74) & (yy < 0.88)
    img[pot] = [0.72, 0.40, 0.26]
    leaves = ((xx - 0.72) ** 2 / 0.012 + (yy - 0.62) ** 2 / 0.02) < 1
    img[leaves] = [0.30, 0.52, 0.30]
    # 一隻貓
    cat = ((xx - 0.30) ** 2 / 0.006 + (yy - 0.80) ** 2 / 0.004) < 1
    head = ((xx - 0.37) ** 2 + (yy - 0.74) ** 2) < 0.0016
    img[cat | head] = [0.20, 0.18, 0.18]
    # 復古泛黃
    img = img * 0.9 + np.array([0.08, 0.06, 0.0])
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))
    save(im, "photo.png")


def notice_sealed():
    W, H = 512, 384
    im = Image.new("RGB", (W, H), (246, 243, 236))
    d = ImageDraw.Draw(im)
    d.text((40, 36), "原房門", font=font(FONT_HAND, 92), fill=(30, 30, 30))
    d.text((40, 150), "今日收回", font=font(FONT_HAND, 72), fill=(30, 30, 30))
    d.text((40, 270), "請改用指定門框　— 房東", font=font(FONT_HAND, 32), fill=(70, 70, 70))
    # 紅色收字章
    d.ellipse([352, 40, 472, 160], outline=(190, 40, 40), width=8)
    d.text((372, 52), "收", font=font(FONT_HAND, 84), fill=(190, 40, 40))
    im = im.filter(ImageFilter.GaussianBlur(0.4))
    save(im, "notice_sealed.png")


def address_plate():
    W, H = 256, 128
    im = Image.new("RGB", (W, H), (60, 72, 84))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([6, 6, W - 7, H - 7], radius=12, outline=(200, 205, 210), width=5)
    d.text((40, 16), "3F-2", font=font(FONT_SANS, 76), fill=(235, 238, 240))
    save(im, "address_plate.png")


def rug():
    S = 512
    yy = np.arange(S)[:, None]
    xx = np.arange(S)[None, :]
    stripes = (np.sin(yy * 2 * math.pi / 64) > 0.55).astype(float)
    band = (np.sin(yy * 2 * math.pi / 256 + 0.5) > 0.9).astype(float)
    weave = 0.5 + 0.5 * np.sin(xx * 1.3) * np.sin(yy * 1.3)
    base = np.array([0.86, 0.82, 0.74])
    col2 = np.array([0.33, 0.52, 0.52])
    col3 = np.array([0.80, 0.48, 0.34])
    stripes = stripes * np.ones((1, S))
    band = band * np.ones((1, S))
    img = base * (1 - stripes[..., None]) + col2 * stripes[..., None]
    img = img * (1 - band[..., None]) + col3 * band[..., None]
    img *= (0.92 + 0.08 * weave)[..., None]
    img *= (0.95 + 0.05 * tile_noise(S, S, 2))[..., None]
    save(img, "rug.png")


def bubble():
    S = 256
    im = Image.new("RGBA", (S, S), (235, 242, 248, 70))
    d = ImageDraw.Draw(im)
    step = 32
    for r in range(0, S, step):
        off = (r // step) % 2 * step // 2
        for c in range(-step, S + step, step):
            x, y = c + off, r + step // 2
            d.ellipse([x - 12, y - 12, x + 12, y + 12], fill=(245, 250, 255, 150), outline=(255, 255, 255, 220), width=2)
            d.ellipse([x - 6, y - 8, x - 1, y - 3], fill=(255, 255, 255, 240))
    save(im, "bubble.png")


def metal_ribbed():
    S = 256
    xx = np.arange(S)[None, :]
    rib = 0.5 + 0.5 * np.cos(xx * 2 * math.pi / 32)
    n = tile_noise(S, S, 6)
    scuff = tile_noise(S, S, 0.8)
    v = 0.72 + 0.12 * rib - 0.06 * n - 0.04 * scuff
    img = np.stack([v * 0.96, v * 0.98, v * 1.0], -1) * np.ones((S, 1, 1))
    save(img, "metal_ribbed.png")
    h = rib * np.ones((S, S))
    save(normal_from_height(h, 1.2), "metal_ribbed_n.png")


def truck_floor():
    S = 512
    img = np.zeros((S, S, 3))
    w = S // 4
    g = tile_noise(S, S, 3)
    for i in range(4):
        v = 0.42 + RNG.uniform(-0.04, 0.04)
        st = 0.5 + 0.5 * np.sin(np.arange(w)[None, :] * 0.2 + g[:, i * w:(i + 1) * w] * 8)
        img[:, i * w:(i + 1) * w] = np.array([0.55, 0.40, 0.27])[None, None, :] * (v / 0.42) * (0.9 + 0.1 * st[..., None])
        img[:, i * w:i * w + 10] = [0.45, 0.46, 0.48]
        img[:, i * w + 3:i * w + 5] = [0.65, 0.66, 0.68]
    save(img, "truck_floor.png")


def fabric():
    S = 256
    xx = np.arange(S)[None, :]
    yy = np.arange(S)[:, None]
    weave = (np.sin(xx * 2 * math.pi / 4) * np.sin(yy * 2 * math.pi / 4))
    n = tile_noise(S, S, 1.5)
    v = 0.92 + 0.05 * weave - 0.08 * n
    base = np.array([0.66, 0.62, 0.56])
    save(base[None, None, :] * v[..., None], "fabric.png")
    save(normal_from_height(weave * 0.5 + 0.5, 0.6), "fabric_n.png")


def shutter():
    S = 256
    yy = np.arange(S)[:, None]
    rib = 0.5 + 0.5 * np.cos(yy * 2 * math.pi / 32)
    n = tile_noise(S, S, 4)
    v = 0.66 + 0.15 * rib - 0.07 * n
    base = np.array([0.74, 0.78, 0.76])
    img = base[None, None, :] * v[..., None] * np.ones((1, S, 1))
    save(img, "shutter.png")
    save(normal_from_height(rib * np.ones((S, S)), 2.0), "shutter_n.png")


def circle_tape():
    S = 512
    yy, xx = np.mgrid[0:S, 0:S]
    c = S / 2
    r = np.sqrt((xx - c) ** 2 + (yy - c) ** 2)
    ang = np.arctan2(yy - c, xx - c)
    R = S * 0.44
    width = 18 + 3 * np.sin(ang * 7)
    ring = np.clip(1 - np.abs(r - R) / width * 1.0, 0, 1)
    ring = (ring > 0.05).astype(float)
    # 每段膠帶之間留小縫
    seg = (np.mod(ang + math.pi, 2 * math.pi / 10) > 0.03).astype(float)
    a = ring * seg * 0.95
    # 中央十字
    cross = ((np.abs(xx - c) < 9) & (np.abs(yy - c) < 46)) | ((np.abs(yy - c) < 9) & (np.abs(xx - c) < 46))
    a = np.maximum(a, cross * 0.95)
    rgb = np.ones((S, S, 3)) * np.array([0.93, 0.62, 0.20]) * (0.92 + 0.08 * tile_noise(S, S, 1.0))[..., None]
    save(np.concatenate([rgb, a[..., None]], -1), "circle_tape.png")


def arrow_tape():
    S = 256
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    col = (240, 160, 50, 235)
    d.polygon([(128, 20), (220, 120), (160, 120), (160, 236), (96, 236), (96, 120), (36, 120)], fill=col)
    save(im, "arrow_tape.png")


def paper(name, W, H, lines=False, perforate=False):
    n = tile_noise(H, W, 6)
    f = tile_noise(H, W, 0.7)
    v = 0.97 - 0.03 * n - 0.02 * f
    img = np.stack([v, v * 0.985, v * 0.95], -1)
    a = np.ones((H, W))
    if lines:
        for y in range(120, H - 40, 52):
            img[y:y + 2, 40:W - 40] *= np.array([0.80, 0.86, 0.95])
    if perforate:
        for x in range(0, W, 24):
            for y0 in (0, H - 12):
                yy, xx = np.mgrid[0:12, 0:24]
                tri = (np.abs(xx - 12) < (12 - yy if y0 == 0 else yy)) if True else None
                a[y0:y0 + 12, x:x + 24][~tri[:, :min(24, W - x)]] = 0
    save(np.concatenate([img, a[..., None]], -1), name)


def curtain():
    W, H = 256, 512
    xx = np.arange(W)[None, :]
    folds = 0.5 + 0.5 * np.sin(xx * 2 * math.pi / 42 + tile_noise(H, W, 20) * 2)
    v = 0.92 + 0.08 * folds
    a = 0.42 + 0.22 * folds
    img = np.concatenate([np.stack([v, v, v * 0.98], -1), a[..., None]], -1)
    save(img, "curtain.png")


def icon():
    S = 1024
    im = Image.new("RGB", (S, S), (244, 205, 120))
    d = ImageDraw.Draw(im)
    # 背景光
    for r in range(700, 0, -20):
        t = r / 700
        col = (int(250 - 20 * t), int(222 - 40 * t), int(160 - 60 * t))
        d.ellipse([S // 2 - r, S // 2 - r - 60, S // 2 + r, S // 2 + r - 60], fill=col)
    # 紙箱
    box = [(212, 470), (812, 470), (812, 900), (212, 900)]
    d.polygon(box, fill=(186, 140, 92))
    d.polygon([(212, 470), (512, 380), (812, 470), (512, 560)], fill=(206, 160, 110))
    # 箱裡的門洞與光
    d.polygon([(412, 520), (612, 520), (612, 860), (412, 860)], fill=(255, 246, 214))
    d.polygon([(412, 860), (612, 860), (700, 900), (324, 900)], fill=(250, 220, 150))
    d.rectangle([412, 520, 612, 530], fill=(120, 84, 50))
    # 膠帶
    d.rectangle([212, 600, 812, 650], fill=(236, 160, 56))
    # 門牌
    d.rounded_rectangle([392, 210, 632, 320], radius=14, fill=(226, 200, 160), outline=(110, 74, 44), width=6)
    d.line([(452, 210), (512, 150), (572, 210)], fill=(110, 74, 44), width=6)
    d.text((420, 216), "客廳", font=font(FONT_HAND, 84), fill=(40, 28, 20))
    save(im, "icon.png")


def window_sky():
    """陽台外的天空與遠方樓房（貼在陽台外的遠景板上）。"""
    W, H = 1024, 512
    yy = np.linspace(0, 1, H)[:, None]
    sky = np.stack([0.62 + 0.30 * yy, 0.78 + 0.18 * yy, 0.96 + 0.02 * yy], -1) * np.ones((1, W, 1))
    img = sky.copy()
    clouds = tile_noise(H, W, 14)
    cm = np.clip((clouds - 0.55) * 3, 0, 1) * (1 - yy) * 0.8
    img = img * (1 - cm[..., None]) + cm[..., None] * np.array([1.0, 1.0, 1.0])
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    x = 0
    while x < W:
        bw = int(RNG.integers(60, 160))
        bh = int(RNG.integers(120, 300))
        tone = int(RNG.integers(180, 215))
        col = (tone, tone + 4, tone + 10)
        d.rectangle([x, H - bh, x + bw, H], fill=col)
        for wy in range(H - bh + 16, H - 10, 26):
            for wx in range(x + 10, x + bw - 14, 22):
                if RNG.random() < 0.8:
                    c2 = (tone - 30, tone - 24, tone - 10)
                    d.rectangle([wx, wy, wx + 10, wy + 12], fill=c2)
        x += bw + int(RNG.integers(4, 20))
    im = im.filter(ImageFilter.GaussianBlur(1.6))
    save(im, "skyline.png")


def leaves():
    S = 256
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for i in range(26):
        cx, cy = RNG.uniform(30, S - 30), RNG.uniform(30, S - 30)
        ang = RNG.uniform(0, 6.28)
        L = RNG.uniform(40, 70)
        w = L * 0.36
        pts = []
        for t in np.linspace(0, 1, 12):
            pts.append((cx + math.cos(ang) * L * (t - 0.5) - math.sin(ang) * w * math.sin(t * math.pi) * 0.5,
                        cy + math.sin(ang) * L * (t - 0.5) + math.cos(ang) * w * math.sin(t * math.pi) * 0.5))
        for t in np.linspace(1, 0, 12):
            pts.append((cx + math.cos(ang) * L * (t - 0.5) + math.sin(ang) * w * math.sin(t * math.pi) * 0.5,
                        cy + math.sin(ang) * L * (t - 0.5) - math.cos(ang) * w * math.sin(t * math.pi) * 0.5))
        g = int(RNG.integers(110, 170))
        d.polygon(pts, fill=(int(g * 0.45), g, int(g * 0.4), 255))
    save(im, "leaves.png")


def moving_notices():
    directory = os.path.join(ROOT, "Assets", "_MoveOut", "Resources", "Wayfinding")
    os.makedirs(directory, exist_ok=True)
    for filename, english, title, caption, icon in [
        ("handover", "MOVING DAY", "退租日", "自己的東西自己帶走", "key"),
        ("freight", "FREIGHT ACCESS", "搬運門", "大型家具由此通行", "cart"),
        ("cargo", "CARGO RECEIVING", "貨物在此上車", "請留通道給下一件", "box"),
    ]:
        ink, paper, orange = "#234440", "#f5ebce", "#e9a64c"
        im = Image.new("RGB", (768, 470), paper)
        d = ImageDraw.Draw(im)
        d.rectangle((0, 0, 767, 86), fill=ink)
        d.text((34, 15), english, fill=paper, font=ImageFont.truetype(FONT_SANS, 40))
        d.rectangle((32, 112, 190, 310), fill=orange)
        if icon == "key":
            d.ellipse((74, 148, 145, 219), outline=ink, width=15)
            d.line((109, 214, 109, 282, 140, 282), fill=ink, width=15)
            d.line((109, 259, 136, 259), fill=ink, width=12)
        elif icon == "cart":
            d.line((51, 154, 71, 154, 74, 242, 164, 242), fill=ink, width=11)
            d.rectangle((87, 176, 152, 224), outline=ink, width=8)
            for x in (84, 150):
                d.ellipse((x-10, 252, x+10, 272), fill=ink)
        else:
            d.rectangle((57, 174, 166, 263), outline=ink, width=10)
            d.line((111, 177, 111, 217), fill=ink, width=13)
        d.text((212, 147), title, fill=ink, font=ImageFont.truetype(FONT_HAND, 73))
        d.line((32, 333, 736, 333), fill=ink, width=4)
        d.text((38, 355), caption, fill=ink, font=ImageFont.truetype(FONT_SANS, 40))
        im.save(os.path.join(directory, filename + ".png"))


if __name__ == "__main__":
    floor_wood()
    tile_floor()
    plaster("wall_plaster.png", (0.93, 0.92, 0.89))
    plaster("ceiling.png", (0.95, 0.95, 0.94), amount=0.03, size=256)
    concrete()
    tape()
    cardboard(True)
    cardboard(False)
    archive_label()
    wood("door_wood.png", (0.08, 0.50, 0.62), grain=0.14)
    wood("wardrobe_wood.png", (0.065, 0.62, 0.36), grain=0.18, stripes_freq=0.08)
    wood("light_wood.png", (0.10, 0.35, 0.86), grain=0.10)
    for label, fname in (("客廳", "plate_living.png"), ("空房", "plate_empty.png"), ("陽台", "plate_balcony.png"), ("玄關", "plate_foyer.png")):
        plate(label, fname)
    faded_mark()
    books_atlas()
    photo()
    notice_sealed()
    address_plate()
    rug()
    bubble()
    metal_ribbed()
    truck_floor()
    fabric()
    shutter()
    circle_tape()
    arrow_tape()
    paper("ui_paper.png", 512, 720, lines=True)
    paper("ui_receipt.png", 512, 1024, perforate=True)
    curtain()
    icon()
    moving_notices()
    window_sky()
    leaves()
