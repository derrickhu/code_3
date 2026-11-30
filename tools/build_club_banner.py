#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
合成微信游戏圈横幅 Assets/Resources/Art/club_banner.jpg（1080x540）：
右侧梁山聚义水墨Q版主视觉 + 左侧暗场渐变 + 官方聚义堂角标 + 金漆书法主标题 + 福利副标题。
"""

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
RAW = Path("/Users/rosa/.gemini/antigravity/brain/6b49f230-72c1-4010-bc1e-d50f1872df8f/club_banner_raw_1795953536469.jpg")
OUT = ROOT / "Assets/Resources/Art/club_banner.jpg"

FULL_BRUSH = Path("/Users/rosa/rosa_games/jiancai-rosa/tmp/fonts/MaShanZheng.ttf")
FULL_KAI = Path("/Users/rosa/rosa_games/jiancai-rosa/tmp/fonts/LXGWWenKai-Medium.ttf")
BRUSH = FULL_BRUSH if FULL_BRUSH.exists() else ROOT / "Assets/Resources/Fonts/Brush.ttf"
KAI = FULL_KAI if FULL_KAI.exists() else ROOT / "Assets/Resources/Fonts/Kai.ttf"


def draw_stroked(draw, xy, text, font, fill, stroke_fill, stroke_width):
    draw.text((xy[0] + 3, xy[1] + 4), text, font=font, fill=(10, 6, 4, 215))
    draw.text(xy, text, font=font, fill=fill, stroke_width=stroke_width, stroke_fill=stroke_fill)


def main():
    W, H = 1080, 540
    src = Image.open(RAW).convert("RGB")
    sw = W
    sh = round(src.height * W / src.width)
    scaled = src.resize((sw, sh), Image.Resampling.LANCZOS)
    top_crop = max(0, (sh - H) // 2 + 10)
    if top_crop + H > sh:
        top_crop = sh - H
    canvas = scaled.crop((0, top_crop, W, top_crop + H)).convert("RGBA")

    # 左侧暗场渐变，保证文字与右侧人物互不干扰
    grad = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gpx = grad.load()
    for x in range(W):
        t = max(0.0, min(1.0, (555 - x) / 470.0))
        alpha = int(212 * (t ** 1.32))
        if alpha > 0:
            for y in range(H):
                gpx[x, y] = (20, 12, 8, alpha)
    canvas = Image.alpha_composite(canvas, grad)

    overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)

    f_tag = ImageFont.truetype(str(KAI), 26)
    f_title = ImageFont.truetype(str(BRUSH), 64)
    f_sub1 = ImageFont.truetype(str(KAI), 30)
    f_sub2 = ImageFont.truetype(str(KAI), 25)

    draw.rounded_rectangle((42, 118, 52, 424), radius=5, fill=(232, 184, 74, 245))

    pill_box = (72, 118, 358, 166)
    draw.rounded_rectangle(pill_box, radius=12, fill=(168, 46, 32, 230), outline=(238, 194, 104, 245), width=2)
    draw.text((92, 127), "梁山聚义堂 · 官方阵地", font=f_tag, fill=(255, 238, 190, 255))

    draw_stroked(draw, (70, 194), "营救宋江游戏圈", f_title, (255, 224, 132, 255), (36, 18, 10, 255), 4)
    draw_stroked(draw, (74, 294), "入圈即领 180铜钱 + 传说天书", f_sub1, (255, 246, 226, 255), (28, 16, 10, 240), 2)
    draw_stroked(draw, (74, 348), "摆字论阵 · 每日互动领军饷好礼", f_sub2, (228, 202, 158, 245), (24, 14, 8, 220), 2)

    final_img = Image.alpha_composite(canvas, overlay).convert("RGB")
    OUT.parent.mkdir(parents=True, exist_ok=True)
    final_img.save(OUT, "JPEG", quality=90, optimize=True, subsampling=0)
    print(f"Saved {OUT} ({final_img.width}x{final_img.height}, {OUT.stat().st_size // 1024}KB)")


if __name__ == "__main__":
    main()
