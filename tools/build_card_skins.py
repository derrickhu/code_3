#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
基于 build_ui_skin.py 同源金漆数学着色器，生成 4 套 2× 分辨率九宫格英雄/条目卡片皮：
  - skin_card_paper.png    立体宣纸卡片面（45°顶光斜角 + 宣纸细纤维 + 内阴影，供运行时染色）
  - skin_card_bronze.png   地煞青铜素纹框（黛褐青铜立体斜角 + 细内线 + 四角铜钉）
  - skin_card_gold.png     天罡鎏金祥云框（雕塑鎏金双线 + 暗漆槽 + 四角金菱）
  - skin_card_crimson.png  绝品朱漆红金框（朱砂红漆 + 内外双鎏金斜角 + 四角金钻）

全部 128×128，九宫格 border=36（配合 Ui.Skin scale=2f 使用，手机端边线极锐利、零违和）。
"""

from pathlib import Path
import sys
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parent))
import build_ui_skin as base

ART = base.ART
BRONZE_DARK = np.array([62, 54, 48], float)
BRONZE = np.array([124, 108, 92], float)
BRONZE_LIGHT = np.array([196, 178, 152], float)

CRIMSON_TOP = np.array([196, 52, 38], float)
CRIMSON_DEEP = np.array([118, 22, 16], float)


def metallic(e, a, b, up, c_dark, c_mid, c_light):
    t = np.clip((e - a) / max(b - a, 1e-6), 0, 1)
    k = np.clip(1 - np.abs(t - 0.36) / 0.64, 0, 1) ** 1.25
    lit = np.clip(0.54 + 0.46 * up, 0, 1)[..., None]
    c = c_dark + (c_mid - c_dark) * np.clip(k * 1.55, 0, 1)[..., None]
    hi = np.clip((k - 0.52) / 0.48, 0, 1)[..., None] * lit
    c = c + (c_light - c) * hi
    return c * (0.80 + 0.20 * lit)


def card_paper():
    """立体宣纸卡面：带 45° 左上柔和内高光、右下微暗厚影与宣纸纤维肌理。"""
    n, B, R = 128, 36, 22
    d, up = base.rrect(n, n, R)
    e = -d
    x, y = base.grid(n, n)
    # 轻微 45° 顶左光源过渡（避免平涂死板）
    grad = np.clip(0.5 - (y / n * 0.42 + x / n * 0.14), 0, 1)
    rng = np.random.default_rng(29)
    fib = rng.normal(0, 1, (n, n))
    fib = (fib + np.roll(fib, 1, 1) + np.roll(fib, 2, 1) + np.roll(fib, -1, 0)) / 4
    vignette = 0.90 + 0.10 * np.clip(e / 20.0, 0, 1) ** 0.65
    top_hi = np.clip(1 - np.abs(e - 10.5) / 3.5, 0, 1) * np.clip(up, 0, 1) * 0.14
    bot_lo = np.clip(1 - np.abs(e - 10.5) / 4.0, 0, 1) * np.clip(-up, 0, 1) * 0.12
    lum = (vignette * (0.93 + 0.08 * grad) * (1 - bot_lo) + top_hi) * 255.0 + fib * 2.6
    v = np.clip(lum, 0, 255)[..., None] * np.ones(3)
    return base.compose([(base.band(e, 4, 999), v, 1.0)], (n, n)), B


def card_bronze():
    """地煞青铜素纹框：外墨线 + 青铜斜角边 + 极细内古铜线 + 四角小铜钉。"""
    n, B, R = 128, 36, 22
    d, up = base.rrect(n, n, R)
    e = -d
    im = base.compose([
        (base.band(e, 0, 13.5), base.EDGE, 0.95),
        (base.band(e, 2.5, 9.5), metallic(e, 2.5, 9.5, up, BRONZE_DARK, BRONZE, BRONZE_LIGHT), 1.0),
        (base.band(e, 9.5, 11.5), base.EDGE, 0.72),
        (base.band(e, 15.0, 16.6), metallic(e, 15.0, 16.6, up, BRONZE_DARK, BRONZE, BRONZE_LIGHT), 0.75),
    ], (n, n))
    dr = ImageDraw.Draw(im)
    for cx in (16, n - 16):
        for cy in (16, n - 16):
            base.diamond(dr, cx, cy, 4.5, (186, 168, 140, 240), (46, 38, 32, 240))
    return im, B


def card_gold():
    """天罡鎏金祥云框：外墨线 + 雕塑鎏金边 + 暗漆细槽 + 内金线 + 四角金菱。"""
    n, B, R = 128, 36, 22
    d, up = base.rrect(n, n, R)
    e = -d
    im = base.compose([
        (base.band(e, 0, 18.0), base.EDGE, 0.96),
        (base.band(e, 2.5, 10.5), base.gold(e, 2.5, 10.5, up), 1.0),
        (base.band(e, 10.5, 14.2), base.lacquer(e, 10.5, 14.2, up), 1.0),
        (base.band(e, 14.2, 16.8), base.gold(e, 14.2, 16.8, up), 0.95),
    ], (n, n))
    dr = ImageDraw.Draw(im)
    for cx in (17, n - 17):
        for cy in (17, n - 17):
            base.diamond(dr, cx, cy, 6.5, (242, 208, 126, 255), (42, 26, 14, 255))
    return im, B


def card_crimson():
    """绝品朱漆红金框：厚鎏金外棱 + 皇室朱砂红漆带 + 亮金内线 + 四角红金菱钻。"""
    n, B, R = 128, 36, 22
    d, up = base.rrect(n, n, R)
    e = -d
    t = np.clip((e - 10.0) / 8.0, 0, 1)[..., None]
    crimson = CRIMSON_TOP * (1 - t) + CRIMSON_DEEP * t + np.clip(up, 0, 1)[..., None] * 24.0
    im = base.compose([
        (base.band(e, 0, 21.5), base.EDGE, 0.98),
        (base.band(e, 2.5, 9.8), base.gold(e, 2.5, 9.8, up), 1.0),
        (base.band(e, 9.8, 17.6), crimson, 1.0),
        (base.band(e, 17.6, 20.5), base.gold(e, 17.6, 20.5, up), 1.0),
    ], (n, n))
    dr = ImageDraw.Draw(im)
    for cx in (18, n - 18):
        for cy in (18, n - 18):
            base.diamond(dr, cx, cy, 8.2, (254, 228, 148, 255), (156, 24, 18, 255))
    return im, B


def main():
    out = {
        "skin_card_paper": card_paper()[0],
        "skin_card_bronze": card_bronze()[0],
        "skin_card_gold": card_gold()[0],
        "skin_card_crimson": card_crimson()[0],
    }
    for name, im in out.items():
        p = ART / f"{name}.png"
        im.save(p, optimize=True)
        print(f"[card_skins] {p.name:22s} {im.size[0]}x{im.size[1]}  {p.stat().st_size / 1024:.1f}KB")


if __name__ == "__main__":
    main()
