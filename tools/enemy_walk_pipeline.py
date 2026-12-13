#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
《营救宋江》官兵 8 帧自然行走动画生产管线（Vidu 图生视频 -> 自动周期检测 -> BiRefNet 零白边抠图 -> 躯干质心+脚底锁地对齐）

用法:
  1) 准备白底参考图:
     /usr/bin/python3 tools/enemy_walk_pipeline.py prep --enemy en_zu --dir walk
  2) 从视频抽取 8 帧无缝循环并生成对比图与 GIF:
     /usr/bin/python3 tools/enemy_walk_pipeline.py extract --enemy en_zu --dir walk --video /path/to/clip.mp4 [--install]
  3) 生成全部 6 官兵 × 3 方向（新旧对比）总览表:
     /usr/bin/python3 tools/enemy_walk_pipeline.py sheet --dir walk --out /tmp/walk_sheet.png
"""

import argparse
import json
import os
import subprocess
import sys
from pathlib import Path
from typing import Dict, List, Optional, Tuple

os.environ.setdefault("OMP_NUM_THREADS", "8")

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[1]
RES_ART = ROOT / "Assets" / "Resources" / "Art"
CDN_ART = ROOT / "Assets" / "ArtCdn"
WORK_ROOT = Path("/Users/huyi/dk_proj/game_assets/code_3/assets/anim_v2")

CANVAS = 512
FIG_EN = 340          # 统一官兵身高像素（与 Art.EnemyFigure = 340/512 完全对齐，侧/正/背 100% 同高！）
FOOT_RATIO = 0.86     # 脚底固定在画布 y = 0.86 * 512 = 440px（与 Art.FigureFoot = 0.86 完全对齐）
ALPHA_CUTOFF = 12
TARGET_FRAMES = 8

ENEMIES = ["en_zu", "en_zu2", "en_chai", "en_jia", "en_bu", "en_xianwei"]
DIRS = ["walk", "front", "back"]

# 各官兵专属外观与步态描述（彻底杜绝高抬腿正步/僵直滑步）
ENEMY_DESC: Dict[str, Dict[str, str]] = {
    "en_zu": {
        "cn": "刀卒",
        "who": "chibi Song dynasty imperial foot soldier wearing dark iron lamellar armor, helmet with red plume, holding a curved steel saber in one hand",
        "gait_walk": "steady brisk natural walking cycle on an invisible treadmill, normal relaxed low foot clearance heel-to-toe stride (NEVER high-knee marching, keep knees low and natural), subtle vertical torso bob, arms and curved saber swinging gently in opposition to the legs, red helmet plume bobbing softly",
        "gait_front": "steady natural walking cycle straight toward the camera on an invisible treadmill, staying centered at constant size (do NOT walk closer or grow bigger), alternating left and right boots stepping forward naturally with subtle knee bend, slight left-right weight shift and shoulder sway, arms and curved saber swinging naturally",
        "gait_back": "steady natural walking cycle straight away from the camera seen strictly from behind on an invisible treadmill, staying centered at constant size (do NOT shrink smaller), alternating left and right boots stepping forward naturally showing boot soles lifting slightly, subtle shoulder and hip sway, arms and saber swinging gently",
    },
    "en_zu2": {
        "cn": "枪卒",
        "who": "chibi Song dynasty imperial spearman wearing dark iron lamellar armor, helmet with red plume, carrying a long wooden-shafted steel spear upright at his side",
        "gait_walk": "steady brisk natural walking cycle on an invisible treadmill, normal relaxed low foot clearance heel-to-toe stride (NEVER high-knee marching, keep knees low and natural), subtle torso bob, spear held steadily slanted forward moving gently with the arm swing, free arm swinging in opposition to legs, red helmet plume bobbing softly",
        "gait_front": "steady natural walking cycle straight toward the camera on an invisible treadmill, staying centered at constant size (do NOT walk closer or grow bigger), alternating left and right legs stepping forward naturally with subtle weight shift, spear carried upright bobbing gently with each step, free arm swinging naturally",
        "gait_back": "steady natural walking cycle straight away from the camera seen strictly from behind on an invisible treadmill, staying centered at constant size (do NOT shrink smaller), alternating left and right boots stepping naturally, subtle shoulder sway, upright spear bobbing gently with each step",
    },
    "en_chai": {
        "cn": "急差",
        "who": "chibi Song dynasty fast county bailiff runner wearing navy blue cloth uniform, black scholar-official cap with rear ties, red waist sash, holding a short wooden baton",
        "gait_walk": "energetic natural light running/jogging cycle on an invisible treadmill, torso leaning slightly forward into the run, smooth natural alternating running strides with relaxed knees and quick feet pushing off behind, both arms pumping naturally in opposition holding the wooden baton, red waist sash fluttering slightly",
        "gait_front": "energetic natural light jogging cycle straight toward the camera on an invisible treadmill, staying centered at constant size (do NOT grow larger), brisk alternating legs stepping forward with natural knee bend, arms pumping energetically holding the baton, lively vertical bounce and red sash motion",
        "gait_back": "energetic natural light jogging cycle straight away from the camera seen strictly from behind on an invisible treadmill, staying centered at constant size (do NOT shrink smaller), brisk alternating boots lifting and kicking back naturally, arms pumping energetically with baton, lively torso bounce",
    },
    "en_jia": {
        "cn": "重甲",
        "who": "stocky bearded chibi Song dynasty heavy armored infantryman wearing thick dark red-trimmed lamellar armor, red-plumed helmet, carrying a large round wooden-and-iron shield",
        "gait_walk": "heavy grounded deliberate armored walking cycle on an invisible treadmill, solid low-lift plodding boot steps carrying heavy armor weight (NEVER high-knee marching), subtle heavy shoulder roll and torso weight shift on every footfall, round shield held steady with slight natural bounce, red helmet plume swaying gently",
        "gait_front": "heavy grounded deliberate armored walking cycle straight toward the camera on an invisible treadmill, staying centered at constant size (do NOT grow larger), sturdy alternating short boot steps, visible heavy left-right waddle weight shift of armored shoulders, round shield held firmly bobbing slightly",
        "gait_back": "heavy grounded deliberate armored walking cycle straight away from the camera seen strictly from behind on an invisible treadmill, staying centered at constant size (do NOT shrink smaller), sturdy alternating heavy boot steps, noticeable armored shoulder sway left and right, round shield shifting gently at side",
    },
    "en_bu": {
        "cn": "捕头",
        "who": "burly bearded chibi Song dynasty elite constable captain wearing dark red-trimmed armor, dark official peaked cap, carrying a heavy iron chain-flail in his hand and a sword at his waist",
        "gait_walk": "confident heavy authoritative marching walk cycle on an invisible treadmill, solid grounded natural boot strides with low natural knee clearance (NEVER high-knee goose-stepping), subtle swaggering shoulder roll and chest bob, iron chain-flail swinging slightly with natural inertia in time with the stride",
        "gait_front": "confident heavy authoritative walk cycle straight toward the camera on an invisible treadmill, staying centered at constant size (do NOT grow larger), solid alternating boot steps with natural knee bend and subtle swagger weight shift, iron chain-flail swinging gently at his side",
        "gait_back": "confident heavy authoritative walk cycle straight away from the camera seen strictly from behind on an invisible treadmill, staying centered at constant size (do NOT shrink smaller), solid alternating heavy boot steps, authoritative broad-shouldered sway left and right, chain-flail swaying slightly",
    },
    "en_xianwei": {
        "cn": "县尉",
        "who": "imposing bearded chibi Song dynasty county military magistrate boss wearing ornate black-and-gold trimmed armor, dark official cap with gold emblem, flowing crimson red cape, holding a gleaming broadsword",
        "gait_walk": "commanding heavy boss walk cycle on an invisible treadmill, powerful grounded natural strides with low deliberate boot steps (NEVER high-knee marching), dignified torso sway and subtle vertical step weight, broadsword carried confidently moving gently with his arm, crimson red cape billowing and trailing softly with each step",
        "gait_front": "commanding heavy boss walk cycle straight toward the camera on an invisible treadmill, staying centered at constant size (do NOT grow larger), powerful alternating boot steps with dignified weight shift, broadsword held at ready moving slightly with arm swing, crimson red cape flowing behind his shoulders",
        "gait_back": "commanding heavy boss walk cycle straight away from the camera seen strictly from behind on an invisible treadmill, staying centered at constant size (do NOT shrink smaller), powerful alternating heavy boot steps visible beneath the crimson red cape, broad shoulders swaying with command, red cape rippling smoothly with each step",
    },
}

_rembg_session = None


def get_rembg_session():
    global _rembg_session
    if _rembg_session is None:
        from rembg import new_session
        # 严格遵循 remove-background 规范：默认 birefnet-general + CPUExecutionProvider，禁用 CoreML
        _rembg_session = new_session("birefnet-general", providers=["CPUExecutionProvider"])
    return _rembg_session


def build_prompt(enemy: str, direction: str) -> str:
    d = ENEMY_DESC[enemy]
    if direction == "walk":
        facing = "facing strictly to the LEFT in 3/4 side view (keep facing LEFT, never turn toward the camera, never walk off frame)"
        gait = d["gait_walk"]
    elif direction == "front":
        facing = "facing strictly straight forward toward the viewer (keep facing straight ahead, never turn sideways)"
        gait = d["gait_front"]
    else:
        facing = "seen strictly from behind facing straight away from the viewer (keep back facing camera, never turn around)"
        gait = d["gait_back"]
    return (
        f"Single uninterrupted continuous shot on a completely empty pure solid white backdrop. "
        f"This exact illustrated {d['who']} walks continuously in place as if on an invisible treadmill, "
        f"staying centered at the exact same position and constant scale throughout the entire clip, {facing}. "
        f"Clear, lively, natural walking biomechanics: {gait}. "
        f"Preserve the exact original hand-drawn cel-shaded illustration style, thick dark ink outlines, colors, face, outfit, and weapon. "
        f"Completely locked static camera, pure empty white background only, no floor, no shadows, no cutaways, no borders."
    )


def prep_ref(enemy: str, direction: str, custom_src: Optional[str] = None) -> Tuple[Path, str]:
    """生成 1024×1024 纯白底居中参考图（人物占高 58%，留足前后迈步与武器摆动余量）。"""
    out_dir = WORK_ROOT / enemy / direction
    out_dir.mkdir(parents=True, exist_ok=True)
    ref_path = out_dir / "ref_white.png"

    if custom_src:
        src_path = Path(custom_src)
    elif direction == "walk":
        # 侧面优先用高清晰静态立绘（Assets/Resources/Art/en_*.png），全部天然朝左且线条最精良
        src_path = RES_ART / f"{enemy}.png"
    elif direction == "front":
        src_path = CDN_ART / f"{enemy}_front_0.png"
    else:
        src_path = CDN_ART / f"{enemy}_back_0.png"

    if not src_path.exists():
        raise FileNotFoundError(f"Missing reference sprite: {src_path}")

    im = Image.open(src_path).convert("RGBA")
    arr = np.array(im)
    # 兼容透明 PNG 与纯白底 JPG 参考图
    if (arr[..., 3] < 250).any():
        bb = im.getbbox()
        if bb:
            im = im.crop(bb)
    else:
        nonwhite = np.linalg.norm(arr[..., :3].astype(np.float32) - 255.0, axis=2) > 18.0
        ys, xs = np.where(nonwhite)
        if len(xs) > 10:
            im = im.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))

    canvas_sz = 1024
    target_h = int(canvas_sz * 0.56)
    scale = target_h / im.height
    nw = max(1, round(im.width * scale))
    nh = max(1, round(im.height * scale))
    if nw > int(canvas_sz * 0.68):
        scale = int(canvas_sz * 0.68) / im.width
        nw = max(1, round(im.width * scale))
        nh = max(1, round(im.height * scale))
    im = im.resize((nw, nh), Image.Resampling.LANCZOS)

    bg = Image.new("RGBA", (canvas_sz, canvas_sz), (255, 255, 255, 255))
    x = (canvas_sz - nw) // 2
    y = int(canvas_sz * 0.80) - nh
    bg.alpha_composite(im, (x, y))
    bg.convert("RGB").save(ref_path)

    prompt = build_prompt(enemy, direction)
    (out_dir / "prompt.txt").write_text(prompt + "\n", encoding="utf-8")
    return ref_path, prompt


def extract_video_frames(video_path: Path, frames_dir: Path) -> List[Path]:
    frames_dir.mkdir(parents=True, exist_ok=True)
    for old in frames_dir.glob("f_*.png"):
        old.unlink()
    subprocess.run(
        [
            "ffmpeg", "-y", "-loglevel", "error",
            "-i", str(video_path),
            str(frames_dir / "f_%04d.png"),
        ],
        check=True,
    )
    return sorted(frames_dir.glob("f_*.png"))


def quick_fg_mask(rgb: np.ndarray) -> np.ndarray:
    """快速白底前景分割，仅用于周期搜索（最终导出 8 帧使用 BiRefNet 精抠）。"""
    # 取四角中位背景色（抗轻微白平衡偏移）
    h, w, _ = rgb.shape
    corners = np.concatenate([
        rgb[:16, :16].reshape(-1, 3),
        rgb[:16, -16:].reshape(-1, 3),
        rgb[-16:, :16].reshape(-1, 3),
        rgb[-16:, -16:].reshape(-1, 3),
    ], axis=0)
    bg = np.median(corners, axis=0)
    dist = np.linalg.norm(rgb.astype(np.float32) - bg.astype(np.float32), axis=2)
    mask = dist > 22.0
    # 去掉孤立噪点，只留最大连通域（允许武器微分离）
    lab, n = ndimage.label(ndimage.binary_dilation(mask, iterations=3))
    if n == 0:
        return mask
    sizes = ndimage.sum(mask, lab, range(1, n + 1))
    main = int(np.argmax(sizes)) + 1
    return mask & (lab == main)


def normalize_patch_for_cycle(rgb: np.ndarray, mask: np.ndarray, size: int = 96) -> Tuple[np.ndarray, np.ndarray, Tuple[int, int, int, int]]:
    ys, xs = np.where(mask)
    if len(xs) < 40:
        return np.zeros((size, size, 3), np.float32), np.zeros((size, size), np.float32), (0, 0, 1, 1)
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    # 用躯干核心重心对齐 X，脚底对齐底部
    fh = y1 - y0
    ty0, ty1 = y0 + int(fh * 0.15), y0 + int(fh * 0.65)
    t_xs = np.where(mask[ty0:ty1, :])[1]
    cx = float(np.median(t_xs)) if len(t_xs) > 10 else 0.5 * (x0 + x1)
    box_h = max(fh, x1 - x0)
    pad = int(box_h * 0.12)
    side = box_h + pad * 2
    cx_i = int(round(cx))
    crop_x0 = cx_i - side // 2
    crop_y0 = y1 + pad - side

    H, W, _ = rgb.shape
    patch_rgb = np.full((side, side, 3), 255, dtype=np.uint8)
    patch_m = np.zeros((side, side), dtype=np.uint8)
    sx0, sy0 = max(0, crop_x0), max(0, crop_y0)
    sx1, sy1 = min(W, crop_x0 + side), min(H, crop_y0 + side)
    dx0, dy0 = sx0 - crop_x0, sy0 - crop_y0
    patch_rgb[dy0:dy0 + (sy1 - sy0), dx0:dx0 + (sx1 - sx0)] = rgb[sy0:sy1, sx0:sx1]
    patch_m[dy0:dy0 + (sy1 - sy0), dx0:dx0 + (sx1 - sx0)] = (mask[sy0:sy1, sx0:sx1].astype(np.uint8) * 255)

    im_rgb = Image.fromarray(patch_rgb).resize((size, size), Image.Resampling.BILINEAR)
    im_m = Image.fromarray(patch_m).resize((size, size), Image.Resampling.BILINEAR)
    return np.asarray(im_rgb, dtype=np.float32) / 255.0, np.asarray(im_m, dtype=np.float32) / 255.0, (x0, y0, x1, y1)


def find_best_cycle(frame_paths: List[Path], min_period: int = 16, max_period: int = 44) -> Tuple[int, int, dict]:
    """在视频帧序列中搜索最佳完整双步循环 [t0, t0 + T]，同时保证：
    1) 首尾无缝闭合（含 t0+1 vs t0+T+1 速度方向一致，杜绝半周期误判）
    2) 半周期处 (t0 + T//2) 腿部姿态与 t0 明显交替（真双步，不挑静止段）
    3) 高度稳定（无镜头缩放漂移）
    """
    n = len(frame_paths)
    patches_rgb, patches_m, heights, areas, clean_bg = [], [], [], [], []
    # 只关注下半身腿部运动权重的权重图（让周期匹配以脚步相位为主导！）
    S = 96
    leg_weight = np.ones((S, S), dtype=np.float32)
    leg_weight[int(S * 0.55):, :] = 3.0  # 腿脚区 3× 权重

    for p in frame_paths:
        rgb = np.asarray(Image.open(p).convert("RGB"))
        corners = np.concatenate([
            rgb[:16, :16].reshape(-1, 3),
            rgb[:16, -16:].reshape(-1, 3),
            rgb[-16:, :16].reshape(-1, 3),
            rgb[-16:, -16:].reshape(-1, 3),
        ], axis=0)
        is_white_bg = float(corners.mean()) > 235.0
        clean_bg.append(is_white_bg)
        m = quick_fg_mask(rgb)
        pr, pm, (x0, y0, x1, y1) = normalize_patch_for_cycle(rgb, m, S)
        patches_rgb.append(pr)
        patches_m.append(pm)
        heights.append(y1 - y0)
        areas.append(int(m.sum()))

    heights = np.array(heights, dtype=np.float32)
    clean_arr = np.array(clean_bg, dtype=bool)
    valid_hs = heights[clean_arr] if clean_arr.any() else heights
    med_h = float(np.median(valid_hs[min(6, len(valid_hs) - 1):])) if len(valid_hs) > 0 else 100.0

    def frame_diff(i: int, j: int) -> float:
        dm = np.abs(patches_m[i] - patches_m[j]) * leg_weight
        dr = np.mean(np.abs(patches_rgb[i] - patches_rgb[j]), axis=2) * leg_weight
        return float(0.65 * dm.mean() + 0.35 * dr.mean())

    def leg_diff(i: int, j: int) -> float:
        lo = int(S * 0.58)
        dm = np.abs(patches_m[i][lo:] - patches_m[j][lo:])
        dr = np.mean(np.abs(patches_rgb[i][lo:] - patches_rgb[j][lo:]), axis=2)
        return float(0.7 * dm.mean() + 0.3 * dr.mean())

    # 跳过开头前 8 帧启动过渡期
    start_min = min(8, max(0, n - min_period - 4))
    best_score = 1e9
    best_t0, best_T = start_min, min(24, max(8, n - start_min - 2))
    best_stats = {}

    for T in range(min_period, min(max_period + 1, n - start_min - 2)):
        for t0 in range(start_min, n - T - 2):
            if not clean_arr[t0:t0 + T + 2].all():
                continue
            seg_h = heights[t0:t0 + T + 1]
            h_drift = float((seg_h.max() - seg_h.min()) / max(1.0, med_h))
            if h_drift > 0.16:
                continue

            # 首尾闭合误差 + 邻帧方向连续误差（防半周期 / 反相匹配）
            seam0 = frame_diff(t0, t0 + T)
            seam1 = frame_diff(t0 + 1, t0 + T + 1)
            seam = 0.6 * seam0 + 0.4 * seam1

            # 采 8 帧检查腿部真实运动幅度（必须真正在迈步！）
            idxs = [t0 + round(k * T / TARGET_FRAMES) for k in range(TARGET_FRAMES)]
            step_motion = float(np.mean([leg_diff(idxs[k], idxs[(k + 1) % TARGET_FRAMES]) for k in range(TARGET_FRAMES)]))
            half_diff = leg_diff(idxs[0], idxs[TARGET_FRAMES // 2])
            quarter_diff = leg_diff(idxs[0], idxs[TARGET_FRAMES // 4])

            # 惩罚静止段和过小振幅；轻微偏好 20~36 帧完整双步周期
            if step_motion < 0.012:
                continue
            period_prior = 0.0 if 20 <= T <= 36 else 0.006 * min(abs(T - 20), abs(T - 36))
            # 鼓励饱满步态幅度，同时强约束首尾闭合
            score = seam + 0.25 * h_drift + period_prior - 0.18 * min(step_motion, 0.08) - 0.10 * min(half_diff, 0.10) - 0.08 * min(quarter_diff, 0.10)
            if score < best_score:
                best_score = score
                best_t0, best_T = t0, T
                best_stats = {
                    "t0": t0,
                    "period_frames": T,
                    "seam_err": round(seam, 5),
                    "leg_step_motion": round(step_motion, 5),
                    "half_cycle_leg_diff": round(half_diff, 5),
                    "height_drift": round(h_drift, 4),
                    "score": round(score, 5),
                }

    return best_t0, best_T, best_stats


def clean_matting(im_rgba: Image.Image) -> Image.Image:
    """BiRefNet 精抠后清理半透明白尘并保留主体（含相连武器）。"""
    arr = np.array(im_rgba)
    alpha = arr[..., 3]
    alpha[alpha < ALPHA_CUTOFF] = 0
    # 轻微去白边污色：对半透明过渡边缘避免白底渗色
    semi = (alpha > 0) & (alpha < 180)
    if semi.any():
        # 稍微压低半透明像素被白底污染的亮度
        rgb = arr[..., :3].astype(np.float32)
        a_f = (alpha.astype(np.float32) / 255.0)[..., None]
        # un-premultiply against white (255) conservatively
        unmix = np.clip((rgb - 255.0 * (1.0 - a_f) * 0.55) / np.maximum(a_f, 0.35), 0, 255)
        arr[..., :3] = np.where(semi[..., None], unmix.astype(np.uint8), arr[..., :3])

    mask = alpha > 0
    if mask.any():
        lab, n = ndimage.label(ndimage.binary_dilation(mask, iterations=5))
        if n > 1:
            sizes = ndimage.sum(mask, lab, range(1, n + 1))
            main = int(np.argmax(sizes)) + 1
            keep = lab == main
            # 保留靠近主体的小碎件（如铁链/红缨）
            arr[..., 3][~keep] = 0

    out = Image.fromarray(arr)
    bb = out.getbbox()
    return out.crop(bb) if bb else out


def torso_center_x(im: Image.Image) -> float:
    """按躯干+头部核心区域（高 12%..65%）计算水平质心，彻底消除迈腿导致的头部左右瞬移！"""
    a = np.array(im)[..., 3].astype(np.float32)
    h, w = a.shape
    band = a[int(h * 0.12):int(h * 0.65), :]
    col_sum = band.sum(axis=0)
    total = float(col_sum.sum())
    if total <= 1e-3:
        return w * 0.5
    xs = np.arange(w, dtype=np.float32)
    return float((col_sum * xs).sum() / total)


def core_body_height(im: Image.Image) -> float:
    """量主体人物身高（尽量不受头顶偶发高举枪尖干扰），用于统一缩放基准。"""
    a = np.array(im)[..., 3] > 20
    # 轻腐蚀滤掉细枪杆
    core = ndimage.binary_erosion(a, iterations=5)
    lab, n = ndimage.label(core)
    if n == 0:
        return float(im.height)
    sizes = ndimage.sum(core, lab, range(1, n + 1))
    main = int(np.argmax(sizes)) + 1
    ys = np.where((lab == main).any(axis=1))[0]
    return float(ys[-1] - ys[0] + 10)


def align_8_frames(
    cutouts: List[Image.Image],
    ref_body_ratio: Optional[float] = None,
) -> List[Image.Image]:
    """将 8 帧按统一比例缩放至 512×512：
    - 8 帧共用同一个中位缩放比，保留真实走路上下起伏（不强拉成同高！）
    - X 轴锁在躯干核心质心（头部稳如泰山，腿脚在身下自然摆动）
    - Y 轴脚底紧贴 y = 0.86 * 512 = 440px，且保证总身高严格等于 FIG_EN (340px)
    """
    full_hs = [f.height for f in cutouts]
    med_full_h = float(np.median(full_hs))
    scale = FIG_EN / max(1.0, med_full_h)

    # 先测缩放后是否会顶出画布或横向越界
    top_y = int(round(CANVAS * FOOT_RATIO))
    max_h_scaled = max(f.height * scale for f in cutouts)
    if max_h_scaled > top_y - 12:
        scale *= (top_y - 12) / max_h_scaled

    aligned: List[Image.Image] = []
    for f in cutouts:
        nw = max(1, round(f.width * scale))
        nh = max(1, round(f.height * scale))
        fr = f.resize((nw, nh), Image.Resampling.LANCZOS)
        cx = torso_center_x(fr)
        x = int(round(CANVAS * 0.5 - cx))
        y = int(round(top_y - nh))
        if x < 4:
            x = 4
        elif x + nw > CANVAS - 4:
            x = CANVAS - 4 - nw
        if y < 4:
            y = 4
        cv = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
        cv.alpha_composite(fr, (x, y))
        aligned.append(cv)
    return aligned


def render_preview(enemy: str, direction: str, new_frames: List[Image.Image], out_dir: Path):
    """输出：1) 8 帧双底色（战场羊皮纸 + 深石板）联系表（含旧版 4 帧对比）；2) 10fps 循环预览 GIF。"""
    cell = 160
    pad = 8
    old_frames = []
    for i in range(4):
        p = CDN_ART / f"{enemy}_{direction}_{i}.png"
        if p.exists():
            old_frames.append(Image.open(p).convert("RGBA"))

    # Contact sheet: Row 0 = OLD (4 frames on parchment), Row 1 = NEW 0..7 (parchment), Row 2 = NEW 0..7 (dark slate halo check)
    cols = max(8, len(new_frames))
    W = 110 + cols * (cell + pad) + pad
    H = 38 + 3 * (cell + pad) + pad
    sheet = Image.new("RGBA", (W, H), (24, 28, 36, 255))
    draw = ImageDraw.Draw(sheet)
    draw.text((12, 10), f"{enemy} ({ENEMY_DESC[enemy]['cn']}) [{direction}] — OLD 4f vs NEW 8f (BiRefNet + Torso-Lock)", fill=(240, 226, 190))

    rows_meta = [
        ("OLD (4f)", old_frames, (222, 210, 186, 255)),
        ("NEW (8f)\nParchment", new_frames, (222, 210, 186, 255)),
        ("NEW (8f)\nHaloCheck", new_frames, (28, 34, 44, 255)),
    ]
    for r, (label, frames, bg_col) in enumerate(rows_meta):
        y0 = 38 + r * (cell + pad)
        draw.text((10, y0 + cell // 2 - 12), label, fill=(220, 224, 232))
        for c, fr in enumerate(frames):
            x0 = 110 + c * (cell + pad)
            draw.rectangle([x0, y0, x0 + cell - 1, y0 + cell - 1], fill=bg_col, outline=(95, 102, 118, 255))
            foot_y = y0 + int(cell * FOOT_RATIO)
            draw.line([(x0, foot_y), (x0 + cell, foot_y)], fill=(220, 70, 70, 180), width=1)
            draw.line([(x0 + cell // 2, y0), (x0 + cell // 2, y0 + cell)], fill=(80, 140, 220, 100), width=1)
            sheet.alpha_composite(fr.resize((cell, cell), Image.Resampling.LANCZOS), (x0, y0))
            bb = fr.getbbox()
            if bb:
                hr = (bb[3] - bb[1]) / fr.height
                fr_bot = bb[3] / fr.height
                draw.text((x0 + 4, y0 + 2), f"#{c} h={hr:.2f} f={fr_bot:.2f}", fill=(255, 220, 120) if r == 2 else (30, 30, 120))

    sheet_path = out_dir / "contact_compare.png"
    sheet.convert("RGB").save(sheet_path)

    # Save animated GIF (side-by-side OLD vs NEW on sandstone ground!)
    gif_frames = []
    gw, gh = 260, 280
    for k in range(len(new_frames)):
        im = Image.new("RGBA", (gw * 2, gh), (206, 188, 158, 255))
        d2 = ImageDraw.Draw(im)
        # subtle road lines
        foot_px = 24 + int(240 * FOOT_RATIO)
        d2.line([(0, foot_px), (gw * 2, foot_px)], fill=(150, 128, 98, 255), width=2)
        d2.text((14, 6), f"OLD v1.3.8 ({len(old_frames)}f)", fill=(120, 30, 30))
        d2.text((gw + 14, 6), f"NEW v1.3.9 ({len(new_frames)}f) #{k}", fill=(20, 100, 50))
        if old_frames:
            of = old_frames[(k // 2) % len(old_frames)].resize((240, 240), Image.Resampling.LANCZOS)
            im.alpha_composite(of, (10, 24))
        nf = new_frames[k].resize((240, 240), Image.Resampling.LANCZOS)
        im.alpha_composite(nf, (gw + 10, 24))
        gif_frames.append(im.convert("P", palette=Image.Palette.ADAPTIVE))

    gif_path = out_dir / "preview_compare.gif"
    gif_frames[0].save(
        gif_path,
        save_all=True,
        append_images=gif_frames[1:],
        duration=105,  # ~9.5 fps (~0.84s full 2-step walk cycle)
        loop=0,
    )
    return sheet_path, gif_path


def run_extract(enemy: str, direction: str, video_path: Path, install: bool = False):
    from rembg import remove

    out_dir = WORK_ROOT / enemy / direction
    out_dir.mkdir(parents=True, exist_ok=True)
    frames_dir = out_dir / "raw_frames"
    all_frames = extract_video_frames(video_path, frames_dir)
    if len(all_frames) < 20:
        raise RuntimeError(f"Video too short ({len(all_frames)} frames): {video_path}")

    t0, T, stats = find_best_cycle(all_frames)
    picked_idxs = [t0 + round(k * T / TARGET_FRAMES) for k in range(TARGET_FRAMES)]
    stats["picked_indices"] = picked_idxs
    stats["total_video_frames"] = len(all_frames)
    print(f"[{enemy}/{direction}] cycle found: t0={t0}, T={T} ({T/24:.2f}s), picked={picked_idxs}, seam={stats['seam_err']}, leg_motion={stats['leg_step_motion']}")

    session = get_rembg_session()
    cutouts: List[Image.Image] = []
    for k, idx in enumerate(picked_idxs):
        src = Image.open(all_frames[idx]).convert("RGB")
        # 强制 4 边扩一点纯白边防主体贴边导致 BiRefNet 误切
        pad = 24
        padded = Image.new("RGB", (src.width + pad * 2, src.height + pad * 2), (255, 255, 255))
        padded.paste(src, (pad, pad))
        cut = remove(padded, session=session, post_process_mask=True)
        cut = clean_matting(cut)
        cutouts.append(cut)

    aligned = align_8_frames(cutouts)

    out_frames_dir = out_dir / "frames"
    out_frames_dir.mkdir(parents=True, exist_ok=True)
    for k, fr in enumerate(aligned):
        fr.save(out_frames_dir / f"{enemy}_{direction}_{k}.png", optimize=True)
        if install:
            fr.save(CDN_ART / f"{enemy}_{direction}_{k}.png", optimize=True)

    sheet_path, gif_path = render_preview(enemy, direction, aligned, out_dir)
    (out_dir / "cycle_stats.json").write_text(json.dumps(stats, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[{enemy}/{direction}] DONE -> {out_frames_dir} | sheet={sheet_path} | gif={gif_path} | installed={install}")


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)

    p_prep = sub.add_parser("prep")
    p_prep.add_argument("--enemy", required=True, choices=ENEMIES)
    p_prep.add_argument("--dir", required=True, choices=DIRS)
    p_prep.add_argument("--src", default=None)

    p_ext = sub.add_parser("extract")
    p_ext.add_argument("--enemy", required=True, choices=ENEMIES)
    p_ext.add_argument("--dir", required=True, choices=DIRS)
    p_ext.add_argument("--video", required=True)
    p_ext.add_argument("--install", action="store_true")

    p_bext = sub.add_parser("batch-extract")
    p_bext.add_argument("--dir", required=True, choices=DIRS)
    p_bext.add_argument("--enemies", nargs="+", default=ENEMIES)
    p_bext.add_argument("--video-name", default="raw_q2.mp4")
    p_bext.add_argument("--install", action="store_true")

    p_sheet = sub.add_parser("master-sheet")
    p_sheet.add_argument("--dir", required=True, choices=DIRS)
    p_sheet.add_argument("--out", required=True)

    args = ap.parse_args()
    if args.cmd == "prep":
        ref, prompt = prep_ref(args.enemy, args.dir, args.src)
        print("REF:", ref)
        print("PROMPT:", prompt)
    elif args.cmd == "extract":
        run_extract(args.enemy, args.dir, Path(args.video), install=args.install)
    elif args.cmd == "batch-extract":
        for en in args.enemies:
            vp = WORK_ROOT / en / args.dir / args.video_name
            if not vp.exists():
                print(f"[SKIP] missing {vp}")
                continue
            run_extract(en, args.dir, vp, install=args.install)
    elif args.cmd == "master-sheet":
        cell = 136
        pad = 6
        label_w = 100
        W = label_w + TARGET_FRAMES * (cell + pad) + pad
        H = 38 + len(ENEMIES) * (cell + pad) + pad
        cv = Image.new("RGBA", (W, H), (26, 30, 38, 255))
        draw = ImageDraw.Draw(cv)
        draw.text((12, 10), f"NEW 8-FRAME ANIMATIONS — DIRECTION: {args.dir.upper()} (All 6 Enemies, BiRefNet + Torso-Lock)", fill=(242, 228, 192))
        for r, en in enumerate(ENEMIES):
            y0 = 38 + r * (cell + pad)
            draw.text((10, y0 + cell // 2 - 12), f"{en}\n({ENEMY_DESC[en]['cn']})", fill=(228, 232, 240))
            fdir = WORK_ROOT / en / args.dir / "frames"
            for c in range(TARGET_FRAMES):
                x0 = label_w + c * (cell + pad)
                draw.rectangle([x0, y0, x0 + cell - 1, y0 + cell - 1], fill=(222, 210, 186, 255), outline=(100, 108, 124, 255))
                fy = y0 + int(cell * FOOT_RATIO)
                draw.line([(x0, fy), (x0 + cell, fy)], fill=(210, 60, 60, 180), width=1)
                draw.line([(x0 + cell // 2, y0), (x0 + cell // 2, y0 + cell)], fill=(70, 130, 210, 90), width=1)
                fp = fdir / f"{en}_{args.dir}_{c}.png"
                if fp.exists():
                    im = Image.open(fp).convert("RGBA")
                    cv.alpha_composite(im.resize((cell, cell), Image.Resampling.LANCZOS), (x0, y0))
                    bb = im.getbbox()
                    if bb:
                        hr = (bb[3] - bb[1]) / im.height
                        draw.text((x0 + 3, y0 + 2), f"#{c} h={hr:.2f}", fill=(30, 30, 120))
        Path(args.out).parent.mkdir(parents=True, exist_ok=True)
        cv.convert("RGB").save(args.out)
        print("MASTER SHEET:", args.out)


if __name__ == "__main__":
    main()
