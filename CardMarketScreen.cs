using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardMarketApp
{
    /// <summary>
    /// Our custom phone screen - subclasses RestockItemScreen on a cloned prefab,
    /// exactly like EGOCustomShopScreen does.
    /// </summary>
    public class CardMarketScreen : RestockItemScreen
    {
        private const int TAB_WANTED = 0;
        private const int TAB_FOR_SALE = 1;
        private const int TAB_AUCTIONS = 2;

        private int _currentTab = TAB_WANTED;

        // Cached hierarchy refs
        private Transform _animGrp;
        private Transform _topBar;
        private Transform _scrollerGrp;
        private TextMeshProUGUI _urlBarText;
        private readonly List<GameObject> _listingRows = new List<GameObject>();
        private readonly List<TextMeshProUGUI> _tabLabels = new List<TextMeshProUGUI>();
        private readonly string[] _ourTabNames = { "Wanted", "For Sale", "Auctions" };
        private readonly string[] _origTabNames = new string[4];

        // ── Awake ──────────────────────────────────────────────────────────────

        protected override void Awake()
        {
            Plugin.Log.LogInfo("[CardMarketScreen] Awake()");

            try
            {
                // Mirror EGO Shop's Awake exactly
                var screenGroup = transform.Find("ScreenGrp")?.gameObject;
                var animGrp = screenGroup != null
                    ? screenGroup.transform.Find("AnimGrp") as RectTransform
                    : transform.Find("AnimGrp") as RectTransform;

                _animGrp = animGrp;

                if (animGrp != null)
                {
                    // These are what EGO Shop sets before calling base.Awake()
                    m_ScreenGroup = screenGroup ?? animGrp.gameObject;
                    var sliderTransform = animGrp.Find("WebsiteContent_Grp/ScrollerGrp");
                    Plugin.Log.LogInfo($"[CardMarketScreen] WebsiteContent_Grp/ScrollerGrp: {(sliderTransform != null ? sliderTransform.name : "NULL - trying fallback")}");
                    if (sliderTransform == null)
                        sliderTransform = animGrp.Find("ScrollerGrp") ?? animGrp.Find("WebsiteContent_Grp") ?? animGrp;
                    m_SliderGrp = sliderTransform.gameObject;
                    _scrollerGrp = sliderTransform;

                    var scrollEnd = animGrp.Find("ScrollEnd");
                    var scrollEndComparer = animGrp.Find("ScrollEndComparer");
                    Plugin.Log.LogInfo($"[CardMarketScreen] ScrollEnd: {(scrollEnd != null ? "found" : "NULL")}, ScrollEndComparer: {(scrollEndComparer != null ? "found" : "NULL")}");
                    if (scrollEnd != null) m_ScrollEndPos = scrollEnd.gameObject;
                    if (scrollEndComparer != null) m_ScrollEndComparer = scrollEndComparer.gameObject;
                    // GenericSliderScreen.Awake needs these - create them if missing
                    if (m_ScrollEndPos == null)
                    {
                        var go = new GameObject("ScrollEnd");
                        go.transform.SetParent(animGrp, false);
                        m_ScrollEndPos = go;
                    }
                    if (m_ScrollEndComparer == null)
                    {
                        var go = new GameObject("ScrollEndComparer");
                        go.transform.SetParent(animGrp, false);
                        m_ScrollEndComparer = go;
                    }

                    // Scroll settings from EGO Shop
                    m_ScrollEndPosOffsetYAmount = 0f;
                    m_MaximizePosY = -100f;
                    m_ScrollSpeedMultiplier = 1f;
                    m_GamepadJoystickSpeedMultiplier = 1f;
                    m_MaxPosXClamp = 100000f;
                    m_EvalSliderMaxOnOpen = true;
                    m_ResetScrollPosOnOpen = true;
                    m_CloseIfScreenOpened = true;

                    // Find child screens on parent
                    var parent = transform.parent;
                    if (parent != null)
                    {
                        var addToCart = parent.Find("RestockItemAddToCartScreen")?.GetComponent<RestockItemAddToCartScreen>();
                        var checkout = parent.Find("RestockItemCheckoutScreen")?.GetComponent<RestockItemCheckoutScreen>();
                        if (addToCart != null)
                        {
                            m_RestockItemAddToCartScreen = addToCart;
                            // Clear parent reference exactly like EGO Shop does
                            Traverse.Create(addToCart).Field("m_ParentScreen").SetValue(null);
                        }
                        if (checkout != null)
                        {
                            m_RestockItemCheckoutScreen = checkout;
                            Traverse.Create(checkout).Field("m_ParentScreen").SetValue(null);
                        }
                    }

                    // Sort screen
                    var sortScreen = animGrp.Find("SortingUIScreen")?.GetComponent<UIScreenBase>();
                    if (sortScreen != null) m_SortUIScreen = sortScreen;

                    // Tab highlights
                    var topBar = animGrp.Find("WebsiteTopBar");
                    _topBar = topBar;
                    string[] btnNames = { "PackBtn", "AccessoriesBtn", "FigurineBtn", "AllBtn" };
                    m_PageButtonHighlightList = new List<GameObject>();
                    for (int i = 0; i < btnNames.Length; i++)
                    {
                        var btn = topBar?.Find(btnNames[i]);
                        var highlight = btn?.Find("AnimGrp/BGBarGrp/BGBlack")?.gameObject;
                        if (highlight != null) m_PageButtonHighlightList.Add(highlight);

                        var label = btn?.GetComponentInChildren<TextMeshProUGUI>(true);
                        if (label != null)
                        {
                            if (i < _origTabNames.Length) _origTabNames[i] = label.text;
                            _tabLabels.Add(label);
                        }
                    }

                    // URL bar
                    _urlBarText = animGrp.Find("WebsiteURLBar")?.GetComponentInChildren<TextMeshProUGUI>();
                    if (_urlBarText != null) _urlBarText.text = "https://card-market.local/";

                    // Hide cart UI - we don't use it
                    topBar?.Find("TotalPriceBG")?.gameObject.SetActive(false);
                    topBar?.Find("NotificationGrp")?.gameObject.SetActive(false);

                    // Build panel list from scroller
                    m_RestockItemPanelUIList = new List<RestockItemPanelUI>();
                    if (_scrollerGrp != null)
                    {
                        foreach (Transform row in _scrollerGrp)
                        {
                            foreach (Transform cell in row)
                            {
                                var panel = cell.GetComponent<RestockItemPanelUI>();
                                if (panel != null) m_RestockItemPanelUIList.Add(panel);
                            }
                        }
                    }

                    Plugin.Log.LogInfo($"[CardMarketScreen] Found {m_RestockItemPanelUIList.Count} panels.");
                }

                // Call base.Awake() but catch the GenericSliderScreen crash
                // It crashes at 0x00006 but still sets up what we need before that
                try { base.Awake(); } catch { }

                // Rewire tab buttons AFTER base.Awake so we override its wiring
                RewireTabButtons(_topBar);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketScreen] Awake() exception:\n" + ex);
            }
        }

        private void RewireTabButtons(Transform topBar)
        {
            if (topBar == null) return;

            string[] btnNames = { "PackBtn", "AccessoriesBtn", "FigurineBtn", "AllBtn" };
            for (int i = 0; i < btnNames.Length && i < 3; i++) // only 3 tabs for us
            {
                int captured = i;
                var btnTransform = topBar.Find(btnNames[i]);
                if (btnTransform == null) continue;

                var btn = btnTransform.GetComponentInChildren<UnityEngine.UI.Button>(true);
                if (btn == null) continue;

                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => OnPressChangePageButton(captured));
                Plugin.Log.LogInfo($"[CardMarketScreen] Rewired tab button {btnNames[i]} -> index {captured}");
            }

            // Hide AllBtn - we only have 3 tabs
            var allBtn = topBar.Find("AllBtn");
            if (allBtn != null) allBtn.gameObject.SetActive(false);
        }

        // ── Overrides ──────────────────────────────────────────────────────────

        protected override void OnOpenScreen()
        {
            Plugin.Log.LogInfo("[CardMarketScreen] OnOpenScreen()");
            Plugin.Log.LogInfo($"[CardMarketScreen] Panel count: {m_RestockItemPanelUIList?.Count ?? -1}");
            Plugin.Log.LogInfo($"[CardMarketScreen] ScrollerGrp: {(_scrollerGrp != null ? _scrollerGrp.name : "NULL")}");
            Plugin.Log.LogInfo($"[CardMarketScreen] TabHighlights: {m_PageButtonHighlightList?.Count ?? -1}");
            Plugin.Log.LogInfo($"[CardMarketScreen] TabLabels: {_tabLabels?.Count ?? -1}");
            if (_topBar != null)
            {
                string[] btnNames = { "PackBtn", "AccessoriesBtn", "FigurineBtn", "AllBtn" };
                foreach (var n in btnNames)
                {
                    var b = _topBar.Find(n);
                    var btn = b?.GetComponentInChildren<UnityEngine.UI.Button>(true);
                    Plugin.Log.LogInfo($"[CardMarketScreen] {n}: found={b != null}, hasButton={btn != null}, listenerCount={btn?.onClick.GetPersistentEventCount() ?? -1}");
                }
            }
            _currentTab = TAB_WANTED;
            RenameTabLabels();
            base.OnOpenScreen();
            StartCoroutine(PopulateNextFrame());
        }

        private IEnumerator PopulateNextFrame()
        {
            yield return null;
            PopulateTab(_currentTab);
            UpdateTabHighlights();
        }

        protected override void Init()
        {
            m_FinishLoading = true;
            UpdateTabHighlights();
        }

        protected override void EvaluateRestockItemPanelUI(int pageIndex)
        {
            // We manage panels ourselves
        }

        public new void OnPressChangePageButton(int index)
        {
            Plugin.Log.LogInfo($"[CardMarketScreen] OnPressChangePageButton called with index={index}");
            if (index < 0 || index > TAB_AUCTIONS) return;
            _currentTab = index;
            PopulateTab(_currentTab);
            UpdateTabHighlights();
        }

        protected override void OnCloseScreen()
        {
            RestoreTabLabels();
            ClearListingRows();
            base.OnCloseScreen();
        }

        // ── Tab population ─────────────────────────────────────────────────────

        private void PopulateTab(int tab)
        {
            ClearListingRows();
            switch (tab)
            {
                case TAB_WANTED: PopulateWanted(); break;
                case TAB_FOR_SALE: PopulateForSale(); break;
                case TAB_AUCTIONS: PopulateAuctions(); break;
            }
        }

        private void PopulateWanted()
        {
            var listings = MarketManager.Instance?.WantedListings;
            if (listings == null || listings.Count == 0)
            { ShowEmptyMessage("No one is looking for cards right now.\nCheck back tomorrow!"); return; }

            bool any = false;
            foreach (var l in listings)
            {
                if (l.IsCompleted || l.IsExpired || l.HasExpiredByTime) continue;
                FillPanel(l);
                any = true;
            }
            if (!any) ShowEmptyMessage("No active wanted listings.\nCheck back tomorrow!");
        }

        private void PopulateForSale()
        {
            var listings = MarketManager.Instance?.SellListings;
            if (listings == null || listings.Count == 0)
            { ShowEmptyMessage("No cards for sale right now.\nCheck back later!"); return; }

            bool any = false;
            foreach (var l in listings)
            {
                if (l.IsExpired || l.IsAccepted || l.IsDeclined) continue;
                FillPanel(l);
                any = true;
            }
            if (!any) ShowEmptyMessage("No active sale listings.\nCheck back later!");
        }

        private void PopulateAuctions()
        {
            ShowEmptyMessage("Auctions coming soon!\nStay tuned for a future update.");
        }

        // ── Panel filling ──────────────────────────────────────────────────────

        private void FillPanel(WantedListing listing)
        {
            var panel = GetNextPanel();
            if (panel == null) return;

            SafeSetText(panel.m_ItemNameText,
                listing.CardDisplayName + " (" + listing.ExpansionDisplayName + ")");
            SafeSetText(panel.m_AmountText,
                "Qty : 1");
            SafeSetText(panel.m_UnitPriceText,
                "$" + listing.OfferedPrice.ToString("F2"));
            SafeSetText(panel.m_TotalPriceText,
                listing.NpcName + " | " + listing.DaysRemaining + "d left");

            RewireButton(panel, listing.PlayerHasCard ? "Sell" : "Need Card",
                listing.PlayerHasCard
                    ? new Color(0.15f, 0.70f, 0.25f)
                    : new Color(0.4f, 0.4f, 0.4f),
                () =>
                {
                    if (!listing.PlayerHasCard) { ShowPopup("You don't have this card!"); return; }
                    bool ok = MarketManager.Instance.TrySellCardToNpc(listing);
                    ShowPopup(ok
                        ? "Sold to " + listing.NpcName + " for $" + listing.OfferedPrice.ToString("F2") + "!"
                        : "Transaction failed.");
                    if (ok) PopulateTab(_currentTab);
                });

            panel.gameObject.SetActive(true);
            _listingRows.Add(panel.gameObject);
        }

        private void FillPanel(SellListing listing)
        {
            var panel = GetNextPanel();
            if (panel == null) return;

            float mp = CPlayerData.GetCardMarketPrice(listing.CardData);

            SafeSetText(panel.m_ItemNameText,
                listing.CardDisplayName + " (" + listing.ExpansionDisplayName + ")");
            SafeSetText(panel.m_AmountText,
                "Qty : 1");
            SafeSetText(panel.m_UnitPriceText,
                "$" + listing.OfferPrice.ToString("F2"));
            SafeSetText(panel.m_TotalPriceText,
                listing.NpcName + " | MP $" + mp.ToString("F2"));

            RewireButton(panel, "Buy",
                new Color(0.20f, 0.50f, 1.00f),
                () =>
                {
                    bool ok = MarketManager.Instance.TryBuyFromNpc(listing);
                    ShowPopup(ok
                        ? "Bought " + listing.CardDisplayName + " for $" + listing.OfferPrice.ToString("F2") + "!"
                        : "Not enough money or transaction failed.");
                    if (ok) PopulateTab(_currentTab);
                });

            panel.gameObject.SetActive(true);
            _listingRows.Add(panel.gameObject);
        }

        // Tracks which panel index to use next
        private int _nextPanelIndex = 0;

        private RestockItemPanelUI GetNextPanel()
        {
            if (m_RestockItemPanelUIList == null) return null;

            // Reset and hide all first if starting fresh
            if (_nextPanelIndex == 0)
            {
                foreach (var p in m_RestockItemPanelUIList)
                    if (p != null) p.gameObject.SetActive(false);
            }

            while (_nextPanelIndex < m_RestockItemPanelUIList.Count)
            {
                var panel = m_RestockItemPanelUIList[_nextPanelIndex++];
                if (panel != null) return panel;
            }
            return null;
        }

        // ── UI helpers ─────────────────────────────────────────────────────────

        private void ClearListingRows()
        {
            _nextPanelIndex = 0;
            if (m_RestockItemPanelUIList != null)
                foreach (var p in m_RestockItemPanelUIList)
                    if (p != null) p.gameObject.SetActive(false);
            _listingRows.Clear();
        }

        private void ShowEmptyMessage(string message)
        {
            var panel = GetNextPanel();
            if (panel == null) return;

            SafeSetText(panel.m_ItemNameText, message);
            SafeSetText(panel.m_AmountText, "");
            SafeSetText(panel.m_UnitPriceText, "");
            SafeSetText(panel.m_TotalPriceText, "");

            // Hide the buy button
            var btn = panel.GetComponentInChildren<Button>(true);
            if (btn != null) btn.gameObject.SetActive(false);

            panel.gameObject.SetActive(true);
            _listingRows.Add(panel.gameObject);
        }

        private void RewireButton(RestockItemPanelUI panel, string label, Color color, Action onClick)
        {
            var btn = panel.GetComponentInChildren<Button>(true);
            if (btn == null) return;

            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var img = btn.GetComponent<Image>();
            if (img != null) img.color = color;

            var txt = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (txt != null) txt.text = label;

            btn.gameObject.SetActive(true);
        }

        private void ShowPopup(string message)
        {
            try
            {
                var popup = CSingleton<NotEnoughResourceTextPopup>.Instance;
                if (popup == null) return;
                for (int i = 0; i < popup.m_ShowTextGameObjectList.Count; i++)
                {
                    if (!popup.m_ShowTextGameObjectList[i].activeSelf)
                    {
                        popup.m_ShowTextList[i].text = message;
                        popup.m_ShowTextGameObjectList[i].SetActive(true);
                        return;
                    }
                }
            }
            catch { }
        }

        private void UpdateTabHighlights()
        {
            if (m_PageButtonHighlightList == null) return;
            for (int i = 0; i < m_PageButtonHighlightList.Count; i++)
                if (m_PageButtonHighlightList[i] != null)
                    m_PageButtonHighlightList[i].SetActive(i == _currentTab);
        }

        private void RenameTabLabels()
        {
            for (int i = 0; i < _ourTabNames.Length && i < _tabLabels.Count; i++)
                _tabLabels[i].text = _ourTabNames[i];
        }

        private void RestoreTabLabels()
        {
            for (int i = 0; i < _origTabNames.Length && i < _tabLabels.Count; i++)
                _tabLabels[i].text = _origTabNames[i];
        }

        private static void SafeSetText(TextMeshProUGUI tmp, string text)
        {
            if (tmp != null) tmp.text = text;
        }
    }
}