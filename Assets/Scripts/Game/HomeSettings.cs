using System;
using Gp.PublishSdk;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 合规设置页四件套（接入 com.gp.publish-sdk）：
    /// 1. 背景音乐 / 游戏音效独立开关；
    /// 2. 云端存档状态展示 + 「立即同步」按钮；
    /// 3. 中性「玩家 ID」（优先 8 位短码）+ 一键「复制 ID」（走 WxClipboard.Copy）；
    /// 4. 底部真实动态版本号（AppVersionInfo.FormatFooter）绑定 FiveTapTrigger（3 秒 5 连点）
    ///    唤起中性「账号诊断信息」弹窗（6 位一次性认领码 RequestClaimCodeAsync + OpenID/UnionID 诊断）；
    ///    普通玩家界面绝不出现任何敏感调试词。
    /// </summary>
    public sealed partial class HomeScreen
    {
        static readonly FiveTapTrigger VersionTapTrigger = new FiveTapTrigger(5, 3f);

        Text _settingsSyncLabel;
        Text _settingsIdLabel;
        Text _settingsVersionLabel;
        bool _syncingManual;
        bool _claimingDiag;

        public void ShowSettings()
        {
            VersionTapTrigger.Reset();
            Panel("设置", out var card, new Vector2(880, 1140), OnSettingsClosed);

            // 1. 音频设置（独立音乐 + 音效）
            Ui.Label(card, "音频设置", 36, Pal.Ink, new Vector2(-240, 405), new Vector2(300, 52), TextAnchor.MiddleLeft, Fonts.Brush);
            Text musicTxt = null, sfxTxt = null;
            var musicBtn = Ui.CartoonBtn(card, MusicBtnText(), new Vector2(360, 96), new Vector2(-195, 315),
                Sfx.Music ? Ui.BtnGreen : Ui.BtnDark, () =>
                {
                    Sfx.Music = !Sfx.Music;
                    Save.D.bgmMuted = !Sfx.Music;
                    Save.Write();
                    if (Sfx.On) Sfx.Play(Snd.Tap);
                    if (musicTxt) musicTxt.text = MusicBtnText();
                    Toast(Sfx.Music ? "背景音乐已开启" : "背景音乐已关闭");
                }, 34, null, Sfx.Music ? Pal.Ink : Pal.Paper);
            musicTxt = musicBtn.Find("body/text")?.GetComponent<Text>();

            var sfxBtn = Ui.CartoonBtn(card, SfxBtnText(), new Vector2(360, 96), new Vector2(195, 315),
                Sfx.On ? Ui.BtnGreen : Ui.BtnDark, () =>
                {
                    Sfx.On = !Sfx.On;
                    Save.D.sfx = Sfx.On;
                    Save.Write();
                    if (Sfx.On) Sfx.Play(Snd.Tap);
                    if (sfxTxt) sfxTxt.text = SfxBtnText();
                    Toast(Sfx.On ? "游戏音效已开启" : "游戏音效已关闭");
                }, 34, null, Sfx.On ? Pal.Ink : Pal.Paper);
            sfxTxt = sfxBtn.Find("body/text")?.GetComponent<Text>();

            // 2. 云端存档状态 + 立即同步
            var cloudWell = Ui.Framed(card, new Vector2(760, 190), new Vector2(0, 125), Pal.Hex("E8D7B2"), Edge, 4f, "cloudBox");
            Ui.Label(cloudWell.transform, "云端存档", 34, Pal.Ink, new Vector2(-200, 44), new Vector2(300, 44), TextAnchor.MiddleLeft, Fonts.Brush);
            _settingsSyncLabel = Ui.Label(cloudWell.transform, CloudSync.StatusText, 28, Pal.InkSoft, new Vector2(-120, -24), new Vector2(460, 60), TextAnchor.MiddleLeft);
            _settingsSyncLabel.resizeTextForBestFit = true;
            _settingsSyncLabel.resizeTextMinSize = 20;
            _settingsSyncLabel.resizeTextMaxSize = 28;
            Ui.CartoonBtn(cloudWell.transform, "立即同步", new Vector2(210, 84), new Vector2(238, 0), Ui.BtnBlue, OnTapManualSync, 32);

            // 3. 中性玩家 ID（优先 8 位短码）+ 一键复制 ID
            var idWell = Ui.Framed(card, new Vector2(760, 190), new Vector2(0, -100), Pal.Hex("E8D7B2"), Edge, 4f, "idBox");
            Ui.Label(idWell.transform, "玩家 ID", 34, Pal.Ink, new Vector2(-200, 44), new Vector2(300, 44), TextAnchor.MiddleLeft, Fonts.Brush);
            _settingsIdLabel = Ui.Label(idWell.transform, ResolvePlayerIdDisplay(), 30, Pal.Ink, new Vector2(-120, -24), new Vector2(460, 60), TextAnchor.MiddleLeft);
            _settingsIdLabel.resizeTextForBestFit = true;
            _settingsIdLabel.resizeTextMinSize = 20;
            _settingsIdLabel.resizeTextMaxSize = 30;
            Ui.CartoonBtn(idWell.transform, "复制 ID", new Vector2(210, 84), new Vector2(238, 0), Ui.BtnYellow, () =>
            {
                string id = PublishSdk.Manage.ResolveNeutralPlayerId("");
                if (string.IsNullOrEmpty(id)) id = Backend.UserId;
                if (string.IsNullOrEmpty(id))
                {
                    Nope("账号初始化中，请稍后再试");
                    return;
                }
                WxClipboard.Copy(id, () => Toast("已复制玩家 ID：" + id), () => Nope("复制失败，请稍后重试"));
            }, 32, null, Edge);

            // 4. 隐私保护指引 + 收纳进设置页的公告与游戏圈（大厅瘦身，零丢失）
            Ui.CartoonBtn(card, "游戏公告", new Vector2(240, 82), new Vector2(-260, -280), Ui.BtnOrange, () => ShowNotice(), 32);
            Ui.CartoonBtn(card, "游戏圈福利", new Vector2(240, 82), new Vector2(0, -280), Ui.BtnGreen, () => ShowGameClub(), 32, null, Pal.Ink);
            Ui.CartoonBtn(card, "隐私指引", new Vector2(240, 82), new Vector2(260, -280), Ui.BtnDark, () => WxSession.OpenPrivacyContract(), 32);

            // 5. 底部统一动态真实版本号行（绑定 FiveTapTrigger 3 秒 5 连点唤起中性账号诊断窗）
            var verHit = Ui.Box(card, new Vector2(740, 80), new Vector2(0, -430), new Color(0f, 0f, 0f, 0f), null, "versionFooter");
            verHit.raycastTarget = true;
            _settingsVersionLabel = Ui.Label(verHit.transform,
                AppVersionInfo.FormatFooter("营救宋江", PublishSdk.Manage.PlayerCode),
                28, Pal.InkSoft, Vector2.zero, new Vector2(720, 60), TextAnchor.MiddleCenter);
            _settingsVersionLabel.resizeTextForBestFit = true;
            _settingsVersionLabel.resizeTextMinSize = 20;
            _settingsVersionLabel.resizeTextMaxSize = 28;
            Ui.Tap(verHit, OnVersionFooterTap);

            Ui.Label(card, "数据安全提示：本地双槽与云端自动双重保护", 22, Pal.InkSoft.A(0.8f), new Vector2(0, -496), new Vector2(720, 36));
        }

        void OnSettingsClosed()
        {
            _settingsSyncLabel = null;
            _settingsIdLabel = null;
            _settingsVersionLabel = null;
        }

        void RefreshSettingsIdentity()
        {
            if (_settingsIdLabel) _settingsIdLabel.text = ResolvePlayerIdDisplay();
            if (_settingsVersionLabel)
                _settingsVersionLabel.text = AppVersionInfo.FormatFooter("营救宋江", PublishSdk.Manage.PlayerCode);
        }

        static string MusicBtnText() => Sfx.Music ? "背景音乐：开" : "背景音乐：关";
        static string SfxBtnText() => Sfx.On ? "游戏音效：开" : "游戏音效：关";

        static string ResolvePlayerIdDisplay()
        {
            string code = PublishSdk.Manage.ResolveNeutralPlayerId("本地好汉");
            return string.IsNullOrEmpty(code) ? "本地好汉" : code;
        }

        void OnTapManualSync()
        {
            if (_syncingManual) return;
            _syncingManual = true;
            if (_settingsSyncLabel) _settingsSyncLabel.text = "正在同步云端存档...";
            CloudSync.ManualSync((ok, msg) =>
            {
                _syncingManual = false;
                if (_settingsSyncLabel) _settingsSyncLabel.text = CloudSync.StatusText;
                Refresh();
                if (ok) Toast(msg);
                else Nope(msg);
            });
        }

        async void OnVersionFooterTap()
        {
            if (!VersionTapTrigger.RecordTap()) return;
            if (_claimingDiag) return;
            _claimingDiag = true;
            Toast("正在获取账号诊断信息...");
            ClaimCodeResult res = null;
            try
            {
                res = await PublishSdk.Manage.RequestClaimCodeAsync();
            }
            catch (Exception ex)
            {
                res = new ClaimCodeResult { Ok = false, Error = ex.Message };
            }
            _claimingDiag = false;
            if (!this || !_root) return;
            RefreshSettingsIdentity();
            ShowIdentityDiagnostics(res);
        }

        /// <summary>中性合规的「账号诊断信息」弹窗：展示 6 位一次性认领码、版本、短码、OpenID/UnionID 与刷新按钮。</summary>
        void ShowIdentityDiagnostics(ClaimCodeResult res)
        {
            Panel("账号诊断信息", out var card, new Vector2(880, 1080));

            // 顶部 6 位一次性认领码卡片
            var codeCard = Ui.Framed(card, new Vector2(760, 220), new Vector2(0, 315), Pal.Hex("F6EED9"), Edge, 4f, "claimBox");
            string claimCode = res != null && res.Ok ? (res.ClaimCode ?? "") : "";
            if (!string.IsNullOrEmpty(claimCode))
            {
                string spaced = claimCode.Length == 6
                    ? claimCode.Substring(0, 3) + " " + claimCode.Substring(3, 3)
                    : claimCode;
                Ui.Label(codeCard.transform, "一次性认领码（5 分钟内有效）", 26, Pal.InkSoft, new Vector2(0, 66), new Vector2(700, 38));
                Ui.Label(codeCard.transform, spaced, 66, Pal.Hex("B8342A"), new Vector2(0, 2), new Vector2(700, 84), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Label(codeCard.transform, "请将该 6 位编号提供给客服或技术支持核验", 23, Pal.InkSoft, new Vector2(0, -68), new Vector2(700, 36));
            }
            else
            {
                string err = res != null && !string.IsNullOrEmpty(res.Error) ? res.Error : "暂未获取到认领码";
                Ui.Label(codeCard.transform, "一次性认领码获取失败", 32, Pal.Hex("B8342A"), new Vector2(0, 38), new Vector2(700, 48), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Label(codeCard.transform, err, 26, Pal.InkSoft, new Vector2(0, -34), new Vector2(700, 86));
            }

            string openId = res != null && !string.IsNullOrEmpty(res.OpenId) ? res.OpenId : PublishSdk.Manage.OpenId;
            string unionId = res != null && !string.IsNullOrEmpty(res.UnionId) ? res.UnionId : PublishSdk.Manage.UnionId;
            string shortCode = res != null && !string.IsNullOrEmpty(res.PlayerCode) ? res.PlayerCode : PublishSdk.Manage.PlayerCode;

            // 中部账号诊断信息卡片（首行含 AppVersionInfo.DiagnosticSummary）
            var infoCard = Ui.Framed(card, new Vector2(760, 360), new Vector2(0, -10), Pal.Hex("E8D7B2"), Edge, 4f, "diagInfo");
            Ui.Label(infoCard.transform, "客户端版本：" + AppVersionInfo.DiagnosticSummary, 26, Pal.Ink, new Vector2(0, 128), new Vector2(700, 42), TextAnchor.MiddleLeft);
            Ui.Label(infoCard.transform, "玩家短码：" + (string.IsNullOrEmpty(shortCode) ? "未分配" : shortCode), 26, Pal.Ink, new Vector2(0, 74), new Vector2(700, 42), TextAnchor.MiddleLeft);

            var openLbl = Ui.Label(infoCard.transform, "账号 ID：" + (string.IsNullOrEmpty(openId) ? "未登录" : openId), 23, Pal.InkSoft, new Vector2(0, 14), new Vector2(700, 50), TextAnchor.MiddleLeft);
            openLbl.resizeTextForBestFit = true;
            openLbl.resizeTextMinSize = 16;
            openLbl.resizeTextMaxSize = 23;

            string unionLine = string.IsNullOrEmpty(unionId)
                ? "统一 ID：暂未生效（需开放平台绑定）"
                : "统一 ID：" + unionId;
            var unionLbl = Ui.Label(infoCard.transform, unionLine, 23, string.IsNullOrEmpty(unionId) ? Pal.InkSoft : Pal.Hex("1F6F3D"),
                new Vector2(0, -48), new Vector2(700, 50), TextAnchor.MiddleLeft);
            unionLbl.resizeTextForBestFit = true;
            unionLbl.resizeTextMinSize = 16;
            unionLbl.resizeTextMaxSize = 23;

            Ui.Label(infoCard.transform, "存档状态：" + CloudSync.StatusText, 24, Pal.InkSoft, new Vector2(0, -116), new Vector2(700, 42), TextAnchor.MiddleLeft);

            // 底部按钮行
            Ui.CartoonBtn(card, "复制认领码", new Vector2(235, 88), new Vector2(-255, -278), Ui.BtnYellow, () =>
            {
                if (string.IsNullOrEmpty(claimCode)) { Nope("当前暂无认领码"); return; }
                WxClipboard.Copy(claimCode, () => Toast("已复制 6 位认领码"), () => Nope("复制失败"));
            }, 28, null, Edge);

            Ui.CartoonBtn(card, "复制 ID", new Vector2(235, 88), new Vector2(0, -278), Ui.BtnBlue, () =>
            {
                string target = !string.IsNullOrEmpty(unionId) ? unionId : (!string.IsNullOrEmpty(openId) ? openId : shortCode);
                if (string.IsNullOrEmpty(target)) { Nope("暂无可复制的 ID"); return; }
                WxClipboard.Copy(target, () => Toast("已复制账号标识"), () => Nope("复制失败"));
            }, 28);

            Ui.CartoonBtn(card, "刷新状态", new Vector2(235, 88), new Vector2(255, -278), Ui.BtnGreen, async () =>
            {
                Toast("正在刷新账号状态...");
                bool ok = await PublishSdk.Manage.RefreshAsync(true);
                SyncGmButton();
                RefreshSettingsIdentity();
                Toast(ok ? "账号状态已刷新" : "刷新失败，请稍后重试");
            }, 28, null, Pal.Ink);

            // 仅在双轨门控 Gm.Allowed 生效时显现调试入口；普通玩家完全不渲染，严禁泄露任何敏感词
            if (Gm.Allowed)
            {
                Ui.CartoonBtn(card, "打开运维调试工具", new Vector2(420, 84), new Vector2(0, -408), Ui.BtnRed, () => ShowGm(), 32);
            }
        }
    }
}
