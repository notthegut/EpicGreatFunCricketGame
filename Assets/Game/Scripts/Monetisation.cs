using System;

namespace Cricket
{
    public interface IAds
    {
        void ShowInterstitial(Action closed);
        void ShowRewarded(Action<bool> finished);
    }

    public interface IStore
    {
        string Price(string productId);
        void Buy(string productId, Action<bool> finished);
    }

    public static class Products
    {
        public const string RemoveAds = "remove_ads";
        public const string CoinsSmall = "coins_2500";
        public const string CoinsLarge = "coins_15000";

        public static void Grant(string id)
        {
            var d = Profile.Data;
            if (id == RemoveAds) d.NoAds = true;
            else if (id == CoinsSmall) d.Coins += 2500;
            else if (id == CoinsLarge) d.Coins += 15000;
            Profile.Save();
        }
    }

    /// The only place the game talks to ad and store SDKs.
    /// Swap Ads for a LevelPlay implementation and Store for a Unity IAP one when the accounts exist.
    public static class Monetisation
    {
        public static IAds Ads;
        public static IStore Store;

        public static void MatchFinished(Action then)
        {
            if (Profile.Data.NoAds || Ads == null) then();
            else Ads.ShowInterstitial(then);
        }
    }

#if UNITY_EDITOR || DEBUG
    /// Placeholder ads and purchases for testing. Compiled out of release builds so nothing is granted for free.
    public class TestAds : IAds
    {
        readonly UI ui;
        public TestAds(UI ui) { this.ui = ui; }
        public void ShowInterstitial(Action closed) =>
            ui.Dialog("TEST AD", "An interstitial ad will play here.", ("Close", closed));
        public void ShowRewarded(Action<bool> finished) =>
            ui.Dialog("TEST REWARDED AD", "A rewarded video will play here.", ("Watch it", () => finished(true)), ("Skip", () => finished(false)));
    }

    public class TestStore : IStore
    {
        readonly UI ui;
        public TestStore(UI ui) { this.ui = ui; }
        public string Price(string id) => id == Products.RemoveAds ? "£2.99" : id == Products.CoinsSmall ? "£1.99" : "£7.99";
        public void Buy(string id, Action<bool> finished) =>
            ui.Dialog("TEST PURCHASE", "No money is taken. Simulate buying " + id + "?", ("Buy", () => finished(true)), ("Cancel", () => finished(false)));
    }
#endif
}
