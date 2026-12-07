using System;

namespace Rescue.Sim
{
    /// <summary>
    /// 工作室跨游矩阵互推配置（纯数据模型，可由 songjiang-api live.crossPromo 远程开关或切换目标游戏）。
    /// </summary>
    [Serializable]
    public sealed class CrossPromoSlot
    {
        public bool enabled = true;
        public string slotId = "lobby_float";
        public string targetGameKey = "biehuang";
        public string appId = "wxde332003e4d0ef23";
        public string creativeId = "bh_mat_songjiang_01";
        public string badge = "新";
        public string label = "梁山新作";
        public string title = "《宋江别慌张》姊妹新作上线";
        public string subtitle = "Q萌水浒二合升星 · 满屏神兵爽快割草\n32位梁山好汉齐聚，免下载单手即玩";
        public string giftCode = "MAT01";
        public string giftDesc = "进游戏左上角头像→口令兑换\n立领 招募令×2 + 元宝×150 + 铜钱×2000";
        public string path = "?utm_source=studio_matrix&utm_medium=lobby_float&utm_campaign=bh_p1_matrix&utm_content=bh_mat_songjiang_01&from_game=songjiang";
    }

    /// <summary>工作室互推解析与展示门禁规则（零引擎依赖，供客户端与 NUnit 共用）。</summary>
    public static class CrossPromoRules
    {
        public const string DefaultTargetGameKey = "biehuang";
        public const string DefaultAppId = "wxde332003e4d0ef23";
        public const string DefaultCreativeId = "bh_mat_songjiang_01";
        public const string DefaultGiftCode = "MAT01";

        public static CrossPromoSlot DefaultForSongjiang() => new CrossPromoSlot();

        /// <summary>
        /// 合并远程配置与兜底默认值：
        /// - 远程未配置（null 或空 appId 且 enabled==false 为默认反序列化零值）时回退默认启用；
        /// - 远程显式下发 enabled=false 且带有 targetGameKey/slotId/appId 时严格关闭入口；
        /// - 远程换新游戏时自动补齐标准 studio_matrix 追踪 query。
        /// </summary>
        public static CrossPromoSlot Resolve(CrossPromoSlot remote)
        {
            var def = DefaultForSongjiang();
            if (remote == null) return def;

            bool hasAnyRemoteField =
                !string.IsNullOrEmpty(remote.appId)
                || !string.IsNullOrEmpty(remote.targetGameKey)
                || !string.IsNullOrEmpty(remote.slotId)
                || !string.IsNullOrEmpty(remote.label);

            if (!hasAnyRemoteField) return def;

            if (!remote.enabled)
            {
                return new CrossPromoSlot
                {
                    enabled = false,
                    slotId = Pick(remote.slotId, def.slotId),
                    targetGameKey = Pick(remote.targetGameKey, def.targetGameKey),
                    appId = remote.appId ?? "",
                    creativeId = Pick(remote.creativeId, def.creativeId),
                };
            }

            string targetKey = Pick(remote.targetGameKey, def.targetGameKey);
            string slotId = Pick(remote.slotId, def.slotId);
            string creativeId = Pick(remote.creativeId, def.creativeId);
            string path = Pick(remote.path, BuildMatrixPath(slotId, creativeId));
            if (path.IndexOf("utm_source=", StringComparison.OrdinalIgnoreCase) < 0)
            {
                path = BuildMatrixPath(slotId, creativeId);
            }

            return new CrossPromoSlot
            {
                enabled = true,
                slotId = slotId,
                targetGameKey = targetKey,
                appId = Pick(remote.appId, def.appId),
                creativeId = creativeId,
                badge = Pick(remote.badge, def.badge),
                label = Pick(remote.label, def.label),
                title = Pick(remote.title, def.title),
                subtitle = Pick(remote.subtitle, def.subtitle),
                giftCode = Pick(remote.giftCode, def.giftCode),
                giftDesc = Pick(remote.giftDesc, def.giftDesc),
                path = path,
            };
        }

        public static string BuildMatrixPath(string slotId, string creativeId, string campaign = "bh_p1_matrix")
        {
            string s = string.IsNullOrEmpty(slotId) ? "lobby_float" : slotId.Trim();
            string c = string.IsNullOrEmpty(creativeId) ? DefaultCreativeId : creativeId.Trim();
            string camp = string.IsNullOrEmpty(campaign) ? "bh_p1_matrix" : campaign.Trim();
            return $"?utm_source=studio_matrix&utm_medium={s}&utm_campaign={camp}&utm_content={c}&from_game=songjiang";
        }

        /// <summary>首关新手期内严禁展示互推浮窗，打通第 1 回或完成至少 1 场战斗后再自然亮出。</summary>
        public static bool ShouldShowEntry(CrossPromoSlot slot, int unlocked, int battles)
        {
            if (slot == null || !slot.enabled || string.IsNullOrEmpty(slot.appId)) return false;
            return unlocked >= 1 || battles >= 1;
        }

        static string Pick(string value, string fallback) =>
            string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}
