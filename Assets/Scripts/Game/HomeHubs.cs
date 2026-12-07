using UnityEngine;

namespace Rescue
{
    /// <summary>打通第 2 回后的轻量复访钩子：引导添加到「我的小程序」并种下明日领礼预期。</summary>
    public sealed partial class HomeScreen
    {
        const string L2ShortcutTipKey = "rescue_l2_shortcut_tip";

        /// <summary>打通第 2 回「拳打镇关西」回山寨时弹出一次轻量复访钩子：引导添加到我的小程序并种下明日领礼锚点。</summary>
        void TryShowL2ShortcutHook()
        {
            if (Save.D.unlocked != 2 || Save.ShortcutClaimedToday) return;
            if (PlayerPrefs.GetInt(L2ShortcutTipKey, 0) != 0) return;
            PlayerPrefs.SetInt(L2ShortcutTipKey, 1);
            PlayerPrefs.Save();

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.72f), true, "hub");
            var card = Ui.WoodPanel(Ui.Fit(layer, 960), new Vector2(860, 760), Vector2.zero, Pal.Hex("C9402E"), Pal.Hex("F3E6C6"));
            Ui.Title(card, "连捷两回 · 明日厚礼", new Vector2(0, 366), 72);
            Ui.CloseX(card, new Vector2(-422, 366), () => Destroy(layer.gameObject));

            Ui.Icon(card, "ui_hongbao", 148, new Vector2(0, 178));
            Ui.Label(card,
                "点微信右上角「…」→「添加到我的小程序」\n\n明天从微信下拉进入，立领 铜钱×100 + 体力×5，\n还能翻倍领取山寨离线粮饷与七日次日兵器匣！",
                32, Pal.Ink, new Vector2(0, -10), new Vector2(740, 210));
            Ui.CartoonBtn(card, "去领今日聚义豪礼", new Vector2(460, 102), new Vector2(0, -196), Ui.BtnRed, () =>
            {
                Destroy(layer.gameObject);
                ShowLiveOps();
            }, 40);
            var later = Ui.Label(card, "知道了，稍后再加", 28, Pal.InkSoft, new Vector2(0, -304), new Vector2(340, 48));
            later.raycastTarget = true;
            Ui.Tap(later, () => Destroy(layer.gameObject));
            Tween.Pop(card, 0.25f);
        }
    }
}
