using System;
using System.Collections;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 微信游戏圈福利页（参考 code_1 游戏圈架构，采用水墨金漆宣纸视觉组装）：
    /// 1) 顶部金边黑漆画框镶嵌「营救宋江游戏圈」水墨横幅（club_banner）；
    /// 2) 中段聚义堂引导挂板承载宋江头像、入圈说明与「前往游戏圈」微信原生按钮热区；
    /// 3) 下部任务卷轴按「可领取 → 进行中 → 前置待解锁 → 已领取」四段呈现入圈礼、累计点赞/评论三级链与今日日常；
    /// 4) 切回前台多拍轮询自动同步，弹子层遮挡时自动隐藏微信原生按钮防穿透。
    /// </summary>
    public sealed partial class HomeScreen
    {
        public void ShowGameClub()
        {
            Save.NoteClubSeen();
            Analytics.ClubOpen();
            Refresh();
            var old = _root.Find("clubPanel");
            if (old != null) Destroy(old.gameObject);
            var layer = Panel("微信游戏圈", out var card, new Vector2(960, 1520), () =>
            {
                WxSession.CloseGameClub();
                Refresh();
            });
            layer.name = "clubPanel";
            layer.gameObject.AddComponent<GameClubPanel>().Bind(layer, card, Refresh);
        }
    }

    public sealed class GameClubPanel : MonoBehaviour
    {
        static readonly float[] ReturnPolls = { 0.15f, 1.5f, 3.8f };
        static readonly Color Edge = Pal.Hex("2E2119");

        public static GameClubPanel Active { get; private set; }

        Action _onRefresh;
        RectTransform _layer;
        RectTransform _card;
        RectTransform _goBtn;
        RectTransform _listHost;
        Text _guideSub;
        bool _settled;
        Coroutine _pollCo;

        public void Bind(RectTransform layer, RectTransform card, Action onRefresh)
        {
            Active = this;
            _layer = layer;
            _card = card;
            _onRefresh = onRefresh;
            ClubReward.EnsureDay(Save.D.club, Save.Today);

            // 1. 顶部水墨横幅（864x432，2:1）
            const float banW = 864f, banH = 432f, banY = 456f;
            Ui.Framed(card, new Vector2(banW + 12f, banH + 12f), new Vector2(0, banY), Pal.Hex("1D130D"), Ui.GoldLine, 5f, "banFrame");
            var banVp = Ui.Rect(card, "banViewport");
            banVp.anchoredPosition = new Vector2(0, banY);
            banVp.sizeDelta = new Vector2(banW, banH);
            banVp.gameObject.AddComponent<RectMask2D>();
            var banImg = Ui.Box(banVp, new Vector2(banW, banH), Vector2.zero, Color.white, Art.Img("club_banner"), "bannerArt");
            banImg.type = Image.Type.Simple;

            // 2. 中段宋江引导挂板与「前往游戏圈」原生按钮热区
            const float guideY = 152f;
            var guide = Ui.Framed(card, new Vector2(874, 128), new Vector2(0, guideY), Pal.Hex("342319"), Ui.GoldLine, 4f, "guideDeck").rectTransform;

            var songFrame = Ui.Framed(guide, new Vector2(92f, 92f), new Vector2(-372f, 0f), Pal.Hex("D8C49C"), Ui.GoldLine, 4f, "songFrame");
            Ui.Icon(songFrame.transform, "ui_avatar", 84f, Vector2.zero, "songIcon");

            var gTitle = Ui.Label(guide, "加入梁山游戏圈  领天书神兵助战礼", 30, Ui.GoldText,
                new Vector2(-62f, 24f), new Vector2(476f, 42f), TextAnchor.MiddleLeft, Fonts.Brush, "guideTitle");
            Ui.Stroke(gTitle, Pal.Hex("120B07"), 2f);

            _guideSub = Ui.Label(guide, "", 22, Pal.Hex("EADBC0"),
                new Vector2(-62f, -22f), new Vector2(476f, 36f), TextAnchor.MiddleLeft, Fonts.Kai, "guideSub");
            _guideSub.verticalOverflow = VerticalWrapMode.Truncate;
            _guideSub.resizeTextForBestFit = true;
            _guideSub.resizeTextMinSize = 17;
            _guideSub.resizeTextMaxSize = 22;

            _goBtn = Ui.CartoonBtn(guide, "前往游戏圈", new Vector2(224f, 84f), new Vector2(304f, 0f), Ui.BtnBlue, OnGoClub, 34);

            // 3. 下部任务滚动列表宿主
            _listHost = Ui.Rect(card, "listHost");
            _listHost.anchoredPosition = new Vector2(0f, -318f);
            _listHost.sizeDelta = new Vector2(876f, 780f);

            RebuildTasks();

            if (WxSession.InWeChat && !WxSession.Devtools)
            {
                StartCoroutine(WaitCardSettled());
                GameClubService.Sync(true, null);
            }
        }

        void OnEnable()
        {
            WxSession.Shown += OnReturnFromWx;
            GameClubService.Synced += OnClubSynced;
        }

        void OnDisable()
        {
            WxSession.Shown -= OnReturnFromWx;
            GameClubService.Synced -= OnClubSynced;
            WxSession.CloseGameClub();
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            WxSession.CloseGameClub();
        }

        void Update()
        {
            if (!WxSession.InWeChat || WxSession.Devtools || !_settled || _goBtn == null) return;
            WxSession.SyncGameClub(_goBtn, IsPanelTopMost());
        }

        bool IsPanelTopMost()
        {
            if (_layer == null || _layer.parent == null || WxSession.PrivacyShowing) return false;
            if (_layer.childCount > 1) return false;
            return _layer.GetSiblingIndex() == _layer.parent.childCount - 1;
        }

        IEnumerator WaitCardSettled()
        {
            float still = 0f;
            float start = Time.realtimeSinceStartup;
            Rect last = default;
            while (_goBtn != null && still < 0.12f && Time.realtimeSinceStartup - start < 1.5f)
            {
                yield return null;
                if (_goBtn == null) yield break;
                Canvas.ForceUpdateCanvases();
                Rect now = WxSession.ScreenRect(_goBtn);
                bool moved = Mathf.Abs(now.x - last.x) > 0.5f || Mathf.Abs(now.y - last.y) > 0.5f
                    || Mathf.Abs(now.width - last.width) > 0.5f || Mathf.Abs(now.height - last.height) > 0.5f
                    || now.width < 4f || now.height < 4f;
                if (moved) { last = now; still = 0f; }
                else still += Time.unscaledDeltaTime;
            }
            _settled = true;
            if (_goBtn != null) WxSession.SyncGameClub(_goBtn, IsPanelTopMost());
        }

        void OnReturnFromWx()
        {
            if (this == null || !WxSession.InWeChat || WxSession.Devtools) return;
            if (_pollCo != null) StopCoroutine(_pollCo);
            _pollCo = StartCoroutine(PollOnReturn());
        }

        IEnumerator PollOnReturn()
        {
            float prev = 0f;
            foreach (float d in ReturnPolls)
            {
                if (d > prev) yield return new WaitForSecondsRealtime(d - prev);
                prev = d;
                if (this == null) yield break;
                GameClubService.Sync(false, null);
            }
        }

        void OnClubSynced()
        {
            if (this == null) return;
            RebuildTasks();
        }

        void OnGoClub()
        {
            if (Application.isEditor || Gm.Allowed || WxSession.Devtools)
            {
                Save.SimulateClubStep();
                RebuildTasks();
                Ui.Toast("开发工具模拟：已同步入圈及点赞/评论/发帖 +1");
                return;
            }
            if (!WxSession.InWeChat)
            {
                Ui.Toast("请在微信小游戏内打开游戏圈");
                return;
            }
            Ui.Toast("正在前往微信游戏圈…");
        }

        public void RebuildTasks()
        {
            if (_listHost == null) return;
            _onRefresh?.Invoke();
            string today = Save.Today;
            var p = Save.D.club;
            ClubReward.EnsureDay(p, today);

            bool joined = p.joined != 0;
            if (_guideSub != null)
            {
                _guideSub.text = joined
                    ? "已入伙游戏圈 · 圈内点赞评论返回自动同步领赏"
                    : "入圈即领 180铜钱 + 传说天书 + 15体力";
                _guideSub.color = joined ? Pal.Hex("8CE884") : Pal.Hex("EADBC0");
            }

            float prevScrollY = 0f;
            var oldScroll = _listHost.Find("clubScroll/content") as RectTransform;
            if (oldScroll != null) prevScrollY = oldScroll.anchoredPosition.y;

            for (int i = _listHost.childCount - 1; i >= 0; i--)
            {
                var ch = _listHost.GetChild(i);
                ch.SetParent(null, false);
                Destroy(ch.gameObject);
            }

            var order = new List<int>(ClubReward.Tasks.Length);
            for (int pass = 0; pass < 4; pass++)
            {
                for (int i = 0; i < ClubReward.Tasks.Length; i++)
                {
                    bool taken = ClubReward.TaskTaken(p, today, i);
                    bool unlocked = ClubReward.TaskUnlocked(p, i);
                    bool can = ClubReward.CanClaimTask(p, today, i);
                    if (pass == 0 && can) order.Add(i);
                    else if (pass == 1 && unlocked && !taken && !can) order.Add(i);
                    else if (pass == 2 && !unlocked && !taken) order.Add(i);
                    else if (pass == 3 && taken) order.Add(i);
                }
            }

            const float rowPitch = 154f;
            float contentH = order.Count * rowPitch + 12f;
            var content = Ui.Scroll(_listHost, new Vector2(876f, 780f), Vector2.zero, contentH, "clubScroll");
            for (int k = 0; k < order.Count; k++)
            {
                int idx = order[k];
                var pos = Ui.Top(content, 0f, 78f + k * rowPitch);
                BuildTaskRow(content, pos, idx, today);
            }
            if (prevScrollY > 1f) Ui.ScrollTo(content, prevScrollY);
        }

        void BuildTaskRow(RectTransform content, Vector2 pos, int idx, string today)
        {
            var p = Save.D.club;
            var t = ClubReward.Tasks[idx];
            bool taken = ClubReward.TaskTaken(p, today, idx);
            bool unlocked = ClubReward.TaskUnlocked(p, idx);
            bool can = ClubReward.CanClaimTask(p, today, idx);
            int cur = Mathf.Min(t.Need, ClubReward.TaskValue(p, today, idx));

            Color faceCol = can ? Pal.Hex("FDF0C4") : (!unlocked || taken) ? Pal.Hex("DDD2BC") : Pal.Hex("F5EBD4");
            Color edgeCol = can ? Pal.Hex("D9822B") : (!unlocked || taken) ? Pal.Hex("8A7B68") : Pal.Hex("6B523B");
            var card = Ui.Framed(content, new Vector2(860f, 140f), pos, faceCol, edgeCol, can ? 5f : 4f, "clubTask" + idx);
            var row = card.rectTransform;

            // 左侧最多 3 枚奖励格（90x90，间距 102）
            if (t.Rewards != null)
            {
                for (int r = 0; r < t.Rewards.Length && r < 3; r++)
                {
                    float tx = -366f + r * 102f;
                    BuildGiftTile(row, Save.DescribeClubGift(t.Rewards[r]), new Vector2(tx, 0f), 90f, !unlocked || taken);
                }
            }

            const float textLeft = -96f;
            if (!unlocked && !taken)
            {
                string preName = t.PreId >= 0 && t.PreId < ClubReward.Tasks.Length ? ClubReward.Tasks[t.PreId].Name : "前置任务";
                const float spanRight = 408f;
                float spanW = spanRight - textLeft;
                float spanCx = textLeft + spanW * 0.5f;

                var lockTitle = Ui.Label(row, $"{t.Name}（{cur}/{t.Need}）", 27, Pal.Hex("685C4E"),
                    new Vector2(spanCx, 24f), new Vector2(spanW, 40f), TextAnchor.MiddleLeft);
                lockTitle.fontStyle = FontStyle.Bold;
                lockTitle.verticalOverflow = VerticalWrapMode.Truncate;
                lockTitle.resizeTextForBestFit = true;
                lockTitle.resizeTextMinSize = 20;
                lockTitle.resizeTextMaxSize = 27;

                Ui.Tag(row, "待解锁", Pal.Hex("8A6248"), new Vector2(textLeft + 48f, -22f), 92f, 20);
                var preTxt = Ui.Label(row, $"领完「{preName}」后开启", 23, Pal.RedDeep,
                    new Vector2(spanCx + 54f, -22f), new Vector2(spanW - 108f, 34f), TextAnchor.MiddleLeft);
                preTxt.verticalOverflow = VerticalWrapMode.Truncate;
                preTxt.resizeTextForBestFit = true;
                preTxt.resizeTextMinSize = 18;
                preTxt.resizeTextMaxSize = 23;

                var lockHit = Ui.Box(row, new Vector2(spanW, 124f), new Vector2(spanCx, 0f), Color.clear, Art.White, "lockHit");
                Ui.Tap(lockHit, () => Ui.Nope($"请先完成并领取「{preName}」"));
                return;
            }

            const float btnW = 176f;
            const float btnCx = 318f;
            float midRight = btnCx - btnW * 0.5f - 18f;
            float midW = Mathf.Max(180f, midRight - textLeft);
            float midCx = textLeft + midW * 0.5f;

            var title = Ui.Label(row, t.Name, 27, taken ? Pal.Hex("6E6254") : Pal.Ink,
                new Vector2(midCx, 25f), new Vector2(midW, 40f), TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 19;
            title.resizeTextMaxSize = 27;

            DrawProgressBar(row, new Vector2(midCx, -24f), new Vector2(midW, 30f), cur, t.Need, can, taken);

            if (taken)
            {
                var stamp = Ui.Framed(row, new Vector2(158f, 68f), new Vector2(btnCx, 0f), Pal.Hex("CFC3AC"), Pal.Hex("8A7B68"), 3f, "doneStamp");
                Ui.Label(stamp.transform, "✓ 已领取", 27, Pal.Hex("5E5346"), Vector2.zero, new Vector2(150f, 60f)).fontStyle = FontStyle.Bold;
            }
            else if (can)
            {
                int captureIdx = idx;
                var claimBtn = Ui.CartoonBtn(row, "领 取", new Vector2(btnW, 84f), new Vector2(btnCx, 0f), Ui.BtnYellow, () =>
                {
                    var got = Save.ClaimClubTask(captureIdx);
                    if (got == null || got.Count == 0) return;
                    Analytics.ClubClaim(captureIdx);
                    Sfx.Play(Snd.Rain);
                    RebuildTasks();
                    ShowRewardModal(got);
                }, 36, null, Edge);
                var dot = Ui.Box(claimBtn, new Vector2(28f, 28f), new Vector2(btnW * 0.5f - 10f, 34f), Pal.Hex("E8392B"), Art.Circle, "redDot");
                dot.type = Image.Type.Simple;
            }
            else
            {
                Ui.CartoonBtn(row, "去完成", new Vector2(btnW, 80f), new Vector2(btnCx, 0f), Ui.BtnDark, () =>
                {
                    if (GameClubService.TryManualSync(() => PromptGoClub())) return;
                    PromptGoClub();
                }, 32);
            }
        }

        void PromptGoClub()
        {
            if (_goBtn != null) Tween.Punch(_goBtn, 0.24f, 0.14f);
            if (Application.isEditor || Gm.Allowed || WxSession.Devtools)
                Ui.Toast("点上方「前往游戏圈」可模拟互动进度 +1");
            else
                Ui.Toast("请点上方「前往游戏圈」互动后返回领奖");
        }

        static void DrawProgressBar(RectTransform parent, Vector2 pos, Vector2 size, int cur, int need, bool can, bool taken)
        {
            var bg = Ui.Box(parent, size, pos, Pal.Hex("3A2A20"), Art.Rounded, "barBg");
            bg.pixelsPerUnitMultiplier = 1.6f;

            float frac = Mathf.Clamp01(cur / (float)Mathf.Max(1, need));
            if (frac > 0.01f)
            {
                float pad = 4f;
                float innerW = Mathf.Max(18f, (size.x - pad * 2f) * frac);
                float innerH = size.y - pad * 2f;
                Color fillCol = taken ? Pal.Hex("8A8275") : (can || cur >= need) ? Pal.Hex("4E8A3E") : Pal.Hex("D9822B");
                var fill = Ui.Box(bg.transform, new Vector2(innerW, innerH),
                    new Vector2(-(size.x - pad * 2f) * 0.5f + innerW * 0.5f, 0f), fillCol, Art.Rounded, "barFill");
                fill.pixelsPerUnitMultiplier = 1.8f;
            }

            var txt = Ui.Label(bg.transform, $"{cur}/{need}", 22, Pal.Paper, Vector2.zero, size);
            txt.fontStyle = FontStyle.Bold;
            Ui.Stroke(txt, Edge, 1.5f);
        }

        static RectTransform BuildGiftTile(Transform parent, Save.GrantedClubItem item, Vector2 pos, float size, bool dimmed)
        {
            Color edgeCol = ShopItem.ColorOf(item.Rarity);
            Color discCol = item.Rarity switch
            {
                "传说" => Pal.Hex("F6D28B"),
                "史诗" => Pal.Hex("DEC2F5"),
                "卓越" => Pal.Hex("BCE2F7"),
                _ => Pal.Hex("D4E8A8"),
            };
            var tile = Ui.Framed(parent, new Vector2(size, size), pos, discCol, edgeCol, 4f, "giftTile");
            var rt = (RectTransform)tile.transform.parent;
            var icon = Ui.Icon(tile.transform, item.Icon, size * 0.72f, new Vector2(0f, 4f), "icon");
            var cnt = Ui.Label(tile.transform, "×" + item.Count, Mathf.RoundToInt(size * 0.26f), Pal.Paper,
                new Vector2(0f, -size * 0.31f), new Vector2(size - 6f, size * 0.34f), TextAnchor.MiddleRight);
            cnt.fontStyle = FontStyle.Bold;
            Ui.Stroke(cnt, Edge, 2f);

            if (dimmed)
            {
                foreach (var img in rt.GetComponentsInChildren<Image>())
                    img.color = new Color(img.color.r * 0.85f, img.color.g * 0.85f, img.color.b * 0.85f, img.color.a);
            }

            tile.raycastTarget = true;
            Ui.Tap(tile, () =>
            {
                if (!string.IsNullOrEmpty(item.Tip))
                    Ui.Toast($"{item.Name}：{item.Tip}");
            });
            return rt;
        }

        void ShowRewardModal(List<Save.GrantedClubItem> got)
        {
            WxSession.CloseGameClub();
            var shade = Ui.Fill(_layer, new Color(0f, 0f, 0f, 0.72f), true, "clubReward");
            var fit = Ui.Fit(shade, 900f);
            var glow = Ui.Box(fit, new Vector2(920f, 720f), Vector2.zero, Pal.Hex("FFE6A3").A(0.26f), Art.SoftDot, "glow");
            glow.type = Image.Type.Simple;

            var box = Ui.WoodPanel(fit, new Vector2(820f, 560f), Vector2.zero, null, Pal.Hex("F5EBD4"), "rewardCard");
            Ui.Title(box, "游戏圈赏赐", new Vector2(0f, 272f), 80);

            int n = got.Count;
            const float gap = 220f;
            for (int i = 0; i < n; i++)
            {
                float x = (i - (n - 1) * 0.5f) * gap;
                var it = got[i];
                BuildGiftTile(box, it, new Vector2(x, 42f), 132f, false);
                var nm = Ui.Label(box, $"{it.Name} ×{it.Count}", 28, Pal.Ink, new Vector2(x, -56f), new Vector2(204f, 42f));
                nm.fontStyle = FontStyle.Bold;
                nm.verticalOverflow = VerticalWrapMode.Truncate;
                nm.resizeTextForBestFit = true;
                nm.resizeTextMinSize = 20;
                nm.resizeTextMaxSize = 28;
            }

            Ui.CartoonBtn(box, "收入囊中", new Vector2(340f, 102f), new Vector2(0f, -172f), Ui.BtnRed, () =>
            {
                if (shade != null) Destroy(shade.gameObject);
            }, 44);
            Tween.Pop(box, 0.25f);
        }
    }
}
