using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using PhoneOverhaul.API;
using System;
using UnityEngine;

namespace CardMarketApp
{
    [BepInPlugin("com.kritterbizkit.cardmarketapp", "Card Market App", "1.0.0")]
    [BepInDependency("munch.PhoneOverhaul", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static Plugin Instance;

        private readonly Harmony _harmony = new Harmony("com.kritterbizkit.cardmarketapp");

        internal static ConfigEntry<int> RefreshIntervalMinutes;
        internal static ConfigEntry<int> MinSellListings;
        internal static ConfigEntry<int> MaxSellListings;
        internal static ConfigEntry<int> MinWantedListings;
        internal static ConfigEntry<int> MaxWantedListings;
        internal static ConfigEntry<float> WantedPriceMultiplierMin;
        internal static ConfigEntry<float> WantedPriceMultiplierMax;
        internal static ConfigEntry<int> CustomerWaitDaysMin;
        internal static ConfigEntry<int> CustomerWaitDaysMax;
        internal static ConfigEntry<bool> EnableAuctions;
        internal static ConfigEntry<int> AuctionDurationDays;
        internal static ConfigEntry<int> MaxAuctionListings;

        private void Awake()
        {
            Instance = this;
            Log = base.Logger;

            InitConfig();
            _harmony.PatchAll();

            // Market manager
            var mgr = new GameObject("CardMarketApp.Manager");
            DontDestroyOnLoad(mgr);
            mgr.AddComponent<MarketManager>();

            // Phone bridge - Awake() is correct per the template
            var bridge = new GameObject("CardMarketApp.PhoneBridge");
            DontDestroyOnLoad(bridge);
            bridge.AddComponent<PhoneBridge>();

            Log.LogInfo("Card Market App loaded!");
        }

        private void OnDestroy()
        {
            _harmony.UnpatchSelf();
        }

        private void InitConfig()
        {
            RefreshIntervalMinutes = Config.Bind("General", "RefreshIntervalMinutes", 30, "How often (real-time minutes) listings refresh.");
            MinSellListings = Config.Bind("Sell Listings", "MinListings", 1, "Min NPC sell listings.");
            MaxSellListings = Config.Bind("Sell Listings", "MaxListings", 5, "Max NPC sell listings.");
            MinWantedListings = Config.Bind("Wanted Listings", "MinListings", 1, "Min wanted listings.");
            MaxWantedListings = Config.Bind("Wanted Listings", "MaxListings", 5, "Max wanted listings.");
            WantedPriceMultiplierMin = Config.Bind("Wanted Listings", "PriceMultiplierMin", 1.1f, "Min offer multiplier above MP.");
            WantedPriceMultiplierMax = Config.Bind("Wanted Listings", "PriceMultiplierMax", 1.5f, "Max offer multiplier above MP.");
            CustomerWaitDaysMin = Config.Bind("Wanted Listings", "WaitDaysMin", 1, "Min days customer waits.");
            CustomerWaitDaysMax = Config.Bind("Wanted Listings", "WaitDaysMax", 3, "Max days customer waits.");
            EnableAuctions = Config.Bind("Auctions", "EnableAuctions", true, "Enable auctions.");
            AuctionDurationDays = Config.Bind("Auctions", "AuctionDurationDays", 2, "Days per auction.");
            MaxAuctionListings = Config.Bind("Auctions", "MaxAuctionListings", 3, "Max simultaneous auctions.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Phone bridge - matches template pattern exactly: register in Awake()
    // ─────────────────────────────────────────────────────────────────────────
    public class PhoneBridge : MonoBehaviour
    {
        private void Awake()
        {
            var registry = PhoneOverhaulAPI.Registry;
            if (registry == null)
            {
                Plugin.Log.LogWarning("[CardMarketApp] Phone - Overhaul API not found. Is it installed?");
                return;
            }

            registry.Register(new AppSpec
            {
                AppId = "CardMarketApp",
                DisplayName = "Card Market",
                Icon = "CardMarketIcon",
                InnerBackground = null,
                OuterBackground = null,
                OnClick = CardMarketAppEvents.HandleClick
            });

            Plugin.Log.LogInfo("[CardMarketApp] Phone app registered successfully.");
        }
    }

    public static class CardMarketAppEvents
    {
        public static void HandleClick()
        {
            Plugin.Log.LogInfo("[CardMarketApp] App icon clicked!");
            try
            {
                CardMarketShop.OpenShop();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketApp] HandleClick failed:\n" + ex);
            }
        }
    }
}