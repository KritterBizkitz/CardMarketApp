using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CardMarketApp
{
    public class MarketManager : MonoBehaviour
    {
        public static MarketManager Instance { get; private set; }

        public List<SellListing> SellListings { get; private set; } = new List<SellListing>();
        public List<WantedListing> WantedListings { get; private set; } = new List<WantedListing>();
        public List<AuctionListing> AuctionListings { get; private set; } = new List<AuctionListing>();

        public event Action OnListingsRefreshed;

        private static readonly System.Random _rng = new System.Random();

        private float _nextRefreshTime;
        private float _refreshIntervalSeconds;
        private bool _initialized;

        // A pool of NPC names for flavor
        private static readonly string[] NpcNames = new string[]
        {
            "Jake", "Marcus", "Tina", "Sofia", "Derek", "Priya", "Lena", "Omar",
            "Chloe", "Brent", "Yuki", "Felix", "Nadia", "Theo", "Iris", "Ravi",
            "Dana", "Hugo", "Mia", "Cole", "Petra", "Leon", "Sasha", "Finn",
            "Zara", "Eli", "Jade", "Nate", "Vera", "Cam"
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            _refreshIntervalSeconds = Plugin.RefreshIntervalMinutes.Value * 60f;
            _nextRefreshTime = Time.realtimeSinceStartup; // Generate listings immediately
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.realtimeSinceStartup + _refreshIntervalSeconds;
                StartCoroutine(RefreshListings());
            }
        }

        public void ForceRefresh()
        {
            _nextRefreshTime = Time.realtimeSinceStartup;
        }

        public float TimeUntilNextRefresh()
        {
            return Mathf.Max(0f, _nextRefreshTime - Time.realtimeSinceStartup);
        }

        // Called by the day start patch so wanted listing timers tick down
        public void OnDayStarted()
        {
            foreach (var listing in WantedListings)
            {
                if (!listing.IsCompleted && !listing.IsExpired)
                {
                    listing.DaysElapsed++;
                    if (listing.DaysElapsed >= listing.DaysWillingToWait)
                        listing.IsExpired = true;
                }
            }

            foreach (var auction in AuctionListings)
            {
                if (!auction.IsComplete)
                {
                    auction.DaysElapsed++;

                    // Simulate NPC counter-bidding at day change
                    SimulateNpcAuctionBids(auction);

                    if (auction.DaysElapsed >= auction.DurationDays)
                        FinalizeAuction(auction);
                }
            }

            OnListingsRefreshed?.Invoke();
        }

        private IEnumerator RefreshListings()
        {
            // Remove expired or handled listings first
            SellListings.RemoveAll(l => l.IsExpired || l.IsAccepted || l.IsDeclined);
            WantedListings.RemoveAll(l => l.IsCompleted || l.IsExpired || l.HasExpiredByTime);

            // Determine how many new listings to generate to top up to max
            int sellCount = UnityEngine.Random.Range(
                Plugin.MinSellListings.Value,
                Plugin.MaxSellListings.Value + 1
            );
            int wantedCount = UnityEngine.Random.Range(
                Plugin.MinWantedListings.Value,
                Plugin.MaxWantedListings.Value + 1
            );

            float expirySeconds = Plugin.RefreshIntervalMinutes.Value * 60f * 2f; // listings last 2 cycles

            // Generate sell listings
            for (int i = 0; i < sellCount; i++)
            {
                CardData card = GetRandomCard();
                if (card == null) continue;

                float mp = GetMarketPrice(card);
                if (mp <= 0f) continue;

                // NPCs sell at a small discount to make it attractive
                float discountMult = (float)(_rng.NextDouble() * 0.3 + 0.6); // 60% to 90% of MP
                float offerPrice = Mathf.Round(mp * discountMult * 100f) / 100f;

                SellListings.Add(new SellListing
                {
                    CardData = card,
                    OfferPrice = offerPrice,
                    NpcName = RandomNpcName(),
                    IsAccepted = false,
                    IsDeclined = false,
                    ExpiresAtRealTime = Time.realtimeSinceStartup + expirySeconds
                });

                yield return null;
            }

            // Generate wanted listings
            for (int i = 0; i < wantedCount; i++)
            {
                CardData card = GetRandomCard();
                if (card == null) continue;

                float mp = GetMarketPrice(card);
                if (mp <= 0f) continue;

                float multMin = Plugin.WantedPriceMultiplierMin.Value;
                float multMax = Plugin.WantedPriceMultiplierMax.Value;
                float mult = multMin + (float)_rng.NextDouble() * (multMax - multMin);
                float offeredPrice = Mathf.Round(mp * mult * 100f) / 100f;

                int waitDays = _rng.Next(
                    Plugin.CustomerWaitDaysMin.Value,
                    Plugin.CustomerWaitDaysMax.Value + 1
                );

                bool playerHas = PlayerHasCard(card);

                WantedListings.Add(new WantedListing
                {
                    CardData = card,
                    OfferedPrice = offeredPrice,
                    NpcName = RandomNpcName(),
                    DaysWillingToWait = waitDays,
                    DaysElapsed = 0,
                    IsCompleted = false,
                    IsExpired = false,
                    PlayerHasCard = playerHas,
                    ExpiresAtRealTime = Time.realtimeSinceStartup + expirySeconds
                });

                yield return null;
            }

            // Generate auction listings if enabled
            if (Plugin.EnableAuctions.Value)
            {
                AuctionListings.RemoveAll(a => a.IsComplete);

                int auctionsToAdd = Plugin.MaxAuctionListings.Value - AuctionListings.Count;
                for (int i = 0; i < auctionsToAdd; i++)
                {
                    CardData card = GetRandomCard();
                    if (card == null) continue;

                    float mp = GetMarketPrice(card);
                    if (mp <= 0f) continue;

                    float startBid = Mathf.Round(mp * 0.5f * 100f) / 100f;

                    var bidders = GenerateNpcBidders(mp);

                    AuctionListings.Add(new AuctionListing
                    {
                        CardData = card,
                        StartingBid = startBid,
                        CurrentBid = startBid,
                        CurrentBidderName = string.Empty,
                        PlayerBid = 0f,
                        DurationDays = Plugin.AuctionDurationDays.Value,
                        DaysElapsed = 0,
                        IsComplete = false,
                        PlayerWon = false,
                        NpcSeller = RandomNpcName(),
                        NpcBidders = bidders
                    });

                    yield return null;
                }
            }

            // Refresh player has card state for wanted listings
            foreach (var listing in WantedListings)
            {
                if (!listing.IsCompleted && !listing.IsExpired)
                    listing.PlayerHasCard = PlayerHasCard(listing.CardData);
            }

            OnListingsRefreshed?.Invoke();
        }

        private AuctionNpcBidder[] GenerateNpcBidders(float marketPrice)
        {
            int count = _rng.Next(2, 5); // 2 to 4 NPC bidders per auction
            var bidders = new AuctionNpcBidder[count];

            for (int i = 0; i < count; i++)
            {
                float budgetMult = 0.8f + (float)_rng.NextDouble() * 0.8f; // 80% to 160% of market
                bidders[i] = new AuctionNpcBidder
                {
                    Name = RandomNpcName(),
                    MaxBudget = Mathf.Round(marketPrice * budgetMult * 100f) / 100f,
                    Aggressiveness = (float)_rng.NextDouble()
                };
            }

            return bidders;
        }

        private void SimulateNpcAuctionBids(AuctionListing auction)
        {
            if (auction.NpcBidders == null) return;

            foreach (var npc in auction.NpcBidders)
            {
                if (npc.MaxBudget <= auction.CurrentBid) continue;

                // Aggressive bidders are more likely to bid each day
                if (_rng.NextDouble() > (0.3 + npc.Aggressiveness * 0.4)) continue;

                float increment = Mathf.Max(0.25f, auction.CurrentBid * 0.05f);
                float newBid = auction.CurrentBid + increment;

                if (newBid <= npc.MaxBudget)
                {
                    auction.CurrentBid = Mathf.Round(newBid * 100f) / 100f;
                    auction.CurrentBidderName = npc.Name;
                }
            }
        }

        private void FinalizeAuction(AuctionListing auction)
        {
            auction.IsComplete = true;

            if (auction.PlayerBid > 0 && auction.PlayerBid >= auction.CurrentBid)
            {
                // Player wins
                auction.PlayerWon = true;

                // Deduct money from player and give them the card
                try
                {
                    AddMoney(-auction.PlayerBid);
                    // We need to give the player the card
                    // The game uses ReduceCard to remove and presumably has an AddCard equivalent
                    TryAddCardToPlayer(auction.CardData);
                    Plugin.Log.LogInfo("[CardMarketApp] Player won auction for " + auction.CardDisplayName);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError("[CardMarketApp] Failed to finalize player auction win:\n" + ex);
                }
            }
            else
            {
                auction.PlayerWon = false;
            }
        }

        // Try to sell a card to an NPC (from a wanted listing)
        public bool TrySellCardToNpc(WantedListing listing)
        {
            try
            {
                if (!PlayerHasCard(listing.CardData))
                    return false;

                CPlayerData.ReduceCard(listing.CardData, 1);
                AddMoney(listing.OfferedPrice);

                listing.IsCompleted = true;
                OnListingsRefreshed?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketApp] TrySellCardToNpc failed:\n" + ex);
                return false;
            }
        }

        // Accept a sell listing (buy from NPC)
        public bool TryBuyFromNpc(SellListing listing)
        {
            try
            {
                float balance = GetMoney();
                if (balance < listing.OfferPrice)
                    return false;

                AddMoney(-listing.OfferPrice);
                TryAddCardToPlayer(listing.CardData);

                listing.IsAccepted = true;
                OnListingsRefreshed?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketApp] TryBuyFromNpc failed:\n" + ex);
                return false;
            }
        }

        public void DeclineSellListing(SellListing listing)
        {
            listing.IsDeclined = true;
            OnListingsRefreshed?.Invoke();
        }

        // Place or update a player bid on an auction
        public bool PlaceAuctionBid(AuctionListing auction, float bidAmount)
        {
            try
            {
                if (!auction.IsActive) return false;
                if (bidAmount <= auction.CurrentBid) return false;

                float balance = GetMoney();
                if (bidAmount > balance) return false;

                auction.PlayerBid = bidAmount;
                auction.CurrentBid = bidAmount;
                auction.CurrentBidderName = "You";

                OnListingsRefreshed?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketApp] PlaceAuctionBid failed:\n" + ex);
                return false;
            }
        }

        // Helpers

        private CardData GetRandomCard()
        {
            try
            {
                var expansions = (ECardExpansionType[])Enum.GetValues(typeof(ECardExpansionType));
                var validExpansions = new List<ECardExpansionType>();

                foreach (var exp in expansions)
                {
                    if (exp == ECardExpansionType.None) continue;
                    validExpansions.Add(exp);
                }

                if (validExpansions.Count == 0) return null;

                // Pick a random expansion
                ECardExpansionType chosenExp = validExpansions[_rng.Next(validExpansions.Count)];

                // Try ghost dimension variant too
                bool useGhostDim = chosenExp == ECardExpansionType.Ghost && _rng.NextDouble() > 0.5;

                var collected = CPlayerData.GetCardCollectedList(chosenExp, useGhostDim);
                if (collected == null || collected.Count == 0) return null;

                // Get a random card index from the expansion
                int attempts = 0;
                while (attempts < 20)
                {
                    int idx = _rng.Next(collected.Count);
                    CardData card = CPlayerData.GetCardData(idx, chosenExp, useGhostDim);
                    if (card != null && card.monsterType != EMonsterType.None)
                        return card;
                    attempts++;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("[CardMarketApp] GetRandomCard failed: " + ex.Message);
            }

            return null;
        }

        private float GetMarketPrice(CardData card)
        {
            try
            {
                return CPlayerData.GetCardMarketPrice(card);
            }
            catch
            {
                return 0f;
            }
        }

        private bool PlayerHasCard(CardData card)
        {
            try
            {
                if (card == null) return false;
                int owned = CPlayerData.GetCardAmount(card);
                return owned > 0;
            }
            catch
            {
                return false;
            }
        }

        private void TryAddCardToPlayer(CardData card)
        {
            try
            {
                // Attempt to find an AddCard method on CPlayerData via reflection
                var method = HarmonyLib.AccessTools.Method(typeof(CPlayerData), "AddCard",
                    new Type[] { typeof(CardData), typeof(int) });
                if (method != null)
                {
                    method.Invoke(null, new object[] { card, 1 });
                    return;
                }

                // Fallback: try IncreaseCard or similar
                method = HarmonyLib.AccessTools.Method(typeof(CPlayerData), "IncreaseCard",
                    new Type[] { typeof(CardData), typeof(int) });
                if (method != null)
                {
                    method.Invoke(null, new object[] { card, 1 });
                    return;
                }

                Plugin.Log.LogWarning("[CardMarketApp] Could not find a method to add card to player inventory. Card not granted.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[CardMarketApp] TryAddCardToPlayer failed:\n" + ex);
            }
        }

        private string RandomNpcName()
        {
            return NpcNames[_rng.Next(NpcNames.Length)];
        }
        // ── Money helpers (method names resolved via reflection) ──────────────
        private static System.Reflection.MethodInfo _addMoneyMethod;
        private static System.Reflection.MethodInfo _getMoneyMethod;

        private static void AddMoney(float amount)
        {
            try
            {
                if (_addMoneyMethod == null)
                    _addMoneyMethod =
                        HarmonyLib.AccessTools.Method(typeof(CPlayerData), "AddMoney") ??
                        HarmonyLib.AccessTools.Method(typeof(CPlayerData), "AddGold") ??
                        HarmonyLib.AccessTools.Method(typeof(CPlayerData), "AddCurrency");

                if (_addMoneyMethod != null)
                    _addMoneyMethod.Invoke(null, new object[] { amount });
                else
                    Plugin.Log.LogError("[MarketManager] Could not find AddMoney method on CPlayerData!");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[MarketManager] AddMoney failed: " + ex.Message);
            }
        }

        private static float GetMoney()
        {
            try
            {
                if (_getMoneyMethod == null)
                    _getMoneyMethod =
                        HarmonyLib.AccessTools.Method(typeof(CPlayerData), "GetMoney") ??
                        HarmonyLib.AccessTools.Method(typeof(CPlayerData), "GetGold") ??
                        HarmonyLib.AccessTools.Method(typeof(CPlayerData), "GetCurrency");

                if (_getMoneyMethod != null)
                    return (float)_getMoneyMethod.Invoke(null, null);

                // Last resort - try reading a static field
                var field =
                    HarmonyLib.AccessTools.Field(typeof(CPlayerData), "m_Money") ??
                    HarmonyLib.AccessTools.Field(typeof(CPlayerData), "m_Gold") ??
                    HarmonyLib.AccessTools.Field(typeof(CPlayerData), "m_Currency");
                if (field != null)
                    return Convert.ToSingle(field.GetValue(null));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("[MarketManager] GetMoney failed: " + ex.Message);
            }
            return 0f;
        }

    }
}