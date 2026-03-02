using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardMarketApp
{
    /// <summary>
    /// Handles creation and display of the Card Market phone app UI.
    /// All UI is built programmatically since we cannot ship Unity assets.
    /// </summary>
    public static class CardMarketUI
    {
        private static GameObject _rootPanel;
        private static bool _isVisible;

        private static TextMeshProUGUI _statusLabel;

        private static Transform _sellContent;
        private static Transform _wantedContent;
        private static Transform _auctionContent;

        private static int _currentTab = 0; // 0 = sell, 1 = wanted, 2 = auction

        private static readonly Color ColorBackground = new Color(0.08f, 0.09f, 0.12f, 0.97f);
        private static readonly Color ColorHeaderBg = new Color(0.15f, 0.20f, 0.30f, 1f);
        private static readonly Color ColorCardBg = new Color(0.13f, 0.15f, 0.20f, 1f);
        private static readonly Color ColorAccent = new Color(0.27f, 0.55f, 0.90f, 1f);
        private static readonly Color ColorGreen = new Color(0.20f, 0.75f, 0.40f, 1f);
        private static readonly Color ColorRed = new Color(0.85f, 0.25f, 0.25f, 1f);
        private static readonly Color ColorGold = new Color(0.95f, 0.78f, 0.20f, 1f);
        private static readonly Color ColorText = new Color(0.92f, 0.92f, 0.95f, 1f);
        private static readonly Color ColorSubText = new Color(0.65f, 0.68f, 0.72f, 1f);

        public static void Show()
        {
            if (_rootPanel == null)
                BuildUI();

            _isVisible = true;
            _rootPanel.SetActive(true);
            PopulateCurrentTab();

            // Subscribe to refresh events
            if (MarketManager.Instance != null)
                MarketManager.Instance.OnListingsRefreshed += OnListingsRefreshed;
        }

        public static void Hide()
        {
            _isVisible = false;
            if (_rootPanel != null)
                _rootPanel.SetActive(false);

            if (MarketManager.Instance != null)
                MarketManager.Instance.OnListingsRefreshed -= OnListingsRefreshed;
        }

        private static void OnListingsRefreshed()
        {
            if (_isVisible)
                PopulateCurrentTab();
        }

        // -----------------------------------------------------------------------
        // UI Construction
        // -----------------------------------------------------------------------

        private static void BuildUI()
        {
            // Find the game's phone UI canvas
            Canvas phoneCanvas = FindPhoneCanvas();
            Transform parent = phoneCanvas != null ? phoneCanvas.transform : null;

            _rootPanel = CreatePanel("CardMarketRoot", parent, new Vector2(380, 620), ColorBackground);

            // Header bar
            var header = CreatePanel("Header", _rootPanel.transform, new Vector2(380, 50), ColorHeaderBg);
            SetAnchors(header, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -50), new Vector2(0, 0));

            var titleText = CreateLabel("Card Market", header.transform, 18, ColorAccent, TextAlignmentOptions.Center);
            FillParent(titleText.gameObject);

            // Close button
            var closeBtn = CreateButton("X", _rootPanel.transform, new Vector2(40, 40), ColorRed, Hide);
            var closeBtnRect = closeBtn.GetComponent<RectTransform>();
            closeBtnRect.anchorMin = new Vector2(1, 1);
            closeBtnRect.anchorMax = new Vector2(1, 1);
            closeBtnRect.anchoredPosition = new Vector2(-25, -25);

            // Tab bar
            var tabBar = CreatePanel("TabBar", _rootPanel.transform, new Vector2(380, 42), ColorHeaderBg);
            SetAnchors(tabBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -92), new Vector2(0, -50));

            CreateTabButton("For Sale", tabBar.transform, 0f, () => SwitchTab(0));
            CreateTabButton("Wanted", tabBar.transform, 127f, () => SwitchTab(1));
            if (Plugin.EnableAuctions.Value)
                CreateTabButton("Auctions", tabBar.transform, 254f, () => SwitchTab(2));

            // Status bar (refresh timer)
            var statusBar = CreatePanel("StatusBar", _rootPanel.transform, new Vector2(380, 28), new Color(0.06f, 0.07f, 0.10f, 1f));
            SetAnchors(statusBar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 28));
            _statusLabel = CreateLabel("", statusBar.transform, 11, ColorSubText, TextAlignmentOptions.Center);
            FillParent(_statusLabel.gameObject);

            // Scrollable content area
            var scrollArea = CreateScrollView("ScrollArea", _rootPanel.transform);
            SetAnchors(scrollArea, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 28), new Vector2(0, -92));

            _sellContent = CreateContentPane("SellContent", scrollArea);
            _wantedContent = CreateContentPane("WantedContent", scrollArea);
            _auctionContent = CreateContentPane("AuctionContent", scrollArea);

            // Refresh button (bottom right of header)
            var refreshBtn = CreateButton("Refresh", header.transform, new Vector2(70, 30), ColorAccent, () =>
            {
                MarketManager.Instance?.ForceRefresh();
            });
            var rRect = refreshBtn.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(1, 0.5f);
            rRect.anchorMax = new Vector2(1, 0.5f);
            rRect.anchoredPosition = new Vector2(-45, 0);

            SwitchTab(0);

            // Start the status ticker via a MonoBehaviour host
            var host = new GameObject("CardMarketUI.TickerHost");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<UICoroutineHost>().StartCoroutine(TickRefreshTimer());
        }

        private static void CreateTabButton(string label, Transform parent, float xOffset, Action onClick)
        {
            var btn = CreateButton(label, parent, new Vector2(120, 38), ColorAccent, onClick);
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0, 0);
            r.anchorMax = new Vector2(0, 1);
            r.offsetMin = new Vector2(xOffset + 3, 2);
            r.offsetMax = new Vector2(xOffset + 120 - 3, -2);
        }

        // -----------------------------------------------------------------------
        // Tab Switching & Content Population
        // -----------------------------------------------------------------------

        private static void SwitchTab(int tab)
        {
            _currentTab = tab;
            _sellContent.gameObject.SetActive(tab == 0);
            _wantedContent.gameObject.SetActive(tab == 1);
            _auctionContent.gameObject.SetActive(tab == 2);
            PopulateCurrentTab();
        }

        private static void PopulateCurrentTab()
        {
            switch (_currentTab)
            {
                case 0: PopulateSellListings(); break;
                case 1: PopulateWantedListings(); break;
                case 2: PopulateAuctionListings(); break;
            }
        }

        // -- Sell Listings (NPCs selling cards to the player) --

        private static void PopulateSellListings()
        {
            ClearChildren(_sellContent);

            var mgr = MarketManager.Instance;
            if (mgr == null) return;

            if (mgr.SellListings.Count == 0)
            {
                CreateLabel("No cards for sale right now.\nCheck back later!", _sellContent, 14, ColorSubText, TextAlignmentOptions.Center);
                return;
            }

            foreach (var listing in mgr.SellListings)
            {
                if (listing.IsAccepted || listing.IsDeclined || listing.IsExpired) continue;
                CreateSellCard(listing, _sellContent);
            }
        }

        private static void CreateSellCard(SellListing listing, Transform parent)
        {
            var card = CreatePanel("SellCard_" + listing.NpcName, parent, new Vector2(340, 110), ColorCardBg);
            AddVerticalLayoutGroup(card, 6, new RectOffset(10, 10, 8, 8));

            // NPC name + expansion badge row
            var topRow = CreateHorizontalRow(card.transform, 22);
            CreateLabel(listing.NpcName + " wants to sell:", topRow.transform, 12, ColorSubText, TextAlignmentOptions.Left);
            CreateLabel("[" + listing.ExpansionDisplayName + "]", topRow.transform, 11, ColorAccent, TextAlignmentOptions.Right);

            // Card name
            CreateLabel(listing.CardDisplayName, card.transform, 16, ColorText, TextAlignmentOptions.Left);

            // Price row
            var priceRow = CreateHorizontalRow(card.transform, 22);
            float mp = listing.CardData != null ? CPlayerData.GetCardMarketPrice(listing.CardData) : 0f;
            CreateLabel("Market: $" + mp.ToString("F2"), priceRow.transform, 12, ColorSubText, TextAlignmentOptions.Left);
            CreateLabel("Asking: $" + listing.OfferPrice.ToString("F2"), priceRow.transform, 13, ColorGreen, TextAlignmentOptions.Right);

            // Button row
            var btnRow = CreateHorizontalRow(card.transform, 32);

            var capturedListing = listing;
            CreateButton("Buy", btnRow.transform, new Vector2(100, 28), ColorGreen, () =>
            {
                bool success = MarketManager.Instance.TryBuyFromNpc(capturedListing);
                if (!success)
                    ShowNotification("Not enough funds!");
                else
                    PopulateSellListings();
            });

            CreateButton("Pass", btnRow.transform, new Vector2(80, 28), ColorRed, () =>
            {
                MarketManager.Instance.DeclineSellListing(capturedListing);
                PopulateSellListings();
            });
        }

        // -- Wanted Listings (NPCs looking to buy cards from the player) --

        private static void PopulateWantedListings()
        {
            ClearChildren(_wantedContent);

            var mgr = MarketManager.Instance;
            if (mgr == null) return;

            if (mgr.WantedListings.Count == 0)
            {
                CreateLabel("Nobody is looking for cards\nright now. Check back later!", _wantedContent, 14, ColorSubText, TextAlignmentOptions.Center);
                return;
            }

            foreach (var listing in mgr.WantedListings)
            {
                if (listing.IsCompleted || listing.IsExpired || listing.HasExpiredByTime) continue;
                CreateWantedCard(listing, _wantedContent);
            }
        }

        private static void CreateWantedCard(WantedListing listing, Transform parent)
        {
            var card = CreatePanel("WantedCard_" + listing.NpcName, parent, new Vector2(340, 130), ColorCardBg);
            AddVerticalLayoutGroup(card, 6, new RectOffset(10, 10, 8, 8));

            // Top row
            var topRow = CreateHorizontalRow(card.transform, 22);
            CreateLabel(listing.NpcName + " is looking for:", topRow.transform, 12, ColorSubText, TextAlignmentOptions.Left);
            CreateLabel("[" + listing.ExpansionDisplayName + "]", topRow.transform, 11, ColorAccent, TextAlignmentOptions.Right);

            // Card name
            CreateLabel(listing.CardDisplayName, card.transform, 16, ColorText, TextAlignmentOptions.Left);

            // Price + wait row
            var priceRow = CreateHorizontalRow(card.transform, 22);
            float mp = listing.CardData != null ? CPlayerData.GetCardMarketPrice(listing.CardData) : 0f;
            CreateLabel("Market: $" + mp.ToString("F2"), priceRow.transform, 12, ColorSubText, TextAlignmentOptions.Left);
            CreateLabel("Offering: $" + listing.OfferedPrice.ToString("F2"), priceRow.transform, 13, ColorGold, TextAlignmentOptions.Right);

            // Days remaining
            string waitText = listing.DaysRemaining <= 0
                ? "Expires today!"
                : listing.DaysRemaining + " day(s) remaining";
            CreateLabel(waitText, card.transform, 11, listing.DaysRemaining <= 1 ? ColorRed : ColorSubText, TextAlignmentOptions.Left);

            // Button row
            var btnRow = CreateHorizontalRow(card.transform, 32);
            var capturedListing = listing;

            if (listing.PlayerHasCard)
            {
                CreateButton("Sell It", btnRow.transform, new Vector2(100, 28), ColorGold, () =>
                {
                    bool success = MarketManager.Instance.TrySellCardToNpc(capturedListing);
                    if (!success)
                        ShowNotification("Card not found in inventory!");
                    else
                        PopulateWantedListings();
                });
            }
            else
            {
                CreateLabel("You don't have this card yet.", card.transform, 11, ColorRed, TextAlignmentOptions.Left);
                CreateButton("I'll Source It", btnRow.transform, new Vector2(120, 28), ColorAccent, () =>
                {
                    // Player acknowledges, listing stays active
                    ShowNotification("Great! You have " + listing.DaysRemaining + " day(s) to find it.");
                });
            }
        }

        // -- Auction Listings --

        private static void PopulateAuctionListings()
        {
            ClearChildren(_auctionContent);

            var mgr = MarketManager.Instance;
            if (mgr == null) return;

            if (!Plugin.EnableAuctions.Value)
            {
                CreateLabel("Auctions are disabled in config.", _auctionContent, 13, ColorSubText, TextAlignmentOptions.Center);
                return;
            }

            bool any = false;
            foreach (var auction in mgr.AuctionListings)
            {
                if (auction.IsComplete) continue;
                CreateAuctionCard(auction, _auctionContent);
                any = true;
            }

            // Show completed auctions briefly
            foreach (var auction in mgr.AuctionListings)
            {
                if (!auction.IsComplete) continue;
                CreateCompletedAuctionCard(auction, _auctionContent);
            }

            if (!any && mgr.AuctionListings.Count == 0)
            {
                CreateLabel("No auctions running.\nCheck back after the next refresh!", _auctionContent, 14, ColorSubText, TextAlignmentOptions.Center);
            }
        }

        private static void CreateAuctionCard(AuctionListing auction, Transform parent)
        {
            var card = CreatePanel("AuctionCard_" + auction.CardDisplayName, parent, new Vector2(340, 150), ColorCardBg);
            AddVerticalLayoutGroup(card, 6, new RectOffset(10, 10, 8, 8));

            // Top row
            var topRow = CreateHorizontalRow(card.transform, 22);
            CreateLabel("Auction by " + auction.NpcSeller, topRow.transform, 11, ColorSubText, TextAlignmentOptions.Left);
            CreateLabel("[" + auction.ExpansionDisplayName + "]", topRow.transform, 11, ColorAccent, TextAlignmentOptions.Right);

            // Card name
            CreateLabel(auction.CardDisplayName, card.transform, 16, ColorText, TextAlignmentOptions.Left);

            // Bid info
            var bidRow = CreateHorizontalRow(card.transform, 22);
            string leaderText = string.IsNullOrEmpty(auction.CurrentBidderName) ? "No bids yet" : "Leading: " + auction.CurrentBidderName;
            CreateLabel(leaderText, bidRow.transform, 12, ColorSubText, TextAlignmentOptions.Left);
            CreateLabel("$" + auction.CurrentBid.ToString("F2"), bidRow.transform, 14, ColorGold, TextAlignmentOptions.Right);

            // Days remaining
            CreateLabel(auction.DaysRemaining + " day(s) left", card.transform, 11, auction.DaysRemaining <= 1 ? ColorRed : ColorSubText, TextAlignmentOptions.Left);

            // Bid row
            var btnRow = CreateHorizontalRow(card.transform, 36);
            var capturedAuction = auction;

            // Bid input (simple +10%, +25%, custom)
            CreateButton("+10%", btnRow.transform, new Vector2(60, 30), ColorAccent, () =>
            {
                float bid = Mathf.Round(capturedAuction.CurrentBid * 1.10f * 100f) / 100f;
                bool ok = MarketManager.Instance.PlaceAuctionBid(capturedAuction, bid);
                ShowNotification(ok ? "Bid placed: $" + bid.ToString("F2") : "Insufficient funds or bid too low.");
                PopulateAuctionListings();
            });

            CreateButton("+25%", btnRow.transform, new Vector2(60, 30), ColorAccent, () =>
            {
                float bid = Mathf.Round(capturedAuction.CurrentBid * 1.25f * 100f) / 100f;
                bool ok = MarketManager.Instance.PlaceAuctionBid(capturedAuction, bid);
                ShowNotification(ok ? "Bid placed: $" + bid.ToString("F2") : "Insufficient funds or bid too low.");
                PopulateAuctionListings();
            });

            if (auction.PlayerBid > 0)
            {
                CreateLabel("Your bid: $" + auction.PlayerBid.ToString("F2"), card.transform, 11, ColorGreen, TextAlignmentOptions.Left);
            }
        }

        private static void CreateCompletedAuctionCard(AuctionListing auction, Transform parent)
        {
            var card = CreatePanel("DoneAuction", parent, new Vector2(340, 80), ColorCardBg);
            AddVerticalLayoutGroup(card, 4, new RectOffset(10, 10, 8, 8));

            string resultText = auction.PlayerWon
                ? "You won: " + auction.CardDisplayName + " for $" + auction.PlayerBid.ToString("F2")
                : auction.CardDisplayName + " sold to " + auction.CurrentBidderName;

            Color col = auction.PlayerWon ? ColorGreen : ColorSubText;
            CreateLabel("[Ended] " + resultText, card.transform, 12, col, TextAlignmentOptions.Left);
        }

        // -----------------------------------------------------------------------
        // Timer coroutine
        // -----------------------------------------------------------------------

        private static IEnumerator TickRefreshTimer()
        {
            while (true)
            {
                if (_isVisible && _statusLabel != null && MarketManager.Instance != null)
                {
                    float sec = MarketManager.Instance.TimeUntilNextRefresh();
                    int m = (int)(sec / 60);
                    int s = (int)(sec % 60);
                    _statusLabel.text = string.Format("Next refresh in {0:D2}:{1:D2}", m, s);
                }
                yield return new WaitForSeconds(1f);
            }
        }

        // -----------------------------------------------------------------------
        // Notification helper
        // -----------------------------------------------------------------------

        private static void ShowNotification(string text)
        {
            try
            {
                var popup = CSingleton<NotEnoughResourceTextPopup>.Instance;
                for (int j = 0; j < popup.m_ShowTextGameObjectList.Count; j++)
                {
                    if (!popup.m_ShowTextGameObjectList[j].activeSelf)
                    {
                        popup.m_ShowTextList[j].text = text;
                        popup.m_ShowTextGameObjectList[j].gameObject.SetActive(true);
                        break;
                    }
                }
            }
            catch { }
        }

        // -----------------------------------------------------------------------
        // UI Builder Helpers
        // -----------------------------------------------------------------------

        private static Canvas FindPhoneCanvas()
        {
            try
            {
                // Try to find the phone UI GameObject by name
                var phoneGo = GameObject.Find("PhoneUI") ?? GameObject.Find("Phone") ?? GameObject.Find("MobilePhone");
                if (phoneGo != null)
                {
                    var canvas = phoneGo.GetComponentInChildren<Canvas>();
                    if (canvas != null) return canvas;
                }
            }
            catch { }

            // Fallback to any overlay canvas
            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
            foreach (var c in canvases)
            {
                if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                    return c;
            }

            return null;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;

            var img = go.AddComponent<Image>();
            img.color = color;

            return go;
        }

        private static TextMeshProUGUI CreateLabel(string text, Transform parent, float fontSize, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject("Label_" + text.Substring(0, Math.Min(text.Length, 12)));
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableWordWrapping = true;

            return tmp;
        }

        private static GameObject CreateButton(string label, Transform parent, Vector2 size, Color bgColor, Action onClick)
        {
            var go = CreatePanel("Btn_" + label, parent, size, bgColor);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;

            var txt = CreateLabel(label, go.transform, 12, Color.white, TextAlignmentOptions.Center);
            FillParent(txt.gameObject);

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            return go;
        }

        private static GameObject CreateScrollView(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            FillRectTransform(rect);

            var scroll = go.AddComponent<ScrollRect>();

            var viewportGo = new GameObject("Viewport");
            viewportGo.transform.SetParent(go.transform, false);
            var vpRect = viewportGo.AddComponent<RectTransform>();
            FillRectTransform(vpRect);
            viewportGo.AddComponent<Image>().color = new Color(0, 0, 0, 0.01f);
            var mask = viewportGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRect = contentGo.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0, 0);

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childAlignment = UnityEngine.TextAnchor.UpperCenter;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = vpRect;
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 30;

            return go;
        }

        private static Transform CreateContentPane(string name, GameObject scrollView)
        {
            var content = scrollView.GetComponentInChildren<VerticalLayoutGroup>().transform;

            var pane = new GameObject(name);
            pane.transform.SetParent(content, false);

            var vlg = pane.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8;
            vlg.childAlignment = UnityEngine.TextAnchor.UpperCenter;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = pane.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var rect = pane.GetComponent<RectTransform>();
            if (rect == null) rect = pane.AddComponent<RectTransform>();

            return pane.transform;
        }

        private static GameObject CreateHorizontalRow(Transform parent, float height)
        {
            var go = new GameObject("Row");
            go.transform.SetParent(parent, false);

            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0, height);

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = UnityEngine.TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;
            hlg.spacing = 6;

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;

            return go;
        }

        private static void AddVerticalLayoutGroup(GameObject go, float spacing, RectOffset padding)
        {
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = padding;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childAlignment = UnityEngine.TextAnchor.UpperLeft;

            var csf = go.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private static void SetAnchors(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rect = go.GetComponent<RectTransform>();
            if (rect == null) return;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void FillParent(GameObject go)
        {
            var rect = go.GetComponent<RectTransform>();
            if (rect == null) rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void FillRectTransform(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
        }
    }

    // Minimal MonoBehaviour used only to host coroutines from static context
    public class UICoroutineHost : MonoBehaviour { }
}