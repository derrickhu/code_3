using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// T0 工作室跨游互推矩阵入口（营救宋江 → 宋江别慌张等姊妹新作）：
    /// - 100% 由 songjiang-api live.crossPromo 远程控制开关与目标游戏；
    /// - 仅在玩家过第 1 回/打过 1 战后自然浮现于右列最下方，绝不打扰新手首关；
    /// - 点击弹窗一键复制专属老玩家口令（MAT01）并携带 studio_matrix 追踪 query 直跳目标微信小游戏。
    /// </summary>
    public sealed partial class HomeScreen
    {
        RectTransform _crossPromoEntry;
        Image _crossPromoDot;
        Text _crossPromoGlyph;
        Text _crossPromoCaption;
        bool _crossPromoExposed;

        void BuildCrossPromo(RectTransform tr)
        {
            var slot = LiveConfig.CrossPromo;
            string glyph = string.IsNullOrEmpty(slot.badge) ? "新" : slot.badge;
            string caption = string.IsNullOrEmpty(slot.label) ? "梁山新作" : slot.label;
            _crossPromoDot = MedalBtn(tr, glyph, caption, new Vector2(-88, -858), 108, ShowCrossPromo);
            _crossPromoEntry = (RectTransform)_crossPromoDot.transform.parent;
            _crossPromoEntry.name = "crossPromoEntry";
            _crossPromoGlyph = _crossPromoEntry.Find("glyph")?.GetComponent<Text>();
            _crossPromoCaption = _crossPromoEntry.Find("labelText")?.GetComponent<Text>();
            LiveConfig.Refreshed -= OnCrossPromoConfigRefreshed;
            LiveConfig.Refreshed += OnCrossPromoConfigRefreshed;
        }

        void CleanupCrossPromo()
        {
            LiveConfig.Refreshed -= OnCrossPromoConfigRefreshed;
        }

        void OnCrossPromoConfigRefreshed()
        {
            if (_root != null) Refresh();
        }

        void RefreshCrossPromo(bool showBasic, bool showLiveOps, bool showOffline)
        {
            if (_crossPromoEntry == null) return;
            var slot = LiveConfig.CrossPromo;
            // 保护前 10 回核心留存成长期，仅在玩家推过第 10 回或累计 15 场后才自然展露跨游互推入口
            bool maturePlayer = Save.D.unlocked >= 10 || Save.D.battles >= 15;
            bool visible = showBasic && maturePlayer && CrossPromoRules.ShouldShowEntry(slot, Save.D.unlocked, Save.D.battles);
            _crossPromoEntry.gameObject.SetActive(visible);
            if (!visible) return;

            if (_crossPromoGlyph != null && !string.IsNullOrEmpty(slot.badge))
                _crossPromoGlyph.text = slot.badge;
            if (_crossPromoCaption != null && !string.IsNullOrEmpty(slot.label))
                _crossPromoCaption.text = slot.label;

            // 动态紧贴右列已有图标下方，避免中间留空或与离线粮饷重叠
            float y = showLiveOps ? (showOffline ? -858f : -696f) : -534f;
            _crossPromoEntry.anchoredPosition = new Vector2(-88f, y);

            if (_crossPromoDot != null) _crossPromoDot.gameObject.SetActive(false);

            if (!_crossPromoExposed)
            {
                _crossPromoExposed = true;
                Analytics.CrossPromoExpose(slot.targetGameKey, slot.slotId, slot.creativeId);
            }
        }

        internal void ShowCrossPromo()
        {
            var slot = LiveConfig.CrossPromo;
            if (slot == null || !slot.enabled) return;

            PlayerPrefs.SetInt("rescue_matrix_seen_" + slot.creativeId, 1);
            PlayerPrefs.Save();
            if (_crossPromoDot != null) _crossPromoDot.gameObject.SetActive(false);

            Analytics.CrossPromoClick(slot.targetGameKey, slot.slotId, slot.creativeId, "open_modal");

            var layer = Panel(string.IsNullOrEmpty(slot.label) ? "梁山新作" : slot.label, out var card, new Vector2(860, 790));

            Ui.Icon(card, "ui_hongbao", 118, new Vector2(0, 232));

            var title = Ui.Label(card, slot.title, 44, Pal.Hex("8A2210"), new Vector2(0, 128), new Vector2(760, 66));
            title.fontStyle = FontStyle.Bold;

            Ui.Label(card, slot.subtitle, 30, Pal.Ink, new Vector2(0, 34), new Vector2(760, 96));

            // 专属老玩家口令牌匾
            var plaque = Ui.Box(card, new Vector2(720, 178), new Vector2(0, -108), Pal.Hex("F8EBD0"), null, "giftPlaque");
            Ui.Box(plaque.rectTransform, new Vector2(720, 4), new Vector2(0, 87), Pal.Hex("D29B47"));
            Ui.Box(plaque.rectTransform, new Vector2(720, 4), new Vector2(0, -87), Pal.Hex("D29B47"));

            string codeLine = string.IsNullOrEmpty(slot.giftCode)
                ? "免下载即点即玩 · 微信官方同厂精品"
                : $"老玩家专属口令：{slot.giftCode}";
            var codeText = Ui.Label(plaque.rectTransform, codeLine, 40, Pal.Hex("B82914"), new Vector2(0, 40), new Vector2(680, 56));
            codeText.fontStyle = FontStyle.Bold;

            Ui.Label(plaque.rectTransform, slot.giftDesc, 26, Pal.InkSoft, new Vector2(0, -34), new Vector2(680, 78));

            Ui.CartoonBtn(card, "复制口令并试玩", new Vector2(480, 102), new Vector2(0, -246), Ui.BtnRed, () =>
            {
                Analytics.CrossPromoClick(slot.targetGameKey, slot.slotId, slot.creativeId, "jump");
                if (!string.IsNullOrEmpty(slot.giftCode))
                {
                    WxSession.CopyText(slot.giftCode);
                }
                Destroy(layer.gameObject);
                WxSession.NavigateToMiniProgram(slot.appId, slot.path, (ok, msg) =>
                {
                    if (!ok && msg != null && msg.IndexOf("cancel", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        Toast($"已复制口令 {slot.giftCode}，微信搜「宋江别慌张」即可试玩");
                    }
                    else if (!WxSession.InWeChat)
                    {
                        Toast($"已复制口令 {slot.giftCode}（真机将直跳《宋江别慌张》）");
                    }
                });
            }, 40);

            var later = Ui.Label(card, "先留在营救宋江", 28, Pal.InkSoft, new Vector2(0, -332), new Vector2(360, 64));
            later.raycastTarget = true;
            Ui.Tap(later, () => Destroy(layer.gameObject));
        }
    }
}
