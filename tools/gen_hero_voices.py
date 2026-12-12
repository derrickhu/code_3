#!/usr/bin/env python3
"""生成《营救宋江》核心 18 位天罡好汉与 8 组合体绝技国风语音喝彩。
输出至 Assets/StreamingAssets/Voice/*.mp3（零首包占用，CDN 增量上传，开局按卡池预载）。

依赖：edge-tts, ffmpeg
用法：python3 tools/gen_hero_voices.py
"""
import asyncio
import json
import os
import pathlib
import subprocess
import tempfile
import edge_tts

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT_DIR = ROOT / "Assets" / "StreamingAssets" / "Voice"
OUT_DIR.mkdir(parents=True, exist_ok=True)

# 音色分配：
# - zh-CN-YunjianNeural : 豪放热血侠客/猛将（鲁智深、武松、李逵、秦明、林冲、史进、关胜、卢俊义、杨志）
# - zh-CN-YunyangNeural : 沉稳儒雅寨主/军师/道长（宋江、吴用、公孙胜、朱武、花荣）
# - zh-CN-YunxiNeural   : 潇洒清朗俊杰（燕青、戴宗）
# - zh-CN-XiaoxiaoNeural / zh-CN-XiaoyiNeural : 飒爽侠女 / 泼辣女掌柜（扈三娘、孙二娘）

VOICES = [
    # 18 位高频核心好汉（HeroId 对应文件名全部小写）
    ("vo_hero_songjiang",     "zh-CN-YunyangNeural", "+6%",  "-2Hz", "替天行道！梁山兄弟，随我破阵！"),
    ("vo_hero_wusong",        "zh-CN-YunjianNeural", "+10%", "-3Hz", "景阳冈的虎都打得，区区官兵何足道哉！"),
    ("vo_hero_linchong",      "zh-CN-YunjianNeural", "+8%",  "-2Hz", "风雪山神庙，丈八蛇矛取尔首级！"),
    ("vo_hero_luzhishen",     "zh-CN-YunjianNeural", "+6%",  "-7Hz", "哈哈！洒家这禅杖，专打不平之辈！"),
    ("vo_hero_likui",         "zh-CN-YunjianNeural", "+16%", "-5Hz", "杀杀杀！铁牛双斧，劈开一条血路！"),
    ("vo_hero_wuyong",        "zh-CN-YunyangNeural", "+4%",  "+0Hz", "运筹帷幄，敌军已入我掌中！"),
    ("vo_hero_gongsunsheng",  "zh-CN-YunyangNeural", "+3%",  "-4Hz", "道法自然，九天玄雷听吾号令！"),
    ("vo_hero_huarong",       "zh-CN-YunxiNeural",   "+10%", "+0Hz", "神臂弓开，百步之外矢无虚发！"),
    ("vo_hero_shijin",        "zh-CN-YunjianNeural", "+12%", "+1Hz", "九纹龙在此，谁敢前来一战！"),
    ("vo_hero_lujunyi",       "zh-CN-YunjianNeural", "+6%",  "-4Hz", "玉麒麟亲临，三军将士破敌扬威！"),
    ("vo_hero_guansheng",     "zh-CN-YunjianNeural", "+5%",  "-6Hz", "青龙偃月刀下，岂容贼寇猖狂！"),
    ("vo_hero_qinming",       "zh-CN-YunjianNeural", "+14%", "-3Hz", "霹雳火起，狼牙棒扫平贼营！"),
    ("vo_hero_husanniang",    "zh-CN-XiaoxiaoNeural","+12%", "+2Hz", "双刀流光，看一丈青如何破阵！"),
    ("vo_hero_yanqing",       "zh-CN-YunxiNeural",   "+12%", "+4Hz", "浪子燕青来也，弩箭无声索魂！"),
    ("vo_hero_daizong",       "zh-CN-YunxiNeural",   "+15%", "+2Hz", "神行甲马起，全军疾行如风！"),
    ("vo_hero_yangzhi",       "zh-CN-YunjianNeural", "+8%",  "-2Hz", "青面兽宝刀出鞘，吹毛断发！"),
    ("vo_hero_zhuwu",         "zh-CN-YunyangNeural", "+6%",  "+1Hz", "神机奇阵已成，敌寇插翅难飞！"),
    ("vo_hero_sunerniang",    "zh-CN-XiaoyiNeural",  "+12%", "+3Hz", "客官慢走，十字坡的烈酒管够！"),

    # 8 组双将合体绝技（ComboDef.Id 0..7）
    ("vo_combo_0", "zh-CN-YunjianNeural", "+12%", "+0Hz", "少华龙蛇阵！青金双龙破敌营！"),
    ("vo_combo_1", "zh-CN-YunjianNeural", "+9%",  "-5Hz", "野猪林断风雪！寒矛禅杖镇四方！"),
    ("vo_combo_2", "zh-CN-YunjianNeural", "+11%", "-2Hz", "血刃及时雨！刀光起处义气存！"),
    ("vo_combo_3", "zh-CN-YunyangNeural", "+8%",  "-3Hz", "五雷破天阵！九天玄雷荡乾坤！"),
    ("vo_combo_4", "zh-CN-YunjianNeural", "+15%", "-4Hz", "霹雳铁斧狂岚！焚天裂地杀个痛快！"),
    ("vo_combo_5", "zh-CN-YunjianNeural", "+10%", "-1Hz", "神臂玉麟斩！箭贯长虹破千军！"),
    ("vo_combo_6", "zh-CN-YunjianNeural", "+7%",  "-5Hz", "青龙宝刀镇江山！一刀霜寒震九州！"),
    ("vo_combo_7", "zh-CN-XiaoxiaoNeural","+14%", "+2Hz", "一丈神行奇袭！疾风双刃定乾坤！"),
]


async def synth_one(item, sem):
    key, voice, rate, pitch, text = item
    out_mp3 = OUT_DIR / f"{key}.mp3"
    async with sem:
        with tempfile.TemporaryDirectory() as td:
            raw_mp3 = pathlib.Path(td) / f"{key}_raw.mp3"
            comm = edge_tts.Communicate(text=text, voice=voice, rate=rate, pitch=pitch)
            await comm.save(str(raw_mp3))
            # 裁剪前后空白静音、轻微人声高通+清晰度均衡、标准化响度 -14 LUFS、24kHz 单声道 48kbps
            af = (
                "silenceremove=start_periods=1:start_silence=0.03:start_threshold=-45dB,"
                "areverse,silenceremove=start_periods=1:start_silence=0.04:start_threshold=-45dB,areverse,"
                "highpass=f=90,equalizer=f=3200:t=q:w=1.2:g=2.5,"
                "loudnorm=I=-14:TP=-1.5:LRA=7"
            )
            cmd = [
                "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
                "-i", str(raw_mp3),
                "-af", af,
                "-ac", "1", "-ar", "24000", "-b:a", "48k",
                str(out_mp3),
            ]
            subprocess.run(cmd, check=True)
            # 探测时长
            probe = subprocess.check_output([
                "ffprobe", "-v", "error", "-show_entries", "format=duration",
                "-of", "default=noprint_wrappers=1:nokey=1", str(out_mp3)
            ]).decode().strip()
            dur = float(probe) if probe else 0.0
            size = out_mp3.stat().st_size
            return {"key": key, "voice": voice, "dur": round(dur, 2), "bytes": size, "text": text}


async def main():
    sem = asyncio.Semaphore(4)
    results = await asyncio.gather(*(synth_one(it, sem) for it in VOICES))
    total_bytes = sum(r["bytes"] for r in results)
    print(f"Generated {len(results)} voice clips, total = {total_bytes / 1024:.1f} KB")
    for r in results:
        print(f"  {r['key']:22s}  {r['dur']:4.2f}s  {r['bytes']/1024:5.1f}KB  {r['text']}")
    manifest = OUT_DIR / "manifest.json"
    manifest.write_text(json.dumps(results, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    asyncio.run(main())
