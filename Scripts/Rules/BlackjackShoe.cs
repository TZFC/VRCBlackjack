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
    /// Pure UdonSharp-compatible shoe builder, Fisher-Yates shuffler, penetration cut-card check,
    /// and Hi-Lo true count math.
    /// </summary>
    public static class BlackjackShoe
    {
        public static int ClampDeckCount(int deckCount)
        {
            if (deckCount < 1) return 1;
            if (deckCount > 8) return 8;
            return deckCount;
        }

        public static int ClampPenetrationPercent(int penetrationPercent)
        {
            if (penetrationPercent < 50) return 50;
            if (penetrationPercent > 90) return 90;
            return penetrationPercent;
        }

        public static int ClampCutPercent(int cutPercent)
        {
            if (cutPercent < 10) return 10;
            if (cutPercent > 90) return 90;
            return cutPercent;
        }

        public static int ComputeCutIndex(int shoeLength, int cutPercent)
        {
            if (shoeLength <= 1) return 0;
            int clamped = ClampCutPercent(cutPercent);
            int idx = (shoeLength * clamped) / 100;
            if (idx < 1) idx = 1;
            if (idx >= shoeLength) idx = shoeLength - 1;
            return idx;
        }

        /// <summary>
        /// Cuts the shoe in-place at cutIndex so shoe[cutIndex] moves to index 0,
        /// preserving the exact multiset of cards.
        /// </summary>
        public static void CutShoe(int[] shoe, int cutIndex)
        {
            if (shoe == null || shoe.Length <= 1) return;
            int len = shoe.Length;
            int k = cutIndex % len;
            if (k < 0) k += len;
            if (k == 0) return;

            int[] rotated = new int[len];
            for (int i = 0; i < len; i++)
            {
                rotated[i] = shoe[(i + k) % len];
            }
            for (int i = 0; i < len; i++)
            {
                shoe[i] = rotated[i];
            }
        }

        public static int[] BuildOrderedShoe(int deckCount)
        {
            int decks = ClampDeckCount(deckCount);
            int total = decks * BlackjackCard.CARDS_PER_DECK;
            int[] shoe = new int[total];
            int idx = 0;
            for (int d = 0; d < decks; d++)
            {
                for (int c = 0; c < BlackjackCard.CARDS_PER_DECK; c++)
                {
                    shoe[idx] = c;
                    idx++;
                }
            }
            return shoe;
        }

        /// <summary>
        /// Deterministic Fisher-Yates shuffle (useful for unit tests and reproducible shoes).
        /// </summary>
        public static void ShuffleShoeSeeded(int[] shoe, int seed)
        {
            if (shoe == null || shoe.Length <= 1) return;

            uint state = (uint)seed;
            if (state == 0) state = 0x6D2B79F5u;

            for (int i = shoe.Length - 1; i > 0; i--)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                int j = (int)(state % (uint)(i + 1));

                int tmp = shoe[i];
                shoe[i] = shoe[j];
                shoe[j] = tmp;
            }
        }

        public static bool NeedsReshuffle(int totalCards, int dealtCards, int penetrationPercent)
        {
            if (totalCards <= 0) return true;
            if (dealtCards >= totalCards) return true;

            int pen = ClampPenetrationPercent(penetrationPercent);
            // Reshuffle when dealtCards / totalCards >= pen / 100
            return dealtCards * 100 >= totalCards * pen;
        }

        public static float GetDecksRemaining(int totalCards, int dealtCards)
        {
            int remaining = totalCards - dealtCards;
            if (remaining <= 0) return 0.5f;
            float decks = remaining / 52f;
            return decks < 0.25f ? 0.25f : decks;
        }

        public static float GetTrueCount(int runningCount, int totalCards, int dealtCards)
        {
            return runningCount / GetDecksRemaining(totalCards, dealtCards);
        }
    }
}
