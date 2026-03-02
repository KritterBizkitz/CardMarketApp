using HarmonyLib;
using UnityEngine;

namespace CardMarketApp
{
    [HarmonyPatch]
    public static class GamePatches
    {
        // Day started - tick market timers
        [HarmonyPatch(typeof(PriceChangeManager), "OnDayStarted")]
        [HarmonyPostfix]
        private static void OnDayStartedPostfix()
        {
            MarketManager.Instance?.OnDayStarted();
        }

        // Intercept tab button calls on our cloned screen - patch both base classes
        [HarmonyPatch(typeof(RestockItemScreen), "OnPressChangePageButton")]
        [HarmonyPrefix]
        private static bool RestockOnPressChangePageButtonPrefix(RestockItemScreen __instance, int index)
        {
            var market = __instance as CardMarketScreen;
            if (market != null)
            {
                Plugin.Log.LogInfo($"[GamePatches] RestockItemScreen.OnPressChangePageButton intercepted index={index}");
                market.OnPressChangePageButton(index);
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(GenericSliderScreen), "OnPressChangePageButton")]
        [HarmonyPrefix]
        private static bool GenericOnPressChangePageButtonPrefix(GenericSliderScreen __instance, int index)
        {
            var market = __instance as CardMarketScreen;
            if (market != null)
            {
                Plugin.Log.LogInfo($"[GamePatches] GenericSliderScreen.OnPressChangePageButton intercepted index={index}");
                market.OnPressChangePageButton(index);
                return false;
            }
            return true;
        }

        // CGameManager.Start fires when a save is loaded and the game world is ready.
        // This is where EGO Shop creates its root GO - the scene hierarchy exists here.
        [HarmonyPatch(typeof(CGameManager), "Awake")]
        [HarmonyPostfix]
        private static void OnGameManagerStartPostfix()
        {
            Plugin.Log.LogInfo("[CardMarketApp] CGameManager.Start - initializing CardMarketShop.");

            // If shop manager doesn't exist yet, create it now that the scene is loaded
            if (CardMarketShop.Instance == null)
            {
                var root = new GameObject("[CardMarketApp]");
                Object.DontDestroyOnLoad(root);
                root.AddComponent<MarketManager>();
                CardMarketShop.EnsureManager(root);
                Plugin.Log.LogInfo("[CardMarketApp] Root GO and CardMarketShop created.");
            }
        }
    }
}