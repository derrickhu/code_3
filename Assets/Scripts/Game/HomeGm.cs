using System;
using Gp.PublishSdk;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 双轨 GM 门控（严格对齐 com.gp.publish-sdk GameManageClient）：
    /// - IsDevEnv：仅编辑器、微信开发者工具或截图验收开关；与广告跳过严格隔离；
    /// - RemoteGmEnabled：经分旁路远程白名单（UnionID 全局 / OpenID 单游戏，fail-closed）；
    /// - Allowed = IsDevEnv || RemoteGmEnabled。
    /// </summary>
    public static class Gm
    {
        /// <summary>截图验收强制打开。正式包不要设。</summary>
        public static bool Force;

        public static bool IsDevEnv
        {
            get
            {
                if (Force || Application.isEditor) return true;
                return WxSession.Devtools;
            }
        }

        public static bool RemoteGmEnabled => PublishSdk.Manage.RemoteGmEnabled;

        public static bool Allowed => IsDevEnv || PublishSdk.Manage.GmAllowed;

        public static bool HasPermission(string perm) => IsDevEnv || PublishSdk.Manage.HasPermission(perm);
    }

    /// <summary>主界面 GM：跳过剧情回、模拟跨零点、道具全解锁、标配一键清档（本地双槽 + 云端强制覆盖）。</summary>
    public sealed partial class HomeScreen
    {
        Text _gmStatus;
        RectTransform _gmHost;
        RectTransform _gmBtn;

        void BuildGm(RectTransform tr)
        {
            _gmHost = tr;
            SyncGmButton();
        }

        void SyncGmButton()
        {
            if (!_gmHost) return;
            bool allow = Gm.Allowed;
            if (!allow)
            {
                if (_gmBtn) Destroy(_gmBtn.gameObject);
                _gmBtn = null;
                return;
            }
            if (_gmBtn != null) return;
            // 置于「神秘商人」底边(-352)与「聚义福利」顶边(-480)之间的空白区(-416)，上下各留 ~37px、距主标题右缘留 20px，零遮挡。
            _gmBtn = Ui.CartoonBtn(_gmHost, "GM", new Vector2(104, 54), new Vector2(-88, -416), Ui.BtnRed, ShowGm, 30);
            _gmBtn.SetAsLastSibling();
        }

        public void ShowGm()
        {
            if (!Gm.Allowed) return;
            Panel("GM", out var card, new Vector2(820, 1280));
            _gmStatus = Ui.Label(card, GmFrontier(), 40, Pal.Ink, new Vector2(0, 420), new Vector2(720, 70), TextAnchor.MiddleCenter, Fonts.Brush);
            _gmStatus.resizeTextForBestFit = true;
            _gmStatus.resizeTextMinSize = 28;
            _gmStatus.resizeTextMaxSize = 40;
            bool hall = Save.StoryDone;
            Ui.Label(card,
                $"授权来源：{PublishSdk.Manage.GmSourceSummary}\n" +
                (hall ? "聚义厅按赢下一阵计。关卡全开跳到第二十一阵。" : "跳过按赢下这一回计，好汉照常入伙。"),
                26, Pal.InkSoft, new Vector2(0, 315), new Vector2(720, 96));
            Ui.CartoonBtn(card, hall ? "跳过本阵" : "跳过本回", new Vector2(560, 102), new Vector2(0, 175), Ui.BtnRed, () => GmSkip(1), 44);
            Ui.CartoonBtn(card, hall ? "连跳五阵" : "连跳五回", new Vector2(560, 102), new Vector2(0, 52), Ui.BtnOrange, () => GmSkip(5), 44);
            Ui.CartoonBtn(card, "关卡全开", new Vector2(560, 102), new Vector2(0, -71), Ui.BtnGreen, () => GmSkip(ChapterDef.StoryCount), 44, null, Pal.Ink);
            Ui.CartoonBtn(card, "发道具+模拟跨零点", new Vector2(560, 102), new Vector2(0, -194), Ui.BtnYellow, GmTestRollover, 40, null, Pal.Ink);
            Ui.CartoonBtn(card, "道具全解锁", new Vector2(560, 102), new Vector2(0, -317), Ui.BtnBlue, GmUnlockAllItems, 44);
            Ui.CartoonBtn(card, "一键清档", new Vector2(560, 102), new Vector2(0, -440), Ui.BtnDark, () =>
            {
                Confirm("一键清档", "彻底清空本地双槽存档并强制覆盖云端为第 1 回初始新档\n铜钱、进度、兵器都将清空，无法恢复", "确认清档", WipeAll);
            }, 44);
        }

        /// <summary>验收用：17 件商店货按正常购买各入库 1 件。多出来的主动收回，上场名额不变。</summary>
        void GmUnlockAllItems()
        {
            foreach (var it in ShopItem.All)
            {
                if (it.Active)
                {
                    if (it.Count() <= 0) it.Give();
                    while (it.Count() > 1) it.Take();
                }
                else if (!it.Owned()) it.Give();
            }
            Save.Write();
            Refresh();
            Ui.Toast($"已按商店规则解锁全部 {ShopItem.All.Length} 件，主动每种 1 个。出征仍带 {Save.MaxActiveField} 主动 / {Save.MaxPassiveField} 被动。", -640f);
        }

        void GmTestRollover()
        {
            // 先给满几件主被动（含招贤酒、十字坡灶、萧让代笔、蒙汗药），再模拟过零点结算
            ShopItem.All[12].Give(); // 十字坡灶
            ShopItem.All[13].Give(); // 招贤酒
            ShopItem.All[0].Give();  // 生辰纲
            ShopItem.All[14].Give(); // 萧让代笔
            ShopItem.All[4].Give();  // 蒙汗药
            Save.RolloverItemsForNewDay();
            Save.ConsumeCarryNotice(out var kept, out var coins);
            Save.Write();
            Refresh();
            Ui.Toast($"模拟跨零点完成：保留「{kept}」，旧货折银 +{coins}！", -640f);
        }

        void WipeAll()
        {
            if (!Gm.Allowed || !Gm.HasPermission("wipe"))
            {
                Nope("当前账号暂无清档权限");
                return;
            }
            Save.Wipe();
            _selected = 0;
            Refresh();
            if (_gmStatus) _gmStatus.text = GmFrontier();
            Ui.Toast("本地双槽已清空，正在覆盖云端存档...", -640f);
            CloudSync.ForcePushWipe(ok =>
            {
                LiveConfig.SubmitRank(true);
                Ui.Toast(ok ? "一键清档完成（本地双槽与云端均已重置）" : "本地双槽已重置（云端离线，联网后请再同步）", -640f);
            });
        }

        /// <summary>聚义厅难度到第二十一阵封顶，再往后只是阵数变大。</summary>
        const int EndlessCap = 21;

        public void GmSkip(int count)
        {
            if (Save.StoryDone)
            {
                SkipHall(count);
                return;
            }
            int before = Save.JoinedCount;
            int n = Save.SkipStory(count);
            if (n <= 0) return;
            Save.Write();
            _selected = Mathf.Clamp(Save.D.unlocked, 0, ChapterDef.StoryCount);
            Refresh();
            if (_gmStatus) _gmStatus.text = GmFrontier();
            int fresh = Save.JoinedCount - before;
            string where = Save.StoryDone ? "聚义厅已开" : "现在第" + BattleView.ToCn(Save.D.unlocked + 1) + "回";
            // 默认提示条正好压在最下面的按钮上，放到面板下方。
            Ui.Toast(fresh > 0 ? $"跳过 {n} 回，{fresh} 人入伙，{where}" : $"跳过 {n} 回，{where}", -640f);
        }

        void SkipHall(int count)
        {
            int n = count;
            if (count >= ChapterDef.StoryCount)
            {
                if (Save.D.endlessRound >= EndlessCap)
                {
                    Toast("已经是最难的一阵");
                    return;
                }
                n = EndlessCap - Save.D.endlessRound;
            }
            Save.D.endlessBest = Mathf.Max(Save.D.endlessBest, Save.D.endlessRound + n - 1);
            Save.D.endlessRound += n;
            Save.Write();
            _selected = ChapterDef.StoryCount;
            Refresh();
            if (_gmStatus) _gmStatus.text = GmFrontier();
            Ui.Toast($"跳过 {n} 阵，现在第{BattleView.ToCn(Save.D.endlessRound)}阵", -640f);
        }

        static string GmFrontier()
        {
            if (Save.StoryDone) return "聚义厅 · 第" + BattleView.ToCn(Save.D.endlessRound) + "阵";
            var ch = ChapterDef.All[Save.D.unlocked];
            return "下一回　第" + BattleView.ToCn(ch.Index + 1) + "回 · " + ch.Name;
        }
    }
}
