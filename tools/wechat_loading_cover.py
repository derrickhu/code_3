#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
《营救宋江》微信启动封面与导出后补丁（严格对齐工作室 loading-screen-standard v2.0）：
1. 直接委托工作室统一合成器 compose_loading_cover.py（按项目根目录 loading-cover.json 复用官方 T/CADPA 12+ 徽章、
   墨金雕塑槽框、无缝底部暗场、菱纹饰线、48 字健康忠告、著作权人与自动同步的 vX.Y.Z 版本号，同步输出 Unity 纯净底图与
   带版本号微信封面，并像素级修补 wechat-minigame/minigame/game.js loadingPageConfig 与 8s 防卡死兜底）；
2. 随包拷贝分享图（share.jpg / share_sq.jpg）；
3. 关闭真机 QUIC/HTTP2 防止排行榜握手失败，并关闭开发版 __usePrivacyCheck__ 避免 112 报错。
"""

import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CONFIG = ROOT / "loading-cover.json"


def find_composer() -> Path:
    candidates = []
    for env_key in ("DEV_SKILL_ROOT", "GAME_SKILLS_ROOT"):
        v = os.environ.get(env_key)
        if v:
            candidates.append(Path(v) / "skills/10-dev/02-engine/minigame-ui-ux/scripts/compose_loading_cover.py")
    candidates.extend([
        Path.home() / ".gemini/config/plugins/game-skills/skills/minigame-ui-ux/scripts/compose_loading_cover.py",
        Path.home() / ".cursor/skills/minigame-ui-ux/scripts/compose_loading_cover.py",
        ROOT.parent / "game-skills/skills/10-dev/02-engine/minigame-ui-ux/scripts/compose_loading_cover.py",
        Path.home() / "dk_proj/game-skills/skills/10-dev/02-engine/minigame-ui-ux/scripts/compose_loading_cover.py",
    ])
    for c in candidates:
        if c.exists():
            return c.resolve()
    raise SystemExit("未找到工作室统一合成脚本 compose_loading_cover.py，请检查 game-skills 挂载路径")


def run_studio_composer(skip_game_js: bool = False) -> None:
    if not CONFIG.exists():
        raise SystemExit(f"缺少工作室标准配置文件: {CONFIG}")
    composer = find_composer()
    py = "/usr/bin/python3" if Path("/usr/bin/python3").exists() else sys.executable
    cmd = [py, str(composer), "--config", str(CONFIG), "--base-dir", str(ROOT)]
    if skip_game_js:
        cmd.append("--skip-game-js")
    r = subprocess.run(cmd, cwd=str(ROOT), check=False)
    if r.returncode != 0:
        raise SystemExit(f"compose_loading_cover.py 执行失败 (exit {r.returncode})")


TRANSPORT_HOOK = """// songjiang: Unity 的请求走插件，不经过 weapp-adapter。真机关掉 QUIC 和高性能模式，否则排行榜握手失败。
function lockSongjiangTransport() {
    if (typeof wx === 'undefined' || !wx.request || wx.request.__songjiangLocked) return;
    const raw = wx.request.bind(wx);
    function locked(opt) {
        if (opt && typeof opt === 'object') {
            opt.enableQuic = false;
            opt.enableHttp2 = false;
            opt.useHighPerformanceMode = false;
        }
        return raw(opt);
    }
    locked.__songjiangLocked = true;
    wx.request = locked;
}
lockSongjiangTransport();
"""


def patch_request_transport() -> None:
    """导出的适配器默认开 QUIC。真机握手失败，开调试才通，排行榜就显示连不上。"""
    path = ROOT / "wechat-minigame/minigame/weapp-adapter.js"
    if path.exists():
        js = path.read_text(encoding="utf-8")
        old = "enableHttp2: true,\n                                enableQuic: true,"
        new = "enableHttp2: false,\n                                enableQuic: false,"
        if old in js:
            path.write_text(js.replace(old, new, 1), encoding="utf-8")
            print("已关 weapp-adapter 的 QUIC/HTTP2")
    game = ROOT / "wechat-minigame/minigame/game.js"
    if not game.exists():
        return
    src = game.read_text(encoding="utf-8")
    if "lockSongjiangTransport" not in src:
        needle = "const managerConfig = {"
        if needle not in src:
            print("game.js 没有 managerConfig，请求钩子没插上")
        else:
            src = src.replace(needle, TRANSPORT_HOOK + needle, 1)
    if "requirePlugin('UnityPlugin'" in src and src.count("lockSongjiangTransport()") < 2:
        src = src.replace("}).default;\n", "}).default;\n            lockSongjiangTransport();\n", 1)
    game.write_text(src, encoding="utf-8")
    print("已让 Unity 的请求关掉 QUIC")


def patch_privacy_check() -> None:
    """开发版、体验版不走隐私接口校验。没勾用户信息时，点授权会被微信打成 112。"""
    path = ROOT / "wechat-minigame/minigame/game.json"
    if not path.exists():
        return
    js = path.read_text(encoding="utf-8")
    if "__usePrivacyCheck__" in js:
        return
    js = js.replace("{", '{\n  "__usePrivacyCheck__": false,', 1)
    path.write_text(js, encoding="utf-8")
    print("已关开发版隐私接口校验")


def copy_share() -> None:
    """分享图不进首包资源，放在代码包 images/ 里，imageUrl 用相对路径。"""
    src_dir = ROOT / "tools/share"
    dst_dir = ROOT / "wechat-minigame/minigame/images"
    dst_dir.mkdir(parents=True, exist_ok=True)
    for name in ("share.jpg", "share_sq.jpg"):
        src = src_dir / name
        if not src.exists():
            raise SystemExit(f"缺少 {src}，先跑 tools/build_share_art.py")
        dst = dst_dir / name
        shutil.copyfile(src, dst)
        print(f"分享图 {dst.name}  {dst.stat().st_size // 1024}KB")


def main() -> None:
    prepare_only = "--prepare-only" in sys.argv
    run_studio_composer(skip_game_js=prepare_only)
    if not prepare_only:
        copy_share()
        patch_request_transport()
        patch_privacy_check()


if __name__ == "__main__":
    main()
