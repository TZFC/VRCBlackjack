/*
Copyright 2022 CentauriCore

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.
 */

using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class DeckManager : UdonSharpBehaviour
    {
        [Header("Deck Manager")]
        [Space(20)]
        [UdonSynced] public int NumberOfDecks = 6;
        [UdonSynced] public int PenetrationPercent = 75;
        public GameObject[] CardReferences = new GameObject[52];

        // Shoe state (synced by table owner)
        [UdonSynced] public int[] ShoeCards;
        [UdonSynced] public int ShoeDrawIndex = 0;
        [UdonSynced] public int VisibleCardsDealt = 0;
        [UdonSynced] public int RunningCount = 0;
        [UdonSynced] public int ShoeDeckCount = 0;
        [UdonSynced] public bool ShoeNeedsCut = true;
        [UdonSynced] public bool ShoeWasBurned = false;
        [UdonSynced] public int LastBurnedCard = -1;
        [UdonSynced] public int LastCutIndex = 0;

        public BlackjackRulesManager RulesManager;
        public Controller GameController;

        // Legacy field kept for compatibility with any Inspector references
        [HideInInspector] public int[] NumOfEachCardLeft;

        private void Start()
        {
            NumberOfDecks = BlackjackShoe.ClampDeckCount(NumberOfDecks);
            PenetrationPercent = BlackjackShoe.ClampPenetrationPercent(PenetrationPercent);
            if (Networking.IsOwner(gameObject))
            {
                BuildAndShuffleShoe();
            }
        }

        public void AddDeck()
        {
            if (RulesManager != null)
            {
                RulesManager._AddDeck();
                return;
            }
            if (NumberOfDecks >= 8) return;
            NumberOfDecks++;
            RequestSerialization();
        }

        public void SubtractDeck()
        {
            if (RulesManager != null)
            {
                RulesManager._SubtractDeck();
                return;
            }
            if (NumberOfDecks <= 1)
            {
                NumberOfDecks = 1;
                RequestSerialization();
                return;
            }
            NumberOfDecks--;
            RequestSerialization();
        }

        public void ApplyRuleSettings(int deckCount, int penetrationPercent)
        {
            int clampedDecks = BlackjackShoe.ClampDeckCount(deckCount);
            int clampedPen = BlackjackShoe.ClampPenetrationPercent(penetrationPercent);

            bool deckCountChanged = NumberOfDecks != clampedDecks;
            NumberOfDecks = clampedDecks;
            PenetrationPercent = clampedPen;

            if (Networking.IsOwner(gameObject))
            {
                if (deckCountChanged && (GameController == null || !GameController.GameActive))
                {
                    BuildAndShuffleShoe();
                }
                else
                {
                    RequestSerialization();
                }
            }
        }

        /// <summary>
        /// Called at the start of a round. Only reshuffles when shoe is empty, uninitialized,
        /// deck count changed, or penetration cut-card threshold has been reached.
        /// Returns true if the newly shuffled shoe requires a player cut + dealer burn card.
        /// </summary>
        public bool EnsureShoeReadyForNewRound()
        {
            if (!Networking.IsOwner(gameObject)) return false;

            int targetDecks = BlackjackShoe.ClampDeckCount(NumberOfDecks);
            if (ShoeCards == null ||
                ShoeCards.Length != targetDecks * BlackjackCard.CARDS_PER_DECK ||
                ShoeDeckCount != targetDecks ||
                BlackjackShoe.NeedsReshuffle(ShoeCards.Length, ShoeDrawIndex, PenetrationPercent))
            {
                BuildAndShuffleShoe();
            }

            return ShoeNeedsCut;
        }

        /// <summary>
        /// Cuts the current shoe at the player's chosen percentage and burns the top card face-down.
        /// </summary>
        public void ApplyCutAndBurnFirstCard(int cutPercent)
        {
            if (!Networking.IsOwner(gameObject)) return;

            int targetDecks = BlackjackShoe.ClampDeckCount(NumberOfDecks);
            if (ShoeCards == null || ShoeCards.Length != targetDecks * BlackjackCard.CARDS_PER_DECK)
            {
                BuildAndShuffleShoe();
            }

            int cutIdx = BlackjackShoe.ComputeCutIndex(ShoeCards.Length, cutPercent);
            BlackjackShoe.CutShoe(ShoeCards, cutIdx);
            LastCutIndex = cutIdx;

            // Dealer burns the first card face-down (unseen, so RunningCount and VisibleCardsDealt stay 0)
            LastBurnedCard = ShoeCards.Length > 0 ? ShoeCards[0] : -1;
            ShoeDrawIndex = ShoeCards.Length > 0 ? 1 : 0;
            VisibleCardsDealt = 0;
            ShoeWasBurned = ShoeCards.Length > 0;
            ShoeNeedsCut = false;
            RunningCount = 0;
            RequestSerialization();
        }

        public void ForceReshuffleShoe()
        {
            if (!Networking.IsOwner(gameObject)) return;
            BuildAndShuffleShoe();
        }

        /// <summary>
        /// Legacy entry point kept safe: ensures shoe exists rather than resetting every hand.
        /// </summary>
        public void InitializeDeck()
        {
            EnsureShoeReadyForNewRound();
        }

        private void BuildAndShuffleShoe()
        {
            int decks = BlackjackShoe.ClampDeckCount(NumberOfDecks);
            ShoeDeckCount = decks;
            ShoeCards = BlackjackShoe.BuildOrderedShoe(decks);

            // Fisher-Yates shuffle using UnityEngine.Random (UdonSharp-safe)
            for (int i = ShoeCards.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int tmp = ShoeCards[i];
                ShoeCards[i] = ShoeCards[j];
                ShoeCards[j] = tmp;
            }

            ShoeDrawIndex = 0;
            VisibleCardsDealt = 0;
            RunningCount = 0;
            ShoeNeedsCut = true;
            ShoeWasBurned = false;
            LastBurnedCard = -1;
            LastCutIndex = 0;
            RequestSerialization();
        }

        /// <summary>
        /// Pops the next card index (0..51) from the shared Fisher-Yates shoe.
        /// Owner-authoritative.
        /// </summary>
        public int DrawNextCard()
        {
            if (ShoeCards == null || ShoeCards.Length == 0 || ShoeDrawIndex >= ShoeCards.Length)
            {
                BuildAndShuffleShoe();
            }

            int cardIndex = ShoeCards[ShoeDrawIndex];
            ShoeDrawIndex++;
            VisibleCardsDealt++;
            RunningCount += BlackjackCard.GetHiLoValue(cardIndex);
            RequestSerialization();
            return cardIndex;
        }

        /// <summary>
        /// Draws a card face-down (such as the dealer's hole card) without updating RunningCount or VisibleCardsDealt until revealed.
        /// </summary>
        public int DrawHiddenCard()
        {
            if (ShoeCards == null || ShoeCards.Length == 0 || ShoeDrawIndex >= ShoeCards.Length)
            {
                BuildAndShuffleShoe();
            }

            int cardIndex = ShoeCards[ShoeDrawIndex];
            ShoeDrawIndex++;
            RequestSerialization();
            return cardIndex;
        }

        /// <summary>
        /// Updates RunningCount and VisibleCardsDealt when a previously drawn hidden hole card is flipped face-up.
        /// </summary>
        public void RevealHiddenCard(int cardIndex)
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (cardIndex < 0) return;
            VisibleCardsDealt++;
            RunningCount += BlackjackCard.GetHiLoValue(cardIndex);
            RequestSerialization();
        }

        public int GetCardsRemaining()
        {
            if (ShoeCards == null) return BlackjackShoe.ClampDeckCount(NumberOfDecks) * BlackjackCard.CARDS_PER_DECK;
            int rem = ShoeCards.Length - ShoeDrawIndex;
            return rem < 0 ? 0 : rem;
        }

        public int GetTotalShoeCards()
        {
            if (ShoeCards == null || ShoeCards.Length == 0)
            {
                return BlackjackShoe.ClampDeckCount(NumberOfDecks) * BlackjackCard.CARDS_PER_DECK;
            }
            return ShoeCards.Length;
        }

        public float GetTrueCount()
        {
            return BlackjackShoe.GetTrueCount(RunningCount, GetTotalShoeCards(), VisibleCardsDealt);
        }
    }
}
