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

namespace CentauriCore.Blackjack
{
    /// <summary>
    /// Pure UdonSharp-compatible helpers mapping DeckManager.CardReferences indices (0..51)
    /// to rank, suit, blackjack point value, and Hi-Lo card counting value.
    /// </summary>
    public static class BlackjackCard
    {
        public const int SUIT_CLUBS = 0;
        public const int SUIT_DIAMONDS = 1;
        public const int SUIT_HEARTS = 2;
        public const int SUIT_SPADES = 3;

        public const int RANK_2 = 2;
        public const int RANK_3 = 3;
        public const int RANK_4 = 4;
        public const int RANK_5 = 5;
        public const int RANK_6 = 6;
        public const int RANK_7 = 7;
        public const int RANK_8 = 8;
        public const int RANK_9 = 9;
        public const int RANK_10 = 10;
        public const int RANK_JACK = 11;
        public const int RANK_QUEEN = 12;
        public const int RANK_KING = 13;
        public const int RANK_ACE = 14;

        public const int CARDS_PER_DECK = 52;

        /// <summary>
        /// Returns the card rank (2..10, 11=J, 12=Q, 13=K, 14=A), or 0 for invalid index.
        /// Matches exact CardReferences order in Blackjack.prefab:
        /// 0..31: 2..9; 32..35: 10; 36..39: J; 40..43: K; 44..47: Q; 48..51: A.
        /// </summary>
        public static int GetRank(int cardIndex)
        {
            if (cardIndex < 0 || cardIndex >= CARDS_PER_DECK) return 0;

            int group = cardIndex / 4;
            if (group <= 8) return group + 2; // 0->2 .. 8->10
            if (group == 9) return RANK_JACK;
            if (group == 10) return RANK_KING; // 40..43 are Kings in Blackjack.prefab
            if (group == 11) return RANK_QUEEN; // 44..47 are Queens in Blackjack.prefab
            return RANK_ACE;
        }

        /// <summary>
        /// Returns the suit constant (0=Clubs, 1=Diamonds, 2=Hearts, 3=Spades), or -1 if invalid.
        /// Note: In Blackjack.prefab, 48=Ace Diamonds and 49=Ace Clubs (swapped relative to 0..47).
        /// </summary>
        public static int GetSuit(int cardIndex)
        {
            if (cardIndex < 0 || cardIndex >= CARDS_PER_DECK) return -1;

            if (cardIndex == 48) return SUIT_DIAMONDS;
            if (cardIndex == 49) return SUIT_CLUBS;
            return cardIndex % 4;
        }

        /// <summary>
        /// Returns the Blackjack point value (2..10, 11 for Ace), or 0 if invalid.
        /// </summary>
        public static int GetValue(int cardIndex)
        {
            int rank = GetRank(cardIndex);
            if (rank == 0) return 0;
            if (rank == RANK_ACE) return 11;
            if (rank >= RANK_10) return 10;
            return rank;
        }

        public static bool IsAce(int cardIndex)
        {
            return GetRank(cardIndex) == RANK_ACE;
        }

        public static bool IsTenValue(int cardIndex)
        {
            return GetValue(cardIndex) == 10;
        }

        public static bool AreSuited(int cardA, int cardB)
        {
            int suitA = GetSuit(cardA);
            int suitB = GetSuit(cardB);
            return suitA >= 0 && suitA == suitB;
        }

        /// <summary>
        /// Returns Hi-Lo count value: +1 for 2..6, 0 for 7..9, -1 for 10..Ace.
        /// </summary>
        public static int GetHiLoValue(int cardIndex)
        {
            int value = GetValue(cardIndex);
            if (value == 0) return 0;
            if (value <= 6) return 1;
            if (value <= 9) return 0;
            return -1;
        }

        /// <summary>
        /// Builds a valid DeckManager.CardReferences index from rank (2..14) and suit (0..3).
        /// </summary>
        public static int MakeCardIndex(int rank, int suit)
        {
            if (suit < 0 || suit > 3) return -1;

            if (rank >= RANK_2 && rank <= RANK_10)
            {
                return (rank - 2) * 4 + suit;
            }
            if (rank == RANK_JACK) return 36 + suit;
            if (rank == RANK_KING) return 40 + suit;
            if (rank == RANK_QUEEN) return 44 + suit;
            if (rank == RANK_ACE)
            {
                if (suit == SUIT_DIAMONDS) return 48;
                if (suit == SUIT_CLUBS) return 49;
                return 48 + suit;
            }

            return -1;
        }
    }
}
