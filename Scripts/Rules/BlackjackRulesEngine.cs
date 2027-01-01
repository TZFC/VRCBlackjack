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
    /// Pure UdonSharp-compatible Blackjack rules engine:
    /// hand evaluation, action legality (hit, stand, double, split, surrender, insurance),
    /// dealer play decisions, and exact half-chip payout settlement.
    /// </summary>
    public static class BlackjackRulesEngine
    {
        public const int MAX_HANDS = 4;
        public const int MAX_CARDS_PER_HAND = 11;

        public const int OUTCOME_LOSE = 0;
        public const int OUTCOME_PUSH = 1;
        public const int OUTCOME_WIN = 2;
        public const int OUTCOME_BLACKJACK = 3;
        public const int OUTCOME_SUITED_BLACKJACK = 4;
        public const int OUTCOME_SURRENDER = 5;
        public const int OUTCOME_FIVE_CARD_CHARLIE = 6;

        public static int EvaluateHandTotal(int[] cards, int offset, int count)
        {
            if (cards == null || count <= 0) return 0;

            int total = 0;
            int softAces = 0;
            int limit = offset + count;
            if (limit > cards.Length) limit = cards.Length;

            for (int i = offset; i < limit; i++)
            {
                int val = BlackjackCard.GetValue(cards[i]);
                if (val == 11)
                {
                    total += 11;
                    softAces++;
                }
                else
                {
                    total += val;
                }
            }

            while (total > 21 && softAces > 0)
            {
                total -= 10;
                softAces--;
            }

            return total;
        }

        public static bool IsSoftHand(int[] cards, int offset, int count)
        {
            if (cards == null || count <= 0) return false;

            int total = 0;
            int softAces = 0;
            int limit = offset + count;
            if (limit > cards.Length) limit = cards.Length;

            for (int i = offset; i < limit; i++)
            {
                int val = BlackjackCard.GetValue(cards[i]);
                if (val == 11)
                {
                    total += 11;
                    softAces++;
                }
                else
                {
                    total += val;
                }
            }

            while (total > 21 && softAces > 0)
            {
                total -= 10;
                softAces--;
            }

            return softAces > 0;
        }

        public static bool IsBust(int[] cards, int offset, int count)
        {
            return EvaluateHandTotal(cards, offset, count) > 21;
        }

        public static bool IsNaturalBlackjack(int[] cards, int offset, int count, bool isFromSplit, int[] rules)
        {
            if (cards == null || count != 2) return false;
            if (offset + 1 >= cards.Length) return false;

            if (isFromSplit)
            {
                if (rules == null || rules[BlackjackRuleConfig.RULE_SPLIT_21_IS_BLACKJACK] == 0)
                {
                    return false;
                }
            }

            return EvaluateHandTotal(cards, offset, 2) == 21;
        }

        public static bool IsSuitedBlackjack(int[] cards, int offset, int count, bool isFromSplit, int[] rules)
        {
            if (!IsNaturalBlackjack(cards, offset, count, isFromSplit, rules)) return false;
            return BlackjackCard.AreSuited(cards[offset], cards[offset + 1]);
        }

        public static bool IsFiveCardCharlie(int[] cards, int offset, int count, int[] rules)
        {
            if (rules == null || rules[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] == 0) return false;
            if (count < 5) return false;
            return EvaluateHandTotal(cards, offset, count) <= 21;
        }

        public static bool CanHit(
            int[] cards,
            int offset,
            int count,
            bool isSplitAce,
            bool isDoubled,
            bool isSurrendered,
            bool isStood,
            int[] rules)
        {
            if (cards == null || count < 2 || count >= MAX_CARDS_PER_HAND) return false;
            if (isDoubled || isSurrendered || isStood) return false;
            if (EvaluateHandTotal(cards, offset, count) >= 21) return false;
            if (IsFiveCardCharlie(cards, offset, count, rules)) return false;

            if (isSplitAce)
            {
                if (rules == null || rules[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES] == 0)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool CanDouble(
            int[] cards,
            int offset,
            int count,
            bool isFromSplit,
            bool isSplitAce,
            bool isDoubled,
            bool isSurrendered,
            bool isStood,
            int handBetHalfChips,
            int availableHalfChips,
            bool usingChips,
            int[] rules)
        {
            if (rules == null || cards == null || count < 2 || count >= MAX_CARDS_PER_HAND) return false;
            if (isDoubled || isSurrendered || isStood) return false;
            if (EvaluateHandTotal(cards, offset, count) >= 21) return false;
            if (IsFiveCardCharlie(cards, offset, count, rules)) return false;

            if (usingChips && availableHalfChips < handBetHalfChips) return false;

            if (isSplitAce)
            {
                if (rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] == 0) return false;
            }
            else if (isFromSplit)
            {
                if (rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] == 0) return false;
            }

            int dblRule = rules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION];
            if (dblRule != BlackjackRuleConfig.DOUBLE_ANY_CARDS && count != 2)
            {
                return false;
            }

            if (dblRule == BlackjackRuleConfig.DOUBLE_9_10_11)
            {
                int total = EvaluateHandTotal(cards, offset, count);
                if (total < 9 || total > 11) return false;
            }
            else if (dblRule == BlackjackRuleConfig.DOUBLE_10_11)
            {
                int total = EvaluateHandTotal(cards, offset, count);
                if (total < 10 || total > 11) return false;
            }

            return true;
        }

        public static bool CanSplit(
            int[] cards,
            int offset,
            int count,
            bool isSplitAce,
            int activeHandCount,
            bool isDoubled,
            bool isSurrendered,
            bool isStood,
            int handBetHalfChips,
            int availableHalfChips,
            bool usingChips,
            int[] rules)
        {
            if (rules == null || cards == null || count != 2) return false;
            if (offset + 1 >= cards.Length) return false;
            if (isDoubled || isSurrendered || isStood) return false;

            int maxHands = rules[BlackjackRuleConfig.RULE_MAX_SPLIT_HANDS];
            if (maxHands < 2) maxHands = 2;
            if (maxHands > MAX_HANDS) maxHands = MAX_HANDS;
            if (activeHandCount >= maxHands) return false;

            if (usingChips && availableHalfChips < handBetHalfChips) return false;

            int cardA = cards[offset];
            int cardB = cards[offset + 1];

            bool pairMatches;
            if (rules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] != 0)
            {
                pairMatches = BlackjackCard.GetRank(cardA) == BlackjackCard.GetRank(cardB);
            }
            else
            {
                pairMatches = BlackjackCard.GetValue(cardA) == BlackjackCard.GetValue(cardB);
            }

            if (!pairMatches) return false;

            // If this hand came from splitting Aces, re-splitting Aces requires RULE_ALLOW_RESPLIT_ACES
            if (isSplitAce && BlackjackCard.IsAce(cardA))
            {
                if (rules[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] == 0)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool CanSurrender(
            int[] cards,
            int offset,
            int count,
            bool isFromSplit,
            bool isDoubled,
            bool isSurrendered,
            bool isStood,
            int dealerUpcard,
            bool isBeforeDealerPeek,
            int[] rules)
        {
            if (rules == null || cards == null || count != 2) return false;
            if (isDoubled || isSurrendered || isStood) return false;

            int surrMode = rules[BlackjackRuleConfig.RULE_SURRENDER];
            if (surrMode == BlackjackRuleConfig.SURRENDER_NONE) return false;

            if (isBeforeDealerPeek && surrMode != BlackjackRuleConfig.SURRENDER_EARLY)
            {
                return false;
            }
            if (!isBeforeDealerPeek && surrMode == BlackjackRuleConfig.SURRENDER_EARLY)
            {
                // Early surrender happens before dealer peek; once past peek it's only allowed if not blocked,
                // though in practice player acts once. Allow surrender during player turn only for Late Surrender,
                // or during Early Surrender window for Early Surrender.
                return false;
            }

            if (isFromSplit && rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] == 0)
            {
                return false;
            }

            if (BlackjackCard.IsAce(dealerUpcard) && rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_VS_ACE] == 0)
            {
                return false;
            }

            // Cannot surrender a natural blackjack
            if (IsNaturalBlackjack(cards, offset, count, isFromSplit, rules)) return false;

            return true;
        }

        public static int GetInsuranceBetHalfChips(int baseBetHalfChips)
        {
            return baseBetHalfChips / 2;
        }

        public static bool CanTakeInsurance(
            int dealerUpcard,
            bool hasAlreadyDecidedInsurance,
            int baseBetHalfChips,
            int availableHalfChips,
            bool usingChips,
            int[] rules)
        {
            if (rules == null || rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] == 0) return false;
            if (hasAlreadyDecidedInsurance) return false;
            if (!BlackjackCard.IsAce(dealerUpcard)) return false;

            int insBet = GetInsuranceBetHalfChips(baseBetHalfChips);
            if (usingChips)
            {
                if (insBet <= 0 || availableHalfChips < insBet) return false;
            }

            return true;
        }

        /// <summary>
        /// After dealing the second card to a split Ace hand, returns true when the player
        /// cannot hit, double, or further resplit that hand (so the hand auto-stands).
        /// </summary>
        public static bool ShouldAutoStandAfterSplitAceDeal(
            int[] cards,
            int offset,
            int count,
            bool isSplitAce,
            int activeHandCount,
            int handBetHalfChips,
            int availableHalfChips,
            bool usingChips,
            int[] rules)
        {
            if (!isSplitAce) return false;

            if (EvaluateHandTotal(cards, offset, count) >= 21) return true;

            bool canHit = CanHit(cards, offset, count, true, false, false, false, rules);
            bool canDouble = CanDouble(cards, offset, count, true, true, false, false, false, handBetHalfChips, availableHalfChips, usingChips, rules);
            bool canResplit = CanSplit(cards, offset, count, true, activeHandCount, false, false, false, handBetHalfChips, availableHalfChips, usingChips, rules);

            return !canHit && !canDouble && !canResplit;
        }

        public static bool DealerDealsHoleCardUpfront(int[] rules)
        {
            if (rules == null) return true;
            return rules[BlackjackRuleConfig.RULE_DEALER_PEEK] == BlackjackRuleConfig.PEEK_AMERICAN;
        }

        public static bool ShouldDealerPeek(int dealerUpcard, int[] rules)
        {
            if (rules == null) return false;
            if (rules[BlackjackRuleConfig.RULE_DEALER_PEEK] != BlackjackRuleConfig.PEEK_AMERICAN) return false;
            int val = BlackjackCard.GetValue(dealerUpcard);
            return val == 10 || val == 11;
        }

        public static bool ShouldDealerHit(int[] dealerCards, int dealerCardCount, int[] rules)
        {
            int total = EvaluateHandTotal(dealerCards, 0, dealerCardCount);
            if (total < 17) return true;
            if (total > 17) return false;

            // total == 17
            if (rules != null && rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0)
            {
                return IsSoftHand(dealerCards, 0, dealerCardCount);
            }

            return false;
        }

        public static bool ShouldDealerDrawCards(bool anyLiveNonBjNonSurrenderedHand, bool anyNaturalBjHand, int[] rules)
        {
            return ShouldDealerDrawCards(anyLiveNonBjNonSurrenderedHand, anyNaturalBjHand, false, rules);
        }

        public static bool ShouldDealerDrawCards(bool anyLiveNonBjNonSurrenderedHand, bool anyNaturalBjHand, bool anyInsuranceBet, int[] rules)
        {
            if (anyLiveNonBjNonSurrenderedHand) return true;

            // In ENHC / ENHC-OBO, if dealer only has 1 card and a player has Natural BJ
            // or an active insurance bet, dealer must still draw their second card.
            if (!DealerDealsHoleCardUpfront(rules) && (anyNaturalBjHand || anyInsuranceBet))
            {
                return true;
            }

            return false;
        }

        public static int GetHandOutcome(
            int[] playerCards,
            int pOffset,
            int pCount,
            bool isFromSplit,
            bool isSurrendered,
            int[] dealerCards,
            int dCount,
            int[] rules)
        {
            if (isSurrendered) return OUTCOME_SURRENDER;

            int playerTotal = EvaluateHandTotal(playerCards, pOffset, pCount);
            if (playerTotal > 21) return OUTCOME_LOSE;

            bool playerBj = IsNaturalBlackjack(playerCards, pOffset, pCount, isFromSplit, rules);
            bool dealerBj = IsNaturalBlackjack(dealerCards, 0, dCount, false, rules);

            if (playerBj && dealerBj) return OUTCOME_PUSH;
            if (playerBj)
            {
                if (IsSuitedBlackjack(playerCards, pOffset, pCount, isFromSplit, rules) &&
                    rules != null && rules[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] != 0)
                {
                    return OUTCOME_SUITED_BLACKJACK;
                }
                return OUTCOME_BLACKJACK;
            }
            if (dealerBj) return OUTCOME_LOSE;

            if (IsFiveCardCharlie(playerCards, pOffset, pCount, rules))
            {
                return OUTCOME_FIVE_CARD_CHARLIE;
            }

            int dealerTotal = EvaluateHandTotal(dealerCards, 0, dCount);
            if (dealerTotal > 21) return OUTCOME_WIN;
            if (playerTotal > dealerTotal) return OUTCOME_WIN;
            if (playerTotal < dealerTotal) return OUTCOME_LOSE;
            return OUTCOME_PUSH;
        }

        /// <summary>
        /// Computes exact net chip delta in half-chip units (where 1 chip = 2 half-units).
        /// Assumes player did NOT forfeit bets upfront (just like ChipController, which adjusts
        /// balance by net win/loss at settlement).
        /// </summary>
        public static int SettleHand(
            int[] playerCards,
            int pOffset,
            int pCount,
            bool isFromSplit,
            bool isAdditionalSplitHand,
            bool isDoubled,
            bool isSurrendered,
            int originalBetHalfChips,
            int currentHandBetHalfChips,
            int[] dealerCards,
            int dCount,
            int[] rules)
        {
            if (isSurrendered)
            {
                return -(currentHandBetHalfChips / 2);
            }

            int outcome = GetHandOutcome(playerCards, pOffset, pCount, isFromSplit, isSurrendered, dealerCards, dCount, rules);

            if (outcome == OUTCOME_BLACKJACK)
            {
                if (rules != null && rules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] == BlackjackRuleConfig.BJ_PAYOUT_2_TO_1)
                {
                    return currentHandBetHalfChips * 2;
                }
                // 3:2 payout (always exact integer in half-chip units when bet is whole chips, i.e., even half-units)
                return (currentHandBetHalfChips * 3) / 2;
            }

            if (outcome == OUTCOME_SUITED_BLACKJACK)
            {
                return currentHandBetHalfChips * 2;
            }

            if (outcome == OUTCOME_FIVE_CARD_CHARLIE || outcome == OUTCOME_WIN)
            {
                return currentHandBetHalfChips;
            }

            if (outcome == OUTCOME_PUSH)
            {
                return 0;
            }

            // OUTCOME_LOSE
            // Handle ENHC Original Bet Only (OBO): if dealer has natural BJ under ENHC-OBO,
            // player only loses their single original bet on hand 0 (no loss for extra split/double wagers).
            bool dealerBj = IsNaturalBlackjack(dealerCards, 0, dCount, false, rules);
            if (dealerBj && rules != null && rules[BlackjackRuleConfig.RULE_DEALER_PEEK] == BlackjackRuleConfig.PEEK_ENHC_OBO)
            {
                if (isAdditionalSplitHand)
                {
                    return 0;
                }
                if (isDoubled)
                {
                    return -originalBetHalfChips;
                }
            }

            return -currentHandBetHalfChips;
        }

        public static int SettleInsurance(int insuranceBetHalfChips, bool dealerHasNaturalBlackjack)
        {
            if (insuranceBetHalfChips <= 0) return 0;
            return dealerHasNaturalBlackjack ? insuranceBetHalfChips * 2 : -insuranceBetHalfChips;
        }

        /// <summary>
        /// Returns the first active hand index (0..activeHands-1) not yet marked with finishedMask,
        /// or -1 when all split hands for the seat are finished.
        /// </summary>
        public static int FindNextUnfinishedHand(int activeHands, int[] handFlags, int flagsOffset, int finishedMask)
        {
            if (handFlags == null || activeHands <= 0) return -1;
            int max = activeHands < MAX_HANDS ? activeHands : MAX_HANDS;
            for (int h = 0; h < max; h++)
            {
                int slot = flagsOffset + h;
                if (slot < 0 || slot >= handFlags.Length) break;
                if ((handFlags[slot] & finishedMask) == 0)
                {
                    return h;
                }
            }
            return -1;
        }
    }
}
