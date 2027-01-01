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
        public Button NextHandButton;
        public Button HitNormalButton;
        public Button HitSplitButton;
        public Button StandButton;
        public Button SplitButton;
        public Button DoubleButton;
        public Button SurrenderButton;
        public Button EarlySurrenderButton;
        public Button DeclineEarlySurrenderButton;
        public Button InsuranceYesButton;
        public Button InsuranceNoButton;

        public TextMeshProUGUI InsuranceYesLabel;
        public TextMeshProUGUI PhaseStatusLabel;
        public TextMeshProUGUI HandsSummaryLabel;

        private const float BLINK_DURATION = 1.0f;
        private const float BLINK_HALF_PERIOD = 0.167f;

        private float _nextRefresh = 0f;
        private bool _blinkActive = false;
        private float _blinkStartTime = 0f;
        private float _blinkEndTime = 0f;
        private bool _blinkPreTurn = false;
        private Button _blinkBtnA;
        private Button _blinkBtnB;
        private Color _blinkColorA = Color.white;
        private Color _blinkColorB = Color.white;

        private void Start()
        {
            RefreshView();
        }

        private void Update()
        {
            if (_blinkActive)
            {
                float now = Time.unscaledTime;
                if (now >= _blinkEndTime)
                {
                    ClearBlink();
                    RefreshView();
                }
                else
                {
                    bool flashOn = Mathf.FloorToInt((now - _blinkStartTime) / BLINK_HALF_PERIOD) % 2 == 0;
                    ApplyButtonColor(_blinkBtnA, flashOn ? _blinkColorA : Color.white);
                    ApplyButtonColor(_blinkBtnB, flashOn ? _blinkColorB : Color.white);
                }
            }

            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.1f;
                RefreshView();
            }
        }

        public bool IsBlinking()
        {
            return _blinkActive && Time.unscaledTime < _blinkEndTime;
        }

        public void ClearBlink()
        {
            ApplyButtonColor(_blinkBtnA, Color.white);
            ApplyButtonColor(_blinkBtnB, Color.white);
            _blinkBtnA = null;
            _blinkBtnB = null;
            _blinkActive = false;
            _blinkPreTurn = false;
        }

        public void TriggerStrategyFeedback(int chosenAction, int bestAction, bool wasSplitHand, bool isEarlySurrenderPhase)
        {
            ClearBlink();

            Color green = new Color(0.2f, 1f, 0.35f, 1f);
            Color red = new Color(1f, 0.2f, 0.2f, 1f);
            Color blue = new Color(0.2f, 0.55f, 1f, 1f);

            Button chosenBtn = GetButtonForAction(chosenAction, wasSplitHand, isEarlySurrenderPhase);
            Button bestBtn = GetButtonForAction(bestAction, wasSplitHand, isEarlySurrenderPhase);

            if (chosenAction == bestAction)
            {
                _blinkBtnA = chosenBtn;
                _blinkColorA = green;
                _blinkBtnB = null;
            }
            else
            {
                _blinkBtnA = chosenBtn;
                _blinkColorA = red;
                _blinkBtnB = bestBtn;
                _blinkColorB = blue;
            }

            if (_blinkBtnA == null && _blinkBtnB == null) return;

            _blinkPreTurn = isEarlySurrenderPhase
                || chosenAction == Controller.ACTION_INSURANCE_YES
                || chosenAction == Controller.ACTION_INSURANCE_NO
                || bestAction == Controller.ACTION_INSURANCE_YES
                || bestAction == Controller.ACTION_INSURANCE_NO;

            _blinkStartTime = Time.unscaledTime;
            _blinkEndTime = _blinkStartTime + BLINK_DURATION;
            _blinkActive = true;

            ApplyButtonColor(_blinkBtnA, _blinkColorA);
            ApplyButtonColor(_blinkBtnB, _blinkColorB);
            RefreshView();
        }

        private Button GetButtonForAction(int action, bool wasSplitHand, bool isEarlySurrenderPhase)
        {
            if (action == Controller.ACTION_HIT)
            {
                return (wasSplitHand && HitSplitButton != null) ? HitSplitButton : HitNormalButton;
            }
            if (action == Controller.ACTION_STAND) return StandButton;
            if (action == Controller.ACTION_DOUBLE) return DoubleButton;
            if (action == Controller.ACTION_SPLIT) return SplitButton;
            if (action == Controller.ACTION_SURRENDER)
            {
                return isEarlySurrenderPhase ? EarlySurrenderButton : SurrenderButton;
            }
            if (action == Controller.ACTION_EARLY_SURRENDER_DECLINE) return DeclineEarlySurrenderButton;
            if (action == Controller.ACTION_INSURANCE_YES) return InsuranceYesButton;
            if (action == Controller.ACTION_INSURANCE_NO) return InsuranceNoButton;
            return null;
        }

        private void ApplyButtonColor(Button btn, Color color)
        {
            if (btn == null || btn.targetGraphic == null) return;
            btn.targetGraphic.color = color;
        }

        private bool IsButtonBlinking(Button btn)
        {
            return btn != null && IsBlinking() && (btn == _blinkBtnA || btn == _blinkBtnB);
        }

        public void RefreshView()
        {
            if (PlayerController == null || PlayerController.BlackjackController == null) return;

            Controller ctrl = PlayerController.BlackjackController;
            int lang = ctrl.GetLocalLanguage();
            SetBtnText(NextHandButton, "NEXT HAND", lang);
            SetBtnText(HitNormalButton, "Hit Me", lang);
            SetBtnText(StandButton, "Stand", lang);
            SetBtnText(DoubleButton, "Double", lang);
            SetBtnText(SplitButton, "Split", lang);
            SetBtnText(SurrenderButton, "Surrender", lang);
            SetBtnText(EarlySurrenderButton, "Surrender", lang);
            SetBtnText(DeclineEarlySurrenderButton, "Play Hand", lang);
            SetBtnText(InsuranceNoButton, "No Ins", lang);
            bool isRunning = Running || PlayerController.Running;
            bool phaseCanStartNext = ctrl.RoundPhase == Controller.PHASE_IDLE || ctrl.RoundPhase == Controller.PHASE_SETTLEMENT;
            bool showNextHand = isRunning && PlayerController.isOwner && !ctrl.localGameActive && !ctrl.GameActive && phaseCanStartNext;
            if (NextHandButton != null)
            {
                NextHandButton.gameObject.SetActive(showNextHand);
                NextHandButton.interactable = showNextHand;
            }

            bool isLocalActive = isRunning && PlayerController.isOwner && ctrl.localGameActive;
            bool blinking = IsBlinking();
            if (PanelRoot != null && PanelRoot != gameObject)
            {
                PanelRoot.SetActive(isLocalActive || blinking);
            }
            if (!isLocalActive && !blinking)
            {
                if (PreTurnRoot != null) PreTurnRoot.SetActive(false);
                if (HitNormalButton != null) HitNormalButton.gameObject.SetActive(false);
                if (HitSplitButton != null) HitSplitButton.gameObject.SetActive(false);
                if (StandButton != null) StandButton.gameObject.SetActive(false);
                if (DoubleButton != null) DoubleButton.gameObject.SetActive(false);
                if (SplitButton != null) SplitButton.gameObject.SetActive(false);
                if (SurrenderButton != null) SurrenderButton.gameObject.SetActive(false);
                if (EarlySurrenderButton != null) EarlySurrenderButton.gameObject.SetActive(false);
                if (DeclineEarlySurrenderButton != null) DeclineEarlySurrenderButton.gameObject.SetActive(false);
                if (InsuranceYesButton != null) InsuranceYesButton.gameObject.SetActive(false);
                if (InsuranceNoButton != null) InsuranceNoButton.gameObject.SetActive(false);
                if (PhaseStatusLabel != null) PhaseStatusLabel.text = "";
                if (HandsSummaryLabel != null) HandsSummaryLabel.text = "";
                return;
            }

            bool awaitingAck = PlayerController.HasUnacknowledgedAction();
            int phase = ctrl.RoundPhase;
            bool isCutPhase = phase == Controller.PHASE_CUT_DECK;
            bool isMyCut = isCutPhase && ctrl.CutterSeatIndex == PlayerController.PlayerNum;
            bool isPlayerTurn = phase == Controller.PHASE_PLAYER_TURNS && PlayerController.myTurn;
            bool isEarlySurrenderPhase = phase == Controller.PHASE_EARLY_SURRENDER;
            bool isInsurancePhase = phase == Controller.PHASE_INSURANCE;

            bool canHit = PlayerController.CanHitCurrentHand();
            bool canDouble = PlayerController.CanDoubleCurrentHand();
            bool canSplit = PlayerController.CanSplitCurrentHand();
            bool canSurr = PlayerController.CanSurrenderCurrentHand();
            bool canDeclineEarly = PlayerController.CanDeclineEarlySurrender();
            bool canInsDecision = PlayerController.CanDecideInsurance();
            bool canBuyIns = PlayerController.CanBuyInsurance();

            if (HitNormalButton != null)
            {
                bool showHit = (isPlayerTurn && canHit) || IsButtonBlinking(HitNormalButton);
                HitNormalButton.gameObject.SetActive(showHit);
                HitNormalButton.interactable = isPlayerTurn && canHit && !awaitingAck;
            }

            if (HitSplitButton != null)
            {
                HitSplitButton.gameObject.SetActive(false);
            }

            if (StandButton != null)
            {
                bool showStand = isPlayerTurn || IsButtonBlinking(StandButton);
                StandButton.gameObject.SetActive(showStand);
                StandButton.interactable = isPlayerTurn && !awaitingAck;
            }

            if (DoubleButton != null)
            {
                bool showDouble = (isPlayerTurn && canDouble) || IsButtonBlinking(DoubleButton);
                DoubleButton.gameObject.SetActive(showDouble);
                DoubleButton.interactable = isPlayerTurn && canDouble && !awaitingAck;
            }

            if (SplitButton != null)
            {
                bool showSplit = (isPlayerTurn && canSplit) || IsButtonBlinking(SplitButton);
                SplitButton.gameObject.SetActive(showSplit);
                SplitButton.interactable = isPlayerTurn && canSplit && !awaitingAck;
            }

            if (SurrenderButton != null)
            {
                bool showLateSurr = (isPlayerTurn && canSurr) || IsButtonBlinking(SurrenderButton);
                SurrenderButton.gameObject.SetActive(showLateSurr);
                SurrenderButton.interactable = isPlayerTurn && canSurr && !awaitingAck;
            }

            if (PreTurnRoot != null)
            {
                PreTurnRoot.SetActive(isEarlySurrenderPhase || isInsurancePhase || (blinking && _blinkPreTurn));
            }

            if (EarlySurrenderButton != null)
            {
                bool showEarlySurr = (isEarlySurrenderPhase && canSurr) || IsButtonBlinking(EarlySurrenderButton);
                EarlySurrenderButton.gameObject.SetActive(showEarlySurr);
                EarlySurrenderButton.interactable = isEarlySurrenderPhase && canSurr && !awaitingAck;
            }

            if (DeclineEarlySurrenderButton != null)
            {
                bool showDecline = (isEarlySurrenderPhase && canDeclineEarly) || IsButtonBlinking(DeclineEarlySurrenderButton);
                DeclineEarlySurrenderButton.gameObject.SetActive(showDecline);
                DeclineEarlySurrenderButton.interactable = isEarlySurrenderPhase && canDeclineEarly && !awaitingAck;
            }

            if (InsuranceYesButton != null)
            {
                bool showBuyIns = (isInsurancePhase && canBuyIns) || IsButtonBlinking(InsuranceYesButton);
                InsuranceYesButton.gameObject.SetActive(showBuyIns);
                InsuranceYesButton.interactable = isInsurancePhase && canBuyIns && !awaitingAck;
            }
            if (InsuranceNoButton != null)
            {
                bool showNoIns = (isInsurancePhase && canInsDecision) || IsButtonBlinking(InsuranceNoButton);
                InsuranceNoButton.gameObject.SetActive(showNoIns);
                InsuranceNoButton.interactable = isInsurancePhase && canInsDecision && !awaitingAck;
            }

            if (InsuranceYesLabel != null && canInsDecision)
            {
                int seat = PlayerController.PlayerNum;
                int[] h0Cards = ctrl.GetSeatCardsCopy(seat, 0);
                int h0Count = ctrl.SeatHandCardCounts[seat * BlackjackRulesEngine.MAX_HANDS];
                bool isBj = BlackjackRulesEngine.IsNaturalBlackjack(h0Cards, 0, h0Count, false, ctrl.GetActiveRules());
                InsuranceYesLabel.text = BlackjackLocalization.TranslateStaticText(isBj ? "Even Money" : "Insurance", lang);
            }

            if (PhaseStatusLabel != null)
            {
                string notice = ctrl.GetLocalNotice();
                if (!string.IsNullOrEmpty(notice))
                {
                    PhaseStatusLabel.text = notice;
                }
                else
                {
                    PhaseStatusLabel.text = BlackjackLocalization.FormatPhaseStatus(
                        phase, isMyCut, PlayerController.myTurn,
                        PlayerController.GetCurrentHandIndex(), PlayerController.GetActiveHandCount(), lang);
                }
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

        private void SetBtnText(Button btn, string englishKey, int lang)
        {
            if (btn == null) return;
            TextMeshProUGUI tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.text = BlackjackLocalization.TranslateStaticText(englishKey, lang);
            }
        }
    }
}
