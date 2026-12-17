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
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

namespace CentauriCore.Blackjack
{
    public static class BlackjackRulesPrefabBuilder
    {
        private const string BLACKJACK_PREFAB_PATH = "Assets/VRCBlackjack/Prefabs/Internal DO NOT TOUCH/Blackjack.prefab";
        private const string PLAYER0_PREFAB_PATH = "Assets/VRCBlackjack/Prefabs/Internal DO NOT TOUCH/Player 0.prefab";
        private const string FONT_PATH = "Assets/VRCBlackjack/Fonts/LiberationSans SDF.asset";
        private const string RULES_MANAGER_SCRIPT = "Assets/VRCBlackjack/Scripts/BlackjackRulesManager.cs";
        private const string RULES_PANEL_SCRIPT = "Assets/VRCBlackjack/Scripts/RulesPanelUI.cs";
        private const string PLAYER_ACTION_SCRIPT = "Assets/VRCBlackjack/Scripts/PlayerActionUI.cs";

        [MenuItem("Tools/VRCBlackjack/Setup Rules & Action UI on Prefabs")]
        public static void SetupPrefabs()
        {
            if (!EnsureProgramAsset<BlackjackRulesManager>(RULES_MANAGER_SCRIPT) ||
                !EnsureProgramAsset<RulesPanelUI>(RULES_PANEL_SCRIPT) ||
                !EnsureProgramAsset<PlayerActionUI>(PLAYER_ACTION_SCRIPT))
            {
                Debug.LogError("[VRCBlackjack] Aborting prefab setup because one or more UdonSharp program assets are missing or failed to compile. Check Console for U# errors.");
                return;
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);

            SetupPlayerPrefab(PLAYER0_PREFAB_PATH, font);
            SetupBlackjackPrefab(BLACKJACK_PREFAB_PATH, font);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VRCBlackjack] Successfully updated Blackjack.prefab and Player 0.prefab with Rules & Action UI.");
        }

        private static bool EnsureProgramAsset<T>(string scriptPath) where T : UdonSharpBehaviour
        {
            UdonSharpProgramAsset programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(T));
            if (programAsset == null)
            {
                MonoScript monoScript = AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath);
                if (monoScript == null)
                {
                    Debug.LogError($"[VRCBlackjack] Could not find MonoScript at {scriptPath}");
                    return false;
                }

                string assetPath = System.IO.Path.ChangeExtension(scriptPath, ".asset");
                programAsset = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(assetPath);
                if (programAsset == null)
                {
                    programAsset = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                    programAsset.sourceCsScript = monoScript;
                    AssetDatabase.CreateAsset(programAsset, assetPath);
                }
                else if (programAsset.sourceCsScript == null)
                {
                    programAsset.sourceCsScript = monoScript;
                    EditorUtility.SetDirty(programAsset);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                UdonSharpProgramAsset.CompileAllCsPrograms(true);

                programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(T));
            }
            else if (programAsset.SerializedProgramAsset == null)
            {
                UdonSharpProgramAsset.CompileAllCsPrograms(true);
            }

            return programAsset != null && programAsset.SerializedProgramAsset != null;
        }

        private static void SetupPlayerPrefab(string prefabPath, TMP_FontAsset font)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
            {
                Debug.LogError($"Could not load prefab at {prefabPath}");
                return;
            }

            try
            {
                Player player = root.GetComponent<Player>();
                if (player == null)
                {
                    Debug.LogError("Player component not found on Player 0.prefab root.");
                    return;
                }

                Transform existingCanvas = root.transform.Find("PlayerActionCanvas");
                if (existingCanvas != null)
                {
                    Object.DestroyImmediate(existingCanvas.gameObject);
                }

                Transform playerUiCanvas = root.transform.Find("Player UI/Player UI Canvas");
                Transform playerContainer = root.transform.Find("Player UI/Player UI Canvas/Player UI/Player");
                Transform buttonsContainer = root.transform.Find("Player UI/Player UI Canvas/Player UI/Player/Buttons");
                Transform standTemplate = buttonsContainer != null ? buttonsContainer.Find("STAND") : null;

                if (playerUiCanvas == null || playerContainer == null || buttonsContainer == null || standTemplate == null)
                {
                    Debug.LogError("[VRCBlackjack] Could not find Player UI/Player UI Canvas/Player UI/Player/Buttons/STAND inside Player 0.prefab.");
                    return;
                }

                // Expand Player UI Canvas raycast bounds (VRCUiShape) to cover the bottom action row & status lines
                RectTransform canvasRt = playerUiCanvas.GetComponent<RectTransform>();
                if (canvasRt != null)
                {
                    canvasRt.sizeDelta = new Vector2(1250f, 980f);
                }

                // Remove any prior generated children (idempotent)
                foreach (string oldName in new[] { "DOUBLE", "SURRENDER" })
                {
                    Transform existing = buttonsContainer.Find(oldName);
                    if (existing != null) Object.DestroyImmediate(existing.gameObject);
                }
                Transform existingOverlay = playerContainer.Find("ActionOverlay");
                if (existingOverlay != null) Object.DestroyImmediate(existingOverlay.gameObject);

                UdonBehaviour playerUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(player);
                TextMeshProUGUI standTmp = standTemplate.GetComponentInChildren<TextMeshProUGUI>(true);
                TMP_FontAsset buttonFont = standTmp != null && standTmp.font != null ? standTmp.font : font;
                Color labelColor = standTmp != null ? standTmp.color : new Color(0.651f, 0.651f, 0.651f, 1f);

                // Overlay container under Player (aligned with Buttons local position Y = -102)
                GameObject overlayGo = new GameObject("ActionOverlay");
                overlayGo.transform.SetParent(playerContainer, false);
                RectTransform overlayRt = overlayGo.AddComponent<RectTransform>();
                overlayRt.anchorMin = new Vector2(0.5f, 0.5f);
                overlayRt.anchorMax = new Vector2(0.5f, 0.5f);
                overlayRt.pivot = new Vector2(0.5f, 0.5f);
                overlayRt.anchoredPosition = new Vector2(0f, -102f);
                overlayRt.sizeDelta = new Vector2(100f, 100f);

                PlayerActionUI actionUI = overlayGo.AddUdonSharpComponent<PlayerActionUI>();
                actionUI.PlayerController = player;
                actionUI.PanelRoot = overlayGo;
                player.ActionUI = actionUI;

                // Styled buttons inside Player/Buttons (controlled by Active/NotActive turn animations)
                actionUI.DoubleButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, buttonsContainer, "DOUBLE", "Double",
                    new Vector2(-190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.DoubleDown));

                actionUI.SurrenderButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, buttonsContainer, "SURRENDER", "Surrender",
                    new Vector2(190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.Surrender));

                // Pre-turn (Early Surrender / Insurance) styled buttons outside Player/Buttons so they remain clickable before Player Turn
                GameObject preTurnGo = new GameObject("PreTurnRoot");
                preTurnGo.transform.SetParent(overlayGo.transform, false);
                RectTransform preTurnRt = preTurnGo.AddComponent<RectTransform>();
                preTurnRt.anchorMin = new Vector2(0.5f, 0.5f);
                preTurnRt.anchorMax = new Vector2(0.5f, 0.5f);
                preTurnRt.pivot = new Vector2(0.5f, 0.5f);
                preTurnRt.anchoredPosition = Vector2.zero;
                preTurnRt.sizeDelta = new Vector2(100f, 100f);
                actionUI.PreTurnRoot = preTurnGo;

                actionUI.EarlySurrenderButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, preTurnGo.transform, "EARLY_SURRENDER", "Surrender",
                    new Vector2(-190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.Surrender));

                actionUI.DeclineEarlySurrenderButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, preTurnGo.transform, "PLAY_HAND", "Play Hand",
                    new Vector2(190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.DeclineEarlySurrender));

                actionUI.InsuranceYesButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, preTurnGo.transform, "INSURANCE_YES", "Insurance",
                    new Vector2(-190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.TakeInsurance));
                actionUI.InsuranceYesLabel = actionUI.InsuranceYesButton.GetComponentInChildren<TextMeshProUGUI>(true);

                actionUI.InsuranceNoButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, preTurnGo.transform, "INSURANCE_NO", "No Ins",
                    new Vector2(190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.DeclineInsurance));

                // Cut Deck controls (shown to designated cutter before dealing a new/reshuffled shoe)
                GameObject cutDeckGo = new GameObject("CutDeckRoot");
                cutDeckGo.transform.SetParent(overlayGo.transform, false);
                RectTransform cutDeckRt = cutDeckGo.AddComponent<RectTransform>();
                cutDeckRt.anchorMin = new Vector2(0.5f, 0.5f);
                cutDeckRt.anchorMax = new Vector2(0.5f, 0.5f);
                cutDeckRt.pivot = new Vector2(0.5f, 0.5f);
                cutDeckRt.anchoredPosition = Vector2.zero;
                cutDeckRt.sizeDelta = new Vector2(100f, 100f);
                actionUI.CutDeckRoot = cutDeckGo;

                actionUI.CutMinusButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, cutDeckGo.transform, "CUT_MINUS", "-10%",
                    new Vector2(-290f, -1620f), new Vector2(120f, 110f), playerUdon, nameof(Player._DecreaseCutPercent));

                actionUI.CutDeckButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, cutDeckGo.transform, "CUT_DECK", "Cut (50%)",
                    new Vector2(0f, -1620f), new Vector2(340f, 120f), playerUdon, nameof(Player.CutDeck));
                actionUI.CutDeckLabel = actionUI.CutDeckButton.GetComponentInChildren<TextMeshProUGUI>(true);

                actionUI.CutPlusButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, cutDeckGo.transform, "CUT_PLUS", "+10%",
                    new Vector2(290f, -1620f), new Vector2(120f, 110f), playerUdon, nameof(Player._IncreaseCutPercent));

                // "NEXT HAND" button beside "LEAVE GAME" on Player UI/Owner UI/Player UI Canvas (1)
                Transform ownerCanvas = root.transform.Find("Player UI/Owner UI/Player UI Canvas (1)");
                Transform leaveBtnTransform = ownerCanvas != null ? ownerCanvas.Find("LEAVE") : null;
                if (ownerCanvas != null && leaveBtnTransform != null)
                {
                    RectTransform ownerCanvasRt = ownerCanvas.GetComponent<RectTransform>();
                    if (ownerCanvasRt != null)
                    {
                        ownerCanvasRt.sizeDelta = new Vector2(740f, 150f);
                    }

                    RectTransform leaveRt = leaveBtnTransform.GetComponent<RectTransform>();
                    if (leaveRt != null)
                    {
                        leaveRt.anchoredPosition = new Vector2(-175f, 0f);
                        leaveRt.sizeDelta = new Vector2(300f, 100f);
                    }

                    Transform oldNextHand = ownerCanvas.Find("NEXT_HAND");
                    if (oldNextHand != null) Object.DestroyImmediate(oldNextHand.gameObject);

                    actionUI.NextHandButton = CloneStyledPlayerButton(
                        leaveBtnTransform.gameObject, ownerCanvas, "NEXT_HAND", "NEXT HAND",
                        new Vector2(175f, 0f), new Vector2(300f, 100f), playerUdon, nameof(Player.NextHand));
                }

                // Status & multi-hand summary labels styled in the same TMP font
                actionUI.PhaseStatusLabel = CreateText("PhaseStatus", overlayGo.transform, buttonFont, "", 38, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(0f, -1710f), new Vector2(900f, 44f), labelColor);

                actionUI.HandsSummaryLabel = CreateText("HandsSummary", overlayGo.transform, buttonFont, "", 32, FontStyles.Normal, TextAlignmentOptions.Center,
                    new Vector2(0f, -1755f), new Vector2(1100f, 40f), labelColor);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetupBlackjackPrefab(string prefabPath, TMP_FontAsset font)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
            {
                Debug.LogError($"Could not load prefab at {prefabPath}");
                return;
            }

            try
            {
                Controller controller = root.GetComponentInChildren<Controller>(true);
                DeckManager deck = root.GetComponentInChildren<DeckManager>(true);
                if (controller == null || deck == null)
                {
                    Debug.LogError("Controller or DeckManager not found inside Blackjack.prefab.");
                    return;
                }

                BlackjackRulesManager rulesManager = root.GetComponentInChildren<BlackjackRulesManager>(true);
                if (rulesManager == null)
                {
                    GameObject mgrGo = new GameObject("Rules Manager");
                    mgrGo.transform.SetParent(root.transform, false);
                    rulesManager = mgrGo.AddUdonSharpComponent<BlackjackRulesManager>();
                }

                rulesManager.GameController = controller;
                rulesManager.Deck = deck;
                controller.RulesManager = rulesManager;
                deck.RulesManager = rulesManager;
                deck.GameController = controller;

                Transform existingCanvas = root.transform.Find("RulesPanelCanvas");
                if (existingCanvas != null)
                {
                    Object.DestroyImmediate(existingCanvas.gameObject);
                }

                GameObject canvasGo = CreateWorldCanvas("RulesPanelCanvas", root.transform, new Vector2(960f, 740f), 0.001f);
                canvasGo.transform.localPosition = new Vector3(1.22f, 1.28f, -0.95f);
                canvasGo.transform.localRotation = Quaternion.Euler(6f, 162f, 0f);

                GameObject panel = CreatePanel("Panel", canvasGo.transform, new Vector2(960f, 740f), new Color(0.06f, 0.11f, 0.08f, 0.94f));

                RulesPanelUI rulesUI = canvasGo.AddUdonSharpComponent<RulesPanelUI>();
                rulesUI.RulesManager = rulesManager;
                rulesUI.GameController = controller;
                rulesUI.Deck = deck;
                rulesManager.RulesUI = rulesUI;

                UdonBehaviour rulesUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(rulesManager);
                List<Button> ruleButtons = new List<Button>();

                // Header
                CreateText("Title", panel.transform, font, "BLACKJACK RULES & PRESETS", 28, FontStyles.Bold, TextAlignmentOptions.Left,
                    new Vector2(-210f, 340f), new Vector2(490f, 36f), new Color(1f, 0.86f, 0.38f));

                rulesUI.ActivePresetLabel = CreateText("ActivePreset", panel.transform, font, "Active: Classic", 22, FontStyles.Bold, TextAlignmentOptions.Right,
                    new Vector2(215f, 340f), new Vector2(470f, 32f), new Color(0.58f, 0.96f, 0.65f));

                rulesUI.SummaryLabel = CreateText("Summary", panel.transform, font, "", 16, FontStyles.Normal, TextAlignmentOptions.Left,
                    new Vector2(-100f, 310f), new Vector2(710f, 24f), new Color(0.85f, 0.9f, 0.86f));

                rulesUI.ShoeStatusLabel = CreateText("ShoeStatus", panel.transform, font, "Shoe: 312/312", 16, FontStyles.Normal, TextAlignmentOptions.Left,
                    new Vector2(-270f, 282f), new Vector2(370f, 24f), new Color(0.76f, 0.86f, 0.95f));

                Button reshuffleBtn = CreateUdonButton("ReshuffleBtn", panel.transform, font, "RESHUFFLE SHOE", 16,
                    new Vector2(345f, 294f), new Vector2(210f, 34f), new Color(0.24f, 0.44f, 0.58f), rulesUdon, nameof(BlackjackRulesManager._ForceReshuffleShoe));
                ruleButtons.Add(reshuffleBtn);

                // Preset Controls Row
                rulesUI.ClassicPresetButton = CreateUdonButton("ClassicBtn", panel.transform, font, "CLASSIC", 17,
                    new Vector2(-385f, 240f), new Vector2(130f, 36f), new Color(0.18f, 0.50f, 0.30f), rulesUdon, nameof(BlackjackRulesManager._SelectClassicPreset));

                rulesUI.VegasPresetButton = CreateUdonButton("VegasBtn", panel.transform, font, "VEGAS", 17,
                    new Vector2(-245f, 240f), new Vector2(130f, 36f), new Color(0.56f, 0.36f, 0.16f), rulesUdon, nameof(BlackjackRulesManager._SelectVegasPreset));

                CreateUdonButton("PrevPresetBtn", panel.transform, font, "<", 20,
                    new Vector2(-135f, 240f), new Vector2(46f, 36f), new Color(0.25f, 0.28f, 0.32f), rulesUdon, nameof(BlackjackRulesManager._PrevPreset));

                rulesUI.SelectedPresetLabel = CreateText("SelectedPreset", panel.transform, font, "Classic", 18, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(-15f, 240f), new Vector2(175f, 32f), Color.white);

                CreateUdonButton("NextPresetBtn", panel.transform, font, ">", 20,
                    new Vector2(105f, 240f), new Vector2(46f, 36f), new Color(0.25f, 0.28f, 0.32f), rulesUdon, nameof(BlackjackRulesManager._NextPreset));

                rulesUI.LoadPresetButton = CreateUdonButton("LoadPresetBtn", panel.transform, font, "LOAD", 17,
                    new Vector2(215f, 240f), new Vector2(120f, 36f), new Color(0.20f, 0.46f, 0.70f), rulesUdon, nameof(BlackjackRulesManager._LoadSelectedPreset));

                rulesUI.DeletePresetButton = CreateUdonButton("DeletePresetBtn", panel.transform, font, "DEL", 17,
                    new Vector2(360f, 240f), new Vector2(120f, 36f), new Color(0.60f, 0.22f, 0.22f), rulesUdon, nameof(BlackjackRulesManager._DeleteSelectedPreset));

                // Save Custom Preset Row
                rulesUI.PresetNameInput = CreateInputField("PresetNameInput", panel.transform, font, "Enter preset name...",
                    new Vector2(-145f, 194f), new Vector2(430f, 36f));

                rulesUI.SavePresetButton = CreateUdonButton("SavePresetBtn", panel.transform, font, "SAVE PRESET", 17,
                    new Vector2(165f, 194f), new Vector2(160f, 36f), new Color(0.22f, 0.56f, 0.34f), rulesUdon, nameof(BlackjackRulesManager._SaveCurrentAsPreset));

                rulesUI.StatusMessageLabel = CreateText("StatusMessage", panel.transform, font, "", 15, FontStyles.Italic, TextAlignmentOptions.Left,
                    new Vector2(355f, 194f), new Vector2(200f, 32f), new Color(1f, 0.85f, 0.45f));

                // 2-Column Rule Toggles (19 rules)
                float leftX = -230f;
                float rightX = 230f;
                float startY = 136f;
                float rowStep = 47f;

                rulesUI.Soft17Value = CreateRuleToggleRow(panel.transform, font, "Dealer Soft 17", leftX, startY - 0 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleDealerSoft17), ruleButtons);
                rulesUI.ResplitAcesValue = CreateRuleToggleRow(panel.transform, font, "Resplit Aces", leftX, startY - 1 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleResplitAces), ruleButtons);
                rulesUI.DoubleSplitAcesValue = CreateRuleToggleRow(panel.transform, font, "Double Split Aces", leftX, startY - 2 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleDoubleAfterSplitAces), ruleButtons);
                rulesUI.HitSplitAcesValue = CreateRuleToggleRow(panel.transform, font, "Hit Split Aces", leftX, startY - 3 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleHitAfterSplitAces), ruleButtons);
                rulesUI.SurrenderValue = CreateRuleToggleRow(panel.transform, font, "Surrender", leftX, startY - 4 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleSurrender), ruleButtons);
                rulesUI.SurrenderAfterSplitValue = CreateRuleToggleRow(panel.transform, font, "Surrender After Split", leftX, startY - 5 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSurrenderAfterSplit), ruleButtons);
                rulesUI.SurrenderVsAceValue = CreateRuleToggleRow(panel.transform, font, "Surrender vs Ace", leftX, startY - 6 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSurrenderVsAce), ruleButtons);
                rulesUI.BlackjackPayoutValue = CreateRuleToggleRow(panel.transform, font, "Blackjack Payout", leftX, startY - 7 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleBlackjackPayout), ruleButtons);
                rulesUI.SuitedBlackjackValue = CreateRuleToggleRow(panel.transform, font, "Suited BJ Pays 2:1", leftX, startY - 8 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSuitedBlackjack2To1), ruleButtons);
                rulesUI.DeckCountValue = CreateRuleStepperRow(panel.transform, font, "Deck Count", leftX, startY - 9 * rowStep, rulesUdon, nameof(BlackjackRulesManager._SubtractDeck), nameof(BlackjackRulesManager._AddDeck), ruleButtons);

                rulesUI.DoubleAfterSplitValue = CreateRuleToggleRow(panel.transform, font, "Double After Split", rightX, startY - 0 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleDoubleAfterSplit), ruleButtons);
                rulesUI.DoubleRestrictionValue = CreateRuleToggleRow(panel.transform, font, "Double Allowed", rightX, startY - 1 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleDoubleRestriction), ruleButtons);
                rulesUI.MaxSplitHandsValue = CreateRuleToggleRow(panel.transform, font, "Max Split Hands", rightX, startY - 2 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleMaxSplitHands), ruleButtons);
                rulesUI.SplitMatchValue = CreateRuleToggleRow(panel.transform, font, "Split Match", rightX, startY - 3 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSplitExactRankOnly), ruleButtons);
                rulesUI.DealerPeekValue = CreateRuleToggleRow(panel.transform, font, "Dealer Peek", rightX, startY - 4 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleDealerPeek), ruleButtons);
                rulesUI.InsuranceValue = CreateRuleToggleRow(panel.transform, font, "Insurance / Even $", rightX, startY - 5 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleInsurance), ruleButtons);
                rulesUI.FiveCardCharlieValue = CreateRuleToggleRow(panel.transform, font, "5-Card Charlie", rightX, startY - 6 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleFiveCardCharlie), ruleButtons);
                rulesUI.Split21IsBjValue = CreateRuleToggleRow(panel.transform, font, "Split 21 is BJ", rightX, startY - 7 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSplit21IsBlackjack), ruleButtons);
                rulesUI.PenetrationValue = CreateRuleStepperRow(panel.transform, font, "Penetration", rightX, startY - 8 * rowStep, rulesUdon, nameof(BlackjackRulesManager._SubtractPenetration), nameof(BlackjackRulesManager._AddPenetration), ruleButtons);

                rulesUI.RuleButtons = ruleButtons.ToArray();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject CreateWorldCanvas(string name, Transform parent, Vector2 size, float scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.localScale = new Vector3(scale, scale, scale);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;

            go.AddComponent<CanvasScaler>();
            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<VRCUiShape>();

            return go;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;

            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string text,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Vector2 pos,
            Vector2 size,
            Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.enableWordWrapping = false;
            return tmp;
        }

        private static Button CreateUdonButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string label,
            float fontSize,
            Vector2 pos,
            Vector2 size,
            Color bgColor,
            UdonBehaviour targetUdon,
            string eventName)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            if (targetUdon != null && !string.IsNullOrEmpty(eventName))
            {
                UnityEventTools.AddStringPersistentListener(btn.onClick, targetUdon.SendCustomEvent, eventName);
            }

            CreateText("Label", go.transform, font, label, fontSize, FontStyles.Bold, TextAlignmentOptions.Center,
                Vector2.zero, size, Color.white);

            return btn;
        }

        private static Button CloneStyledPlayerButton(
            GameObject templateButton,
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            UdonBehaviour targetUdon,
            string eventName)
        {
            GameObject go = Object.Instantiate(templateButton, parent, false);
            go.name = name;
            go.SetActive(true);

            PositionConstraint posConstraint = go.GetComponent<PositionConstraint>();
            if (posConstraint != null)
            {
                Object.DestroyImmediate(posConstraint);
            }

            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                rt.sizeDelta = size;
                rt.anchoredPosition = anchoredPos;
            }

            Button btn = go.GetComponent<Button>();
            if (btn != null)
            {
                while (btn.onClick.GetPersistentEventCount() > 0)
                {
                    UnityEventTools.RemovePersistentListener(btn.onClick, 0);
                }
                if (targetUdon != null && !string.IsNullOrEmpty(eventName))
                {
                    UnityEventTools.AddStringPersistentListener(btn.onClick, targetUdon.SendCustomEvent, eventName);
                }
            }

            TextMeshProUGUI tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.text = label;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 30f;
                tmp.fontSizeMax = 78f;
            }

            return btn;
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, TMP_FontAsset font, string placeholderText, Vector2 pos, Vector2 size)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            RectTransform rootRt = root.AddComponent<RectTransform>();
            rootRt.sizeDelta = size;
            rootRt.anchoredPosition = pos;

            Image bg = root.AddComponent<Image>();
            bg.color = new Color(0.14f, 0.16f, 0.18f, 1f);

            GameObject textArea = new GameObject("Text Area");
            textArea.transform.SetParent(root.transform, false);
            RectTransform areaRt = textArea.AddComponent<RectTransform>();
            areaRt.anchorMin = Vector2.zero;
            areaRt.anchorMax = Vector2.one;
            areaRt.offsetMin = new Vector2(10f, 4f);
            areaRt.offsetMax = new Vector2(-10f, -4f);
            textArea.AddComponent<RectMask2D>();

            TextMeshProUGUI placeholder = CreateText("Placeholder", textArea.transform, font, placeholderText, 17, FontStyles.Italic, TextAlignmentOptions.Left,
                Vector2.zero, new Vector2(size.x - 20f, size.y - 8f), new Color(0.6f, 0.65f, 0.65f));
            RectTransform phRt = placeholder.rectTransform;
            phRt.anchorMin = Vector2.zero;
            phRt.anchorMax = Vector2.one;
            phRt.offsetMin = Vector2.zero;
            phRt.offsetMax = Vector2.zero;

            TextMeshProUGUI textComp = CreateText("Text", textArea.transform, font, "", 17, FontStyles.Normal, TextAlignmentOptions.Left,
                Vector2.zero, new Vector2(size.x - 20f, size.y - 8f), Color.white);
            RectTransform tcRt = textComp.rectTransform;
            tcRt.anchorMin = Vector2.zero;
            tcRt.anchorMax = Vector2.one;
            tcRt.offsetMin = Vector2.zero;
            tcRt.offsetMax = Vector2.zero;

            TMP_InputField input = root.AddComponent<TMP_InputField>();
            input.textViewport = areaRt;
            input.textComponent = textComp;
            input.placeholder = placeholder;
            input.characterLimit = BlackjackRuleConfig.MAX_PRESET_NAME_LENGTH;
            if (font != null) input.fontAsset = font;

            return input;
        }

        private static TextMeshProUGUI CreateRuleToggleRow(
            Transform parent,
            TMP_FontAsset font,
            string title,
            float centerX,
            float centerY,
            UdonBehaviour targetUdon,
            string eventName,
            List<Button> buttonsOut)
        {
            CreateText(title + "_Label", parent, font, title, 18, FontStyles.Normal, TextAlignmentOptions.Left,
                new Vector2(centerX - 110f, centerY), new Vector2(215f, 36f), new Color(0.92f, 0.94f, 0.92f));

            Button btn = CreateUdonButton(title + "_Btn", parent, font, "...", 16,
                new Vector2(centerX + 110f, centerY), new Vector2(205f, 36f), new Color(0.18f, 0.30f, 0.24f), targetUdon, eventName);
            buttonsOut.Add(btn);
            return btn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private static TextMeshProUGUI CreateRuleStepperRow(
            Transform parent,
            TMP_FontAsset font,
            string title,
            float centerX,
            float centerY,
            UdonBehaviour targetUdon,
            string subEvent,
            string addEvent,
            List<Button> buttonsOut)
        {
            CreateText(title + "_Label", parent, font, title, 18, FontStyles.Normal, TextAlignmentOptions.Left,
                new Vector2(centerX - 110f, centerY), new Vector2(215f, 36f), new Color(0.92f, 0.94f, 0.92f));

            Button subBtn = CreateUdonButton(title + "_Sub", parent, font, "-", 20,
                new Vector2(centerX + 28f, centerY), new Vector2(40f, 36f), new Color(0.28f, 0.32f, 0.34f), targetUdon, subEvent);
            buttonsOut.Add(subBtn);

            TextMeshProUGUI val = CreateText(title + "_Val", parent, font, "...", 17, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(centerX + 110f, centerY), new Vector2(115f, 36f), Color.white);

            Button addBtn = CreateUdonButton(title + "_Add", parent, font, "+", 20,
                new Vector2(centerX + 192f, centerY), new Vector2(40f, 36f), new Color(0.28f, 0.32f, 0.34f), targetUdon, addEvent);
            buttonsOut.Add(addBtn);

            return val;
        }
    }
}
