using System;
using HarmonyLib;
using UnityEngine;

namespace CardMarketApp
{
    /// <summary>
    /// Manages the cloned RestockItemScreen used as our Card Market UI.
    /// Mirrors EGORestockShop exactly.
    /// </summary>
    public class CardMarketShop : MonoBehaviour
    {
        public static CardMarketShop Instance { get; private set; }

        private CardMarketScreen _customScreen;
        private GameObject _screenObject;
        private bool _isInitialized = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Plugin.Log.LogInfo("[CardMarketShop] Manager created.");
        }

        // ── Clone init ─────────────────────────────────────────────────────────

        private bool InitializeClone()
        {
            if (_isInitialized)
                return _customScreen != null;

            try
            {
                Plugin.Log.LogInfo("[CardMarketShop] Starting clone initialization...");

                // Find the vanilla screen exactly like EGO Shop does
                GameObject vanilla = GameObject.Find("Canvas/RestockItemScreen_Grp");
                if (vanilla == null)
                {
                    Plugin.Log.LogError("[CardMarketShop] Could not find Canvas/RestockItemScreen_Grp!");
                    return false;
                }

                Plugin.Log.LogInfo("[CardMarketShop] Found vanilla screen: " + vanilla.name);

                // Clone it
                _screenObject = Instantiate(vanilla, vanilla.transform.parent);
                _screenObject.name = "CardMarket_RestockItemScreen_Grp";

                // Destroy the vanilla RestockItemScreen component
                var vanilla_component = _screenObject.GetComponent<RestockItemScreen>();
                if (vanilla_component != null)
                {
                    Destroy(vanilla_component);
                    Plugin.Log.LogInfo("[CardMarketShop] Destroyed vanilla RestockItemScreen component.");
                }

                // Add our custom screen
                _customScreen = _screenObject.AddComponent<CardMarketScreen>();
                Plugin.Log.LogInfo("[CardMarketShop] Added CardMarketScreen component.");

                _screenObject.transform.SetSiblingIndex(vanilla.transform.GetSiblingIndex());
                _screenObject.SetActive(true);

                _isInitialized = true;
                Plugin.Log.LogInfo("[CardMarketShop] Clone initialized successfully.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketShop] Clone initialization failed:\n" + ex);
                _isInitialized = true;
                return false;
            }
        }

        // ── Open / Close ───────────────────────────────────────────────────────

        public void Open()
        {
            if (!InitializeClone())
            {
                Plugin.Log.LogError("[CardMarketShop] Cannot open - initialization failed.");
                return;
            }

            try
            {
                _screenObject.SetActive(true);
                _customScreen.enabled = true;

                // Find phone screen exactly like EGO Shop does
                GameObject phoneGO = GameObject.Find("CanvasWorldspaceFixedFOV/CanvasGrp/UI_PhoneScreen_Grp");
                if (phoneGO != null)
                {
                    UI_PhoneScreen phoneScreen = phoneGO.GetComponent<UI_PhoneScreen>();
                    if (phoneScreen != null)
                    {
                        Traverse traverse = Traverse.Create(phoneScreen);

                        traverse.Method("OpenChildScreen",
                            new Type[] { typeof(UIScreenBase) }, null)
                            .GetValue(new object[] { _customScreen });

                        PhoneManager.SetCanClosePhone(false);

                        traverse.Method("SetPhoneButtonRaycastEnable",
                            new Type[] { typeof(bool) }, null)
                            .GetValue(new object[] { false });

                        _customScreen.enabled = true;
                        Plugin.Log.LogInfo("[CardMarketShop] Opened via phone screen.");
                        return;
                    }
                }

                // Fallback - open directly
                Plugin.Log.LogWarning("[CardMarketShop] Phone screen not found, opening directly.");
                _customScreen.OpenScreen();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketShop] Open() failed:\n" + ex);
            }
        }

        public void Close()
        {
            if (_customScreen == null) return;
            try
            {
                _customScreen.CloseScreen();
                _screenObject.SetActive(false);
                Plugin.Log.LogInfo("[CardMarketShop] Closed.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketShop] Close() failed:\n" + ex);
            }
        }

        public void ResetState()
        {
            if (_screenObject != null)
            {
                Destroy(_screenObject);
                _screenObject = null;
            }
            _customScreen = null;
            _isInitialized = false;
            Plugin.Log.LogInfo("[CardMarketShop] State reset.");
        }

        // ── Static helpers ─────────────────────────────────────────────────────

        public static void OpenShop()
        {
            // Self-bootstrap if not yet created - handles case where
            // CGameManager.Start patch did not fire
            if (Instance == null)
            {
                Plugin.Log.LogWarning("[CardMarketShop] Manager not found - creating on demand.");
                var root = new GameObject("[CardMarketApp]");
                UnityEngine.Object.DontDestroyOnLoad(root);
                root.AddComponent<MarketManager>();
                EnsureManager(root);

                // Give Unity one frame to call Awake on the new component
                // by using a coroutine on MarketManager
                if (MarketManager.Instance != null)
                    MarketManager.Instance.StartCoroutine(OpenNextFrame());
                return;
            }
            Instance.Open();
        }

        private static System.Collections.IEnumerator OpenNextFrame()
        {
            yield return null;
            if (Instance != null)
                Instance.Open();
            else
                Plugin.Log.LogError("[CardMarketShop] Still null after frame wait!");
        }

        public static void EnsureManager(GameObject parent)
        {
            if (Instance != null) return;
            parent.AddComponent<CardMarketShop>();
        }
    }
}