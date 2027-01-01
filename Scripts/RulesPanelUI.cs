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
using VRC.SDKBase;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RulesPanelUI : UdonSharpBehaviour
    {
        public BlackjackRulesManager RulesManager;
        public Controller GameController;
        public DeckManager Deck;

        [Header("Header & Presets")]
        public TextMeshProUGUI ActivePresetLabel;
        public TextMeshProUGUI SummaryLabel;
        public TextMeshProUGUI ShoeStatusLabel;
        public TextMeshProUGUI SelectedPresetLabel;
        public TextMeshProUGUI StatusMessageLabel;
        public TMP_InputField PresetNameInput;
        public Button SavePresetButton;
        public Button LoadPresetButton;
        public Button DeletePresetButton;
        public Button ClassicPresetButton;
        public Button VegasPresetButton;

        [Header("Rule Value Labels")]
        public TextMeshProUGUI Soft17Value;
        public TextMeshProUGUI ResplitAcesValue;
        public TextMeshProUGUI DoubleSplitAcesValue;
        public TextMeshProUGUI HitSplitAcesValue;
        public TextMeshProUGUI SurrenderValue;
        public TextMeshProUGUI BlackjackPayoutValue;
        public TextMeshProUGUI SuitedBlackjackValue;
        public TextMeshProUGUI DoubleAfterSplitValue;
        public TextMeshProUGUI DoubleRestrictionValue;
        public TextMeshProUGUI MaxSplitHandsValue;
        public TextMeshProUGUI SplitMatchValue;
        public TextMeshProUGUI DealerPeekValue;
        public TextMeshProUGUI InsuranceValue;
        public TextMeshProUGUI FiveCardCharlieValue;
        public TextMeshProUGUI Split21IsBjValue;
        public TextMeshProUGUI SurrenderAfterSplitValue;
        public TextMeshProUGUI SurrenderVsAceValue;
        public TextMeshProUGUI DeckCountValue;
        public TextMeshProUGUI PenetrationValue;

        [Header("Rule Action Buttons (disabled for non-owner or active hand)")]
        public Button[] RuleButtons;

        [Header("Visibility Toggle (Local)")]
        public GameObject PanelContentRoot;
        public TextMeshProUGUI ToggleButtonLabel;
        public CanvasGroup ToggleButtonCanvasGroup;

        private const float HIDDEN_TOGGLE_ALPHA = 0.05f;

        // Strictly local to each player; default OFF.
        private bool _visible = false;
        private float _nextRefreshTime = 0f;

        private void Start()
        {
            gameObject.layer = 0;
            if (PanelContentRoot != null) PanelContentRoot.layer = 0;
            if (ToggleButtonLabel != null)
            {
                ToggleButtonLabel.gameObject.layer = 0;
                if (ToggleButtonLabel.transform.parent != null)
                {
                    ToggleButtonLabel.transform.parent.gameObject.layer = 0;
                }
            }
            BoxCollider bc = GetComponent<BoxCollider>();
            if (bc != null) bc.isTrigger = true;
            ApplyVisibility();
            if (_visible) RefreshView();
        }

        private void Update()
        {
            if (!_visible) return;
            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + 0.25f;
                RefreshView();
            }
        }

        public void _ToggleVisibility()
        {
            _visible = !_visible;
            ApplyVisibility();
            if (_visible)
            {
                RefreshView();
            }
        }

        private void ApplyVisibility()
        {
            if (PanelContentRoot != null)
            {
                PanelContentRoot.SetActive(_visible);
            }
            if (ToggleButtonLabel != null)
            {
                ToggleButtonLabel.text = _visible ? "HIDE RULES PANEL" : "SHOW RULES PANEL";
            }
            ApplyToggleButtonAlpha(_visible);
        }

        private void ApplyToggleButtonAlpha(bool isShown)
        {
            float alpha = isShown ? 1f : HIDDEN_TOGGLE_ALPHA;
            if (ToggleButtonCanvasGroup != null)
            {
                ToggleButtonCanvasGroup.alpha = alpha;
                return;
            }
            if (ToggleButtonLabel != null)
            {
                Color tc = ToggleButtonLabel.color;
                tc.a = alpha;
                ToggleButtonLabel.color = tc;

                Transform parent = ToggleButtonLabel.transform.parent;
                if (parent != null)
                {
                    Image bg = parent.GetComponent<Image>();
                    if (bg != null)
                    {
                        Color bc = bg.color;
                        bc.a = alpha;
                        bg.color = bc;
                    }
                }
            }
        }

        public void RefreshView()
        {
            if (RulesManager == null) return;
            int[] rules = RulesManager.GetRules();

            bool isOwner = GameController == null || Networking.IsOwner(GameController.gameObject);
            bool inHand = GameController != null && (GameController.localGameActive || GameController.GameActive);
            bool settingsAllowed = GameController == null || GameController.CanChangeSettings;
            bool canEdit = isOwner && !inHand && settingsAllowed;

            if (ActivePresetLabel != null)
            {
                ActivePresetLabel.text = "Active: " + RulesManager.ActivePresetName;
            }
            if (SummaryLabel != null)
            {
                SummaryLabel.text = BlackjackRuleConfig.DescribeRulesShort(rules);
            }
            if (ShoeStatusLabel != null && Deck != null)
            {
                int rem = Deck.GetCardsRemaining();
                int tot = Deck.GetTotalShoeCards();
                string shoeInfo = "Shoe: " + rem.ToString() + "/" + tot.ToString();
                if (Deck.ShoeNeedsCut) shoeInfo += " (Needs Cut)";
                else if (Deck.ShoeWasBurned) shoeInfo += " (Burned 1)";
                ShoeStatusLabel.text = shoeInfo;
            }

            if (SelectedPresetLabel != null)
            {
                SelectedPresetLabel.text = RulesManager.GetSelectedPresetName();
            }
            if (StatusMessageLabel != null)
            {
                StatusMessageLabel.text = RulesManager.GetStatusMessage();
            }

            if (Soft17Value != null)
                Soft17Value.text = rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0 ? "H17 (Hit)" : "S17 (Stand)";
            if (ResplitAcesValue != null)
                ResplitAcesValue.text = rules[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] != 0 ? "ON" : "OFF";
            if (DoubleSplitAcesValue != null)
                DoubleSplitAcesValue.text = rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] != 0 ? "ON" : "OFF";
            if (HitSplitAcesValue != null)
                HitSplitAcesValue.text = rules[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES] != 0 ? "ON" : "OFF";

            if (SurrenderValue != null)
            {
                int s = rules[BlackjackRuleConfig.RULE_SURRENDER];
                if (s == BlackjackRuleConfig.SURRENDER_NONE) SurrenderValue.text = "None";
                else if (s == BlackjackRuleConfig.SURRENDER_LATE) SurrenderValue.text = "Late";
                else SurrenderValue.text = "Early";
            }

            if (BlackjackPayoutValue != null)
            {
                BlackjackPayoutValue.text = rules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] == BlackjackRuleConfig.BJ_PAYOUT_2_TO_1 ? "2:1" : "3:2";
            }
            if (SuitedBlackjackValue != null)
            {
                SuitedBlackjackValue.text = rules[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] != 0 ? "2:1" : "Normal";
            }
            if (DoubleAfterSplitValue != null)
            {
                DoubleAfterSplitValue.text = rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0 ? "ON" : "OFF";
            }
            if (DoubleRestrictionValue != null)
            {
                int d = rules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION];
                if (d == BlackjackRuleConfig.DOUBLE_ANY_TWO) DoubleRestrictionValue.text = "Any 2";
                else if (d == BlackjackRuleConfig.DOUBLE_9_10_11) DoubleRestrictionValue.text = "9/10/11";
                else if (d == BlackjackRuleConfig.DOUBLE_10_11) DoubleRestrictionValue.text = "10/11";
                else DoubleRestrictionValue.text = "Any #";
            }
            if (MaxSplitHandsValue != null)
            {
                MaxSplitHandsValue.text = rules[BlackjackRuleConfig.RULE_MAX_SPLIT_HANDS].ToString() + " Hands";
            }
            if (SplitMatchValue != null)
            {
                SplitMatchValue.text = rules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] != 0 ? "Exact Rank" : "Any 10-Val";
            }
            if (DealerPeekValue != null)
            {
                int p = rules[BlackjackRuleConfig.RULE_DEALER_PEEK];
                if (p == BlackjackRuleConfig.PEEK_AMERICAN) DealerPeekValue.text = "American Peek";
                else if (p == BlackjackRuleConfig.PEEK_ENHC) DealerPeekValue.text = "ENHC";
                else DealerPeekValue.text = "ENHC (OBO)";
            }
            if (InsuranceValue != null)
            {
                InsuranceValue.text = rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] != 0 ? "ON" : "OFF";
            }
            if (FiveCardCharlieValue != null)
            {
                FiveCardCharlieValue.text = rules[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] != 0 ? "ON" : "OFF";
            }
            if (Split21IsBjValue != null)
            {
                Split21IsBjValue.text = rules[BlackjackRuleConfig.RULE_SPLIT_21_IS_BLACKJACK] != 0 ? "Natural BJ" : "21 Only";
            }
            if (SurrenderAfterSplitValue != null)
            {
                SurrenderAfterSplitValue.text = rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] != 0 ? "ON" : "OFF";
            }
            if (SurrenderVsAceValue != null)
            {
                SurrenderVsAceValue.text = rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_VS_ACE] != 0 ? "ON" : "OFF";
            }
            if (DeckCountValue != null)
            {
                DeckCountValue.text = rules[BlackjackRuleConfig.RULE_DECK_COUNT].ToString() + " Decks";
            }
            if (PenetrationValue != null)
            {
                PenetrationValue.text = rules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT].ToString() + "%";
            }

            if (RuleButtons != null)
            {
                for (int i = 0; i < RuleButtons.Length; i++)
                {
                    if (RuleButtons[i] != null) RuleButtons[i].interactable = canEdit;
                }
            }

            if (ClassicPresetButton != null) ClassicPresetButton.interactable = canEdit;
            if (VegasPresetButton != null) VegasPresetButton.interactable = canEdit;
            if (LoadPresetButton != null) LoadPresetButton.interactable = canEdit;
            if (SavePresetButton != null) SavePresetButton.interactable = true; // Saving personal presets is always allowed
            if (DeletePresetButton != null)
            {
                DeletePresetButton.interactable = RulesManager.GetSelectedPresetIndex() >= 2;
            }
        }
    }
}
