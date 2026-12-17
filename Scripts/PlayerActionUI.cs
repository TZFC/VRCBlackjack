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

using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PlayerActionUI : UdonSharpBehaviour
    {
        public bool Running;
        public Player PlayerController;

        public GameObject PanelRoot;
        public GameObject PreTurnRoot;
        public GameObject CutDeckRoot;
        public Button NextHandButton;
        public Button CutDeckButton;
        public TextMeshProUGUI CutDeckLabel;
        public Button CutMinusButton;
        public Button CutPlusButton;
        public Button DoubleButton;
        public Button SurrenderButton;
        public Button EarlySurrenderButton;
        public Button DeclineEarlySurrenderButton;
        public Button InsuranceYesButton;
        public Button InsuranceNoButton;

        public TextMeshProUGUI InsuranceYesLabel;
        public TextMeshProUGUI PhaseStatusLabel;
        public TextMeshProUGUI HandsSummaryLabel;

        private float _nextRefresh = 0f;

        private void Start()
        {
            RefreshView();
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.1f;
                RefreshView();
            }
        }

        public void RefreshView()
        {
            if (PlayerController == null || PlayerController.BlackjackController == null) return;

            Controller ctrl = PlayerController.BlackjackController;
            bool isRunning = Running || PlayerController.Running;
            bool showNextHand = isRunning && PlayerController.isOwner && !ctrl.localGameActive && !ctrl.GameActive && ctrl.RoundPhase == Controller.PHASE_IDLE;
            if (NextHandButton != null)
            {
                NextHandButton.gameObject.SetActive(showNextHand);
                NextHandButton.interactable = showNextHand;
            }

            bool isLocalActive = isRunning && PlayerController.isOwner && ctrl.localGameActive;
            if (PanelRoot != null)
            {
                PanelRoot.SetActive(isLocalActive);
            }
            if (!isLocalActive)
            {
                if (PreTurnRoot != null) PreTurnRoot.SetActive(false);
                if (CutDeckRoot != null) CutDeckRoot.SetActive(false);
                if (SurrenderButton != null) SurrenderButton.gameObject.SetActive(false);
                if (EarlySurrenderButton != null) EarlySurrenderButton.gameObject.SetActive(false);
                return;
            }

            int phase = ctrl.RoundPhase;
            bool isCutPhase = phase == Controller.PHASE_CUT_DECK;
            bool isMyCut = isCutPhase && ctrl.CutterSeatIndex == PlayerController.PlayerNum;
            bool isPlayerTurn = phase == Controller.PHASE_PLAYER_TURNS && PlayerController.myTurn;
            bool isEarlySurrenderPhase = phase == Controller.PHASE_EARLY_SURRENDER;
            bool isInsurancePhase = phase == Controller.PHASE_INSURANCE;

            if (CutDeckRoot != null)
            {
                CutDeckRoot.SetActive(isMyCut);
            }
            if (CutDeckLabel != null && isMyCut)
            {
                CutDeckLabel.text = "Cut (" + PlayerController.PendingCutPercent.ToString() + "%)";
            }
            if (CutDeckButton != null) CutDeckButton.interactable = isMyCut;
            if (CutMinusButton != null) CutMinusButton.interactable = isMyCut;
            if (CutPlusButton != null) CutPlusButton.interactable = isMyCut;

            bool canDouble = PlayerController.CanDoubleCurrentHand();
            bool canSurr = PlayerController.CanSurrenderCurrentHand();
            bool canDeclineEarly = PlayerController.CanDeclineEarlySurrender();
            bool canInsDecision = PlayerController.CanDecideInsurance();
            bool canBuyIns = PlayerController.CanBuyInsurance();

            if (DoubleButton != null)
            {
                DoubleButton.gameObject.SetActive(isPlayerTurn);
                DoubleButton.interactable = canDouble;
            }

            if (SurrenderButton != null)
            {
                bool showLateSurr = isPlayerTurn && canSurr;
                SurrenderButton.gameObject.SetActive(showLateSurr);
                SurrenderButton.interactable = showLateSurr;
            }

            if (PreTurnRoot != null)
            {
                PreTurnRoot.SetActive(isEarlySurrenderPhase || isInsurancePhase);
            }

            if (EarlySurrenderButton != null)
            {
                EarlySurrenderButton.gameObject.SetActive(isEarlySurrenderPhase && canSurr);
                EarlySurrenderButton.interactable = canSurr;
            }

            if (DeclineEarlySurrenderButton != null)
            {
                DeclineEarlySurrenderButton.gameObject.SetActive(isEarlySurrenderPhase && canDeclineEarly);
                DeclineEarlySurrenderButton.interactable = canDeclineEarly;
            }

            if (InsuranceYesButton != null)
            {
                InsuranceYesButton.gameObject.SetActive(isInsurancePhase && canInsDecision);
                InsuranceYesButton.interactable = canBuyIns;
            }
            if (InsuranceNoButton != null)
            {
                InsuranceNoButton.gameObject.SetActive(isInsurancePhase && canInsDecision);
                InsuranceNoButton.interactable = canInsDecision;
            }

            if (InsuranceYesLabel != null && canInsDecision)
            {
                int seat = PlayerController.PlayerNum;
                int[] h0Cards = ctrl.GetSeatCardsCopy(seat, 0);
                int h0Count = ctrl.SeatHandCardCounts[seat * BlackjackRulesEngine.MAX_HANDS];
                bool isBj = BlackjackRulesEngine.IsNaturalBlackjack(h0Cards, 0, h0Count, false, ctrl.GetActiveRules());
                InsuranceYesLabel.text = isBj ? "Even Money" : "Insurance";
            }

            if (PhaseStatusLabel != null)
            {
                if (isCutPhase) PhaseStatusLabel.text = isMyCut ? "Cut the Deck to Start" : "Waiting for Deck Cut...";
                else if (isEarlySurrenderPhase) PhaseStatusLabel.text = "Early Surrender?";
                else if (isInsurancePhase) PhaseStatusLabel.text = "Dealer Ace: Insurance?";
                else if (phase == Controller.PHASE_PLAYER_TURNS)
                {
                    if (PlayerController.myTurn)
                    {
                        PhaseStatusLabel.text = "Hand " + (PlayerController.GetCurrentHandIndex() + 1).ToString() + "/" + PlayerController.GetActiveHandCount().ToString() + " Turn";
                    }
                    else
                    {
                        PhaseStatusLabel.text = "Waiting...";
                    }
                }
                else if (phase == Controller.PHASE_DEALER_TURN) PhaseStatusLabel.text = "Dealer Playing...";
                else PhaseStatusLabel.text = "";
            }

            if (HandsSummaryLabel != null)
            {
                int seat = PlayerController.PlayerNum;
                int activeHands = PlayerController.GetActiveHandCount();
                int curHand = PlayerController.GetCurrentHandIndex();
                string summary = "";
                for (int h = 0; h < activeHands; h++)
                {
                    int slot = seat * BlackjackRulesEngine.MAX_HANDS + h;
                    int[] cards = ctrl.GetSeatCardsCopy(seat, h);
                    int count = ctrl.SeatHandCardCounts[slot];
                    int total = BlackjackRulesEngine.EvaluateHandTotal(cards, 0, count);
                    int flags = ctrl.SeatHandFlags[slot];

                    if (h > 0) summary += " | ";
                    string marker = (ctrl.RoundPhase == Controller.PHASE_PLAYER_TURNS && h == curHand && PlayerController.myTurn) ? "*" : "";
                    string state = "";
                    if ((flags & Controller.HAND_FLAG_SURRENDERED) != 0) state = " SURR";
                    else if (total > 21) state = " BUST";
                    else if ((flags & Controller.HAND_FLAG_DOUBLED) != 0) state = " 2x";

                    summary += marker + "H" + (h + 1).ToString() + ":" + total.ToString() + state;
                }
                HandsSummaryLabel.text = summary;
            }
        }
    }
}
