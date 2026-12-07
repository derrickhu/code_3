using NUnit.Framework;
using Rescue.Sim;

namespace Rescue.Tests
{
    public sealed class CrossPromoTests
    {
        [Test]
        public void DefaultConfigTargetsBiehuangWithStandardMatrixQuery()
        {
            var slot = CrossPromoRules.Resolve(null);
            Assert.IsTrue(slot.enabled);
            Assert.AreEqual(CrossPromoRules.DefaultTargetGameKey, slot.targetGameKey);
            Assert.AreEqual(CrossPromoRules.DefaultAppId, slot.appId);
            Assert.AreEqual(CrossPromoRules.DefaultGiftCode, slot.giftCode);
            Assert.AreEqual(CrossPromoRules.DefaultCreativeId, slot.creativeId);
            StringAssert.Contains("utm_source=studio_matrix", slot.path);
            StringAssert.Contains("from_game=songjiang", slot.path);
            StringAssert.Contains("utm_content=bh_mat_songjiang_01", slot.path);
        }

        [Test]
        public void EmptyZeroDeserializedRemoteFallsBackToDefaultEnabled()
        {
            var zeroObj = new CrossPromoSlot
            {
                enabled = false,
                appId = "",
                targetGameKey = "",
                slotId = "",
                label = "",
            };
            var slot = CrossPromoRules.Resolve(zeroObj);
            Assert.IsTrue(slot.enabled);
            Assert.AreEqual(CrossPromoRules.DefaultAppId, slot.appId);
        }

        [Test]
        public void ExplicitRemoteDisableHidesEntryWithoutClientRebuild()
        {
            var remoteOff = new CrossPromoSlot
            {
                enabled = false,
                targetGameKey = "biehuang",
                appId = "wxde332003e4d0ef23",
                slotId = "lobby_float",
            };
            var slot = CrossPromoRules.Resolve(remoteOff);
            Assert.IsFalse(slot.enabled);
            Assert.IsFalse(CrossPromoRules.ShouldShowEntry(slot, unlocked: 5, battles: 10));
        }

        [Test]
        public void RemoteCanSwapTargetGameAndAutoFillMatrixQuery()
        {
            var remote = new CrossPromoSlot
            {
                enabled = true,
                targetGameKey = "blackrosa",
                appId = "wx1234567890abcdef",
                slotId = "lobby_float",
                creativeId = "br_mat_songjiang_01",
                label = "墨字新作",
                path = "",
            };
            var slot = CrossPromoRules.Resolve(remote);
            Assert.IsTrue(slot.enabled);
            Assert.AreEqual("blackrosa", slot.targetGameKey);
            Assert.AreEqual("wx1234567890abcdef", slot.appId);
            Assert.AreEqual("墨字新作", slot.label);
            StringAssert.Contains("utm_source=studio_matrix", slot.path);
            StringAssert.Contains("utm_content=br_mat_songjiang_01", slot.path);
            StringAssert.Contains("from_game=songjiang", slot.path);
        }

        [Test]
        public void EntryIsHiddenDuringFreshStage0FtueAndShownAfterFirstRun()
        {
            var slot = CrossPromoRules.DefaultForSongjiang();
            Assert.IsFalse(CrossPromoRules.ShouldShowEntry(slot, unlocked: 0, battles: 0));
            Assert.IsTrue(CrossPromoRules.ShouldShowEntry(slot, unlocked: 1, battles: 0));
            Assert.IsTrue(CrossPromoRules.ShouldShowEntry(slot, unlocked: 0, battles: 1));
        }
    }
}
