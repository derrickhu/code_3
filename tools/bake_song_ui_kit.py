#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
《营救宋江》v1.4.0 顶级手绘宋风大漆雕金 UI 美术套件烘焙管线

基于手绘原画母版（Nano Banana 宋风木盘/3D朱漆鎏金按钮 + 工作室高定雕金珐琅胶囊 + 宋风雕花云纹框）
进行去白边精抠、精确镜像对称、9-Slice 中段无缝均质化，并输出至 Assets/Resources/Art/，
同时生成深色底板全套自检拼图供肉眼验收。
"""

import collections
import glob
import math
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Assets" / "Resources" / "Art"
BRAIN = Path("/Users/huyi/.gemini/antigravity/brain/fb24ad4d-4ce5-4f46-949d-c42a32b1577c")
CODE2_UI = Path("/Users/huyi/dk_proj/code_2/Assets/Resources/Art/ui")
PILL_KIT = Path("/Users/huyi/.gemini/config/plugins/game-skills/skills/minigame-ui-ux/assets/pill_kit")


def find_latest(folder: Path, pattern: str):
    hits = sorted(folder.glob(pattern))
    return hits[-1] if hits else None


def cutout_white_bg(im: Image.Image, white_thresh: int = 236, soft_band: int = 28) -> Image.Image:
    """外缘泛洪去纯白底 + 半透明边反预乘去白尘（保护内部亮金/亮宣纸区域）。"""
    rgba = im.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)
    h, w, _ = arr.shape
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    min_c = np.minimum(np.minimum(r, g), b)
    max_c = np.maximum(np.maximum(r, g), b)
    is_bg = (min_c >= white_thresh) & ((max_c - min_c) <= 22)

    visited = np.zeros((h, w), dtype=bool)
    q = collections.deque()
    for x in range(w):
        if is_bg[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if is_bg[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if is_bg[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if is_bg[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_bg[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    bg_img = Image.fromarray((visited.astype(np.uint8) * 255), mode="L")
    fringe = (np.array(bg_img.filter(ImageFilter.MaxFilter(5))) > 0) & (~visited)

    alpha = np.where(visited, 0.0, 255.0).astype(np.float32)
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    sat = max_c - min_c
    fringe_w = np.clip((lum - (white_thresh - soft_band)) / float(soft_band), 0.0, 1.0) * np.clip(1.0 - sat / 38.0, 0.0, 1.0)
    alpha = np.where(fringe, (1.0 - fringe_w) * 255.0, alpha)

    a_norm = alpha / 255.0
    semi = fringe & (a_norm > 0.02) & (a_norm < 0.99)
    rgb = arr[:, :, :3].copy()
    for c in range(3):
        unmix = np.clip((rgb[:, :, c] - (1.0 - a_norm) * 255.0) / np.maximum(a_norm, 0.12), 0.0, 255.0)
        rgb[:, :, c] = np.where(semi, unmix, rgb[:, :, c])

    alpha[alpha < 12] = 0
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, :3] = np.round(rgb).astype(np.uint8)
    out[:, :, 3] = np.round(np.clip(alpha, 0.0, 255.0)).astype(np.uint8)
    return Image.fromarray(out, mode="RGBA")


def crop_alpha(im: Image.Image, pad: int = 1) -> Image.Image:
    a = np.array(im)[:, :, 3]
    ys, xs = np.where(a > 16)
    if len(xs) == 0:
        return im
    y0, y1 = max(0, int(ys.min()) - pad), min(im.height, int(ys.max()) + pad + 1)
    x0, x1 = max(0, int(xs.min()) - pad), min(im.width, int(xs.max()) + pad + 1)
    return im.crop((x0, y0, x1, y1))


def mirror_lr(im: Image.Image) -> Image.Image:
    w, h = im.size
    half = w // 2
    left = im.crop((0, 0, half, h))
    right = left.transpose(Image.FLIP_LEFT_RIGHT)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(left, (0, 0))
    out.paste(right, (w - half, 0))
    if w % 2 == 1:
        out.paste(im.crop((half, 0, half + 1, h)), (half, 0))
    return out


def homogenize_h_center(im: Image.Image, border_x: int, strength: float = 0.85, feather: int = 14) -> Image.Image:
    """将九宫格中段 [border_x .. w-border_x] 做平滑水平均质化，消除拉伸接缝并保留细腻材质。"""
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    x0, x1 = border_x, w - border_x
    if x1 <= x0 + 4:
        return im
    med_col = np.median(arr[:, x0:x1, :], axis=1, keepdims=True)
    xs = np.arange(w, dtype=np.float32)
    # 中心权重：在 [x0, x1] 内平滑升到 strength
    wl = np.clip((xs - (x0 - feather)) / max(1.0, float(feather)), 0.0, 1.0)
    wr = np.clip(((x1 + feather) - xs) / max(1.0, float(feather)), 0.0, 1.0)
    w_mask = (wl * wr)[None, :, None] * strength
    out = arr * (1.0 - w_mask) + med_col * w_mask
    return Image.fromarray(np.clip(np.round(out), 0, 255).astype(np.uint8), mode="RGBA")


def warm_indigo_to_walnut(im: Image.Image, target_dark=(42, 26, 16), target_mid=(62, 38, 24)) -> Image.Image:
    """将冷靛蓝底色（保护金雕铜边！）无痕调温为宋代沉稳胡桃木大漆色系。"""
    arr = np.array(im.convert("RGBA"), dtype=np.float32)
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    # 识别冷色（蓝/青灰：b >= r - 4） vs 暖金色（r > b + 12）
    coolness = np.clip((b - r + 14.0) / 36.0, 0.0, 1.0)
    lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0
    # 映射冷色像素到胡桃大漆色温，保留原始明暗纹饰细节！
    scale = np.clip(lum / 0.24, 0.25, 1.55)
    wr = np.clip(target_dark[0] * 0.45 + target_mid[0] * 0.65 * scale, 0, 255)
    wg = np.clip(target_dark[1] * 0.45 + target_mid[1] * 0.65 * scale, 0, 255)
    wb = np.clip(target_dark[2] * 0.45 + target_mid[2] * 0.65 * scale, 0, 255)
    nr = r * (1.0 - coolness) + wr * coolness
    ng = g * (1.0 - coolness) + wg * coolness
    nb = b * (1.0 - coolness) + wb * coolness
    # 微微提暖金色铜饰
    is_gold = (a > 20) & (r > b + 15) & (g > b + 6)
    nr = np.where(is_gold, np.clip(nr * 1.03 + 3, 0, 255), nr)
    ng = np.where(is_gold, np.clip(ng * 0.99, 0, 255), ng)
    nb = np.where(is_gold, np.clip(nb * 0.88, 0, 255), nb)
    out = np.stack([nr, ng, nb, a], axis=-1)
    return Image.fromarray(np.clip(np.round(out), 0, 255).astype(np.uint8), mode="RGBA")


def bake_bench_tray():
    """1. 烘焙手绘宋代点兵备战木盘 ui_battle_bench.png (640x128, 9-slice b=72,34,72,34)。"""
    src = find_latest(BRAIN, "song_dynasty_wooden_holding_tray_v2_*.jpg")
    im = Image.open(src)
    cut = crop_alpha(cutout_white_bg(im, white_thresh=236, soft_band=26), pad=2)
    sym = mirror_lr(cut)
    # 目标比例 640x128 (5:1)，匹配山寨全宽 7.68 x 1.08 宽扁造型
    out = sym.resize((640, 128), Image.Resampling.LANCZOS)
    out = homogenize_h_center(out, border_x=76, strength=0.65, feather=18)
    out.save(ART / "ui_battle_bench.png", optimize=True)
    print(f"[OK] ui_battle_bench.png ({out.size})")
    return out


def bake_battle_slot():
    """2. 烘焙山寨 5 格凹雕木纹宣纸槽 ui_battle_slot.png (160x160, 9-slice b=36)。"""
    im = Image.open(CODE2_UI / "slot_wood.png").convert("RGBA")
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    # 把槽内中间棕木微提亮为温润宣纸米砂色，保持四周雕刻古铜铆钉木框原汁原味！
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    # 内框蒙版（圆角矩形内部）
    r = 16.0
    hx, hy = w * 0.5 - 20.0 - r, h * 0.5 - 20.0 - r
    dx = np.maximum(np.abs(x - cx) - hx, 0.0)
    dy = np.maximum(np.abs(y - cy) - hy, 0.0)
    d = np.hypot(dx, dy) - r
    inside = np.clip((2.0 - d) / 6.0, 0.0, 1.0)[..., None]

    # 温润内凹宣纸底（顶沿柔和内阴影）
    top_sh = np.clip((y - 16.0) / 22.0, 0.0, 1.0)[..., None]
    parch = np.zeros((h, w, 3), dtype=np.float32)
    parch[..., 0] = 236.0 * (0.86 + 0.14 * top_sh[..., 0])
    parch[..., 1] = 223.0 * (0.85 + 0.15 * top_sh[..., 0])
    parch[..., 2] = 194.0 * (0.83 + 0.17 * top_sh[..., 0])
    # 保留 22% 原木纹肌理让槽底有温润纸木感
    blended = parch * 0.78 + np.clip(arr[..., :3] * 1.25, 0, 255) * 0.22
    arr[..., :3] = arr[..., :3] * (1.0 - inside) + blended * inside
    out = Image.fromarray(np.clip(np.round(arr), 0, 255).astype(np.uint8), mode="RGBA")
    out = mirror_lr(out).resize((160, 160), Image.Resampling.LANCZOS)
    out.save(ART / "ui_battle_slot.png", optimize=True)
    print(f"[OK] ui_battle_slot.png ({out.size})")
    return out


def split_3_buttons():
    """3. 切分并烘焙 3 枚手绘 3D 宋风漆器按钮 + 提取全游通用手绘雕金云纹按钮边框 skin_btn_rim.png！"""
    src = find_latest(BRAIN, "song_dynasty_ui_buttons_sheet_v2_*.jpg")
    raw = Image.open(src).convert("RGB")
    W, H = raw.size
    # 按 3 等分竖切（每行一颗按钮）
    row_names = ["ui_btn_crimson_3d", "ui_btn_amber_3d", "ui_btn_walnut_3d"]
    baked = {}
    for idx, name in enumerate(row_names):
        y0 = int(H * idx / 3)
        y1 = int(H * (idx + 1) / 3)
        band = raw.crop((0, y0, W, y1))
        cut = crop_alpha(cutout_white_bg(band, white_thresh=236, soft_band=26), pad=2)
        # 严格左右对称，消除斜角高光拉伸接缝
        sym = mirror_lr(cut)
        # 缩至 384x104（清晰 2x Retina 尺寸），均质化水平中段 [62..322]
        out = sym.resize((384, 104), Image.Resampling.LANCZOS)
        out = homogenize_h_center(out, border_x=64, strength=0.78, feather=16)
        out.save(ART / f"{name}.png", optimize=True)
        baked[name] = out
        print(f"[OK] {name}.png ({out.size})")

    # 从「琥珀金钮」提取纯手绘雕金云纹外框 -> 替换全局 skin_btn_rim.png (192x128, 9-slice border=44)！
    # （琥珀金与金铜外框同色系，绝不出现蓝/黑按钮四角漏红边的问题！）
    bake_global_btn_skin(baked["ui_btn_amber_3d"])
    return baked


def bake_global_btn_skin(gold_btn: Image.Image):
    """升级全局 skin_btn.png & skin_btn_rim.png (192x128, 严格保留 border=44 九宫格契约！)。"""
    bw, bh = 192, 128
    B = 44  # 与 Ui.SkinBtn / Ui.SkinRim 100% 一致！
    src = gold_btn.resize((360, 128), Image.Resampling.LANCZOS)
    corner = 52
    mid_w = bw - corner * 2
    rim_src = Image.new("RGBA", (bw, bh), (0, 0, 0, 0))
    rim_src.paste(src.crop((0, 0, corner, bh)), (0, 0))
    rim_src.paste(src.crop((src.width - corner, 0, src.width, bh)), (bw - corner, 0))
    mid_strip = src.crop((corner, 0, src.width - corner, bh)).resize((mid_w, bh), Image.Resampling.LANCZOS)
    rim_src.paste(mid_strip, (corner, 0))
    rim_src = mirror_lr(rim_src)

    arr = np.array(rim_src, dtype=np.float32)
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    y, x = np.mgrid[0:bh, 0:bw].astype(np.float32)
    # 精准抠空内面：保留四周 15px 雕金边框 + 四角精雕云纹铜包角（精准贴合八角内倒角，零杂色三角！）
    in_rect = (x >= 16) & (x <= bw - 17) & (y >= 16) & (y <= bh - 23)
    dc_tl = (x - 16) + (y - 16)
    dc_tr = ((bw - 17) - x) + (y - 16)
    dc_bl = (x - 16) + ((bh - 23) - y)
    dc_br = ((bw - 17) - x) + ((bh - 23) - y)
    oct_inside = in_rect & (dc_tl >= 19) & (dc_tr >= 19) & (dc_bl >= 21) & (dc_br >= 21)
    # 软羽化 1.2px 让内框过渡极度丝滑
    mask_im = Image.fromarray((oct_inside.astype(np.uint8) * 255), mode="L").filter(ImageFilter.GaussianBlur(1.2))
    rm = np.array(mask_im, dtype=np.float32) / 255.0
    arr[:, :, 3] = a * (1.0 - rm)
    # 同步把金框外沿略调为沉稳古铜金，适配红/金/蓝/黑全系按钮
    arr[:, :, 0] = np.clip(arr[:, :, 0] * 0.96, 0, 255)
    arr[:, :, 1] = np.clip(arr[:, :, 1] * 0.95, 0, 255)
    arr[:, :, 2] = np.clip(arr[:, :, 2] * 0.90, 0, 255)
    rim_out = Image.fromarray(np.clip(np.round(arr), 0, 255).astype(np.uint8), mode="RGBA")
    rim_out = homogenize_h_center(rim_out, border_x=B + 4, strength=0.85, feather=8)
    rim_out.save(ART / "skin_btn_rim.png", optimize=True)

    # 同步生成 4× 超采 3D 厚底可染色漆面底板 skin_btn.png (192x128, border=44)
    SS = 4
    W, H = bw * SS, bh * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = (W - 1) * 0.5, (H - 1) * 0.5
    rad = 18.0 * SS
    pad_x, pad_y = 6.0 * SS, 6.0 * SS
    hx, hy = W * 0.5 - pad_x - rad, H * 0.5 - pad_y - rad
    d = np.hypot(np.maximum(np.abs(xx - cx) - hx, 0.0), np.maximum(np.abs(yy - cy) - hy, 0.0)) - rad
    alpha = np.clip(0.5 - d, 0.0, 1.0)
    yn = yy / float(H)
    # 3D 漆器立面：顶高光亮带 -> 饱满主面 -> 下沿立体暗厚唇（让任意染色按钮都像烤漆木牌！）
    lum = np.where(
        yn < 0.44,
        246.0 - 26.0 * (yn / 0.44),
        np.where(
            yn < 0.80,
            214.0 - 38.0 * ((yn - 0.44) / 0.36),
            142.0 - 28.0 * ((yn - 0.80) / 0.20),
        ),
    )
    # 顶部高光反光条（严格水平均匀，零接缝拉伸）
    top_hi = np.clip(1.0 - np.abs(yn - 0.145) / 0.032, 0.0, 1.0) * 34.0
    # 底部立体唇棱反光线
    lip_line = np.clip(1.0 - np.abs(yn - 0.79) / 0.015, 0.0, 1.0) * 18.0
    v = np.clip(lum + top_hi + lip_line, 0, 255)
    out_arr = np.zeros((H, W, 4), dtype=np.uint8)
    out_arr[..., 0] = np.round(v).astype(np.uint8)
    out_arr[..., 1] = np.round(v).astype(np.uint8)
    out_arr[..., 2] = np.round(v).astype(np.uint8)
    out_arr[..., 3] = np.round(alpha * 255.0).astype(np.uint8)
    btn_face = Image.fromarray(out_arr, mode="RGBA").resize((bw, bh), Image.Resampling.LANCZOS)
    btn_face.save(ART / "skin_btn.png", optimize=True)
    print(f"[OK] skin_btn.png + skin_btn_rim.png ({bw}x{bh}, b={B})")


def bake_dock_and_topbar():
    """4. 烘焙战场底栏乌木雕花战案底板 ui_battle_dock_bg.png (1080x440) 与 顶栏大漆雕金梁 ui_battle_top_bar.png (1080x120)。"""
    # 检查是否有新绘制的 16:9 战案图；有则优先用，否则由手绘宋风云纹雕金 nav_dock_bg.png 调温合成！
    raw_desk = find_latest(BRAIN, "*war_desk*")
    if raw_desk and raw_desk.suffix.lower() in (".jpg", ".jpeg", ".png"):
        im = Image.open(raw_desk).convert("RGBA")
        # 裁去金属横梁上方多余的第一条木板（前 11.2%），让雕金云纹铜铆梁精准成为战场与操控台的物理硬顶边！
        top_cut = int(im.height * 0.112)
        cropped = im.crop((0, top_cut, im.width, im.height))
        dock = cropped.resize((1080, 440), Image.Resampling.LANCZOS)
        # 下半区适度压沉木色确保按钮与宣纸槽极高对比度（保持顶部铜梁满亮度！）
        arr = np.array(dock, dtype=np.float32)
        yn = np.linspace(0, 1, 440, dtype=np.float32)[:, None, None]
        darken = np.where(yn < 0.08, 1.0, 0.90 - 0.20 * ((yn - 0.08) / 0.92))
        arr[:, :, :3] *= darken
        dock = Image.fromarray(np.clip(np.round(arr), 0, 255).astype(np.uint8), mode="RGBA")
        dock.save(ART / "ui_battle_dock_bg.png", optimize=True)
        print(f"[OK] ui_battle_dock_bg.png from painted master ({raw_desk.name}, top_cut={top_cut}px)")
    else:
        # 使用同源手绘宋风雕金云纹 nav_dock_bg.png 调温至深胡桃木大漆 + 延伸木纹底面！
        src = Image.open(CODE2_UI / "nav_dock_bg.png").convert("RGBA")
        warm = warm_indigo_to_walnut(src, target_dark=(34, 21, 13), target_mid=(54, 34, 21))
        # 上半保留原手绘雕金云纹檐口（高 180），下半无缝延展深胡桃木纹暗底（总高 440）
        top_part = warm.resize((1080, 190), Image.Resampling.LANCZOS)
        dock = Image.new("RGBA", (1080, 440), (24, 14, 9, 255))
        # 下部木纹暗板带微妙竖向渐变和云纹压底
        bot_strip = top_part.crop((0, 96, 1080, 174)).resize((1080, 270), Image.Resampling.LANCZOS)
        ba = np.array(bot_strip, dtype=np.float32)
        yn = np.linspace(0, 1, 270, dtype=np.float32)[:, None, None]
        ba[:, :, :3] *= (0.92 - 0.24 * yn)
        dock.paste(Image.fromarray(np.clip(np.round(ba), 0, 255).astype(np.uint8), mode="RGBA"), (0, 170))
        dock.alpha_composite(top_part.crop((0, 0, 1080, 176)), (0, 0))
        dock.save(ART / "ui_battle_dock_bg.png", optimize=True)
        print("[OK] ui_battle_dock_bg.png from warm-harmonized Song cloud-scroll dock")

    # 顶栏黑漆雕金梁：由同源手绘雕金云纹 nav_dock_bg 倒置（让精致云纹金边落在顶栏下沿托住战场！）
    src_hdr = Image.open(CODE2_UI / "nav_dock_bg.png").convert("RGBA")
    warm_hdr = warm_indigo_to_walnut(src_hdr, target_dark=(30, 18, 11), target_mid=(48, 30, 18))
    flipped = warm_hdr.transpose(Image.FLIP_TOP_BOTTOM).resize((1080, 128), Image.Resampling.LANCZOS)
    flipped.save(ART / "ui_battle_top_bar.png", optimize=True)
    print("[OK] ui_battle_top_bar.png (1080x128)")


def bake_global_panel_title_slot_disc():
    """5. 全面升级全局共享皮肤：skin_panel / skin_title / skin_slot / skin_disc（100% 兼容既有九宫格 border！）。"""
    # (A) skin_panel.png (256x256, border=68)：手绘宋风四角鎏金卷草框（中间挖透明，留给 skin_paper）
    src_p = Image.open(CODE2_UI / "lord_drawer_panel.png").convert("RGBA").resize((256, 256), Image.Resampling.LANCZOS)
    arr = np.array(src_p, dtype=np.float32)
    h, w, _ = arr.shape
    # 把外缘冷金微调暖金，并把中心纯浅米白宣纸挖透（保护四角 64px 鎏金云纹与 18px 立体雕金边框！）
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    lum = 0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]
    sat = arr[..., :3].max(axis=2) - arr[..., :3].min(axis=2)
    # 中心亮宣纸：在 [18..238] 内且亮度 > 224 且低饱和（非雕金角花）
    in_inner = (x >= 18) & (x <= w - 19) & (y >= 18) & (y <= h - 19)
    is_paper = in_inner & (lum > 218) & (sat < 38)
    # 保护最外 14px 框边
    # 轻微羽化内边缘
    pm = Image.fromarray((is_paper.astype(np.uint8) * 255), mode="L").filter(ImageFilter.GaussianBlur(1.2))
    pm_f = np.array(pm, dtype=np.float32) / 255.0
    # 框体加一道深胡桃木大漆外描背衬，让它在暗场弹窗上更有厚重宋风大漆质感！
    arr[..., 3] = arr[..., 3] * (1.0 - pm_f)
    # 提暖鎏金光泽
    arr[..., 0] = np.clip(arr[..., 0] * 1.02 + 2, 0, 255)
    arr[..., 2] = np.clip(arr[..., 2] * 0.90, 0, 255)
    panel_fg = Image.fromarray(np.clip(np.round(arr), 0, 255).astype(np.uint8), mode="RGBA")
    panel_fg = mirror_lr(panel_fg)
    # 背面叠一道沉稳胡桃木大漆外沿（宽 24px，透明中空），让浅宣纸内页与黑漆弹窗底形成极高对比
    bg_lac = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    dr = ImageDraw.Draw(bg_lac)
    dr.rounded_rectangle([2, 2, 253, 253], radius=24, fill=(28, 17, 11, 250))
    dr.rounded_rectangle([22, 22, 233, 233], radius=14, fill=(0, 0, 0, 0))
    # 用 alpha 合成：大漆外框 + 手绘雕金云纹框盖在上面
    bg_lac.alpha_composite(panel_fg)
    bg_lac.save(ART / "skin_panel.png", optimize=True)
    print("[OK] skin_panel.png (256x256, b=68)")

    # (B) skin_slot.png (256x96, border=46)：手绘工作室高定雕金珐琅胶囊 pill_obsidian 调温至宋代胡桃大漆！
    src_s = Image.open(PILL_KIT / "pill_obsidian.png").convert("RGBA")
    warm_s = warm_indigo_to_walnut(src_s, target_dark=(30, 19, 12), target_mid=(48, 30, 19))
    slot_out = mirror_lr(warm_s).resize((256, 96), Image.Resampling.LANCZOS)
    slot_out = homogenize_h_center(slot_out, border_x=52, strength=0.85, feather=10)
    slot_out.save(ART / "skin_slot.png", optimize=True)
    print("[OK] skin_slot.png (256x96, b=46)")

    # (C) skin_title.png (400x132, horizontal border=110)：由高定雕金胶囊与黑漆牌匾精炼合成！
    # 采用手绘雕金云纹端帽（从 pill_obsidian + pill_gold 双层雕花）叠在宋代鎏金牌匾上
    src_t = Image.open(PILL_KIT / "pill_obsidian.png").convert("RGBA")
    warm_t = warm_indigo_to_walnut(src_t, target_dark=(32, 19, 12), target_mid=(58, 35, 21))
    # 放大并精修为 400x132 宽匾，两端雕金如意云纹饱满清晰，中段均质零接缝
    title_out = warm_t.resize((400, 132), Image.Resampling.LANCZOS)
    title_out = homogenize_h_center(title_out, border_x=110, strength=0.88, feather=16)
    title_out.save(ART / "skin_title.png", optimize=True)
    print("[OK] skin_title.png (400x132, b=110)")

    # (D) skin_disc.png (256x256)：4× 超采手绘感青铜雕金圆章（加雕金回纹铆钉点 + 温润立体漆心高光）
    SS = 4
    N = 256 * SS
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    cx, cy = (N - 1) * 0.5, (N - 1) * 0.5
    dx, dy = x - cx, y - cy
    dist = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)
    R = N * 0.485
    up = -dy / np.maximum(dist, 1.0)
    e = R - dist

    def band(val, a, b):
        return np.clip(val - a + 1.0, 0, 1) * np.clip(b - val + 1.0, 0, 1)

    # 立体雕金环（带微妙 12 节浮雕暗纹质感）
    flute = 0.94 + 0.06 * np.cos(ang * 12.0)
    g_t = np.clip((e - 12) / 48.0, 0, 1)
    g_k = np.clip(1.0 - np.abs(g_t - 0.36) / 0.64, 0, 1) ** 1.2
    lit = np.clip(0.55 + 0.45 * up, 0, 1)
    gold_rgb = np.stack([
        (118 + 132 * g_k) * (0.76 + 0.24 * lit) * flute,
        (82 + 124 * g_k) * (0.74 + 0.26 * lit) * flute,
        (34 + 78 * g_k) * (0.72 + 0.28 * lit) * flute,
    ], axis=-1)

    # 深胡桃大漆立体章心（上部温润反光弧）
    rr = np.clip(np.hypot(dx, dy + N * 0.10) / (R * 0.85), 0, 1)[..., None]
    lac = np.array([76, 46, 28], float) * (1 - rr) + np.array([22, 13, 8], float) * rr
    gloss = np.clip(1.0 - np.hypot(dx / 0.85, dy + R * 0.34) / (R * 0.48), 0, 1)[..., None] * 26.0
    lac = np.clip(lac + gloss, 0, 255)

    edge_c = np.array([18, 10, 6], float)
    inner_gold = np.array([226, 186, 108], float)

    rgb = np.zeros((N, N, 3), dtype=np.float32)
    a_acc = np.zeros((N, N), dtype=np.float32)
    for cov, col, op in [
        (band(e, 0, 9999), edge_c, 1.0),
        (band(e, 14, 66), gold_rgb, 1.0),
        (band(e, 66, 78), edge_c, 1.0),
        (band(e, 78, 9999), lac, 1.0),
        (band(e, 94, 104), inner_gold * (0.75 + 0.25 * lit[..., None]), 0.85),
    ]:
        col_b = np.broadcast_to(col, (N, N, 3)) if np.ndim(col) == 1 else col
        k = cov * op
        rgb = rgb * (1 - k[..., None]) + col_b * k[..., None]
        a_acc = a_acc * (1 - k) + k

    # 四方位镶嵌 4 颗精致金菱钉（严格落在金圈环上）
    out_hi = Image.fromarray(np.concatenate([np.clip(np.round(rgb), 0, 255), np.clip(np.round(a_acc * 255), 0, 255)[..., None]], axis=-1).astype(np.uint8), mode="RGBA")
    dr2 = ImageDraw.Draw(out_hi)
    ring_r = R - 40
    for deg in (0, 90, 180, 270):
        rx = cx + math.cos(math.radians(deg)) * ring_r
        ry = cy + math.sin(math.radians(deg)) * ring_r
        s = 14
        dr2.polygon([(rx, ry - s), (rx + s, ry), (rx, ry + s), (rx - s, ry)], fill=(252, 224, 152, 255), outline=(44, 26, 12, 255))
    disc_out = out_hi.resize((256, 256), Image.Resampling.LANCZOS)
    disc_out.save(ART / "skin_disc.png", optimize=True)
    print("[OK] skin_disc.png (256x256)")


def bake_warm_obsidian_pill():
    """6. 将 studio pill_obsidian.png 的冷蓝内底无痕调温为宋代乌木大漆黑曜石，保留全部立体金边与釉面高光（幂等）。"""
    src_studio = Path("/Users/huyi/dk_proj/game-skills/skills/10-dev/02-ui-ux/minigame-ui-ux/assets/pill_kit/pill_obsidian.png")
    src = src_studio if src_studio.exists() else ART / "pill_obsidian.png"
    if not src.exists():
        return
    im = Image.open(src).convert("RGBA")
    warm = warm_indigo_to_walnut(im, target_dark=(24, 15, 10), target_mid=(52, 34, 21))
    warm.save(ART / "pill_obsidian.png", optimize=True)
    print(f"[OK] pill_obsidian.png warm-harmonized ({warm.size})")


def render_proof():
    """生成深色石板底板全套件自检图，供肉眼核验零白边、零接缝、全风格统一。"""
    canvas = Image.new("RGBA", (1280, 960), (26, 30, 38, 255))
    dr = ImageDraw.Draw(canvas)
    dr.text((24, 14), "SONG-DYNASTY HANDCRAFTED UI KIT PROOF (v1.4.0) — Dark Slate Halo & Symmetry Check", fill=(242, 226, 186))

    items = [
        ("ui_battle_dock_bg.png", (24, 48), (620, 252)),
        ("ui_battle_top_bar.png", (664, 48), (590, 72)),
        ("ui_battle_bench.png", (664, 142), (590, 118)),
        ("ui_btn_crimson_3d.png", (24, 324), (360, 98)),
        ("ui_btn_amber_3d.png", (408, 324), (360, 98)),
        ("ui_btn_walnut_3d.png", (792, 324), (360, 98)),
        ("skin_panel.png", (24, 450), (220, 220)),
        ("skin_title.png", (268, 450), (380, 126)),
        ("skin_slot.png", (268, 594), (320, 82)),
        ("skin_disc.png", (676, 450), (160, 160)),
        ("ui_battle_slot.png", (860, 450), (160, 160)),
        ("skin_btn_rim.png", (1044, 450), (200, 134)),
        ("pill_obsidian.png", (24, 710), (280, 70)),
        ("pill_gold.png", (328, 710), (280, 70)),
        ("pill_crimson.png", (632, 710), (280, 70)),
        ("pill_jade.png", (936, 710), (280, 70)),
    ]
    for name, (x, y), (w, h) in items:
        p = ART / name
        if not p.exists():
            continue
        im = Image.open(p).convert("RGBA").resize((w, h), Image.Resampling.LANCZOS)
        canvas.alpha_composite(im, (x, y))
        dr.text((x, y + h + 4), name, fill=(185, 198, 218))

    out_p = BRAIN / "scratch" / "song_ui_kit_proof.png"
    out_p.parent.mkdir(parents=True, exist_ok=True)
    canvas.convert("RGB").save(out_p)
    print(f"[PROOF] {out_p}")


def main():
    bake_bench_tray()
    bake_battle_slot()
    split_3_buttons()
    bake_dock_and_topbar()
    bake_global_panel_title_slot_disc()
    bake_warm_obsidian_pill()
    render_proof()


if __name__ == "__main__":
    main()
