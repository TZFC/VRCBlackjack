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

using System.Collections.Generic;
using NUnit.Framework;

namespace CentauriCore.Blackjack.Tests
{
    public class BlackjackRulesTests
    {
        private static int Card(int rank, int suit = BlackjackCard.SUIT_SPADES)
        {
            return BlackjackCard.MakeCardIndex(rank, suit);
        }

        private static int[] Hand(params int[] cards)
        {
            return cards;
        }

        #region Card & Shoe Tests

        [Test]
        public void CardMapping_MatchesPrefabIndicesAndRanks()
        {
            // Verified against Blackjack.prefab CardReferences:
            // 0 = 2C, 40 = KC, 44 = QC, 48 = AD, 49 = AC, 50 = AH, 51 = AS
            Assert.AreEqual(BlackjackCard.RANK_2, BlackjackCard.GetRank(0));
            Assert.AreEqual(BlackjackCard.SUIT_CLUBS, BlackjackCard.GetSuit(0));
            Assert.AreEqual(2, BlackjackCard.GetValue(0));

            Assert.AreEqual(BlackjackCard.RANK_KING, BlackjackCard.GetRank(40));
            Assert.AreEqual(10, BlackjackCard.GetValue(40));

            Assert.AreEqual(BlackjackCard.RANK_QUEEN, BlackjackCard.GetRank(44));
            Assert.AreEqual(10, BlackjackCard.GetValue(44));

            Assert.AreEqual(BlackjackCard.RANK_ACE, BlackjackCard.GetRank(48));
            Assert.AreEqual(BlackjackCard.SUIT_DIAMONDS, BlackjackCard.GetSuit(48));
            Assert.AreEqual(BlackjackCard.RANK_ACE, BlackjackCard.GetRank(49));
            Assert.AreEqual(BlackjackCard.SUIT_CLUBS, BlackjackCard.GetSuit(49));
            Assert.AreEqual(BlackjackCard.RANK_ACE, BlackjackCard.GetRank(50));
            Assert.AreEqual(BlackjackCard.SUIT_HEARTS, BlackjackCard.GetSuit(50));
            Assert.AreEqual(BlackjackCard.RANK_ACE, BlackjackCard.GetRank(51));
            Assert.AreEqual(BlackjackCard.SUIT_SPADES, BlackjackCard.GetSuit(51));

            for (int i = 0; i < 52; i++)
            {
                int r = BlackjackCard.GetRank(i);
                int s = BlackjackCard.GetSuit(i);
                Assert.That(r, Is.InRange(2, 14), $"Invalid rank at {i}");
                Assert.That(s, Is.InRange(0, 3), $"Invalid suit at {i}");
                Assert.AreEqual(i, BlackjackCard.MakeCardIndex(r, s), $"Roundtrip failed at {i}");
            }
        }

        [Test]
        public void Shoe_ExactMultiDeckCounts_No999Bug_AndHiLoZeroSum()
        {
            int[] shoe = BlackjackShoe.BuildOrderedShoe(6);
            Assert.AreEqual(6 * 52, shoe.Length);

            BlackjackShoe.ShuffleShoeSeeded(shoe, 12345);

            int[] counts = new int[52];
            int runningHiLo = 0;
            for (int i = 0; i < shoe.Length; i++)
            {
                counts[shoe[i]]++;
                runningHiLo += BlackjackCard.GetHiLoValue(shoe[i]);
            }

            // Every card appears exactly 6 times (no 999 bug at index 0)
            for (int c = 0; c < 52; c++)
            {
                Assert.AreEqual(6, counts[c], $"Card {c} count mismatch");
            }

            // Full shoe is balanced in Hi-Lo
            Assert.AreEqual(0, runningHiLo);
        }

        [Test]
        public void Shoe_PenetrationAndTrueCount_CalculatedCorrectly()
        {
            // 6 decks = 312 cards, 75% pen => reshuffle at >= 234 dealt
            Assert.IsFalse(BlackjackShoe.NeedsReshuffle(312, 233, 75));
            Assert.IsTrue(BlackjackShoe.NeedsReshuffle(312, 234, 75));

            // 156 cards dealt out of 312 => 3.0 decks remaining => RC +6 => TC +2.0
            float tc = BlackjackShoe.GetTrueCount(6, 312, 156);
            Assert.AreEqual(2.0f, tc, 0.001f);
        }

        [Test]
        public void Shoe_CutAndBurnCard_PreservesMultisetAndRotatesCorrectly()
        {
            int[] shoe = BlackjackShoe.BuildOrderedShoe(1); // 52 cards: 0..51
            Assert.AreEqual(10, BlackjackShoe.ClampCutPercent(0));
            Assert.AreEqual(90, BlackjackShoe.ClampCutPercent(100));

            int cutIdx = BlackjackShoe.ComputeCutIndex(shoe.Length, 50); // 26
            Assert.AreEqual(26, cutIdx);

            BlackjackShoe.CutShoe(shoe, cutIdx);
            // Card originally at index 26 is now at index 0 (burned first card), index 27 is now index 1 (first dealt card)
            Assert.AreEqual(26, shoe[0]);
            Assert.AreEqual(27, shoe[1]);
            Assert.AreEqual(25, shoe[51]);

            // Verify all 52 cards remain intact
            int[] counts = new int[52];
            for (int i = 0; i < shoe.Length; i++) counts[shoe[i]]++;
            for (int c = 0; c < 52; c++) Assert.AreEqual(1, counts[c]);
        }

        #endregion

        #region Hand Evaluation Tests

        [Test]
        public void HandEvaluation_HardSoftAndMultipleAces()
        {
            int[] a7 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_7));
            Assert.AreEqual(18, BlackjackRulesEngine.EvaluateHandTotal(a7, 0, 2));
            Assert.IsTrue(BlackjackRulesEngine.IsSoftHand(a7, 0, 2));

            // A + 7 + 9 = 17 (hard, Ace demoted to 1)
            int[] a79 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_7), Card(BlackjackCard.RANK_9));
            Assert.AreEqual(17, BlackjackRulesEngine.EvaluateHandTotal(a79, 0, 3));
            Assert.IsFalse(BlackjackRulesEngine.IsSoftHand(a79, 0, 3));

            // A + A + 9 = 21 (soft: 11 + 1 + 9)
            int[] aa9 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_9));
            Assert.AreEqual(21, BlackjackRulesEngine.EvaluateHandTotal(aa9, 0, 3));
            Assert.IsTrue(BlackjackRulesEngine.IsSoftHand(aa9, 0, 3));

            // K + Q + 5 = 25 (bust)
            int[] kq5 = Hand(Card(BlackjackCard.RANK_KING), Card(BlackjackCard.RANK_QUEEN), Card(BlackjackCard.RANK_5));
            Assert.AreEqual(25, BlackjackRulesEngine.EvaluateHandTotal(kq5, 0, 3));
            Assert.IsTrue(BlackjackRulesEngine.IsBust(kq5, 0, 3));
        }

        [Test]
        public void NaturalBlackjack_VsThreeCard21_VsSplit21()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();
            int[] bj = Hand(Card(BlackjackCard.RANK_ACE, BlackjackCard.SUIT_SPADES), Card(BlackjackCard.RANK_KING, BlackjackCard.SUIT_SPADES));
            int[] threeCard21 = Hand(Card(BlackjackCard.RANK_7), Card(BlackjackCard.RANK_7), Card(BlackjackCard.RANK_7));

            Assert.IsTrue(BlackjackRulesEngine.IsNaturalBlackjack(bj, 0, 2, false, classic));
            Assert.IsTrue(BlackjackRulesEngine.IsSuitedBlackjack(bj, 0, 2, false, classic));
            Assert.IsFalse(BlackjackRulesEngine.IsNaturalBlackjack(threeCard21, 0, 3, false, classic));
            Assert.IsFalse(BlackjackRulesEngine.IsNaturalBlackjack(bj, 0, 2, true, classic));

            int[] splitBjAllowed = BlackjackRuleConfig.CloneRules(classic);
            splitBjAllowed[BlackjackRuleConfig.RULE_SPLIT_21_IS_BLACKJACK] = 1;
            Assert.IsTrue(BlackjackRulesEngine.IsNaturalBlackjack(bj, 0, 2, true, splitBjAllowed));
        }

        #endregion

        #region Split Rules (Resplit Aces, DASA, HASA, Matching, Max Hands)

        [Test]
        public void Rule1_ResplitAces_ToggledOnVsOff_AndMaxSplitHands()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] pairAces = Hand(Card(BlackjackCard.RANK_ACE, 0), Card(BlackjackCard.RANK_ACE, 1));

            // Resplit Aces ON (Classic): allowed up to MaxSplitHands=4
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(pairAces, 0, 2, true, 2, false, false, false, 20, 100, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(pairAces, 0, 2, true, 3, false, false, false, 20, 100, true, rules));
            // At max hands (4), cannot split further
            Assert.IsFalse(BlackjackRulesEngine.CanSplit(pairAces, 0, 2, true, 4, false, false, false, 20, 100, true, rules));

            // Resplit Aces OFF (Vegas): initial A-A (isSplitAce=false, activeHands=1) CAN split,
            // but post-split A-A (isSplitAce=true, activeHands=2) CANNOT resplit
            rules[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] = 0;
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(pairAces, 0, 2, false, 1, false, false, false, 20, 100, true, rules));
            Assert.IsFalse(BlackjackRulesEngine.CanSplit(pairAces, 0, 2, true, 2, false, false, false, 20, 100, true, rules));
        }

        [Test]
        public void Rule2_DoubleAfterSplitAces_IndependentFromRegularDAS()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] aceNine = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_9));
            int[] eightThree = Hand(Card(BlackjackCard.RANK_8), Card(BlackjackCard.RANK_3));

            // Classic: DASA = 1 -> can double split Ace hand
            Assert.IsTrue(BlackjackRulesEngine.CanDouble(aceNine, 0, 2, true, true, false, false, false, 20, 100, true, rules));

            // Turn off DASA while keeping DAS = 1: split Aces cannot double, split 8s still can
            rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] = 0;
            rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] = 1;
            Assert.IsFalse(BlackjackRulesEngine.CanDouble(aceNine, 0, 2, true, true, false, false, false, 20, 100, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanDouble(eightThree, 0, 2, true, false, false, false, false, 20, 100, true, rules));
        }

        [Test]
        public void Rule3_HitAfterSplitAces_AndAutoStandLogic()
        {
            int[] rules = BlackjackRuleConfig.CreateVegasRules();
            int[] aceFive = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_5));
            int[] aceAce = Hand(Card(BlackjackCard.RANK_ACE, 0), Card(BlackjackCard.RANK_ACE, 1));

            // Vegas: RSA=0, DASA=0, HASA=0 -> cannot hit and auto-stands immediately
            Assert.IsFalse(BlackjackRulesEngine.CanHit(aceFive, 0, 2, true, false, false, false, rules));
            Assert.IsTrue(BlackjackRulesEngine.ShouldAutoStandAfterSplitAceDeal(aceFive, 0, 2, true, 2, 20, 100, true, rules));

            // If RSA=1 only, A+5 auto-stands, but A+A does NOT auto-stand (player can resplit!)
            rules[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] = 1;
            Assert.IsTrue(BlackjackRulesEngine.ShouldAutoStandAfterSplitAceDeal(aceFive, 0, 2, true, 2, 20, 100, true, rules));
            Assert.IsFalse(BlackjackRulesEngine.ShouldAutoStandAfterSplitAceDeal(aceAce, 0, 2, true, 2, 20, 100, true, rules));

            // If HASA=1, player can hit A+5 and does NOT auto-stand
            rules[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES] = 1;
            Assert.IsTrue(BlackjackRulesEngine.CanHit(aceFive, 0, 2, true, false, false, false, rules));
            Assert.IsFalse(BlackjackRulesEngine.ShouldAutoStandAfterSplitAceDeal(aceFive, 0, 2, true, 2, 20, 100, true, rules));
        }

        [Test]
        public void SplitMatching_AnyTenValueVsExactRankOnly()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] kq = Hand(Card(BlackjackCard.RANK_KING), Card(BlackjackCard.RANK_QUEEN));
            int[] kk = Hand(Card(BlackjackCard.RANK_KING, 0), Card(BlackjackCard.RANK_KING, 1));

            rules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] = 0;
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(kq, 0, 2, false, 1, false, false, false, 20, 100, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(kk, 0, 2, false, 1, false, false, false, 20, 100, true, rules));

            rules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] = 1;
            Assert.IsFalse(BlackjackRulesEngine.CanSplit(kq, 0, 2, false, 1, false, false, false, 20, 100, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(kk, 0, 2, false, 1, false, false, false, 20, 100, true, rules));
        }

        [Test]
        public void SplitHands_IndependentBetsAndSettlement_NoFourXBetBug()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();
            int bet = 20; // 10 chips = 20 half-chips

            // Hand 0 doubled to 40 half-chips and wins; Hand 1 stays 20 half-chips and loses
            int[] h0 = Hand(Card(BlackjackCard.RANK_8), Card(BlackjackCard.RANK_3), Card(BlackjackCard.RANK_9)); // 20
            int[] h1 = Hand(Card(BlackjackCard.RANK_8), Card(BlackjackCard.RANK_9)); // 17
            int[] dealer = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_8)); // 18

            int delta0 = BlackjackRulesEngine.SettleHand(h0, 0, 3, true, false, true, false, bet, bet * 2, dealer, 2, classic);
            int delta1 = BlackjackRulesEngine.SettleHand(h1, 0, 2, true, true, false, false, bet, bet, dealer, 2, classic);

            Assert.AreEqual(+40, delta0); // +20 chips
            Assert.AreEqual(-20, delta1); // -10 chips
            Assert.AreEqual(+20, delta0 + delta1); // Net +10 chips (previous buggy code could lose/gain 4x!)
        }

        #endregion

        #region Surrender Rules

        [Test]
        public void Rule4_Surrender_NoneLateEarlyAfterSplitAndVsAce()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] p16 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_6));
            int tenUp = Card(BlackjackCard.RANK_10);
            int aceUp = Card(BlackjackCard.RANK_ACE);

            // None
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_NONE;
            Assert.IsFalse(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, tenUp, false, rules));
            Assert.IsFalse(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, tenUp, true, rules));

            // Late Surrender: allowed during player turn (after peek), NOT before peek
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_LATE;
            Assert.IsFalse(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, tenUp, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, tenUp, false, rules));

            // Early Surrender: allowed before peek, NOT after peek
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_EARLY;
            Assert.IsTrue(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, aceUp, true, rules));
            Assert.IsFalse(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, aceUp, false, rules));

            // Surrender vs Ace disallowed
            rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_VS_ACE] = 0;
            Assert.IsFalse(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, aceUp, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanSurrender(p16, 0, 2, false, false, false, false, tenUp, true, rules));

            // Surrender after split toggle
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_LATE;
            rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] = 0;
            Assert.IsFalse(BlackjackRulesEngine.CanSurrender(p16, 0, 2, true, false, false, false, tenUp, false, rules));
            rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] = 1;
            Assert.IsTrue(BlackjackRulesEngine.CanSurrender(p16, 0, 2, true, false, false, false, tenUp, false, rules));
        }

        [Test]
        public void Surrender_Settlement_HalfBetLossEvenOnOddChips_AndEarlySurvivesDealerBJ()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_EARLY;

            int[] p16 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_6));
            int[] dealerBj = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_KING));

            // Bet 5 chips = 10 half-chips -> surrender loses 5 half-chips (2.5 chips)
            int delta = BlackjackRulesEngine.SettleHand(p16, 0, 2, false, false, false, true, 10, 10, dealerBj, 2, rules);
            Assert.AreEqual(-5, delta);
        }

        #endregion

        #region Dealer S17 vs H17 & Peek Rules

        [Test]
        public void Rule5_DealerSoft17_StandVsHit()
        {
            int[] s17 = BlackjackRuleConfig.CreateClassicRules();
            int[] h17 = BlackjackRuleConfig.CreateVegasRules();

            int[] soft17 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_6));
            int[] hard17 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_7));
            int[] demotedHard17 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_6), Card(BlackjackCard.RANK_10));
            int[] soft18 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_7));
            int[] soft16 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_5));

            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerHit(soft17, 2, s17));
            Assert.IsTrue(BlackjackRulesEngine.ShouldDealerHit(soft17, 2, h17));

            // Hard 17 always stands under both
            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerHit(hard17, 2, s17));
            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerHit(hard17, 2, h17));
            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerHit(demotedHard17, 3, h17));

            // Soft 18 stands under both; Soft 16 hits under both
            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerHit(soft18, 2, h17));
            Assert.IsTrue(BlackjackRulesEngine.ShouldDealerHit(soft16, 2, s17));
        }

        [Test]
        public void DealerPeek_AmericanVsENHC_VsOBO()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] dealerBj = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_KING));
            int[] p19 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_9));

            // American Peek: deals hole card upfront and peeks on A or 10
            Assert.IsTrue(BlackjackRulesEngine.DealerDealsHoleCardUpfront(rules));
            Assert.IsTrue(BlackjackRulesEngine.ShouldDealerPeek(Card(BlackjackCard.RANK_ACE), rules));
            Assert.IsTrue(BlackjackRulesEngine.ShouldDealerPeek(Card(BlackjackCard.RANK_10), rules));
            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerPeek(Card(BlackjackCard.RANK_9), rules));

            // ENHC: player doubled from 20 to 40 half-chips loses full 40
            rules[BlackjackRuleConfig.RULE_DEALER_PEEK] = BlackjackRuleConfig.PEEK_ENHC;
            Assert.IsFalse(BlackjackRulesEngine.DealerDealsHoleCardUpfront(rules));
            Assert.AreEqual(-40, BlackjackRulesEngine.SettleHand(p19, 0, 2, false, false, true, false, 20, 40, dealerBj, 2, rules));
            Assert.AreEqual(-20, BlackjackRulesEngine.SettleHand(p19, 0, 2, true, true, false, false, 20, 20, dealerBj, 2, rules));

            // ENHC OBO: doubled hand loses only original 20, additional split hand loses 0
            rules[BlackjackRuleConfig.RULE_DEALER_PEEK] = BlackjackRuleConfig.PEEK_ENHC_OBO;
            Assert.AreEqual(-20, BlackjackRulesEngine.SettleHand(p19, 0, 2, false, false, true, false, 20, 40, dealerBj, 2, rules));
            Assert.AreEqual(0, BlackjackRulesEngine.SettleHand(p19, 0, 2, true, true, false, false, 20, 20, dealerBj, 2, rules));
        }

        #endregion

        #region Payouts, Double Down, Insurance, Five-Card Charlie

        [Test]
        public void Rule6_BlackjackPayouts_AlwaysAtLeast3To2_AndSuited2To1()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int bet5Chips = 10; // 10 half-chips

            int[] offsuitBj = Hand(Card(BlackjackCard.RANK_ACE, BlackjackCard.SUIT_SPADES), Card(BlackjackCard.RANK_KING, BlackjackCard.SUIT_HEARTS));
            int[] suitedBj = Hand(Card(BlackjackCard.RANK_ACE, BlackjackCard.SUIT_SPADES), Card(BlackjackCard.RANK_KING, BlackjackCard.SUIT_SPADES));
            int[] dealer18 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_8));
            int[] dealerBj = Hand(Card(BlackjackCard.RANK_ACE, BlackjackCard.SUIT_CLUBS), Card(BlackjackCard.RANK_QUEEN, BlackjackCard.SUIT_DIAMONDS));

            // Standard 3:2 on 5 chips = +7.5 chips (+15 half-chips)
            Assert.AreEqual(15, BlackjackRulesEngine.SettleHand(offsuitBj, 0, 2, false, false, false, false, bet5Chips, bet5Chips, dealer18, 2, rules));
            Assert.AreEqual(15, BlackjackRulesEngine.SettleHand(suitedBj, 0, 2, false, false, false, false, bet5Chips, bet5Chips, dealer18, 2, rules));

            // Suited BJ pays 2:1 enabled -> suited = +20 half-chips (10 chips), offsuit = +15 half-chips (7.5 chips)
            rules[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] = 1;
            Assert.AreEqual(20, BlackjackRulesEngine.SettleHand(suitedBj, 0, 2, false, false, false, false, bet5Chips, bet5Chips, dealer18, 2, rules));
            Assert.AreEqual(15, BlackjackRulesEngine.SettleHand(offsuitBj, 0, 2, false, false, false, false, bet5Chips, bet5Chips, dealer18, 2, rules));

            // All BJ pays 2:1
            rules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] = BlackjackRuleConfig.BJ_PAYOUT_2_TO_1;
            Assert.AreEqual(20, BlackjackRulesEngine.SettleHand(offsuitBj, 0, 2, false, false, false, false, bet5Chips, bet5Chips, dealer18, 2, rules));

            // BJ vs BJ always pushes (0)
            Assert.AreEqual(0, BlackjackRulesEngine.SettleHand(suitedBj, 0, 2, false, false, false, false, bet5Chips, bet5Chips, dealerBj, 2, rules));

            // SanitizeRules enforces BJ payout >= 3:2 (cannot be negative or out of bounds)
            rules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] = -5;
            BlackjackRuleConfig.SanitizeRules(rules);
            Assert.AreEqual(BlackjackRuleConfig.BJ_PAYOUT_3_TO_2, rules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT]);
        }

        [Test]
        public void DoubleDown_RestrictionsAndChipAffordability()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] hand8 = Hand(Card(BlackjackCard.RANK_5), Card(BlackjackCard.RANK_3));
            int[] hand9 = Hand(Card(BlackjackCard.RANK_5), Card(BlackjackCard.RANK_4));
            int[] hand10 = Hand(Card(BlackjackCard.RANK_6), Card(BlackjackCard.RANK_4));
            int[] hand10_3cards = Hand(Card(BlackjackCard.RANK_4), Card(BlackjackCard.RANK_3), Card(BlackjackCard.RANK_3));

            // Any 2 cards
            Assert.IsTrue(BlackjackRulesEngine.CanDouble(hand8, 0, 2, false, false, false, false, false, 20, 40, true, rules));
            Assert.IsFalse(BlackjackRulesEngine.CanDouble(hand10_3cards, 0, 3, false, false, false, false, false, 20, 40, true, rules));
            // Not enough chips
            Assert.IsFalse(BlackjackRulesEngine.CanDouble(hand8, 0, 2, false, false, false, false, false, 20, 10, true, rules));

            // 9/10/11 only
            rules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION] = BlackjackRuleConfig.DOUBLE_9_10_11;
            Assert.IsFalse(BlackjackRulesEngine.CanDouble(hand8, 0, 2, false, false, false, false, false, 20, 40, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanDouble(hand9, 0, 2, false, false, false, false, false, 20, 40, true, rules));

            // 10/11 only
            rules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION] = BlackjackRuleConfig.DOUBLE_10_11;
            Assert.IsFalse(BlackjackRulesEngine.CanDouble(hand9, 0, 2, false, false, false, false, false, 20, 40, true, rules));
            Assert.IsTrue(BlackjackRulesEngine.CanDouble(hand10, 0, 2, false, false, false, false, false, 20, 40, true, rules));

            // Any # cards
            rules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION] = BlackjackRuleConfig.DOUBLE_ANY_CARDS;
            Assert.IsTrue(BlackjackRulesEngine.CanDouble(hand10_3cards, 0, 3, false, false, false, false, false, 20, 40, true, rules));
        }

        [Test]
        public void Insurance_AvailabilityAndSettlement()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int aceUp = Card(BlackjackCard.RANK_ACE);
            int tenUp = Card(BlackjackCard.RANK_10);

            Assert.IsTrue(BlackjackRulesEngine.CanTakeInsurance(aceUp, false, 20, 10, true, rules));
            Assert.IsFalse(BlackjackRulesEngine.CanTakeInsurance(tenUp, false, 20, 10, true, rules));
            Assert.IsFalse(BlackjackRulesEngine.CanTakeInsurance(aceUp, true, 20, 10, true, rules));
            Assert.IsFalse(BlackjackRulesEngine.CanTakeInsurance(aceUp, false, 20, 8, true, rules)); // need 10 half-chips

            rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] = 0;
            Assert.IsFalse(BlackjackRulesEngine.CanTakeInsurance(aceUp, false, 20, 100, true, rules));

            Assert.AreEqual(+20, BlackjackRulesEngine.SettleInsurance(10, true));
            Assert.AreEqual(-10, BlackjackRulesEngine.SettleInsurance(10, false));
        }

        [Test]
        public void FiveCardCharlie_BeatsDealer20_LosesToDealerBJ()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] fiveCards18 = Hand(
                Card(BlackjackCard.RANK_2),
                Card(BlackjackCard.RANK_3),
                Card(BlackjackCard.RANK_4),
                Card(BlackjackCard.RANK_4),
                Card(BlackjackCard.RANK_5)
            );
            int[] dealer20 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_KING));
            int[] dealerBj = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_KING));

            // Off: 18 loses to 20
            Assert.AreEqual(-20, BlackjackRulesEngine.SettleHand(fiveCards18, 0, 5, false, false, false, false, 20, 20, dealer20, 2, rules));

            // On: 5-card 18 beats dealer 20, stops hitting, still loses to dealer BJ
            rules[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] = 1;
            Assert.IsFalse(BlackjackRulesEngine.CanHit(fiveCards18, 0, 5, false, false, false, false, rules));
            Assert.AreEqual(+20, BlackjackRulesEngine.SettleHand(fiveCards18, 0, 5, false, false, false, false, 20, 20, dealer20, 2, rules));
            Assert.AreEqual(-20, BlackjackRulesEngine.SettleHand(fiveCards18, 0, 5, false, false, false, false, 20, 20, dealerBj, 2, rules));
        }

        #endregion

        #region Presets & Serialization Tests

        [Test]
        public void BuiltInPresets_ClassicAndVegas_MatchRequirements()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();
            Assert.AreEqual(0, classic[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17]); // S17
            Assert.AreEqual(1, classic[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES]);
            Assert.AreEqual(1, classic[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES]);
            Assert.AreEqual(1, classic[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES]);
            Assert.AreEqual(BlackjackRuleConfig.BJ_PAYOUT_3_TO_2, classic[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT]);

            int[] vegas = BlackjackRuleConfig.CreateVegasRules();
            Assert.AreEqual(1, vegas[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17]); // H17
            Assert.AreEqual(0, vegas[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES]);
            Assert.AreEqual(0, vegas[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES]);
            Assert.AreEqual(0, vegas[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES]);
            Assert.AreEqual(BlackjackRuleConfig.BJ_PAYOUT_3_TO_2, vegas[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT]);
        }

        [Test]
        public void CustomPresets_SaveLoadOverwriteDelete_AndProtection()
        {
            string blob = "";
            int[] custom = BlackjackRuleConfig.CreateClassicRules();
            custom[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] = 1;
            custom[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] = 1;
            custom[BlackjackRuleConfig.RULE_DECK_COUNT] = 2;

            // Cannot overwrite built-ins or empty
            bool ok;
            string err;
            blob = BlackjackRuleConfig.UpsertCustomPreset(blob, "Classic", custom, out ok, out err);
            Assert.IsFalse(ok);
            blob = BlackjackRuleConfig.UpsertCustomPreset(blob, "vegas", custom, out ok, out err);
            Assert.IsFalse(ok);
            blob = BlackjackRuleConfig.UpsertCustomPreset(blob, "   ", custom, out ok, out err);
            Assert.IsFalse(ok);

            // Save custom preset with special separator chars sanitized
            blob = BlackjackRuleConfig.UpsertCustomPreset(blob, "My|2D=Charlie", custom, out ok, out err);
            Assert.IsTrue(ok, err);

            string[] names = BlackjackRuleConfig.GetAllPresetNames(blob);
            Assert.AreEqual(3, names.Length);
            Assert.AreEqual("Classic", names[0]);
            Assert.AreEqual("Vegas", names[1]);
            Assert.AreEqual("My2DCharlie", names[2]);

            int[] loaded = BlackjackRuleConfig.GetPresetRulesByIndex(blob, 2);
            Assert.IsTrue(BlackjackRuleConfig.RulesEqual(custom, loaded));

            // Overwrite same custom preset (case-insensitive)
            custom[BlackjackRuleConfig.RULE_DECK_COUNT] = 8;
            blob = BlackjackRuleConfig.UpsertCustomPreset(blob, "my2dcharlie", custom, out ok, out err);
            Assert.IsTrue(ok, err);
            Assert.AreEqual(3, BlackjackRuleConfig.GetAllPresetNames(blob).Length);
            Assert.AreEqual(8, BlackjackRuleConfig.GetPresetRulesByIndex(blob, 2)[BlackjackRuleConfig.RULE_DECK_COUNT]);

            // Cannot delete built-in
            blob = BlackjackRuleConfig.DeleteCustomPreset(blob, "Classic", out ok, out err);
            Assert.IsFalse(ok);

            // Delete custom
            blob = BlackjackRuleConfig.DeleteCustomPreset(blob, "My2DCharlie", out ok, out err);
            Assert.IsTrue(ok, err);
            Assert.AreEqual(2, BlackjackRuleConfig.GetAllPresetNames(blob).Length);
        }

        [Test]
        public void RuleSerialization_RoundTripsAll19Rules()
        {
            int[] rules = BlackjackRuleConfig.CreateVegasRules();
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_EARLY;
            rules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] = BlackjackRuleConfig.BJ_PAYOUT_2_TO_1;
            rules[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] = 1;
            rules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION] = BlackjackRuleConfig.DOUBLE_9_10_11;
            rules[BlackjackRuleConfig.RULE_MAX_SPLIT_HANDS] = 3;
            rules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] = 1;
            rules[BlackjackRuleConfig.RULE_DEALER_PEEK] = BlackjackRuleConfig.PEEK_ENHC_OBO;
            rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] = 0;
            rules[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] = 1;
            rules[BlackjackRuleConfig.RULE_SPLIT_21_IS_BLACKJACK] = 1;
            rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] = 1;
            rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_VS_ACE] = 0;
            rules[BlackjackRuleConfig.RULE_DECK_COUNT] = 1;
            rules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT] = 85;

            string serialized = BlackjackRuleConfig.SerializeRules(rules);
            int[] restored = BlackjackRuleConfig.DeserializeRules(serialized);
            Assert.IsTrue(BlackjackRuleConfig.RulesEqual(rules, restored));
        }

        #endregion

        #region Strategy Advisor & Hidden Count Tests

        [Test]
        public void StrategyAdvisor_Illustrious18_CountDeviations()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();
            int tenUp = Card(BlackjackCard.RANK_10);
            int twoUp = Card(BlackjackCard.RANK_2);
            int threeUp = Card(BlackjackCard.RANK_3);
            int fiveUp = Card(BlackjackCard.RANK_5);
            int sixUp = Card(BlackjackCard.RANK_6);
            int aceUp = Card(BlackjackCard.RANK_ACE);

            // I18 #1: Insurance / Even Money at TC >= +3
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_INSURANCE_NO, BlackjackStrategyAdvisor.GetBestInsuranceAction(classic, 2.9f));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_INSURANCE_YES, BlackjackStrategyAdvisor.GetBestInsuranceAction(classic, 3.0f));

            // I18 #2: 16 vs 10 (no surrender available) -> Hit below 0, Stand at >= 0
            int[] hard16 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_6));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard16, 0, 2, tenUp, classic, -0.1f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(hard16, 0, 2, tenUp, classic, 0.0f, true, true, true, false, false));

            // I18 #3: 15 vs 10 (no surrender) -> Hit < +4, Stand >= +4
            int[] hard15 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_5));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard15, 0, 2, tenUp, classic, 3.9f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(hard15, 0, 2, tenUp, classic, 4.0f, true, true, true, false, false));

            // I18 #4 & #5: 10,10 vs 5 (+5) and 6 (+4)
            int[] pair10 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_KING));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(pair10, 0, 2, fiveUp, classic, 4.5f, true, true, true, true, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SPLIT, BlackjackStrategyAdvisor.GetBestTurnAction(pair10, 0, 2, fiveUp, classic, 5.0f, true, true, true, true, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(pair10, 0, 2, sixUp, classic, 3.5f, true, true, true, true, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SPLIT, BlackjackStrategyAdvisor.GetBestTurnAction(pair10, 0, 2, sixUp, classic, 4.0f, true, true, true, true, false));

            // I18 #7 & #8: 12 vs 2 (+3) and 3 (+2)
            int[] hard12 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_2));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard12, 0, 2, twoUp, classic, 2.5f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(hard12, 0, 2, twoUp, classic, 3.0f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard12, 0, 2, threeUp, classic, 1.5f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(hard12, 0, 2, threeUp, classic, 2.0f, true, true, true, false, false));

            // I18 #9: 11 vs Ace -> S17 doubles at TC >= +1, H17 doubles at TC 0
            int[] hard11 = Hand(Card(BlackjackCard.RANK_6), Card(BlackjackCard.RANK_5));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard11, 0, 2, aceUp, classic, 0.0f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_DOUBLE, BlackjackStrategyAdvisor.GetBestTurnAction(hard11, 0, 2, aceUp, classic, 1.0f, true, true, true, false, false));

            int[] vegas = BlackjackRuleConfig.CreateVegasRules();
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_DOUBLE, BlackjackStrategyAdvisor.GetBestTurnAction(hard11, 0, 2, aceUp, vegas, 0.0f, true, true, true, false, false));

            // I18 #6: 10 vs 10 -> Double at TC >= +4
            int[] hard10 = Hand(Card(BlackjackCard.RANK_6), Card(BlackjackCard.RANK_4));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard10, 0, 2, tenUp, classic, 3.5f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_DOUBLE, BlackjackStrategyAdvisor.GetBestTurnAction(hard10, 0, 2, tenUp, classic, 4.0f, true, true, true, false, false));

            // I18 #14: 13 vs 2 -> Stand >= -1, Hit < -1
            int[] hard13 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_3));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard13, 0, 2, twoUp, classic, -1.5f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(hard13, 0, 2, twoUp, classic, -1.0f, true, true, true, false, false));
        }

        [Test]
        public void StrategyAdvisor_Fab4_And_EarlySurrender()
        {
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_LATE;
            int tenUp = Card(BlackjackCard.RANK_10);
            int nineUp = Card(BlackjackCard.RANK_9);
            int aceUp = Card(BlackjackCard.RANK_ACE);

            // Fab 4: 15 vs 10 -> Surrender at TC >= 0, Hit at TC < 0
            int[] hard15 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_5));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard15, 0, 2, tenUp, rules, -0.5f, true, true, true, false, true));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SURRENDER, BlackjackStrategyAdvisor.GetBestTurnAction(hard15, 0, 2, tenUp, rules, 0.0f, true, true, true, false, true));

            // Fab 4: 14 vs 10 -> Surrender at TC >= +3
            int[] hard14 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_4));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard14, 0, 2, tenUp, rules, 2.9f, true, true, true, false, true));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SURRENDER, BlackjackStrategyAdvisor.GetBestTurnAction(hard14, 0, 2, tenUp, rules, 3.0f, true, true, true, false, true));

            // Fab 4: 15 vs 9 -> Surrender at TC >= +2
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard15, 0, 2, nineUp, rules, 1.5f, true, true, true, false, true));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SURRENDER, BlackjackStrategyAdvisor.GetBestTurnAction(hard15, 0, 2, nineUp, rules, 2.0f, true, true, true, false, true));

            // 17 vs Ace -> S17 stands, H17 late surrenders
            int[] hard17 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_7));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(hard17, 0, 2, aceUp, rules, 0.0f, true, true, true, false, true));
            rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] = 1;
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SURRENDER, BlackjackStrategyAdvisor.GetBestTurnAction(hard17, 0, 2, aceUp, rules, 0.0f, true, true, true, false, true));

            // S17 American Peek: 8,8 vs 10 splits rather than surrenders
            rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] = 0;
            int[] pair8 = Hand(Card(BlackjackCard.RANK_8), Card(BlackjackCard.RANK_8));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SPLIT, BlackjackStrategyAdvisor.GetBestTurnAction(pair8, 0, 2, tenUp, rules, 0.0f, true, true, true, true, true));

            // Early Surrender
            rules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_EARLY;
            int[] hard12 = Hand(Card(BlackjackCard.RANK_7), Card(BlackjackCard.RANK_5));
            int[] hard6 = Hand(Card(BlackjackCard.RANK_2), Card(BlackjackCard.RANK_4));
            int[] hard18 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_8));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SURRENDER, BlackjackStrategyAdvisor.GetBestEarlySurrenderAction(hard12, 0, 2, aceUp, rules, 0.0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SURRENDER, BlackjackStrategyAdvisor.GetBestEarlySurrenderAction(hard6, 0, 2, aceUp, rules, 0.0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_EARLY_SURRENDER_DECLINE, BlackjackStrategyAdvisor.GetBestEarlySurrenderAction(hard18, 0, 2, aceUp, rules, 0.0f));
        }

        [Test]
        public void StrategyAdvisor_RuleVariations_And_SplitAces_Fallbacks()
        {
            int tenUp = Card(BlackjackCard.RANK_10);
            int sixUp = Card(BlackjackCard.RANK_6);
            int fiveUp = Card(BlackjackCard.RANK_5);
            int twoUp = Card(BlackjackCard.RANK_2);
            int aceUp = Card(BlackjackCard.RANK_ACE);

            // DAS vs NDAS
            int[] dasRules = BlackjackRuleConfig.CreateClassicRules();
            dasRules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] = 1;
            int[] pair4 = Hand(Card(BlackjackCard.RANK_4), Card(BlackjackCard.RANK_4));
            int[] pair2 = Hand(Card(BlackjackCard.RANK_2), Card(BlackjackCard.RANK_2));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SPLIT, BlackjackStrategyAdvisor.GetBestTurnAction(pair4, 0, 2, fiveUp, dasRules, 0f, true, true, true, true, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SPLIT, BlackjackStrategyAdvisor.GetBestTurnAction(pair2, 0, 2, twoUp, dasRules, 0f, true, true, true, true, false));

            int[] ndasRules = BlackjackRuleConfig.CreateClassicRules();
            ndasRules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] = 0;
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(pair4, 0, 2, fiveUp, ndasRules, 0f, true, true, true, true, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(pair2, 0, 2, twoUp, ndasRules, 0f, true, true, true, true, false));

            // ENHC: avoid risky doubles and splits against Dealer 10 / Ace
            int[] enhcRules = BlackjackRuleConfig.CreateClassicRules();
            enhcRules[BlackjackRuleConfig.RULE_DEALER_PEEK] = BlackjackRuleConfig.PEEK_ENHC;
            enhcRules[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_LATE;
            int[] hard11 = Hand(Card(BlackjackCard.RANK_6), Card(BlackjackCard.RANK_5));
            int[] pairAces = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_ACE));
            int[] pair8 = Hand(Card(BlackjackCard.RANK_8), Card(BlackjackCard.RANK_8));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard11, 0, 2, tenUp, enhcRules, 0f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(pairAces, 0, 2, aceUp, enhcRules, 0f, true, true, true, true, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_SURRENDER, BlackjackStrategyAdvisor.GetBestTurnAction(pair8, 0, 2, tenUp, enhcRules, 0f, true, true, true, true, true));

            // Double disabled fallback (e.g. >2 cards or restriction): Soft 18 vs 6 -> Stand, Hard 11 vs 6 -> Hit
            int[] soft18 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_7));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(soft18, 0, 2, sixUp, dasRules, 0f, true, true, false, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_HIT, BlackjackStrategyAdvisor.GetBestTurnAction(hard11, 0, 2, sixUp, dasRules, 0f, true, true, false, false, false));

            // Split Aces: Soft 20 stands even when hitting is allowed; Soft 16 vs 6 doubles if allowed; blocked Vegas split-Aces stands
            int[] splitAce20 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_9));
            int[] splitAce16 = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_5));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(splitAce20, 0, 2, sixUp, dasRules, 0f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_DOUBLE, BlackjackStrategyAdvisor.GetBestTurnAction(splitAce16, 0, 2, sixUp, dasRules, 0f, true, true, true, false, false));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(splitAce16, 0, 2, sixUp, BlackjackRuleConfig.CreateVegasRules(), 0f, false, true, false, false, false));
        }

        [Test]
        public void Shoe_TrueCount_ExcludesHiddenBurnAndHoleCardsUntilRevealed()
        {
            // 6-deck shoe (312 cards): 4 visible low cards (+4 running count), plus unseen burn + unseen hole card.
            // True count must divide only by (312 - VisibleCardsDealt) / 52f.
            float tcWithHiddenHole = BlackjackShoe.GetTrueCount(4, 312, 4);
            Assert.AreEqual(4f / (308f / 52f), tcWithHiddenHole, 0.0001f);

            // Once the hidden King (-1) hole card flips face-up: RunningCount = 3, VisibleCardsDealt = 5.
            float tcAfterReveal = BlackjackShoe.GetTrueCount(3, 312, 5);
            Assert.AreEqual(3f / (307f / 52f), tcAfterReveal, 0.0001f);
        }

        [Test]
        public void ClassicRules_KQVs6_AllowsSplitDoubleAndLateSurrender()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();
            int[] kqHand = Hand(Card(BlackjackCard.RANK_KING), Card(BlackjackCard.RANK_QUEEN));
            int[] kkHand = Hand(Card(BlackjackCard.RANK_KING), Card(BlackjackCard.RANK_KING, BlackjackCard.SUIT_HEARTS));
            int sixUp = Card(BlackjackCard.RANK_6);

            // Under Classic (exact-rank split OFF, late surrender ON): K+Q is a legal split, double (non-restricted), and surrender.
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(kqHand, 0, 2, false, 1, false, false, false, 20, 100, true, classic));
            Assert.IsTrue(BlackjackRulesEngine.CanDouble(kqHand, 0, 2, false, false, false, false, false, 20, 100, true, classic));
            Assert.IsTrue(BlackjackRulesEngine.CanSurrender(kqHand, 0, 2, false, false, false, false, sixUp, false, classic));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_STAND, BlackjackStrategyAdvisor.GetBestTurnAction(kqHand, 0, 2, sixUp, classic, 0f, true, true, true, true, true));

            // With Exact Rank Only ON, K+Q cannot split while K+K still can.
            classic[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] = 1;
            Assert.IsFalse(BlackjackRulesEngine.CanSplit(kqHand, 0, 2, false, 1, false, false, false, 20, 100, true, classic));
            Assert.IsTrue(BlackjackRulesEngine.CanSplit(kkHand, 0, 2, false, 1, false, false, false, 20, 100, true, classic));
        }

        [Test]
        public void ChipFormatting_WholeAndHalfChipPayouts_FormatsCleanly()
        {
            // 5-chip base bet = 10 half-chip units
            int baseBetHalfChips = 10;
            int[] rules = BlackjackRuleConfig.CreateClassicRules();
            int[] bjHand = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_KING));
            int[] hard16 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_6));
            int[] dealer19 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_9));

            // 3:2 Blackjack payout on 5 chips = +7.5 chips (+15 half-units)
            int bjNet = BlackjackRulesEngine.SettleHand(bjHand, 0, 2, false, false, false, false, baseBetHalfChips, baseBetHalfChips, dealer19, 2, rules);
            Assert.AreEqual(15, bjNet);
            Assert.AreEqual("7.5", BlackjackRuleConfig.FormatHalfChips(bjNet));

            // Surrender loss on 5 chips = 2.5 chips (5 half-units)
            int surrNet = BlackjackRulesEngine.SettleHand(hard16, 0, 2, false, false, false, true, baseBetHalfChips, baseBetHalfChips, dealer19, 2, rules);
            Assert.AreEqual(-5, surrNet);
            Assert.AreEqual("-2.5", BlackjackRuleConfig.FormatHalfChips(surrNet));
            Assert.AreEqual("5", BlackjackRuleConfig.FormatHalfChips(baseBetHalfChips));
        }

        [Test]
        public void SplitHandProgression_PlaysEachHandSequentiallyBeforeDealerTurn()
        {
            const int FINISHED = 16 | 8; // HAND_FLAG_STOOD | HAND_FLAG_SURRENDERED
            int[] flags = new int[4];

            // After 1st split -> 2 hands active; starts on Hand 0
            Assert.AreEqual(0, BlackjackRulesEngine.FindNextUnfinishedHand(2, flags, 0, FINISHED));

            // Stand on Hand 0 -> moves to Hand 1 (must NOT jump to dealer turn)
            flags[0] |= 16;
            Assert.AreEqual(1, BlackjackRulesEngine.FindNextUnfinishedHand(2, flags, 0, FINISHED));

            // Re-split Hand 1 -> 3 hands active; stays on Hand 1
            Assert.AreEqual(1, BlackjackRulesEngine.FindNextUnfinishedHand(3, flags, 0, FINISHED));

            // Stand on Hand 1 -> moves to Hand 2
            flags[1] |= 16;
            Assert.AreEqual(2, BlackjackRulesEngine.FindNextUnfinishedHand(3, flags, 0, FINISHED));

            // Re-split Hand 2 -> 4 hands active; stays on Hand 2
            Assert.AreEqual(2, BlackjackRulesEngine.FindNextUnfinishedHand(4, flags, 0, FINISHED));

            // Stand on Hand 2 -> moves to Hand 3
            flags[2] |= 16;
            Assert.AreEqual(3, BlackjackRulesEngine.FindNextUnfinishedHand(4, flags, 0, FINISHED));

            // Stand on final Hand 3 -> all hands finished (-1 triggers dealer turn)
            flags[3] |= 16;
            Assert.AreEqual(-1, BlackjackRulesEngine.FindNextUnfinishedHand(4, flags, 0, FINISHED));
        }

        [Test]
        public void StrategyWall_CellsReflectRulesAndTrueCountDeviations()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();
            int tenCol = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(8);  // 10
            int sixCol = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(4);  // 6
            int twoCol = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(0);  // 2
            int aceCol = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(9);  // Ace

            // Hard 16 vs 10 (Classic Late Surrender ON): SUR at TC 0; with Surrender OFF: Hit at TC -1, Stand at TC 0 (I18 #2)
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SURRENDER, BlackjackStrategyAdvisor.GetHardCellCode(16, tenCol, classic, 0f));
            Assert.AreEqual("SUR", BlackjackStrategyAdvisor.GetCellText(BlackjackStrategyAdvisor.CELL_SURRENDER));

            int[] noSurr = BlackjackRuleConfig.CloneRules(classic);
            noSurr[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_NONE;
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_HIT, BlackjackStrategyAdvisor.GetHardCellCode(16, tenCol, noSurr, -1f));
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_STAND, BlackjackStrategyAdvisor.GetHardCellCode(16, tenCol, noSurr, 0f));

            // Hard 12 vs 2 (I18 #8): Hit at TC 0 -> "H", Stand at TC +3 -> "S"
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_HIT, BlackjackStrategyAdvisor.GetHardCellCode(12, twoCol, classic, 0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_STAND, BlackjackStrategyAdvisor.GetHardCellCode(12, twoCol, classic, 3f));

            // Soft A,8 (Soft 19) vs 6: S17 stands at TC 0, doubles at TC +1; H17 doubles at TC 0
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_STAND, BlackjackStrategyAdvisor.GetSoftCellCode(BlackjackCard.RANK_8, sixCol, classic, 0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_DOUBLE, BlackjackStrategyAdvisor.GetSoftCellCode(BlackjackCard.RANK_8, sixCol, classic, 1f));
            int[] vegas = BlackjackRuleConfig.CreateVegasRules();
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_DOUBLE, BlackjackStrategyAdvisor.GetSoftCellCode(BlackjackCard.RANK_8, sixCol, vegas, 0f));

            // Pair 10,10 vs 6 (I18 #5): N at TC 0 -> "N", Y at TC +4 -> "Y"
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SPLIT_NO, BlackjackStrategyAdvisor.GetPairCellCode(BlackjackCard.RANK_10, sixCol, classic, 0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SPLIT_YES, BlackjackStrategyAdvisor.GetPairCellCode(BlackjackCard.RANK_10, sixCol, classic, 4f));

            // Pair 8,8 vs Ace: Classic S17 splits (Y), H17 late surrenders (SUR)
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SPLIT_YES, BlackjackStrategyAdvisor.GetPairCellCode(BlackjackCard.RANK_8, aceCol, classic, 0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SURRENDER, BlackjackStrategyAdvisor.GetPairCellCode(BlackjackCard.RANK_8, aceCol, vegas, 0f));

            // Early Surrender shows Hard 6 and Hard 12 vs Ace as SUR
            int[] early = BlackjackRuleConfig.CloneRules(classic);
            early[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_EARLY;
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SURRENDER, BlackjackStrategyAdvisor.GetHardCellCode(6, aceCol, early, 0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SURRENDER, BlackjackStrategyAdvisor.GetHardCellCode(12, aceCol, early, 0f));
        }

        [Test]
        public void StrategyWall_Hard17VsHard18_DivergeUnderH17LateSurrenderVsAce()
        {
            int[] h17LateSurr = BlackjackRuleConfig.CreateVegasRules();
            h17LateSurr[BlackjackRuleConfig.RULE_SURRENDER] = BlackjackRuleConfig.SURRENDER_LATE;
            int aceCol = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(9);

            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_SURRENDER, BlackjackStrategyAdvisor.GetHardCellCode(17, aceCol, h17LateSurr, 0f));
            Assert.AreEqual(BlackjackStrategyAdvisor.CELL_STAND, BlackjackStrategyAdvisor.GetHardCellCode(18, aceCol, h17LateSurr, 0f));
        }

        [Test]
        public void OboDouble_PreservesOriginalBetAgainstDealerBlackjack()
        {
            int[] obo = BlackjackRuleConfig.CreateClassicRules();
            obo[BlackjackRuleConfig.RULE_DEALER_PEEK] = BlackjackRuleConfig.PEEK_ENHC_OBO;

            int[] p19 = Hand(Card(BlackjackCard.RANK_10), Card(BlackjackCard.RANK_9));
            int[] dealerBj = Hand(Card(BlackjackCard.RANK_ACE), Card(BlackjackCard.RANK_KING));

            int originalBet = 20;      // 10 chips
            int doubledHandBet = 40;   // 20 chips after doubling

            // Even after doubling, ENHC-OBO loses only the original 20 half-chips (10 chips) vs dealer natural BJ
            int netHand0 = BlackjackRulesEngine.SettleHand(p19, 0, 2, false, false, true, false, originalBet, doubledHandBet, dealerBj, 2, obo);
            Assert.AreEqual(-originalBet, netHand0);

            // Additional split hand loses 0 under ENHC-OBO
            int netSplitHand = BlackjackRulesEngine.SettleHand(p19, 0, 2, true, true, false, false, originalBet, originalBet, dealerBj, 2, obo);
            Assert.AreEqual(0, netSplitHand);
        }

        [Test]
        public void EnhcInsurance_ForcesDealerSecondCardEvenWhenAllHandsBust()
        {
            int[] enhc = BlackjackRuleConfig.CreateClassicRules();
            enhc[BlackjackRuleConfig.RULE_DEALER_PEEK] = BlackjackRuleConfig.PEEK_ENHC;

            int[] peek = BlackjackRuleConfig.CreateClassicRules();
            peek[BlackjackRuleConfig.RULE_DEALER_PEEK] = BlackjackRuleConfig.PEEK_AMERICAN;

            Assert.IsTrue(BlackjackRulesEngine.ShouldDealerDrawCards(false, false, true, enhc));
            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerDrawCards(false, false, false, enhc));
            Assert.IsFalse(BlackjackRulesEngine.ShouldDealerDrawCards(false, false, true, peek));
        }

        [Test]
        public void Shoe_MidRoundRebuild_ExcludesInPlayCardsAndChecksMinimumOpening()
        {
            Assert.AreEqual(4, BlackjackShoe.GetMinimumOpeningCards(1));
            Assert.AreEqual(16, BlackjackShoe.GetMinimumOpeningCards(7));

            // 1 deck (52 cards) with 2C (0), 2C invalid duplicate clamped safely, AS (51), and KS (43) in play
            int[] inPlay = { 0, 51, 43 };
            int[] rebuilt = BlackjackShoe.BuildRemainingShoeExcludingCards(1, inPlay, inPlay.Length);
            Assert.AreEqual(49, rebuilt.Length);

            int[] counts = new int[52];
            for (int i = 0; i < rebuilt.Length; i++) counts[rebuilt[i]]++;
            Assert.AreEqual(0, counts[0]);
            Assert.AreEqual(0, counts[43]);
            Assert.AreEqual(0, counts[51]);
            for (int c = 1; c < 51; c++)
            {
                if (c == 43) continue;
                Assert.AreEqual(1, counts[c], $"Expected 1 copy of card {c}");
            }

            // 2 decks with two copies of card 0 in play leaves 0 copies of card 0 and 102 total cards
            int[] twoDeckInPlay = { 0, 0, 51 };
            int[] rebuilt2 = BlackjackShoe.BuildRemainingShoeExcludingCards(2, twoDeckInPlay, twoDeckInPlay.Length);
            Assert.AreEqual(101, rebuilt2.Length);
            int[] counts2 = new int[52];
            for (int i = 0; i < rebuilt2.Length; i++) counts2[rebuilt2[i]]++;
            Assert.AreEqual(0, counts2[0]);
            Assert.AreEqual(1, counts2[51]);
            Assert.AreEqual(2, counts2[1]);
        }

        [Test]
        public void TrueCountTruncation_NeverRoundsUpAcrossIntegerThresholds()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();

            Assert.AreEqual(29, BlackjackShoe.TruncateTrueCountTenths(2.96f));
            Assert.AreEqual(29, BlackjackShoe.TruncateTrueCountTenths(2.999f));
            Assert.AreEqual(30, BlackjackShoe.TruncateTrueCountTenths(3.0f));
            Assert.AreEqual(0, BlackjackShoe.TruncateTrueCountTenths(0.0f));
            Assert.AreEqual(-9, BlackjackShoe.TruncateTrueCountTenths(-0.96f));
            Assert.AreEqual(-10, BlackjackShoe.TruncateTrueCountTenths(-1.0f));
            Assert.AreEqual(-10, BlackjackShoe.TruncateTrueCountTenths(-1.09f));

            // Advisor threshold alignment: Insurance is NO at +2.99, YES at +3.0
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_INSURANCE_NO, BlackjackStrategyAdvisor.GetBestInsuranceAction(classic, 2.99f));
            Assert.AreEqual(BlackjackStrategyAdvisor.ACTION_INSURANCE_YES, BlackjackStrategyAdvisor.GetBestInsuranceAction(classic, 3.0f));
        }

        [Test]
        public void ThinkingTimeout_DefaultSanitizeCycleAndBackwardCompatDeserialize()
        {
            int[] classic = BlackjackRuleConfig.CreateClassicRules();
            int[] vegas = BlackjackRuleConfig.CreateVegasRules();
            Assert.AreEqual(20, BlackjackRuleConfig.RULE_COUNT);
            Assert.AreEqual(30, classic[BlackjackRuleConfig.RULE_THINKING_TIMEOUT]);
            Assert.AreEqual(30, vegas[BlackjackRuleConfig.RULE_THINKING_TIMEOUT]);

            Assert.AreEqual(0, BlackjackRuleConfig.SanitizeThinkingTimeout(0));
            Assert.AreEqual(0, BlackjackRuleConfig.SanitizeThinkingTimeout(-5));
            Assert.AreEqual(10, BlackjackRuleConfig.SanitizeThinkingTimeout(8));
            Assert.AreEqual(15, BlackjackRuleConfig.SanitizeThinkingTimeout(14));
            Assert.AreEqual(120, BlackjackRuleConfig.SanitizeThinkingTimeout(999));

            Assert.AreEqual(45, BlackjackRuleConfig.NextThinkingTimeout(30));
            Assert.AreEqual(0, BlackjackRuleConfig.NextThinkingTimeout(120));
            Assert.AreEqual(10, BlackjackRuleConfig.NextThinkingTimeout(0));
            Assert.AreEqual(20, BlackjackRuleConfig.PrevThinkingTimeout(30));
            Assert.AreEqual(120, BlackjackRuleConfig.PrevThinkingTimeout(0));

            // Older 19-value preset string must deserialize cleanly with default 30s timeout
            string legacy19 = "v1:0,1,1,1,1,0,0,1,0,4,0,0,1,0,0,0,1,6,75";
            int[] parsedLegacy = BlackjackRuleConfig.DeserializeRules(legacy19);
            Assert.AreEqual(30, parsedLegacy[BlackjackRuleConfig.RULE_THINKING_TIMEOUT]);
            Assert.AreEqual(6, parsedLegacy[BlackjackRuleConfig.RULE_DECK_COUNT]);
        }

        [Test]
        public void Localization_FourLanguages_AllKeysAndCodes()
        {
            Assert.AreEqual(BlackjackLocalization.LANG_EN, BlackjackLocalization.ResolveLanguageFromCode("en-US"));
            Assert.AreEqual(BlackjackLocalization.LANG_ZH_CN, BlackjackLocalization.ResolveLanguageFromCode("zh-CN"));
            Assert.AreEqual(BlackjackLocalization.LANG_ZH_CN, BlackjackLocalization.ResolveLanguageFromCode("zh-Hans"));
            Assert.AreEqual(BlackjackLocalization.LANG_JA, BlackjackLocalization.ResolveLanguageFromCode("ja-JP"));
            Assert.AreEqual(BlackjackLocalization.LANG_KO, BlackjackLocalization.ResolveLanguageFromCode("ko-KR"));

            string[] keys = {
                "Hit Me", "Stand", "Double", "Split", "Surrender", "Insurance", "Even Money",
                "SHOE & COUNT", "Thinking Timeout", "BLACKJACK RULES & PRESETS",
                "BASIC STRATEGY & COUNT DEVIATIONS", "H = Hit", "S = Stand", "D = Double"
            };
            for (int i = 0; i < keys.Length; i++)
            {
                string en = BlackjackLocalization.TranslateStaticText(keys[i], BlackjackLocalization.LANG_EN);
                string zh = BlackjackLocalization.TranslateStaticText(keys[i], BlackjackLocalization.LANG_ZH_CN);
                string ja = BlackjackLocalization.TranslateStaticText(keys[i], BlackjackLocalization.LANG_JA);
                string ko = BlackjackLocalization.TranslateStaticText(keys[i], BlackjackLocalization.LANG_KO);
                Assert.IsFalse(string.IsNullOrEmpty(en), $"EN empty for {keys[i]}");
                Assert.IsFalse(string.IsNullOrEmpty(zh) || zh == en, $"ZH missing for {keys[i]}");
                Assert.IsFalse(string.IsNullOrEmpty(ja) || ja == en, $"JA missing for {keys[i]}");
                Assert.IsFalse(string.IsNullOrEmpty(ko) || ko == en, $"KO missing for {keys[i]}");
            }

            Assert.AreEqual("Off", BlackjackLocalization.FormatTimeout(0, BlackjackLocalization.LANG_EN));
            Assert.AreEqual("不限时", BlackjackLocalization.FormatTimeout(0, BlackjackLocalization.LANG_ZH_CN));
            Assert.AreEqual("なし", BlackjackLocalization.FormatTimeout(0, BlackjackLocalization.LANG_JA));
            Assert.AreEqual("해제", BlackjackLocalization.FormatTimeout(0, BlackjackLocalization.LANG_KO));
        }

        #endregion
    }
}
