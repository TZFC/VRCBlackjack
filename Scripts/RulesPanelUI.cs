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
        public TextMeshProUGUI ThinkingTimeoutValue;

        [Header("Localized Static Labels (Optional)")]
        public TextMeshProUGUI[] StaticLabels;
        public string[] StaticLabelKeys;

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
        private int _lastLang = -1;

        private int GetLang()
        {
            if (GameController != null) return GameController.GetLocalLanguage();
            if (RulesManager != null && RulesManager.GameController != null) return RulesManager.GameController.GetLocalLanguage();
            return BlackjackLocalization.LANG_EN;
        }

        private void ApplyStaticLabels(int lang)
        {
            if (StaticLabels != null && StaticLabelKeys != null)
            {
                int count = StaticLabels.Length < StaticLabelKeys.Length ? StaticLabels.Length : StaticLabelKeys.Length;
                for (int i = 0; i < count; i++)
                {
                    if (StaticLabels[i] != null)
                    {
                        StaticLabels[i].text = BlackjackLocalization.TranslateStaticText(StaticLabelKeys[i], lang);
                    }
                }
            }
        }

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
            int lang = GetLang();
            if (lang != _lastLang)
            {
                _lastLang = lang;
                ApplyVisibility();
                if (_visible) RefreshView();
            }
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
                int lang = GetLang();
                ToggleButtonLabel.text = BlackjackLocalization.TranslateStaticText(
                    _visible ? "HIDE RULES PANEL" : "SHOW RULES PANEL", lang);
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
            int lang = GetLang();
            _lastLang = lang;
            ApplyStaticLabels(lang);

            bool isOwner = GameController == null || Networking.IsOwner(GameController.gameObject);
            bool inHand = GameController != null && (GameController.localGameActive || GameController.GameActive);
            bool settingsAllowed = GameController == null || GameController.CanChangeSettings;
            bool canEdit = isOwner && !inHand && settingsAllowed;

            if (ActivePresetLabel != null)
            {
                ActivePresetLabel.text = BlackjackLocalization.FormatActivePreset(RulesManager.ActivePresetName, lang);
            }
            if (SummaryLabel != null)
            {
                SummaryLabel.text = BlackjackRuleConfig.DescribeRulesShort(rules);
            }
            if (ShoeStatusLabel != null && Deck != null)
            {
                ShoeStatusLabel.text = BlackjackLocalization.FormatShoeStatus(
                    Deck.GetCardsRemaining(), Deck.GetTotalShoeCards(), Deck.ShoeNeedsCut, Deck.ShoeWasBurned, lang);
            }

            if (SelectedPresetLabel != null)
            {
                SelectedPresetLabel.text = BlackjackLocalization.FormatPresetDisplayName(RulesManager.GetSelectedPresetName(), lang);
            }
            if (StatusMessageLabel != null)
            {
                StatusMessageLabel.text = RulesManager.GetStatusMessage();
            }

            if (Soft17Value != null)
                Soft17Value.text = BlackjackLocalization.FormatSoft17(rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0, lang);
            if (ResplitAcesValue != null)
                ResplitAcesValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] != 0, lang);
            if (DoubleSplitAcesValue != null)
                DoubleSplitAcesValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] != 0, lang);
            if (HitSplitAcesValue != null)
                HitSplitAcesValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES] != 0, lang);
            if (SurrenderValue != null)
                SurrenderValue.text = BlackjackLocalization.FormatSurrender(rules[BlackjackRuleConfig.RULE_SURRENDER], lang);
            if (BlackjackPayoutValue != null)
                BlackjackPayoutValue.text = rules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] == BlackjackRuleConfig.BJ_PAYOUT_2_TO_1 ? "2:1" : "3:2";
            if (SuitedBlackjackValue != null)
                SuitedBlackjackValue.text = BlackjackLocalization.FormatSuitedBj(rules[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] != 0, lang);
            if (DoubleAfterSplitValue != null)
                DoubleAfterSplitValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0, lang);
            if (DoubleRestrictionValue != null)
                DoubleRestrictionValue.text = BlackjackLocalization.FormatDoubleRestriction(rules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION], lang);
            if (MaxSplitHandsValue != null)
                MaxSplitHandsValue.text = BlackjackLocalization.FormatMaxSplitHands(rules[BlackjackRuleConfig.RULE_MAX_SPLIT_HANDS], lang);
            if (SplitMatchValue != null)
                SplitMatchValue.text = BlackjackLocalization.FormatSplitMatch(rules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] != 0, lang);
            if (DealerPeekValue != null)
                DealerPeekValue.text = BlackjackLocalization.FormatDealerPeek(rules[BlackjackRuleConfig.RULE_DEALER_PEEK], lang);
            if (InsuranceValue != null)
                InsuranceValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] != 0, lang);
            if (FiveCardCharlieValue != null)
                FiveCardCharlieValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] != 0, lang);
            if (Split21IsBjValue != null)
                Split21IsBjValue.text = BlackjackLocalization.FormatSplit21(rules[BlackjackRuleConfig.RULE_SPLIT_21_IS_BLACKJACK] != 0, lang);
            if (SurrenderAfterSplitValue != null)
                SurrenderAfterSplitValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] != 0, lang);
            if (SurrenderVsAceValue != null)
                SurrenderVsAceValue.text = BlackjackLocalization.FormatOnOff(rules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_VS_ACE] != 0, lang);
            if (DeckCountValue != null)
                DeckCountValue.text = BlackjackLocalization.FormatDeckCount(rules[BlackjackRuleConfig.RULE_DECK_COUNT], lang);
            if (PenetrationValue != null)
                PenetrationValue.text = rules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT].ToString() + "%";
            if (ThinkingTimeoutValue != null)
            {
                int secs = rules.Length > BlackjackRuleConfig.RULE_THINKING_TIMEOUT
                    ? rules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT]
                    : (int)BlackjackRuleConfig.DEFAULT_PLAYER_TURN_TIMEOUT_SECONDS;
                ThinkingTimeoutValue.text = BlackjackLocalization.FormatTimeout(secs, lang);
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
