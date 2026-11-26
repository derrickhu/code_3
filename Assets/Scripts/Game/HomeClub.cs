using System.Collections;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 游戏圈每日任务：发一条帖子领当天抽好的铜钱，通了前五回有机会再带一点体力。
    /// 领取前可以转发一次。八成只会变好，两成可能变差。转发和发帖不分先后。
    /// 「去游戏圈」上盖着微信原生的透明按钮，点它直接进圈。切回来时重查发帖数。
    /// </summary>
    public sealed partial class HomeScreen
    {
        void ShowGameClub()
        {
            var layer = Panel("游戏圈", out var card, new Vector2(900, 1120));
            layer.gameObject.AddComponent<GameClubPanel>().Bind(card);
        }
    }

    public sealed class GameClubPanel : MonoBehaviour
    {
        static readonly float[] ShowPolls = { 0f, 1.5f, 4f, 8f };

        RectTransform _go;
        Text _reward;
        Text _task;
        Text _refreshLabel;
        Text _claimLabel;
        string _block;
        int _posts = -1;
        bool _asking;
        Coroutine _poll;

        public void Bind(RectTransform card)
        {
            Save.EnsureClubOffer();
            Ui.Label(card, "每天在游戏圈发一条帖子就能领", 34, Pal.InkSoft, new Vector2(0, 390), new Vector2(760, 50));
            _reward = Ui.Label(card, "", 56, Pal.Ink, new Vector2(0, 180), new Vector2(760, 240), TextAnchor.MiddleCenter, Fonts.Brush);
            _reward.lineSpacing = 1.15f;
            _task = Ui.Label(card, "", 34, Pal.Ink, new Vector2(0, 10), new Vector2(760, 50));

            var refresh = Ui.CartoonBtn(card, "转发刷新", new Vector2(560, 100), new Vector2(0, -150), Ui.BtnYellow, OnRefresh, 44);
            _refreshLabel = BtnText(refresh);
            _go = Ui.CartoonBtn(card, "去游戏圈", new Vector2(360, 110), new Vector2(-200, -310), Ui.BtnBlue, OnGo, 44);
            var claim = Ui.CartoonBtn(card, "领取", new Vector2(360, 110), new Vector2(200, -310), Ui.BtnRed, OnClaim, 48);
            _claimLabel = BtnText(claim);

            Paint();
            Refresh();
            Ask();
            if (WxSession.InWeChat && !WxSession.Devtools) StartCoroutine(PlaceClubButton());
        }

        void OnEnable() => WxSession.Shown += OnBack;

        void OnDisable() => WxSession.Shown -= OnBack;

        void OnDestroy() => WxSession.CloseGameClub();

        static Text BtnText(RectTransform btn)
        {
            var t = btn.Find("body/text");
            return t != null ? t.GetComponent<Text>() : null;
        }

        IEnumerator PlaceClubButton()
        {
            // 面板打开时会弹一下。等位置停稳再盖，避免透明按钮留在还没张开的地方。
            float still = 0f;
            Rect last = default;
            while (_go != null && still < 0.12f)
            {
                Rect now = WxSession.ScreenRect(_go);
                bool moved = Mathf.Abs(now.x - last.x) > 0.5f || Mathf.Abs(now.y - last.y) > 0.5f
                    || Mathf.Abs(now.width - last.width) > 0.5f || Mathf.Abs(now.height - last.height) > 0.5f
                    || now.width < 4f || now.height < 4f;
                if (moved)
                {
                    last = now;
                    still = 0f;
                }
                else still += Time.unscaledDeltaTime;
                yield return null;
            }
            if (_go != null && !Save.ClubClaimedToday) WxSession.SyncGameClub(_go, true);
        }

        void OnBack()
        {
            if (this == null) return;
            if (_poll != null) StopCoroutine(_poll);
            _poll = StartCoroutine(PollAfterShow());
        }

        IEnumerator PollAfterShow()
        {
            float last = 0f;
            foreach (float at in ShowPolls)
            {
                if (this == null || Save.ClubClaimedToday || _posts > 0) yield break;
                if (at > last) yield return new WaitForSecondsRealtime(at - last);
                last = at;
                Ask();
            }
        }

        void Ask()
        {
            if (_asking || Save.ClubClaimedToday) return;
            _asking = true;
            GameClubService.DailyPosts((count, err) =>
            {
                _asking = false;
                if (this == null) return;
                _block = null;
                if (err != null)
                {
                    Debug.LogWarning("[GameClub] " + err);
                    if (err.IndexOf("隐私", System.StringComparison.Ordinal) >= 0)
                        _block = "需同意隐私协议后才能同步发帖";
                }
                else _posts = Mathf.Max(_posts, count);
                Refresh();
            });
        }

        void Paint()
        {
            if (_reward == null) return;
            string s = "铜钱  " + Save.D.clubCoins;
            if (Save.D.clubStamina > 0) s += "\n体力  +" + Save.D.clubStamina;
            _reward.text = s;
        }

        void Refresh()
        {
            bool claimed = Save.ClubClaimedToday;
            bool used = Save.ClubRefreshedToday;
            if (_refreshLabel != null)
            {
                _refreshLabel.transform.parent.parent.gameObject.SetActive(!claimed);
                if (!claimed) _refreshLabel.text = used ? "今日已刷新" : "转发刷新";
            }
            if (!claimed && _posts <= 0 && !string.IsNullOrEmpty(_block))
            {
                _task.text = _block;
                if (_claimLabel != null) _claimLabel.text = "领取";
                return;
            }
            int done = claimed ? 1 : Mathf.Clamp(_posts, 0, 1);
            if (_posts < 0 && !claimed) done = 0;
            _task.text = claimed ? "今日奖励已领取，明天再来" : "今日发帖  " + done + "/1";
            if (_claimLabel != null) _claimLabel.text = claimed ? "已领取" : "领取";
        }

        void OnGo()
        {
            if (WxSession.Devtools) Ui.Toast("开发者工具里打不开游戏圈，请用手机预览");
            else if (!WxSession.InWeChat) Ui.Toast("游戏圈要在微信里打开");
            else Ui.Toast("没点到游戏圈按钮，退出重进再试");
        }

        void OnRefresh()
        {
            if (Save.ClubClaimedToday) return;
            if (Save.ClubRefreshedToday)
            {
                Ui.Toast("今天已经刷新过了");
                return;
            }
            WxSession.CloseGameClub();
            WxSession.ShareForReward(() =>
            {
                RestoreClubButton();
                if (!Save.RerollClubOffer()) return;
                if (this == null) return;
                Paint();
                Refresh();
                Ui.Toast("奖励已刷新");
            }, () =>
            {
                RestoreClubButton();
                if (this != null) Ui.Toast("转发没发出去");
            });
        }

        void RestoreClubButton()
        {
            if (this == null || _go == null || !WxSession.InWeChat || WxSession.Devtools) return;
            if (Save.ClubClaimedToday) return;
            WxSession.SyncGameClub(_go, true);
        }

        void OnClaim()
        {
            if (Save.ClubClaimedToday)
            {
                Ui.Toast("今天已经领过了");
                return;
            }
            if (_posts <= 0)
            {
                Ui.Toast(!string.IsNullOrEmpty(_block) ? _block
                    : (_asking ? "正在查询发帖记录…" : "先去游戏圈发一条帖子"));
                if (!_asking) Ask();
                return;
            }
            int coins = Save.D.clubCoins;
            int stam = Save.D.clubStamina;
            if (!Save.ClaimClub()) return;
            string extra = stam > 0 ? "，体力 +" + stam : "";
            Ui.Toast("已领取 铜钱 " + coins + extra);
            WxSession.CloseGameClub();
            Refresh();
        }
    }
}
