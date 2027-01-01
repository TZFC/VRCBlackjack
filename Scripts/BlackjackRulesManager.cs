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
#if VRC_ENABLE_PLAYER_PERSISTENCE
using VRC.SDK3.Persistence;
#endif

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class BlackjackRulesManager : UdonSharpBehaviour
    {
        private const string PLAYERDATA_PRESETS_KEY = "vrcbj_rule_presets_v1";

        public Controller GameController;
        public DeckManager Deck;
        public RulesPanelUI RulesUI;

        [UdonSynced] public int[] ActiveRules;
        [UdonSynced] public string ActivePresetName = BlackjackRuleConfig.PRESET_CLASSIC_NAME;

        private string _customPresetsBlob = "";
        private string[] _presetNames;
        private int _selectedPresetIndex = 0;
        private string _statusKey = BlackjackLocalization.STATUS_NONE;
        private string _statusParam = "";
        private bool _initialized = false;

        private void Start()
        {
            EnsureInitialized();
            RefreshPresetList();
            RefreshUI();
        }

        public void EnsureInitialized()
        {
            if (_initialized && ActiveRules != null && ActiveRules.Length == BlackjackRuleConfig.RULE_COUNT)
            {
                return;
            }

            if (ActiveRules == null || ActiveRules.Length != BlackjackRuleConfig.RULE_COUNT)
            {
                ActiveRules = BlackjackRuleConfig.CreateClassicRules();
                if (Deck != null)
                {
                    ActiveRules[BlackjackRuleConfig.RULE_DECK_COUNT] = BlackjackShoe.ClampDeckCount(Deck.NumberOfDecks);
                }
                ActivePresetName = BlackjackRuleConfig.PRESET_CLASSIC_NAME;
            }
            else
            {
                ActiveRules = BlackjackRuleConfig.SanitizeRules(ActiveRules);
            }

            if (string.IsNullOrEmpty(ActivePresetName))
            {
                ActivePresetName = BlackjackRuleConfig.PRESET_CLASSIC_NAME;
            }

            SyncDeckSettings();
            _initialized = true;
        }

        public int[] GetRules()
        {
            EnsureInitialized();
            return ActiveRules;
        }

        public int GetRule(int ruleIndex)
        {
            EnsureInitialized();
            if (ruleIndex < 0 || ruleIndex >= BlackjackRuleConfig.RULE_COUNT) return 0;
            return ActiveRules[ruleIndex];
        }

        private bool CanModifyRules()
        {
            EnsureInitialized();
            if (GameController == null) return true;
            if (!GameController.CanChangeSettings)
            {
                SetStatusKey(BlackjackLocalization.STATUS_SETTINGS_LOCKED, "");
                return false;
            }
            if (!Networking.IsOwner(GameController.gameObject))
            {
                SetStatusKey(BlackjackLocalization.STATUS_TAKE_OWNERSHIP, "");
                return false;
            }
            if (GameController.localGameActive || GameController.GameActive)
            {
                SetStatusKey(BlackjackLocalization.STATUS_FINISH_HAND, "");
                return false;
            }
            return true;
        }

        private void CommitRuleChange(string presetLabel)
        {
            ActiveRules = BlackjackRuleConfig.SanitizeRules(ActiveRules);

            if (!string.IsNullOrEmpty(presetLabel))
            {
                ActivePresetName = presetLabel;
            }
            else
            {
                ActivePresetName = DetectMatchingPresetName();
            }

            SyncDeckSettings();

            if (Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }

            RefreshUI();
        }

        private string DetectMatchingPresetName()
        {
            if (BlackjackRuleConfig.RulesEqual(ActiveRules, BlackjackRuleConfig.CreateClassicRules()))
            {
                return BlackjackRuleConfig.PRESET_CLASSIC_NAME;
            }
            if (BlackjackRuleConfig.RulesEqual(ActiveRules, BlackjackRuleConfig.CreateVegasRules()))
            {
                return BlackjackRuleConfig.PRESET_VEGAS_NAME;
            }

            string[] names = BlackjackRuleConfig.ParsePresetStoreNames(_customPresetsBlob);
            string[] rules = BlackjackRuleConfig.ParsePresetStoreRuleStrings(_customPresetsBlob);
            for (int i = 0; i < names.Length; i++)
            {
                if (BlackjackRuleConfig.RulesEqual(ActiveRules, BlackjackRuleConfig.DeserializeRules(rules[i])))
                {
                    return names[i];
                }
            }

            return "Custom";
        }

        private void SyncDeckSettings()
        {
            if (Deck == null || ActiveRules == null) return;
            Deck.ApplyRuleSettings(
                ActiveRules[BlackjackRuleConfig.RULE_DECK_COUNT],
                ActiveRules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT]
            );
        }

        public void OnDeckCountChangedFromExternal(int newDeckCount)
        {
            EnsureInitialized();
            ActiveRules[BlackjackRuleConfig.RULE_DECK_COUNT] = BlackjackShoe.ClampDeckCount(newDeckCount);
            ActiveRules = BlackjackRuleConfig.SanitizeRules(ActiveRules);
            ActivePresetName = DetectMatchingPresetName();
            if (Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }
            RefreshUI();
        }

        #region Individual Rule Toggles / Cycles (19 Rules)

        public void _ToggleDealerSoft17()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] = ActiveRules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleResplitAces()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] = ActiveRules[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleDoubleAfterSplitAces()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] = ActiveRules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleHitAfterSplitAces()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES] = ActiveRules[BlackjackRuleConfig.RULE_ALLOW_HIT_AFTER_SPLIT_ACES] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _CycleSurrender()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_SURRENDER] = (ActiveRules[BlackjackRuleConfig.RULE_SURRENDER] + 1) % 3;
            CommitRuleChange("");
        }

        public void _CycleBlackjackPayout()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] = ActiveRules[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleSuitedBlackjack2To1()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] = ActiveRules[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleDoubleAfterSplit()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] = ActiveRules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _CycleDoubleRestriction()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION] = (ActiveRules[BlackjackRuleConfig.RULE_DOUBLE_RESTRICTION] + 1) % 4;
            CommitRuleChange("");
        }

        public void _CycleMaxSplitHands()
        {
            if (!CanModifyRules()) return;
            int next = ActiveRules[BlackjackRuleConfig.RULE_MAX_SPLIT_HANDS] + 1;
            if (next > 4) next = 2;
            ActiveRules[BlackjackRuleConfig.RULE_MAX_SPLIT_HANDS] = next;
            CommitRuleChange("");
        }

        public void _ToggleSplitExactRankOnly()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] = ActiveRules[BlackjackRuleConfig.RULE_SPLIT_EXACT_RANK_ONLY] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _CycleDealerPeek()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_DEALER_PEEK] = (ActiveRules[BlackjackRuleConfig.RULE_DEALER_PEEK] + 1) % 3;
            CommitRuleChange("");
        }

        public void _ToggleInsurance()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] = ActiveRules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleFiveCardCharlie()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] = ActiveRules[BlackjackRuleConfig.RULE_FIVE_CARD_CHARLIE] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleSplit21IsBlackjack()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_SPLIT_21_IS_BLACKJACK] = ActiveRules[BlackjackRuleConfig.RULE_SPLIT_21_IS_BLACKJACK] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleSurrenderAfterSplit()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] = ActiveRules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_AFTER_SPLIT] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _ToggleSurrenderVsAce()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_VS_ACE] = ActiveRules[BlackjackRuleConfig.RULE_ALLOW_SURRENDER_VS_ACE] == 0 ? 1 : 0;
            CommitRuleChange("");
        }

        public void _AddDeck()
        {
            if (!CanModifyRules()) return;
            int decks = ActiveRules[BlackjackRuleConfig.RULE_DECK_COUNT] + 1;
            if (decks > 8) decks = 8;
            ActiveRules[BlackjackRuleConfig.RULE_DECK_COUNT] = decks;
            CommitRuleChange("");
        }

        public void _SubtractDeck()
        {
            if (!CanModifyRules()) return;
            int decks = ActiveRules[BlackjackRuleConfig.RULE_DECK_COUNT] - 1;
            if (decks < 1) decks = 1;
            ActiveRules[BlackjackRuleConfig.RULE_DECK_COUNT] = decks;
            CommitRuleChange("");
        }

        public void _AddPenetration()
        {
            if (!CanModifyRules()) return;
            int pen = ActiveRules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT] + 5;
            if (pen > 90) pen = 90;
            ActiveRules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT] = pen;
            CommitRuleChange("");
        }

        public void _SubtractPenetration()
        {
            if (!CanModifyRules()) return;
            int pen = ActiveRules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT] - 5;
            if (pen < 50) pen = 50;
            ActiveRules[BlackjackRuleConfig.RULE_PENETRATION_PERCENT] = pen;
            CommitRuleChange("");
        }

        public void _CycleThinkingTimeout()
        {
            if (!CanModifyRules()) return;
            ActiveRules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT] =
                BlackjackRuleConfig.NextThinkingTimeout(ActiveRules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT]);
            CommitRuleChange("");
        }

        public void _AddThinkingTimeout()
        {
            if (!CanModifyRules()) return;
            int[] steps = BlackjackRuleConfig.GetThinkingTimeoutSteps();
            int cur = BlackjackRuleConfig.SanitizeThinkingTimeout(ActiveRules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT]);
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] == cur)
                {
                    ActiveRules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT] = i + 1 < steps.Length ? steps[i + 1] : steps[i];
                    break;
                }
            }
            CommitRuleChange("");
        }

        public void _SubtractThinkingTimeout()
        {
            if (!CanModifyRules()) return;
            int[] steps = BlackjackRuleConfig.GetThinkingTimeoutSteps();
            int cur = BlackjackRuleConfig.SanitizeThinkingTimeout(ActiveRules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT]);
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] == cur)
                {
                    ActiveRules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT] = i > 0 ? steps[i - 1] : steps[0];
                    break;
                }
            }
            CommitRuleChange("");
        }

        public void _ForceReshuffleShoe()
        {
            if (!CanModifyRules()) return;
            if (Deck != null)
            {
                Deck.ForceReshuffleShoe();
                SetStatusKey(BlackjackLocalization.STATUS_SHOE_RESHUFFLED, "");
            }
            RefreshUI();
        }

        #endregion

        #region Presets & Persistence

        public void _SelectClassicPreset()
        {
            if (!CanModifyRules()) return;
            ActiveRules = BlackjackRuleConfig.CreateClassicRules();
            _selectedPresetIndex = 0;
            SetStatusKey(BlackjackLocalization.STATUS_LOADED_CLASSIC, "");
            CommitRuleChange(BlackjackRuleConfig.PRESET_CLASSIC_NAME);
        }

        public void _SelectVegasPreset()
        {
            if (!CanModifyRules()) return;
            ActiveRules = BlackjackRuleConfig.CreateVegasRules();
            _selectedPresetIndex = 1;
            SetStatusKey(BlackjackLocalization.STATUS_LOADED_VEGAS, "");
            CommitRuleChange(BlackjackRuleConfig.PRESET_VEGAS_NAME);
        }

        public void _PrevPreset()
        {
            RefreshPresetList();
            if (_presetNames.Length <= 0) return;
            _selectedPresetIndex--;
            if (_selectedPresetIndex < 0) _selectedPresetIndex = _presetNames.Length - 1;
            RefreshUI();
        }

        public void _NextPreset()
        {
            RefreshPresetList();
            if (_presetNames.Length <= 0) return;
            _selectedPresetIndex = (_selectedPresetIndex + 1) % _presetNames.Length;
            RefreshUI();
        }

        public void _LoadSelectedPreset()
        {
            if (!CanModifyRules()) return;
            RefreshPresetList();
            if (_selectedPresetIndex < 0 || _selectedPresetIndex >= _presetNames.Length) return;

            ActiveRules = BlackjackRuleConfig.GetPresetRulesByIndex(_customPresetsBlob, _selectedPresetIndex);
            string presetName = _presetNames[_selectedPresetIndex];
            SetStatusKey(BlackjackLocalization.STATUS_LOADED_PRESET, presetName);
            CommitRuleChange(presetName);
        }

        public void _SaveCurrentAsPreset()
        {
            EnsureInitialized();
            string rawName = "";
            if (RulesUI != null && RulesUI.PresetNameInput != null)
            {
                rawName = RulesUI.PresetNameInput.text;
            }
            SaveCustomPreset(rawName);
        }

        public void SaveCustomPreset(string rawName)
        {
            EnsureInitialized();
            bool ok;
            string err;
            string nextBlob = BlackjackRuleConfig.UpsertCustomPreset(_customPresetsBlob, rawName, ActiveRules, out ok, out err);
            if (!ok)
            {
                SetStatus(err);
                RefreshUI();
                return;
            }

            _customPresetsBlob = nextBlob;
            SavePresetsToPlayerData();
            RefreshPresetList();

            string cleanName = BlackjackRuleConfig.SanitizePresetName(rawName);
            for (int i = 0; i < _presetNames.Length; i++)
            {
                if (_presetNames[i].ToLower() == cleanName.ToLower())
                {
                    _selectedPresetIndex = i;
                    break;
                }
            }

            if (Networking.IsOwner(gameObject) && (!GameController || (!GameController.localGameActive && !GameController.GameActive)))
            {
                ActivePresetName = cleanName;
                RequestSerialization();
            }

            SetStatusKey(BlackjackLocalization.STATUS_SAVED_PRESET, cleanName);
            RefreshUI();
        }

        public void _DeleteSelectedPreset()
        {
            RefreshPresetList();
            if (_selectedPresetIndex < 2 || _selectedPresetIndex >= _presetNames.Length)
            {
                SetStatusKey(BlackjackLocalization.STATUS_CANNOT_DELETE_BUILTIN, "");
                RefreshUI();
                return;
            }

            string targetName = _presetNames[_selectedPresetIndex];
            bool ok;
            string err;
            string nextBlob = BlackjackRuleConfig.DeleteCustomPreset(_customPresetsBlob, targetName, out ok, out err);
            if (!ok)
            {
                SetStatus(err);
                RefreshUI();
                return;
            }

            _customPresetsBlob = nextBlob;
            SavePresetsToPlayerData();
            RefreshPresetList();
            if (_selectedPresetIndex >= _presetNames.Length)
            {
                _selectedPresetIndex = _presetNames.Length - 1;
            }
            SetStatusKey(BlackjackLocalization.STATUS_DELETED_PRESET, targetName);
            RefreshUI();
        }

        public string[] GetPresetNames()
        {
            RefreshPresetList();
            return _presetNames;
        }

        public int GetSelectedPresetIndex()
        {
            RefreshPresetList();
            return _selectedPresetIndex;
        }

        public string GetSelectedPresetName()
        {
            RefreshPresetList();
            if (_selectedPresetIndex >= 0 && _selectedPresetIndex < _presetNames.Length)
            {
                return _presetNames[_selectedPresetIndex];
            }
            return BlackjackRuleConfig.PRESET_CLASSIC_NAME;
        }

        public string GetStatusMessage()
        {
            int lang = GameController != null ? GameController.GetLocalLanguage() : BlackjackLocalization.LANG_EN;
            return BlackjackLocalization.FormatStatusMessage(_statusKey, _statusParam, lang);
        }

        private void SetStatusKey(string key, string param)
        {
            _statusKey = key != null ? key : BlackjackLocalization.STATUS_NONE;
            _statusParam = param != null ? param : "";
        }

        private void SetStatus(string msg)
        {
            _statusKey = BlackjackLocalization.STATUS_RAW;
            _statusParam = msg != null ? msg : "";
        }

        private void RefreshPresetList()
        {
            _presetNames = BlackjackRuleConfig.GetAllPresetNames(_customPresetsBlob);
            if (_selectedPresetIndex < 0) _selectedPresetIndex = 0;
            if (_selectedPresetIndex >= _presetNames.Length) _selectedPresetIndex = _presetNames.Length - 1;
        }

        private void SavePresetsToPlayerData()
        {
#if VRC_ENABLE_PLAYER_PERSISTENCE
            if (Networking.LocalPlayer != null)
            {
                PlayerData.SetString(PLAYERDATA_PRESETS_KEY, _customPresetsBlob);
            }
#endif
        }

        private void LoadPresetsFromPlayerData(VRCPlayerApi player)
        {
#if VRC_ENABLE_PLAYER_PERSISTENCE
            if (player == null || !player.isLocal) return;
            string loaded;
            if (PlayerData.TryGetString(player, PLAYERDATA_PRESETS_KEY, out loaded))
            {
                _customPresetsBlob = loaded != null ? loaded : "";
                RefreshPresetList();
                RefreshUI();
            }
#endif
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            LoadPresetsFromPlayerData(player);
        }

#if VRC_ENABLE_PLAYER_PERSISTENCE
        public override void OnPlayerDataUpdated(VRCPlayerApi player, PlayerData.Info[] infos)
        {
            LoadPresetsFromPlayerData(player);
        }
#endif

        #endregion

        public override void OnDeserialization()
        {
            ActiveRules = BlackjackRuleConfig.SanitizeRules(ActiveRules);
            SyncDeckSettings();
            RefreshUI();
        }

        public void RefreshUI()
        {
            if (RulesUI != null)
            {
                RulesUI.RefreshView();
            }
        }
    }
}
