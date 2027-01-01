namespace CentauriCore.Blackjack
{
    /// <summary>
    /// Pure UdonSharp-compatible basic strategy + Hi-Lo count deviation advisor
    /// that accounts for the table's active rule configuration.
    /// </summary>
    public static class BlackjackStrategyAdvisor
    {
        public const int ACTION_HIT = 1;
        public const int ACTION_STAND = 2;
        public const int ACTION_DOUBLE = 3;
        public const int ACTION_SPLIT = 4;
        public const int ACTION_SURRENDER = 5;
        public const int ACTION_INSURANCE_YES = 6;
        public const int ACTION_INSURANCE_NO = 7;
        public const int ACTION_EARLY_SURRENDER_DECLINE = 8;

        public static int GetBestInsuranceAction(int[] rules, float trueCount)
        {
            if (rules != null && rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] != 0)
            {
                // Illustrious 18 #1: Insurance / Even Money is profitable at Hi-Lo TC >= +3.
                if (trueCount >= 3f)
                {
                    return ACTION_INSURANCE_YES;
                }
            }
            return ACTION_INSURANCE_NO;
        }

        public static int GetBestEarlySurrenderAction(
            int[] handCards,
            int offset,
            int cardCount,
            int dealerUpcardIndex,
            int[] rules,
            float trueCount)
        {
            if (rules == null || rules[BlackjackRuleConfig.RULE_SURRENDER] != BlackjackRuleConfig.SURRENDER_EARLY)
            {
                return ACTION_EARLY_SURRENDER_DECLINE;
            }

            if (ShouldSurrender(handCards, offset, cardCount, dealerUpcardIndex, rules, trueCount, true))
            {
                return ACTION_SURRENDER;
            }

            return ACTION_EARLY_SURRENDER_DECLINE;
        }

        public static int GetBestTurnAction(
            int[] handCards,
            int offset,
            int cardCount,
            int dealerUpcardIndex,
            int[] rules,
            float trueCount,
            bool canHit,
            bool canStand,
            bool canDouble,
            bool canSplit,
            bool canSurrender)
        {
            if (handCards == null || cardCount <= 0 || rules == null)
            {
                return canStand ? ACTION_STAND : ACTION_HIT;
            }

            int up = BlackjackCard.GetValue(dealerUpcardIndex); // 2..10, 11=Ace
            if (up < 2) up = 10;

            bool h17 = rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0;
            bool das = rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0;
            bool isEnhc = rules[BlackjackRuleConfig.RULE_DEALER_PEEK] == BlackjackRuleConfig.PEEK_ENHC;
            bool earlySurr = rules[BlackjackRuleConfig.RULE_SURRENDER] == BlackjackRuleConfig.SURRENDER_EARLY;

            int total = BlackjackRulesEngine.EvaluateHandTotal(handCards, offset, cardCount);
            bool isSoft = BlackjackRulesEngine.IsSoftHand(handCards, offset, cardCount);

            // 1. Check Surrender first (Fab 4 / Early Surrender), respecting pair exceptions (e.g. split 8,8 vs 10 in S17).
            if (canSurrender && ShouldSurrender(handCards, offset, cardCount, dealerUpcardIndex, rules, trueCount, earlySurr))
            {
                // Exception: under S17 American Peek, splitting 8,8 beats surrendering vs 9/10/A if splitting is legal.
                bool isPair8 = cardCount == 2
                    && offset + 1 < handCards.Length
                    && BlackjackCard.GetValue(handCards[offset]) == 8
                    && BlackjackCard.GetValue(handCards[offset + 1]) == 8;
                if (!(isPair8 && canSplit && !earlySurr && !isEnhc && !(h17 && up == 11)))
                {
                    return ACTION_SURRENDER;
                }
            }

            // 2. Pair Splitting (2-card hand where splitting is currently legal)
            if (canSplit && cardCount == 2 && offset + 1 < handCards.Length)
            {
                int pairVal = BlackjackCard.GetValue(handCards[offset]); // 2..10, 11=Ace
                bool shouldSplit = ShouldSplitPair(pairVal, up, das, isEnhc, h17, trueCount);
                if (shouldSplit)
                {
                    return ACTION_SPLIT;
                }
            }

            // 3. Soft Totals (hand has a usable Ace counting as 11)
            if (isSoft)
            {
                int softDesired = GetSoftTotalDesiredAction(total, up, h17, isEnhc, trueCount, canDouble);
                return FinalizeAction(softDesired, canHit, canStand, canDouble, canSplit, canSurrender);
            }

            // 4. Hard Totals
            int hardDesired = GetHardTotalDesiredAction(total, up, h17, isEnhc, trueCount, canDouble);
            return FinalizeAction(hardDesired, canHit, canStand, canDouble, canSplit, canSurrender);
        }

        private static bool ShouldSurrender(
            int[] handCards,
            int offset,
            int cardCount,
            int dealerUpcardIndex,
            int[] rules,
            float trueCount,
            bool isEarlySurrender)
        {
            if (rules == null || handCards == null || cardCount != 2) return false;

            int surrRule = rules[BlackjackRuleConfig.RULE_SURRENDER];
            if (surrRule == BlackjackRuleConfig.SURRENDER_NONE) return false;

            int up = BlackjackCard.GetValue(dealerUpcardIndex);
            bool h17 = rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0;
            bool isSoft = BlackjackRulesEngine.IsSoftHand(handCards, offset, cardCount);
            if (isSoft) return false; // Never surrender soft hands in basic/deviation play.

            int total = BlackjackRulesEngine.EvaluateHandTotal(handCards, offset, cardCount);

            if (isEarlySurrender)
            {
                if (up == 11)
                {
                    if ((total >= 5 && total <= 7) || (total >= 12 && total <= 17))
                    {
                        return true;
                    }
                    return false;
                }
                if (up == 10)
                {
                    return total >= 14 && total <= 16;
                }
                if (up == 9)
                {
                    return total == 16;
                }
                return false;
            }

            // Late Surrender + Fab 4 deviations
            if (up == 11)
            {
                if (total == 17) return h17;
                if (total == 16) return h17 || trueCount >= -1f;
                if (total == 15) return h17 ? (trueCount >= -1f) : (trueCount >= 2f);
                return false;
            }

            if (up == 10)
            {
                if (total == 16) return trueCount >= -4f;
                if (total == 15) return trueCount >= 0f;
                if (total == 14) return trueCount >= 3f;
                return false;
            }

            if (up == 9)
            {
                if (total == 16) return trueCount >= -1f;
                if (total == 15) return trueCount >= 2f;
                return false;
            }

            return false;
        }

        private static bool ShouldSplitPair(
            int pairVal,
            int up,
            bool das,
            bool isEnhc,
            bool h17,
            float trueCount)
        {
            if (pairVal == 11) // A,A
            {
                if (isEnhc && up == 11) return false;
                return true;
            }

            if (pairVal == 10) // 10,10 (I18 #4 & #5)
            {
                if (up == 5 && trueCount >= 5f) return true;
                if (up == 6 && trueCount >= 4f) return true;
                return false;
            }

            if (pairVal == 9)
            {
                return up == 2 || up == 3 || up == 4 || up == 5 || up == 6 || up == 8 || up == 9;
            }

            if (pairVal == 8)
            {
                if (isEnhc && (up == 10 || up == 11)) return false;
                if (h17 && up == 11) return false;
                return true;
            }

            if (pairVal == 7)
            {
                return up >= 2 && up <= 7;
            }

            if (pairVal == 6)
            {
                if (das) return up >= 2 && up <= 6;
                return up >= 3 && up <= 6;
            }

            if (pairVal == 5)
            {
                return false; // Play as Hard 10
            }

            if (pairVal == 4)
            {
                return das && (up == 5 || up == 6);
            }

            if (pairVal == 3 || pairVal == 2)
            {
                if (das) return up >= 2 && up <= 7;
                return up >= 4 && up <= 7;
            }

            return false;
        }

        private static int GetSoftTotalDesiredAction(
            int total,
            int up,
            bool h17,
            bool isEnhc,
            float trueCount,
            bool canDouble)
        {
            if (total >= 20)
            {
                return ACTION_STAND;
            }

            if (total == 19)
            {
                if (up == 6 && canDouble && (h17 || trueCount >= 1f))
                {
                    return ACTION_DOUBLE;
                }
                if (up == 5 && canDouble && trueCount >= 1f)
                {
                    return ACTION_DOUBLE;
                }
                if (up == 4 && canDouble && trueCount >= 3f)
                {
                    return ACTION_DOUBLE;
                }
                return ACTION_STAND;
            }

            if (total == 18)
            {
                if (up == 2)
                {
                    if (h17 && canDouble) return ACTION_DOUBLE;
                    return ACTION_STAND;
                }
                if (up >= 3 && up <= 6)
                {
                    return canDouble ? ACTION_DOUBLE : ACTION_STAND;
                }
                if (up == 7 || up == 8)
                {
                    return ACTION_STAND;
                }
                return ACTION_HIT; // vs 9, 10, Ace
            }

            if (total == 17)
            {
                if (up >= 3 && up <= 6 && canDouble) return ACTION_DOUBLE;
                if (up == 2 && canDouble && trueCount >= 1f) return ACTION_DOUBLE;
                return ACTION_HIT;
            }

            if (total == 16 || total == 15)
            {
                if (up >= 4 && up <= 6 && canDouble) return ACTION_DOUBLE;
                return ACTION_HIT;
            }

            if (total == 14 || total == 13)
            {
                if ((up == 5 || up == 6) && canDouble) return ACTION_DOUBLE;
                return ACTION_HIT;
            }

            return ACTION_HIT;
        }

        private static int GetHardTotalDesiredAction(
            int total,
            int up,
            bool h17,
            bool isEnhc,
            float trueCount,
            bool canDouble)
        {
            if (total >= 17)
            {
                return ACTION_STAND;
            }

            if (total == 16)
            {
                if (up >= 2 && up <= 6) return ACTION_STAND;
                if (up == 9 && trueCount >= 5f) return ACTION_STAND; // I18 #13
                if (up == 10 && trueCount >= 0f) return ACTION_STAND; // I18 #2
                return ACTION_HIT;
            }

            if (total == 15)
            {
                if (up >= 2 && up <= 6) return ACTION_STAND;
                if (up == 10 && trueCount >= 4f) return ACTION_STAND; // I18 #3
                return ACTION_HIT;
            }

            if (total == 14)
            {
                if (up >= 2 && up <= 6) return ACTION_STAND;
                return ACTION_HIT;
            }

            if (total == 13)
            {
                if (up == 2) return trueCount >= -1f ? ACTION_STAND : ACTION_HIT; // I18 #14
                if (up == 3) return trueCount >= -2f ? ACTION_STAND : ACTION_HIT; // I18 #18
                if (up >= 4 && up <= 6) return ACTION_STAND;
                return ACTION_HIT;
            }

            if (total == 12)
            {
                if (up == 2) return trueCount >= 3f ? ACTION_STAND : ACTION_HIT;  // I18 #8
                if (up == 3) return trueCount >= 2f ? ACTION_STAND : ACTION_HIT;  // I18 #7
                if (up == 4) return trueCount >= 0f ? ACTION_STAND : ACTION_HIT;  // I18 #15
                if (up == 5) return trueCount >= -2f ? ACTION_STAND : ACTION_HIT; // I18 #16
                if (up == 6) return trueCount >= -1f ? ACTION_STAND : ACTION_HIT; // I18 #17
                return ACTION_HIT;
            }

            if (total == 11)
            {
                if (!canDouble) return ACTION_HIT;
                if (up >= 2 && up <= 9) return ACTION_DOUBLE;
                if (up == 10) return !isEnhc ? ACTION_DOUBLE : ACTION_HIT;
                // vs Ace (I18 #9): H17 is basic Double; S17 is Double at TC >= +1 (unless ENHC)
                if (up == 11) return (!isEnhc && (h17 || trueCount >= 1f)) ? ACTION_DOUBLE : ACTION_HIT;
                return ACTION_HIT;
            }

            if (total == 10)
            {
                if (!canDouble) return ACTION_HIT;
                if (up >= 2 && up <= 9) return ACTION_DOUBLE;
                if (up == 10) return (!isEnhc && trueCount >= 4f) ? ACTION_DOUBLE : ACTION_HIT; // I18 #6
                if (up == 11) return (!isEnhc && (h17 ? trueCount >= 3f : trueCount >= 4f)) ? ACTION_DOUBLE : ACTION_HIT; // I18 #11
                return ACTION_HIT;
            }

            if (total == 9)
            {
                if (!canDouble) return ACTION_HIT;
                if (up == 2) return trueCount >= 1f ? ACTION_DOUBLE : ACTION_HIT; // I18 #10
                if (up >= 3 && up <= 6) return ACTION_DOUBLE;
                if (up == 7) return trueCount >= 3f ? ACTION_DOUBLE : ACTION_HIT; // I18 #12
                return ACTION_HIT;
            }

            return ACTION_HIT;
        }

        private static int FinalizeAction(
            int desired,
            bool canHit,
            bool canStand,
            bool canDouble,
            bool canSplit,
            bool canSurrender)
        {
            if (desired == ACTION_DOUBLE && !canDouble)
            {
                desired = canHit ? ACTION_HIT : ACTION_STAND;
            }
            if (desired == ACTION_SPLIT && !canSplit)
            {
                desired = canHit ? ACTION_HIT : ACTION_STAND;
            }
            if (desired == ACTION_SURRENDER && !canSurrender)
            {
                desired = canHit ? ACTION_HIT : ACTION_STAND;
            }
            if (desired == ACTION_HIT && !canHit)
            {
                desired = ACTION_STAND;
            }
            if (desired == ACTION_STAND && !canStand && canHit)
            {
                desired = ACTION_HIT;
            }
            return desired;
        }

        // --- Cheat-Sheet Wall Cell Queries (0=H, 1=S, 2=D, 3=Y, 4=N, 5=SUR) ---

        public const int CELL_HIT = 0;
        public const int CELL_STAND = 1;
        public const int CELL_DOUBLE = 2;
        public const int CELL_SPLIT_YES = 3;
        public const int CELL_SPLIT_NO = 4;
        public const int CELL_SURRENDER = 5;

        public static string GetCellText(int cellCode)
        {
            if (cellCode == CELL_STAND) return "S";
            if (cellCode == CELL_DOUBLE) return "D";
            if (cellCode == CELL_SPLIT_YES) return "Y";
            if (cellCode == CELL_SPLIT_NO) return "N";
            if (cellCode == CELL_SURRENDER) return "SUR";
            return "H";
        }

        public static int GetDealerUpcardIndexForColumn(int col)
        {
            if (col >= 0 && col <= 8)
            {
                return BlackjackCard.MakeCardIndex(BlackjackCard.RANK_2 + col, BlackjackCard.SUIT_SPADES);
            }
            return BlackjackCard.MakeCardIndex(BlackjackCard.RANK_ACE, BlackjackCard.SUIT_SPADES);
        }

        public static int GetHardCellCode(int hardTotal, int dealerUpcardIndex, int[] rules, float trueCount)
        {
            if (rules == null) return CELL_HIT;

            int[] cards = MakeRepresentativeHardHand(hardTotal);
            if (rules[BlackjackRuleConfig.RULE_SURRENDER] == BlackjackRuleConfig.SURRENDER_EARLY &&
                BlackjackRulesEngine.CanSurrender(cards, 0, 2, false, false, false, false, dealerUpcardIndex, true, rules) &&
                GetBestEarlySurrenderAction(cards, 0, 2, dealerUpcardIndex, rules, trueCount) == ACTION_SURRENDER)
            {
                return CELL_SURRENDER;
            }

            bool canDouble = BlackjackRulesEngine.CanDouble(cards, 0, 2, false, false, false, false, false, 20, 20, false, rules);
            bool canLateSurr = BlackjackRulesEngine.CanSurrender(cards, 0, 2, false, false, false, false, dealerUpcardIndex, false, rules);

            int action = GetBestTurnAction(cards, 0, 2, dealerUpcardIndex, rules, trueCount, true, true, canDouble, false, canLateSurr);
            if (action == ACTION_STAND) return CELL_STAND;
            if (action == ACTION_DOUBLE) return CELL_DOUBLE;
            if (action == ACTION_SURRENDER) return CELL_SURRENDER;
            return CELL_HIT;
        }

        public static int GetSoftCellCode(int otherRank, int dealerUpcardIndex, int[] rules, float trueCount)
        {
            if (rules == null) return CELL_HIT;

            int rank = otherRank < BlackjackCard.RANK_2 ? BlackjackCard.RANK_2 : (otherRank > BlackjackCard.RANK_9 ? BlackjackCard.RANK_9 : otherRank);
            int[] cards = new int[2];
            cards[0] = BlackjackCard.MakeCardIndex(BlackjackCard.RANK_ACE, BlackjackCard.SUIT_SPADES);
            cards[1] = BlackjackCard.MakeCardIndex(rank, BlackjackCard.SUIT_HEARTS);

            bool canDouble = BlackjackRulesEngine.CanDouble(cards, 0, 2, false, false, false, false, false, 20, 20, false, rules);
            int action = GetBestTurnAction(cards, 0, 2, dealerUpcardIndex, rules, trueCount, true, true, canDouble, false, false);
            if (action == ACTION_STAND) return CELL_STAND;
            if (action == ACTION_DOUBLE) return CELL_DOUBLE;
            return CELL_HIT;
        }

        public static int GetPairCellCode(int pairRank, int dealerUpcardIndex, int[] rules, float trueCount)
        {
            if (rules == null) return CELL_SPLIT_NO;

            int[] cards = new int[2];
            cards[0] = BlackjackCard.MakeCardIndex(pairRank, BlackjackCard.SUIT_SPADES);
            cards[1] = BlackjackCard.MakeCardIndex(pairRank, BlackjackCard.SUIT_HEARTS);

            if (rules[BlackjackRuleConfig.RULE_SURRENDER] == BlackjackRuleConfig.SURRENDER_EARLY &&
                BlackjackRulesEngine.CanSurrender(cards, 0, 2, false, false, false, false, dealerUpcardIndex, true, rules) &&
                GetBestEarlySurrenderAction(cards, 0, 2, dealerUpcardIndex, rules, trueCount) == ACTION_SURRENDER)
            {
                return CELL_SURRENDER;
            }

            bool canDouble = BlackjackRulesEngine.CanDouble(cards, 0, 2, false, false, false, false, false, 20, 20, false, rules);
            bool canSplit = BlackjackRulesEngine.CanSplit(cards, 0, 2, false, 1, false, false, false, 20, 20, false, rules);
            bool canLateSurr = BlackjackRulesEngine.CanSurrender(cards, 0, 2, false, false, false, false, dealerUpcardIndex, false, rules);

            int action = GetBestTurnAction(cards, 0, 2, dealerUpcardIndex, rules, trueCount, true, true, canDouble, canSplit, canLateSurr);
            if (action == ACTION_SPLIT) return CELL_SPLIT_YES;
            if (action == ACTION_SURRENDER) return CELL_SURRENDER;
            return CELL_SPLIT_NO;
        }

        private static int[] MakeRepresentativeHardHand(int hardTotal)
        {
            int[] cards = new int[2];
            int r1;
            int r2;
            if (hardTotal >= 18) { r1 = BlackjackCard.RANK_10; r2 = BlackjackCard.RANK_8; }
            else if (hardTotal == 17) { r1 = BlackjackCard.RANK_10; r2 = BlackjackCard.RANK_7; }
            else if (hardTotal == 16) { r1 = BlackjackCard.RANK_10; r2 = BlackjackCard.RANK_6; }
            else if (hardTotal == 15) { r1 = BlackjackCard.RANK_10; r2 = BlackjackCard.RANK_5; }
            else if (hardTotal == 14) { r1 = BlackjackCard.RANK_10; r2 = BlackjackCard.RANK_4; }
            else if (hardTotal == 13) { r1 = BlackjackCard.RANK_10; r2 = BlackjackCard.RANK_3; }
            else if (hardTotal == 12) { r1 = BlackjackCard.RANK_10; r2 = BlackjackCard.RANK_2; }
            else if (hardTotal == 11) { r1 = BlackjackCard.RANK_6; r2 = BlackjackCard.RANK_5; }
            else if (hardTotal == 10) { r1 = BlackjackCard.RANK_6; r2 = BlackjackCard.RANK_4; }
            else if (hardTotal == 9) { r1 = BlackjackCard.RANK_5; r2 = BlackjackCard.RANK_4; }
            else if (hardTotal == 8) { r1 = BlackjackCard.RANK_5; r2 = BlackjackCard.RANK_3; }
            else { r1 = BlackjackCard.RANK_4; r2 = BlackjackCard.RANK_2; }

            cards[0] = BlackjackCard.MakeCardIndex(r1, BlackjackCard.SUIT_SPADES);
            cards[1] = BlackjackCard.MakeCardIndex(r2, BlackjackCard.SUIT_HEARTS);
            return cards;
        }
    }
}
