using System;
using UnityEngine;

namespace CardMarketApp
{
    // A card that an NPC customer wants to sell to the player
    [Serializable]
    public class SellListing
    {
        public CardData CardData;
        public float OfferPrice;          // Price the NPC is asking
        public string NpcName;
        public string NpcPortrait;        // Optional portrait key for flavor
        public bool IsAccepted;
        public bool IsDeclined;
        public float ExpiresAtRealTime;   // Time.realtimeSinceStartup when this listing expires

        public bool IsExpired => Time.realtimeSinceStartup > ExpiresAtRealTime;

        public string CardDisplayName =>
            CardData != null ? CardData.monsterType.ToString() : "Unknown Card";

        public string ExpansionDisplayName =>
            CardData != null ? CardData.expansionType.ToString() : "Unknown";
    }

    // A card that an NPC customer is looking to buy from the player
    [Serializable]
    public class WantedListing
    {
        public CardData CardData;
        public float OfferedPrice;        // What the customer will pay (above market)
        public string NpcName;
        public int DaysWillingToWait;     // How many in-game days they will wait
        public int DaysElapsed;           // Tracks how many days have passed since listing posted
        public bool IsCompleted;
        public bool IsExpired;
        public bool PlayerHasCard;        // Cached: does the player currently own this card?
        public float ExpiresAtRealTime;

        public bool HasExpiredByTime => Time.realtimeSinceStartup > ExpiresAtRealTime;

        public int DaysRemaining => Mathf.Max(0, DaysWillingToWait - DaysElapsed);

        public string CardDisplayName =>
            CardData != null ? CardData.monsterType.ToString() : "Unknown Card";

        public string ExpansionDisplayName =>
            CardData != null ? CardData.expansionType.ToString() : "Unknown";
    }

    // An auction listing where multiple NPCs bid on a card
    [Serializable]
    public class AuctionListing
    {
        public CardData CardData;
        public float StartingBid;
        public float CurrentBid;
        public string CurrentBidderName;
        public float PlayerBid;
        public int DurationDays;
        public int DaysElapsed;
        public bool IsComplete;
        public bool PlayerWon;
        public string NpcSeller;

        // List of NPC bidders that will compete with the player
        public AuctionNpcBidder[] NpcBidders;

        public int DaysRemaining => Mathf.Max(0, DurationDays - DaysElapsed);

        public bool IsActive => !IsComplete && DaysRemaining > 0;

        public string CardDisplayName =>
            CardData != null ? CardData.monsterType.ToString() : "Unknown Card";

        public string ExpansionDisplayName =>
            CardData != null ? CardData.expansionType.ToString() : "Unknown";
    }

    [Serializable]
    public class AuctionNpcBidder
    {
        public string Name;
        public float MaxBudget;     // The highest this NPC will bid
        public float Aggressiveness; // 0 to 1, how quickly they raise their bid
    }
}
