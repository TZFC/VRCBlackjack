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
        private const string CUT_DECK_VISUAL_SCRIPT = "Assets/VRCBlackjack/Scripts/CutDeckVisual.cs";
        private const string COUNT_INDICATOR_SCRIPT = "Assets/VRCBlackjack/Scripts/CountIndicatorUI.cs";
        private const string STRATEGY_WALL_SCRIPT = "Assets/VRCBlackjack/Scripts/StrategyWallUI.cs";
        private const string HOLE_CARD_PREFAB_PATH = "Assets/VRCBlackjack/Prefabs/Card Prefabs/Card Meshes/Empty Card.prefab";
        private const int DEFAULT_LAYER = 0;

        [MenuItem("Tools/VRCBlackjack/Setup Rules & Action UI on Prefabs")]
        public static void SetupPrefabs()
        {
            if (!EnsureProgramAsset<BlackjackRulesManager>(RULES_MANAGER_SCRIPT) ||
                !EnsureProgramAsset<RulesPanelUI>(RULES_PANEL_SCRIPT) ||
                !EnsureProgramAsset<PlayerActionUI>(PLAYER_ACTION_SCRIPT) ||
                !EnsureProgramAsset<CutDeckVisual>(CUT_DECK_VISUAL_SCRIPT) ||
                !EnsureProgramAsset<CountIndicatorUI>(COUNT_INDICATOR_SCRIPT) ||
                !EnsureProgramAsset<StrategyWallUI>(STRATEGY_WALL_SCRIPT))
            {
                Debug.LogError("[VRCBlackjack] Aborting prefab setup because one or more UdonSharp program assets are missing or failed to compile. Check Console for U# errors.");
                return;
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);
            ConfigureChineseFontFallback();

            SetupPlayerPrefab(PLAYER0_PREFAB_PATH, font);
            SetupBlackjackPrefab(BLACKJACK_PREFAB_PATH, font);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VRCBlackjack] Successfully updated Blackjack.prefab and Player 0.prefab with Rules, Action UI & Localization.");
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
                foreach (string oldName in new[] { "DOUBLE", "SPLIT_ACTION", "SURRENDER" })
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

                Transform hitNormalT = buttonsContainer.Find("HIT NORMAL");
                Transform hitSplitT = buttonsContainer.Find("HIT SPLIT");
                Transform splitT = buttonsContainer.Find("SPLIT");
                if (hitNormalT != null) actionUI.HitNormalButton = hitNormalT.GetComponent<Button>();
                if (hitSplitT != null) actionUI.HitSplitButton = hitSplitT.GetComponent<Button>();
                if (splitT != null) splitT.gameObject.SetActive(false);
                actionUI.StandButton = standTemplate.GetComponent<Button>();

                List<TextMeshProUGUI> actionLocalizedLabels = new List<TextMeshProUGUI>();
                List<string> actionLocalizedKeys = new List<string>();

                // Styled buttons inside Player/Buttons (controlled by Active/NotActive turn animations)
                actionUI.DoubleButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, buttonsContainer, "DOUBLE", "Double",
                    new Vector2(-320f, -1620f), new Vector2(250f, 120f), playerUdon, nameof(Player.DoubleDown));
                AddButtonLocalizedLabel(actionUI.DoubleButton, "Double", actionLocalizedLabels, actionLocalizedKeys);

                actionUI.SplitButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, buttonsContainer, "SPLIT_ACTION", "Split",
                    new Vector2(0f, -1620f), new Vector2(250f, 120f), playerUdon, nameof(Player.Split));
                AddButtonLocalizedLabel(actionUI.SplitButton, "Split", actionLocalizedLabels, actionLocalizedKeys);

                actionUI.SurrenderButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, buttonsContainer, "SURRENDER", "Surrender",
                    new Vector2(320f, -1620f), new Vector2(250f, 120f), playerUdon, nameof(Player.Surrender));
                AddButtonLocalizedLabel(actionUI.SurrenderButton, "Surrender", actionLocalizedLabels, actionLocalizedKeys);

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
                AddButtonLocalizedLabel(actionUI.EarlySurrenderButton, "Surrender", actionLocalizedLabels, actionLocalizedKeys);

                actionUI.DeclineEarlySurrenderButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, preTurnGo.transform, "PLAY_HAND", "Play Hand",
                    new Vector2(190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.DeclineEarlySurrender));
                AddButtonLocalizedLabel(actionUI.DeclineEarlySurrenderButton, "Play Hand", actionLocalizedLabels, actionLocalizedKeys);

                actionUI.InsuranceYesButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, preTurnGo.transform, "INSURANCE_YES", "Insurance",
                    new Vector2(-190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.TakeInsurance));
                actionUI.InsuranceYesLabel = actionUI.InsuranceYesButton.GetComponentInChildren<TextMeshProUGUI>(true);

                actionUI.InsuranceNoButton = CloneStyledPlayerButton(
                    standTemplate.gameObject, preTurnGo.transform, "INSURANCE_NO", "No Ins",
                    new Vector2(190f, -1620f), new Vector2(260f, 120f), playerUdon, nameof(Player.DeclineInsurance));
                AddButtonLocalizedLabel(actionUI.InsuranceNoButton, "No Ins", actionLocalizedLabels, actionLocalizedKeys);

                // 3D Cut Deck Visual (scaled to shoe deck count in front of the random cutter player)
                Transform oldCutVisual = root.transform.Find("CutDeckVisual");
                if (oldCutVisual != null) Object.DestroyImmediate(oldCutVisual.gameObject);

                GameObject cutVisualGo = new GameObject("CutDeckVisual");
                cutVisualGo.transform.SetParent(root.transform, false);
                cutVisualGo.transform.localPosition = new Vector3(0f, 0.89f, 0.72f);
                cutVisualGo.transform.localRotation = Quaternion.identity;

                CutDeckVisual cutVisual = cutVisualGo.AddUdonSharpComponent<CutDeckVisual>();
                cutVisual.SeatPlayer = player;
                player.CutVisual = cutVisual;
                cutVisual.HoleCardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HOLE_CARD_PREFAB_PATH);
                UdonBehaviour cutVisualUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(cutVisual);

                GameObject cutRootGo = new GameObject("VisualRoot");
                cutRootGo.transform.SetParent(cutVisualGo.transform, false);
                cutVisual.VisualRoot = cutRootGo;

                GameObject stackContainerGo = new GameObject("StackContainer");
                stackContainerGo.transform.SetParent(cutRootGo.transform, false);
                stackContainerGo.transform.localPosition = Vector3.zero;
                stackContainerGo.transform.localRotation = Quaternion.identity;
                cutVisual.StackContainer = stackContainerGo.transform;

                GameObject cutCanvasGo = CreateWorldCanvas("CutZonesCanvas", cutRootGo.transform, new Vector2(200f, 130f), 0.001f);
                cutCanvasGo.transform.localPosition = new Vector3(0f, 0.095f, 0f);
                cutCanvasGo.transform.localEulerAngles = new Vector3(65f, 180f, 0f);
                cutVisual.CutZonesCanvasRect = cutCanvasGo.GetComponent<RectTransform>();

                GameObject slicesGo = new GameObject("Slices");
                slicesGo.transform.SetParent(cutCanvasGo.transform, false);
                RectTransform slicesRt = slicesGo.AddComponent<RectTransform>();
                slicesRt.anchorMin = Vector2.zero;
                slicesRt.anchorMax = Vector2.one;
                slicesRt.offsetMin = Vector2.zero;
                slicesRt.offsetMax = Vector2.zero;

                HorizontalLayoutGroup slicesLayout = slicesGo.AddComponent<HorizontalLayoutGroup>();
                slicesLayout.childControlWidth = true;
                slicesLayout.childControlHeight = true;
                slicesLayout.childForceExpandWidth = true;
                slicesLayout.childForceExpandHeight = true;
                slicesLayout.spacing = 2f;

                for (int pct = 10; pct <= 90; pct += 10)
                {
                    bool isMiddle = pct == 50;
                    string sliceLabel = isMiddle ? "CUT" : "";
                    Button sliceBtn = CreateUdonButton(
                        "Cut" + pct,
                        slicesGo.transform,
                        font,
                        sliceLabel,
                        16,
                        Vector2.zero,
                        new Vector2(20f, 130f),
                        Color.white,
                        cutVisualUdon,
                        "_Cut" + pct);
                    ColorBlock cb = sliceBtn.colors;
                    cb.normalColor = isMiddle
                        ? new Color(0.22f, 0.85f, 0.42f, 0.25f)
                        : new Color(1f, 0.92f, 0.35f, 0.08f);
                    cb.highlightedColor = new Color(0.25f, 0.95f, 0.45f, 0.55f);
                    cb.pressedColor = new Color(0.15f, 0.85f, 0.35f, 0.80f);
                    cb.selectedColor = new Color(0.25f, 0.95f, 0.45f, 0.45f);
                    sliceBtn.colors = cb;
                    TextMeshProUGUI sliceTmp = sliceBtn.GetComponentInChildren<TextMeshProUGUI>();
                    if (sliceTmp != null)
                    {
                        sliceTmp.raycastTarget = false;
                        if (isMiddle) cutVisual.CutMiddleLabel = sliceTmp;
                    }
                }

                TextMeshProUGUI cutPrompt = CreateText(
                    "CutPrompt",
                    cutCanvasGo.transform,
                    font,
                    "CUT THE DECK\nClick between cards (left to right)",
                    18,
                    FontStyles.Bold,
                    TextAlignmentOptions.Center,
                    new Vector2(0f, 34f),
                    new Vector2(320f, 52f),
                    new Color(1f, 0.90f, 0.42f));
                cutPrompt.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                cutPrompt.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                cutPrompt.enableWordWrapping = true;
                cutPrompt.raycastTarget = false;
                LayoutElement promptLe = cutPrompt.gameObject.AddComponent<LayoutElement>();
                promptLe.ignoreLayout = true;
                cutVisual.PromptLabel = cutPrompt;
                SetLayerRecursively(cutCanvasGo, DEFAULT_LAYER);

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
                    AddButtonLocalizedLabel(actionUI.NextHandButton, "NEXT HAND", actionLocalizedLabels, actionLocalizedKeys);
                }

                // Status & multi-hand summary labels styled in the same TMP font
                actionUI.PhaseStatusLabel = CreateText("PhaseStatus", overlayGo.transform, buttonFont, "", 38, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(0f, -1710f), new Vector2(900f, 44f), labelColor);

                actionUI.HandsSummaryLabel = CreateText("HandsSummary", overlayGo.transform, buttonFont, "", 32, FontStyles.Normal, TextAlignmentOptions.Center,
                    new Vector2(0f, -1755f), new Vector2(1100f, 40f), labelColor);

                actionUI.LocalizedLabels = actionLocalizedLabels.ToArray();
                actionUI.LocalizedLabelKeys = actionLocalizedKeys.ToArray();

                PlayerUIController playerUI = root.GetComponentInChildren<PlayerUIController>(true);
                if (playerUI != null)
                {
                    List<Transform> excluded = new List<Transform>();
                    excluded.Add(overlayGo.transform);
                    excluded.Add(cutVisualGo.transform);
                    if (actionUI.DoubleButton != null) excluded.Add(actionUI.DoubleButton.transform);
                    if (actionUI.SplitButton != null) excluded.Add(actionUI.SplitButton.transform);
                    if (actionUI.SurrenderButton != null) excluded.Add(actionUI.SurrenderButton.transform);
                    if (actionUI.NextHandButton != null) excluded.Add(actionUI.NextHandButton.transform);

                    List<TextMeshProUGUI> playerTmpLabels;
                    List<string> playerTmpKeys;
                    List<Text> playerLegacyLabels;
                    List<string> playerLegacyKeys;
                    CollectStaticLocalizedLabels(root.transform, excluded.ToArray(), out playerTmpLabels, out playerTmpKeys, out playerLegacyLabels, out playerLegacyKeys);

                    playerUI.LocalizedLabels = playerTmpLabels.ToArray();
                    playerUI.LocalizedLabelKeys = playerTmpKeys.ToArray();
                    playerUI.LocalizedLegacyLabels = playerLegacyLabels.ToArray();
                    playerUI.LocalizedLegacyKeys = playerLegacyKeys.ToArray();
                }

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
                controller.UsingChips = true;
                controller.CanChangeSettings = true;
                deck.RulesManager = rulesManager;
                deck.GameController = controller;

                Transform existingCanvas = root.transform.Find("RulesPanelCanvas");
                GameObject canvasGo;
                if (existingCanvas != null)
                {
                    canvasGo = existingCanvas.gameObject;
                    RectTransform existingRt = canvasGo.GetComponent<RectTransform>();
                    if (existingRt != null)
                    {
                        existingRt.sizeDelta = new Vector2(960f, 820f);
                    }
                    EnsureTriggerCanvasCollider(canvasGo, new Vector2(960f, 820f));
                    for (int i = canvasGo.transform.childCount - 1; i >= 0; i--)
                    {
                        Object.DestroyImmediate(canvasGo.transform.GetChild(i).gameObject);
                    }
                }
                else
                {
                    canvasGo = CreateWorldCanvas("RulesPanelCanvas", root.transform, new Vector2(960f, 820f), 0.0017f);
                    canvasGo.transform.localPosition = new Vector3(2.45f, 1.55f, -0.15f);
                    canvasGo.transform.localRotation = Quaternion.Euler(0f, 132f, 0f);
                }

                GameObject panel = CreatePanel("Panel", canvasGo.transform, new Vector2(960f, 740f), new Color(0.06f, 0.11f, 0.08f, 0.94f));
                panel.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 40f);

                RulesPanelUI rulesUI = canvasGo.GetComponent<RulesPanelUI>();
                if (rulesUI == null)
                {
                    rulesUI = canvasGo.AddUdonSharpComponent<RulesPanelUI>();
                }
                rulesUI.RulesManager = rulesManager;
                rulesUI.GameController = controller;
                rulesUI.Deck = deck;
                rulesUI.PanelContentRoot = panel;
                rulesManager.RulesUI = rulesUI;

                UdonBehaviour rulesPanelUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(rulesUI);
                Button toggleRulesBtn = CreateUdonButton("ToggleRulesPanelBtn", canvasGo.transform, font, "HIDE RULES PANEL", 20,
                    new Vector2(0f, -372f), new Vector2(320f, 54f), new Color(0.20f, 0.46f, 0.70f), rulesPanelUdon, nameof(RulesPanelUI._ToggleVisibility));
                rulesUI.ToggleButtonLabel = toggleRulesBtn.GetComponentInChildren<TextMeshProUGUI>();
                rulesUI.ToggleButtonCanvasGroup = AddToggleCanvasGroup(toggleRulesBtn.gameObject);

                UdonBehaviour rulesUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(rulesManager);
                List<Button> ruleButtons = new List<Button>();
                List<TextMeshProUGUI> rulesLocalizedLabels = new List<TextMeshProUGUI>();
                List<string> rulesLocalizedKeys = new List<string>();

                // Header
                TextMeshProUGUI rulesTitle = CreateText("Title", panel.transform, font, "BLACKJACK RULES & PRESETS", 28, FontStyles.Bold, TextAlignmentOptions.Left,
                    new Vector2(-210f, 340f), new Vector2(490f, 36f), new Color(1f, 0.86f, 0.38f));
                AddLocalizedLabel(rulesTitle, "BLACKJACK RULES & PRESETS", rulesLocalizedLabels, rulesLocalizedKeys);

                rulesUI.ActivePresetLabel = CreateText("ActivePreset", panel.transform, font, "Active: Classic", 22, FontStyles.Bold, TextAlignmentOptions.Right,
                    new Vector2(215f, 340f), new Vector2(470f, 32f), new Color(0.58f, 0.96f, 0.65f));

                rulesUI.SummaryLabel = CreateText("Summary", panel.transform, font, "", 16, FontStyles.Normal, TextAlignmentOptions.Left,
                    new Vector2(-100f, 310f), new Vector2(710f, 24f), new Color(0.85f, 0.9f, 0.86f));

                rulesUI.ShoeStatusLabel = CreateText("ShoeStatus", panel.transform, font, "Shoe: 312/312", 16, FontStyles.Normal, TextAlignmentOptions.Left,
                    new Vector2(-270f, 282f), new Vector2(370f, 24f), new Color(0.76f, 0.86f, 0.95f));

                Button reshuffleBtn = CreateUdonButton("ReshuffleBtn", panel.transform, font, "RESHUFFLE SHOE", 16,
                    new Vector2(345f, 294f), new Vector2(210f, 34f), new Color(0.24f, 0.44f, 0.58f), rulesUdon, nameof(BlackjackRulesManager._ForceReshuffleShoe));
                AddButtonLocalizedLabel(reshuffleBtn, "RESHUFFLE SHOE", rulesLocalizedLabels, rulesLocalizedKeys);
                ruleButtons.Add(reshuffleBtn);

                // Preset Controls Row
                rulesUI.ClassicPresetButton = CreateUdonButton("ClassicBtn", panel.transform, font, "CLASSIC", 17,
                    new Vector2(-385f, 240f), new Vector2(130f, 36f), new Color(0.18f, 0.50f, 0.30f), rulesUdon, nameof(BlackjackRulesManager._SelectClassicPreset));
                AddButtonLocalizedLabel(rulesUI.ClassicPresetButton, "CLASSIC", rulesLocalizedLabels, rulesLocalizedKeys);

                rulesUI.VegasPresetButton = CreateUdonButton("VegasBtn", panel.transform, font, "VEGAS", 17,
                    new Vector2(-245f, 240f), new Vector2(130f, 36f), new Color(0.56f, 0.36f, 0.16f), rulesUdon, nameof(BlackjackRulesManager._SelectVegasPreset));
                AddButtonLocalizedLabel(rulesUI.VegasPresetButton, "VEGAS", rulesLocalizedLabels, rulesLocalizedKeys);

                CreateUdonButton("PrevPresetBtn", panel.transform, font, "<", 20,
                    new Vector2(-135f, 240f), new Vector2(46f, 36f), new Color(0.25f, 0.28f, 0.32f), rulesUdon, nameof(BlackjackRulesManager._PrevPreset));

                rulesUI.SelectedPresetLabel = CreateText("SelectedPreset", panel.transform, font, "Classic", 18, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(-15f, 240f), new Vector2(175f, 32f), Color.white);

                CreateUdonButton("NextPresetBtn", panel.transform, font, ">", 20,
                    new Vector2(105f, 240f), new Vector2(46f, 36f), new Color(0.25f, 0.28f, 0.32f), rulesUdon, nameof(BlackjackRulesManager._NextPreset));

                rulesUI.LoadPresetButton = CreateUdonButton("LoadPresetBtn", panel.transform, font, "LOAD", 17,
                    new Vector2(215f, 240f), new Vector2(120f, 36f), new Color(0.20f, 0.46f, 0.70f), rulesUdon, nameof(BlackjackRulesManager._LoadSelectedPreset));
                AddButtonLocalizedLabel(rulesUI.LoadPresetButton, "LOAD", rulesLocalizedLabels, rulesLocalizedKeys);

                rulesUI.DeletePresetButton = CreateUdonButton("DeletePresetBtn", panel.transform, font, "DEL", 17,
                    new Vector2(360f, 240f), new Vector2(120f, 36f), new Color(0.60f, 0.22f, 0.22f), rulesUdon, nameof(BlackjackRulesManager._DeleteSelectedPreset));
                AddButtonLocalizedLabel(rulesUI.DeletePresetButton, "DEL", rulesLocalizedLabels, rulesLocalizedKeys);

                // Save Custom Preset Row
                rulesUI.PresetNameInput = CreateInputField("PresetNameInput", panel.transform, font, "Enter preset name...",
                    new Vector2(-145f, 194f), new Vector2(430f, 36f));
                AddLocalizedLabel(rulesUI.PresetNameInput.placeholder as TextMeshProUGUI, "Enter preset name...", rulesLocalizedLabels, rulesLocalizedKeys);

                rulesUI.SavePresetButton = CreateUdonButton("SavePresetBtn", panel.transform, font, "SAVE PRESET", 17,
                    new Vector2(165f, 194f), new Vector2(160f, 36f), new Color(0.22f, 0.56f, 0.34f), rulesUdon, nameof(BlackjackRulesManager._SaveCurrentAsPreset));
                AddButtonLocalizedLabel(rulesUI.SavePresetButton, "SAVE PRESET", rulesLocalizedLabels, rulesLocalizedKeys);

                rulesUI.StatusMessageLabel = CreateText("StatusMessage", panel.transform, font, "", 15, FontStyles.Italic, TextAlignmentOptions.Left,
                    new Vector2(355f, 194f), new Vector2(200f, 32f), new Color(1f, 0.85f, 0.45f));

                // 2-Column Rule Toggles (19 rules)
                float leftX = -230f;
                float rightX = 230f;
                float startY = 136f;
                float rowStep = 47f;

                rulesUI.Soft17Value = CreateRuleToggleRow(panel.transform, font, "Dealer Soft 17", leftX, startY - 0 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleDealerSoft17), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.ResplitAcesValue = CreateRuleToggleRow(panel.transform, font, "Resplit Aces", leftX, startY - 1 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleResplitAces), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.DoubleSplitAcesValue = CreateRuleToggleRow(panel.transform, font, "Double Split Aces", leftX, startY - 2 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleDoubleAfterSplitAces), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.HitSplitAcesValue = CreateRuleToggleRow(panel.transform, font, "Hit Split Aces", leftX, startY - 3 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleHitAfterSplitAces), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.SurrenderValue = CreateRuleToggleRow(panel.transform, font, "Surrender", leftX, startY - 4 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleSurrender), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.SurrenderAfterSplitValue = CreateRuleToggleRow(panel.transform, font, "Surrender After Split", leftX, startY - 5 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSurrenderAfterSplit), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.SurrenderVsAceValue = CreateRuleToggleRow(panel.transform, font, "Surrender vs Ace", leftX, startY - 6 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSurrenderVsAce), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.BlackjackPayoutValue = CreateRuleToggleRow(panel.transform, font, "Blackjack Payout", leftX, startY - 7 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleBlackjackPayout), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.SuitedBlackjackValue = CreateRuleToggleRow(panel.transform, font, "Suited BJ Pays 2:1", leftX, startY - 8 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSuitedBlackjack2To1), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.DeckCountValue = CreateRuleStepperRow(panel.transform, font, "Deck Count", leftX, startY - 9 * rowStep, rulesUdon, nameof(BlackjackRulesManager._SubtractDeck), nameof(BlackjackRulesManager._AddDeck), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);

                rulesUI.DoubleAfterSplitValue = CreateRuleToggleRow(panel.transform, font, "Double After Split", rightX, startY - 0 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleDoubleAfterSplit), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.DoubleRestrictionValue = CreateRuleToggleRow(panel.transform, font, "Double Allowed", rightX, startY - 1 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleDoubleRestriction), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.MaxSplitHandsValue = CreateRuleToggleRow(panel.transform, font, "Max Split Hands", rightX, startY - 2 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleMaxSplitHands), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.SplitMatchValue = CreateRuleToggleRow(panel.transform, font, "Split Match", rightX, startY - 3 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSplitExactRankOnly), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.DealerPeekValue = CreateRuleToggleRow(panel.transform, font, "Dealer Peek", rightX, startY - 4 * rowStep, rulesUdon, nameof(BlackjackRulesManager._CycleDealerPeek), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.InsuranceValue = CreateRuleToggleRow(panel.transform, font, "Insurance / Even $", rightX, startY - 5 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleInsurance), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.FiveCardCharlieValue = CreateRuleToggleRow(panel.transform, font, "5-Card Charlie", rightX, startY - 6 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleFiveCardCharlie), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.Split21IsBjValue = CreateRuleToggleRow(panel.transform, font, "Split 21 is BJ", rightX, startY - 7 * rowStep, rulesUdon, nameof(BlackjackRulesManager._ToggleSplit21IsBlackjack), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);
                rulesUI.PenetrationValue = CreateRuleStepperRow(panel.transform, font, "Penetration", rightX, startY - 8 * rowStep, rulesUdon, nameof(BlackjackRulesManager._SubtractPenetration), nameof(BlackjackRulesManager._AddPenetration), ruleButtons, rulesLocalizedLabels, rulesLocalizedKeys);

                rulesUI.RuleButtons = ruleButtons.ToArray();
                rulesUI.LocalizedLabels = rulesLocalizedLabels.ToArray();
                rulesUI.LocalizedLabelKeys = rulesLocalizedKeys.ToArray();
                SetLayerRecursively(canvasGo, DEFAULT_LAYER);

                // Dealer Count Indicator Panel (facing players on opposite side of RulesPanelCanvas)
                Transform existingCountCanvas = root.transform.Find("CountIndicatorCanvas");
                if (existingCountCanvas != null)
                {
                    Object.DestroyImmediate(existingCountCanvas.gameObject);
                }

                GameObject countCanvasGo = CreateWorldCanvas("CountIndicatorCanvas", root.transform, new Vector2(360f, 250f), 0.001f);
                countCanvasGo.transform.localPosition = new Vector3(-1.25f, 1.16f, -0.15f);
                countCanvasGo.transform.localRotation = Quaternion.Euler(14f, 205f, 0f);

                GameObject countPanel = CreatePanel("Panel", countCanvasGo.transform, new Vector2(360f, 250f), new Color(0.06f, 0.11f, 0.08f, 0.94f));
                CountIndicatorUI countUI = countCanvasGo.AddUdonSharpComponent<CountIndicatorUI>();
                countUI.Deck = deck;
                countUI.GameController = controller;
                controller.CountIndicator = countUI;
                UdonBehaviour countUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(countUI);

                countUI.TitleLabel = CreateText("Title", countPanel.transform, font, "SHOE & COUNT", 22, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(0f, 96f), new Vector2(320f, 32f), new Color(1f, 0.86f, 0.38f));

                countUI.CardsRemainingLabel = CreateText("CardsRemaining", countPanel.transform, font, "Cards Left: 312 / 312", 22, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(0f, 48f), new Vector2(320f, 32f), new Color(0.86f, 0.94f, 1f));

                countUI.RunningCountLabel = CreateText("RunningCount", countPanel.transform, font, "Running Count: 0", 22, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(0f, 8f), new Vector2(320f, 32f), new Color(0.58f, 0.96f, 0.65f));

                countUI.TrueCountLabel = CreateText("TrueCount", countPanel.transform, font, "True Count: 0.0", 22, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(0f, -32f), new Vector2(320f, 32f), new Color(0.58f, 0.96f, 0.65f));

                Button toggleCountsBtn = CreateUdonButton("ToggleCountsBtn", countPanel.transform, font, "HIDE COUNTS", 18,
                    new Vector2(0f, -88f), new Vector2(240f, 44f), new Color(0.20f, 0.46f, 0.70f), countUdon, nameof(CountIndicatorUI._ToggleShowCounts));
                countUI.ToggleButtonLabel = toggleCountsBtn.GetComponentInChildren<TextMeshProUGUI>();
                countUI.ToggleButtonCanvasGroup = AddToggleCanvasGroup(toggleCountsBtn.gameObject);
                SetLayerRecursively(countCanvasGo, DEFAULT_LAYER);

                StrategyWallUI strategyWallUI = BuildStrategyWallCanvas(root.transform, font, controller, rulesManager, deck);
                controller.StrategyWall = strategyWallUI;

                SetupDealerLanguageControlsAndLocalization(
                    root,
                    controller,
                    canvasGo.transform,
                    countCanvasGo.transform,
                    strategyWallUI != null ? strategyWallUI.transform : null);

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
            go.layer = DEFAULT_LAYER;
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
            EnsureTriggerCanvasCollider(go, size);

            return go;
        }

        private static BoxCollider EnsureTriggerCanvasCollider(GameObject canvasGo, Vector2 size)
        {
            if (canvasGo == null) return null;
            BoxCollider bc = canvasGo.GetComponent<BoxCollider>();
            if (bc == null) bc = canvasGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = Vector3.zero;
            bc.size = new Vector3(size.x, size.y, 8f);
            return bc;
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
            List<Button> buttonsOut,
            List<TextMeshProUGUI> localizedLabels,
            List<string> localizedKeys)
        {
            TextMeshProUGUI titleTmp = CreateText(title + "_Label", parent, font, title, 18, FontStyles.Normal, TextAlignmentOptions.Left,
                new Vector2(centerX - 110f, centerY), new Vector2(215f, 36f), new Color(0.92f, 0.94f, 0.92f));
            AddLocalizedLabel(titleTmp, title, localizedLabels, localizedKeys);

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
            List<Button> buttonsOut,
            List<TextMeshProUGUI> localizedLabels,
            List<string> localizedKeys)
        {
            TextMeshProUGUI titleTmp = CreateText(title + "_Label", parent, font, title, 18, FontStyles.Normal, TextAlignmentOptions.Left,
                new Vector2(centerX - 110f, centerY), new Vector2(215f, 36f), new Color(0.92f, 0.94f, 0.92f));
            AddLocalizedLabel(titleTmp, title, localizedLabels, localizedKeys);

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

        private static StrategyWallUI BuildStrategyWallCanvas(Transform blackjackRoot, TMP_FontAsset font, Controller controller, BlackjackRulesManager rulesManager, DeckManager deck)
        {
            Transform oldWall = blackjackRoot.Find("StrategyWallCanvas");
            GameObject wallCanvasGo;
            if (oldWall != null)
            {
                wallCanvasGo = oldWall.gameObject;
                RectTransform wallRt = wallCanvasGo.GetComponent<RectTransform>();
                if (wallRt != null)
                {
                    wallRt.sizeDelta = new Vector2(2200f, 1360f);
                }
                EnsureTriggerCanvasCollider(wallCanvasGo, new Vector2(2200f, 1360f));
                for (int i = wallCanvasGo.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(wallCanvasGo.transform.GetChild(i).gameObject);
                }
            }
            else
            {
                wallCanvasGo = CreateWorldCanvas("StrategyWallCanvas", blackjackRoot, new Vector2(2200f, 1360f), 0.0014f);
                wallCanvasGo.transform.localPosition = new Vector3(0f, 2.0f, 5.5f);
                wallCanvasGo.transform.localRotation = Quaternion.identity;
            }

            StrategyWallUI wallUI = wallCanvasGo.GetComponent<StrategyWallUI>();
            if (wallUI == null)
            {
                wallUI = wallCanvasGo.AddUdonSharpComponent<StrategyWallUI>();
            }
            wallUI.GameController = controller;
            wallUI.RulesManager = rulesManager;
            wallUI.Deck = deck;
            UdonBehaviour wallUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(wallUI);

            List<TextMeshProUGUI> wallLocalizedLabels = new List<TextMeshProUGUI>();
            List<string> wallLocalizedKeys = new List<string>();

            // Toggle bar stays always clickable even when the chart wall itself is hidden locally
            Button toggleBtn = CreateUdonButton("ToggleStrategyWallBtn", wallCanvasGo.transform, font, "HIDE STRATEGY CHART", 22,
                new Vector2(0f, -640f), new Vector2(380f, 56f), new Color(0.20f, 0.46f, 0.70f), wallUdon, nameof(StrategyWallUI._ToggleVisibility));
            wallUI.ToggleButtonLabel = toggleBtn.GetComponentInChildren<TextMeshProUGUI>();
            wallUI.ToggleButtonCanvasGroup = AddToggleCanvasGroup(toggleBtn.gameObject);

            GameObject wallContent = new GameObject("WallContentRoot");
            wallContent.transform.SetParent(wallCanvasGo.transform, false);
            RectTransform contentRt = wallContent.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.5f, 0.5f);
            contentRt.anchorMax = new Vector2(0.5f, 0.5f);
            contentRt.sizeDelta = new Vector2(2200f, 1280f);
            contentRt.anchoredPosition = Vector2.zero;
            wallUI.WallContentRoot = wallContent;

            // Back-facing solid wall panel so the wall looks finished from behind the table as well
            GameObject backWall = CreatePanel("WallBack", wallContent.transform, new Vector2(2200f, 1280f), new Color(0.04f, 0.06f, 0.05f, 1f));
            backWall.transform.localPosition = new Vector3(0f, 40f, 6f);
            backWall.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            backWall.GetComponent<Image>().raycastTarget = false;

            GameObject wallPanel = CreatePanel("WallPanel", wallContent.transform, new Vector2(2200f, 1280f), new Color(0.05f, 0.08f, 0.07f, 0.97f));
            wallPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 40f);
            wallPanel.GetComponent<Image>().raycastTarget = false;

            TextMeshProUGUI wallTitle = CreateText("Title", wallPanel.transform, font, "BASIC STRATEGY & COUNT DEVIATIONS", 36, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(0f, 590f), new Vector2(1600f, 46f), new Color(1f, 0.86f, 0.38f));
            wallTitle.raycastTarget = false;
            AddLocalizedLabel(wallTitle, "BASIC STRATEGY & COUNT DEVIATIONS", wallLocalizedLabels, wallLocalizedKeys);

            wallUI.HeaderInfoLabel = CreateText("HeaderInfo", wallPanel.transform, font, "Rule: Classic (S17, DAS, LS, 6D)  |  TC: 0.0  |  Ins/Even$: NO", 22, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(0f, 538f), new Vector2(2040f, 34f), new Color(0.62f, 0.95f, 0.68f));
            wallUI.HeaderInfoLabel.raycastTarget = false;

            // Color-coded legend matching exact chart cell colors
            AddLocalizedLabel(BuildLegendBadge(wallPanel.transform, font, "H = Hit", new Vector2(-650f, 488f), BlackjackStrategyAdvisor.CELL_HIT), "H = Hit", wallLocalizedLabels, wallLocalizedKeys);
            AddLocalizedLabel(BuildLegendBadge(wallPanel.transform, font, "S = Stand", new Vector2(-390f, 488f), BlackjackStrategyAdvisor.CELL_STAND), "S = Stand", wallLocalizedLabels, wallLocalizedKeys);
            AddLocalizedLabel(BuildLegendBadge(wallPanel.transform, font, "D = Double", new Vector2(-130f, 488f), BlackjackStrategyAdvisor.CELL_DOUBLE), "D = Double", wallLocalizedLabels, wallLocalizedKeys);
            AddLocalizedLabel(BuildLegendBadge(wallPanel.transform, font, "Y = Split", new Vector2(130f, 488f), BlackjackStrategyAdvisor.CELL_SPLIT_YES), "Y = Split", wallLocalizedLabels, wallLocalizedKeys);
            AddLocalizedLabel(BuildLegendBadge(wallPanel.transform, font, "N = Don't Split", new Vector2(390f, 488f), BlackjackStrategyAdvisor.CELL_SPLIT_NO), "N = Don't Split", wallLocalizedLabels, wallLocalizedKeys);
            AddLocalizedLabel(BuildLegendBadge(wallPanel.transform, font, "SUR = Surrender", new Vector2(650f, 488f), BlackjackStrategyAdvisor.CELL_SURRENDER), "SUR = Surrender", wallLocalizedLabels, wallLocalizedKeys);

            Image[] backgrounds = new Image[290];
            TextMeshProUGUI[] labels = new TextMeshProUGUI[290];
            int[] classic = BlackjackRuleConfig.CreateClassicRules();

            string[] upcardHeaders = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "A" };
            string[] hardRowNames = { "17+", "16", "15", "14", "13", "12", "11", "10", "9", "8", "5-7" };
            string[] softRowNames = { "A,9", "A,8", "A,7", "A,6", "A,5", "A,4", "A,3", "A,2" };
            string[] pairRowNames = { "A,A", "10,10", "9,9", "8,8", "7,7", "6,6", "5,5", "4,4", "3,3", "2,2" };

            float colStep = 84f;

            // Left Table: Hard Totals (11 rows x 10 cols -> indices 0..109)
            float leftLabelX = -970f;
            float leftStartX = -865f;
            TextMeshProUGUI hardTitle = CreateText("HardTitle", wallPanel.transform, font, "HARD TOTALS", 24, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(-530f, 428f), new Vector2(500f, 32f), new Color(1f, 0.86f, 0.38f));
            hardTitle.raycastTarget = false;
            AddLocalizedLabel(hardTitle, "HARD TOTALS", wallLocalizedLabels, wallLocalizedKeys);
            TextMeshProUGUI hardCorner = CreateText("HardCorner", wallPanel.transform, font, "P \\ D", 18, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(leftLabelX, 382f), new Vector2(96f, 34f), new Color(0.82f, 0.88f, 0.85f));
            hardCorner.raycastTarget = false;
            AddLocalizedLabel(hardCorner, "P \\ D", wallLocalizedLabels, wallLocalizedKeys);

            for (int c = 0; c < 10; c++)
            {
                CreateText("HardCol_" + upcardHeaders[c], wallPanel.transform, font, upcardHeaders[c], 20, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(leftStartX + c * colStep, 382f), new Vector2(78f, 34f), new Color(0.85f, 0.92f, 0.98f)).raycastTarget = false;
            }

            for (int r = 0; r < 11; r++)
            {
                float y = 326f - r * 80f;
                int hardTotal = r <= 9 ? (17 - r) : 6;
                CreateText("HardRow_" + hardRowNames[r], wallPanel.transform, font, hardRowNames[r], 22, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(leftLabelX, y), new Vector2(96f, 72f), new Color(0.92f, 0.94f, 0.92f)).raycastTarget = false;

                for (int c = 0; c < 10; c++)
                {
                    int idx = r * 10 + c;
                    int code = BlackjackStrategyAdvisor.GetHardCellCode(hardTotal, BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(c), classic, 0f);
                    CreateStrategyCell(wallPanel.transform, font, "HardCell_" + r + "_" + c, new Vector2(leftStartX + c * colStep, y), new Vector2(78f, 72f), 24, code, out backgrounds[idx], out labels[idx]);
                }
            }

            // Right Top Table: Soft Totals (8 rows x 10 cols -> indices 110..189)
            float rightLabelX = 90f;
            float rightStartX = 195f;
            TextMeshProUGUI softTitle = CreateText("SoftTitle", wallPanel.transform, font, "SOFT TOTALS", 24, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(530f, 428f), new Vector2(500f, 32f), new Color(1f, 0.86f, 0.38f));
            softTitle.raycastTarget = false;
            AddLocalizedLabel(softTitle, "SOFT TOTALS", wallLocalizedLabels, wallLocalizedKeys);
            TextMeshProUGUI softCorner = CreateText("SoftCorner", wallPanel.transform, font, "P \\ D", 18, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(rightLabelX, 392f), new Vector2(96f, 30f), new Color(0.82f, 0.88f, 0.85f));
            softCorner.raycastTarget = false;
            AddLocalizedLabel(softCorner, "P \\ D", wallLocalizedLabels, wallLocalizedKeys);

            for (int c = 0; c < 10; c++)
            {
                CreateText("SoftCol_" + upcardHeaders[c], wallPanel.transform, font, upcardHeaders[c], 19, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(rightStartX + c * colStep, 392f), new Vector2(78f, 30f), new Color(0.85f, 0.92f, 0.98f)).raycastTarget = false;
            }

            for (int r = 0; r < 8; r++)
            {
                float y = 350f - r * 52f;
                int otherRank = BlackjackCard.RANK_9 - r;
                CreateText("SoftRow_" + softRowNames[r], wallPanel.transform, font, softRowNames[r], 20, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(rightLabelX, y), new Vector2(96f, 46f), new Color(0.92f, 0.94f, 0.92f)).raycastTarget = false;

                for (int c = 0; c < 10; c++)
                {
                    int idx = 110 + r * 10 + c;
                    int code = BlackjackStrategyAdvisor.GetSoftCellCode(otherRank, BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(c), classic, 0f);
                    CreateStrategyCell(wallPanel.transform, font, "SoftCell_" + r + "_" + c, new Vector2(rightStartX + c * colStep, y), new Vector2(78f, 46f), 20, code, out backgrounds[idx], out labels[idx]);
                }
            }

            // Right Bottom Table: Pair Splits (10 rows x 10 cols -> indices 190..289)
            TextMeshProUGUI pairTitle = CreateText("PairTitle", wallPanel.transform, font, "PAIR SPLITS", 24, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(530f, -68f), new Vector2(500f, 32f), new Color(1f, 0.86f, 0.38f));
            pairTitle.raycastTarget = false;
            AddLocalizedLabel(pairTitle, "PAIR SPLITS", wallLocalizedLabels, wallLocalizedKeys);
            TextMeshProUGUI pairCorner = CreateText("PairCorner", wallPanel.transform, font, "PAIR \\ D", 18, FontStyles.Bold, TextAlignmentOptions.Center,
                new Vector2(rightLabelX, -102f), new Vector2(96f, 30f), new Color(0.82f, 0.88f, 0.85f));
            pairCorner.raycastTarget = false;
            AddLocalizedLabel(pairCorner, "PAIR \\ D", wallLocalizedLabels, wallLocalizedKeys);

            for (int c = 0; c < 10; c++)
            {
                CreateText("PairCol_" + upcardHeaders[c], wallPanel.transform, font, upcardHeaders[c], 19, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(rightStartX + c * colStep, -102f), new Vector2(78f, 30f), new Color(0.85f, 0.92f, 0.98f)).raycastTarget = false;
            }

            for (int r = 0; r < 10; r++)
            {
                float y = -146f - r * 50f;
                int pairRank = r == 0 ? BlackjackCard.RANK_ACE : (BlackjackCard.RANK_10 - (r - 1));
                CreateText("PairRow_" + pairRowNames[r], wallPanel.transform, font, pairRowNames[r], 20, FontStyles.Bold, TextAlignmentOptions.Center,
                    new Vector2(rightLabelX, y), new Vector2(96f, 44f), new Color(0.92f, 0.94f, 0.92f)).raycastTarget = false;

                for (int c = 0; c < 10; c++)
                {
                    int idx = 190 + r * 10 + c;
                    int code = BlackjackStrategyAdvisor.GetPairCellCode(pairRank, BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(c), classic, 0f);
                    CreateStrategyCell(wallPanel.transform, font, "PairCell_" + r + "_" + c, new Vector2(rightStartX + c * colStep, y), new Vector2(78f, 44f), 20, code, out backgrounds[idx], out labels[idx]);
                }
            }

            wallUI.CellBackgrounds = backgrounds;
            wallUI.CellLabels = labels;
            wallUI.LocalizedLabels = wallLocalizedLabels.ToArray();
            wallUI.LocalizedLabelKeys = wallLocalizedKeys.ToArray();
            SetLayerRecursively(wallCanvasGo, DEFAULT_LAYER);
            return wallUI;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
            }
        }

        private static CanvasGroup AddToggleCanvasGroup(GameObject go)
        {
            if (go == null) return null;
            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;
            return cg;
        }

        private static TextMeshProUGUI BuildLegendBadge(Transform parent, TMP_FontAsset font, string label, Vector2 pos, int cellCode)
        {
            Color bgColor = StrategyWallUI.GetCellBackgroundColor(cellCode);
            Color fgColor = cellCode == BlackjackStrategyAdvisor.CELL_SURRENDER ? Color.white : new Color(0.08f, 0.08f, 0.08f, 1f);

            GameObject go = CreatePanel("Legend_" + cellCode, parent, new Vector2(230f, 36f), bgColor);
            go.GetComponent<RectTransform>().anchoredPosition = pos;
            go.GetComponent<Image>().raycastTarget = false;

            TextMeshProUGUI tmp = CreateText("Text", go.transform, font, label, 18, FontStyles.Bold, TextAlignmentOptions.Center,
                Vector2.zero, new Vector2(220f, 34f), fgColor);
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void CreateStrategyCell(
            Transform parent,
            TMP_FontAsset font,
            string name,
            Vector2 pos,
            Vector2 size,
            float fontSize,
            int code,
            out Image bgOut,
            out TextMeshProUGUI labelOut)
        {
            Color bgColor = StrategyWallUI.GetCellBackgroundColor(code);
            Color fgColor = code == BlackjackStrategyAdvisor.CELL_SURRENDER ? Color.white : new Color(0.08f, 0.08f, 0.08f, 1f);

            GameObject go = CreatePanel(name, parent, size, bgColor);
            go.GetComponent<RectTransform>().anchoredPosition = pos;
            bgOut = go.GetComponent<Image>();
            bgOut.raycastTarget = false;

            labelOut = CreateText("Label", go.transform, font, BlackjackStrategyAdvisor.GetCellText(code), fontSize, FontStyles.Bold, TextAlignmentOptions.Center,
                Vector2.zero, size, fgColor);
            labelOut.raycastTarget = false;
        }

        private static void SetupDealerLanguageControlsAndLocalization(
            GameObject blackjackRoot,
            Controller controller,
            Transform rulesCanvas,
            Transform countCanvas,
            Transform strategyCanvas)
        {
            DealerUIController dealerUI = blackjackRoot.GetComponentInChildren<DealerUIController>(true);
            if (dealerUI == null)
            {
                Debug.LogWarning("[VRCBlackjack] DealerUIController not found inside Blackjack.prefab; skipping dealer language toggle wiring.");
                return;
            }

            UdonBehaviour controllerUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(controller);
            List<TextMeshProUGUI> toggleLabels = new List<TextMeshProUGUI>();
            List<Transform> excludedFromStaticScan = new List<Transform>();
            if (rulesCanvas != null) excludedFromStaticScan.Add(rulesCanvas);
            if (countCanvas != null) excludedFromStaticScan.Add(countCanvas);
            if (strategyCanvas != null) excludedFromStaticScan.Add(strategyCanvas);

            // 1. Auto Canvas: place Language Toggle as child of Start Game so it follows AutoCanvasActive.anim
            Transform autoStartGame = blackjackRoot.transform.Find("Dealer/Dealer UI Controller/Auto Canvas/Mask/Owner/Start Game");
            if (autoStartGame != null)
            {
                Transform existingAutoToggle = autoStartGame.Find("Language Toggle");
                if (existingAutoToggle != null) Object.DestroyImmediate(existingAutoToggle.gameObject);

                Button autoLangBtn = CloneDealerLanguageButton(
                    autoStartGame.gameObject,
                    autoStartGame,
                    "Language Toggle",
                    new Vector2(1580f, 0f),
                    new Vector2(880f, 460f),
                    controllerUdon,
                    nameof(Controller._ToggleLanguage));
                if (autoLangBtn != null)
                {
                    AddAutoCanvasButtonIfMissing(dealerUI, autoLangBtn);
                    TextMeshProUGUI lbl = autoLangBtn.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (lbl != null) toggleLabels.Add(lbl);
                    excludedFromStaticScan.Add(autoLangBtn.transform);
                }
            }
            else
            {
                Debug.LogWarning("[VRCBlackjack] Could not find Auto Canvas Start Game button in Blackjack.prefab.");
            }

            // 2. Manual Canvas: shift Start Game left and place Language Toggle beside it under Mask/Owner
            Transform manualOwner = blackjackRoot.transform.Find("Dealer/Dealer UI Controller/Manual Canvas/Manual Dealer Canvas/Mask/Owner");
            Transform manualStartGame = manualOwner != null ? manualOwner.Find("Start Game") : null;
            if (manualOwner != null && manualStartGame != null)
            {
                Transform existingManualToggle = manualOwner.Find("Language Toggle");
                if (existingManualToggle != null) Object.DestroyImmediate(existingManualToggle.gameObject);

                RectTransform manualStartRt = manualStartGame.GetComponent<RectTransform>();
                if (manualStartRt != null)
                {
                    manualStartRt.anchoredPosition = new Vector2(-420f, -132f);
                    manualStartRt.sizeDelta = new Vector2(1500f, 460f);
                }

                Button manualLangBtn = CloneDealerLanguageButton(
                    manualStartGame.gameObject,
                    manualOwner,
                    "Language Toggle",
                    new Vector2(780f, -132f),
                    new Vector2(760f, 460f),
                    controllerUdon,
                    nameof(Controller._ToggleLanguage));
                if (manualLangBtn != null)
                {
                    TextMeshProUGUI lbl = manualLangBtn.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (lbl != null) toggleLabels.Add(lbl);
                    excludedFromStaticScan.Add(manualLangBtn.transform);
                }
            }
            else
            {
                Debug.LogWarning("[VRCBlackjack] Could not find Manual Canvas Start Game button in Blackjack.prefab.");
            }

            dealerUI.LanguageToggleLabels = toggleLabels.ToArray();

            List<TextMeshProUGUI> dealerTmpLabels;
            List<string> dealerTmpKeys;
            List<Text> unusedLegacyLabels;
            List<string> unusedLegacyKeys;
            CollectStaticLocalizedLabels(
                blackjackRoot.transform,
                excludedFromStaticScan.ToArray(),
                out dealerTmpLabels,
                out dealerTmpKeys,
                out unusedLegacyLabels,
                out unusedLegacyKeys);

            dealerUI.LocalizedLabels = dealerTmpLabels.ToArray();
            dealerUI.LocalizedLabelKeys = dealerTmpKeys.ToArray();
        }

        private static Button CloneDealerLanguageButton(
            GameObject templateButton,
            Transform parent,
            string name,
            Vector2 anchoredPos,
            Vector2 size,
            UdonBehaviour targetUdon,
            string eventName)
        {
            GameObject go = Object.Instantiate(templateButton, parent, false);
            go.name = name;
            go.SetActive(true);

            // Remove any nested clone of Language Toggle if present
            Transform nestedToggle = go.transform.Find(name);
            if (nestedToggle != null) Object.DestroyImmediate(nestedToggle.gameObject);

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
                tmp.text = BlackjackLocalization.GetLanguageToggleButtonText(BlackjackLocalization.LANG_EN);
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 40f;
                tmp.fontSizeMax = 140f;
            }

            return btn;
        }

        private static void AddAutoCanvasButtonIfMissing(DealerUIController dealerUI, Button button)
        {
            if (dealerUI == null || button == null) return;
            List<Button> list = new List<Button>();
            if (dealerUI.AutoCanvasButtons != null)
            {
                for (int i = 0; i < dealerUI.AutoCanvasButtons.Length; i++)
                {
                    Button existing = dealerUI.AutoCanvasButtons[i];
                    if (existing != null && !list.Contains(existing))
                    {
                        list.Add(existing);
                    }
                }
            }
            if (!list.Contains(button))
            {
                list.Add(button);
            }
            dealerUI.AutoCanvasButtons = list.ToArray();
        }

        private static void AddLocalizedLabel(TextMeshProUGUI label, string englishKey, List<TextMeshProUGUI> labelsOut, List<string> keysOut)
        {
            if (label == null || string.IsNullOrEmpty(englishKey)) return;
            labelsOut.Add(label);
            keysOut.Add(englishKey);
        }

        private static void AddButtonLocalizedLabel(Button button, string englishKey, List<TextMeshProUGUI> labelsOut, List<string> keysOut)
        {
            if (button == null || string.IsNullOrEmpty(englishKey)) return;
            TextMeshProUGUI tmp = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                labelsOut.Add(tmp);
                keysOut.Add(englishKey);
            }
        }

        private static bool IsUnderAnyTransform(Transform t, Transform[] excluded)
        {
            if (t == null || excluded == null) return false;
            for (int i = 0; i < excluded.Length; i++)
            {
                if (excluded[i] != null && (t == excluded[i] || t.IsChildOf(excluded[i])))
                {
                    return true;
                }
            }
            return false;
        }

        private static void CollectStaticLocalizedLabels(
            Transform root,
            Transform[] excluded,
            out List<TextMeshProUGUI> tmpLabels,
            out List<string> tmpKeys,
            out List<Text> legacyLabels,
            out List<string> legacyKeys)
        {
            tmpLabels = new List<TextMeshProUGUI>();
            tmpKeys = new List<string>();
            legacyLabels = new List<Text>();
            legacyKeys = new List<string>();

            TextMeshProUGUI[] allTmp = root.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < allTmp.Length; i++)
            {
                TextMeshProUGUI tmp = allTmp[i];
                if (tmp == null || IsUnderAnyTransform(tmp.transform, excluded)) continue;
                string key = tmp.text != null ? tmp.text.Trim() : "";
                if (string.IsNullOrEmpty(key)) continue;
                string translated = BlackjackLocalization.TranslateStaticText(key, BlackjackLocalization.LANG_ZH_CN);
                if (translated != key)
                {
                    tmpLabels.Add(tmp);
                    tmpKeys.Add(key);
                }
            }

            Text[] allLegacy = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < allLegacy.Length; i++)
            {
                Text txt = allLegacy[i];
                if (txt == null || IsUnderAnyTransform(txt.transform, excluded)) continue;
                string key = txt.text != null ? txt.text.Trim() : "";
                if (string.IsNullOrEmpty(key)) continue;
                string translated = BlackjackLocalization.TranslateStaticText(key, BlackjackLocalization.LANG_ZH_CN);
                if (translated != key)
                {
                    legacyLabels.Add(txt);
                    legacyKeys.Add(key);
                }
            }
        }

        private static void ConfigureChineseFontFallback()
        {
            string[] allFontGuids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            TMP_FontAsset cjkFallback = null;
            List<TMP_FontAsset> blackjackFonts = new List<TMP_FontAsset>();

            for (int i = 0; i < allFontGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(allFontGuids[i]);
                TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (asset == null) continue;

                if (path.StartsWith("Assets/VRCBlackjack/Fonts/"))
                {
                    blackjackFonts.Add(asset);
                }

                if (cjkFallback == null && (asset.HasCharacter('牌', false, false) || asset.HasCharacter('简', false, false)))
                {
                    cjkFallback = asset;
                }
            }

            if (cjkFallback == null)
            {
                Debug.LogWarning("[VRCBlackjack] No Simplified Chinese TMP_FontAsset found in the project. Import a CJK font (e.g. Noto Sans SC), generate a TMP Font Asset (Atlas Population Mode: Dynamic or CJK glyph set), and re-run 'Tools/VRCBlackjack/Setup Rules & Action UI on Prefabs' to wire it automatically as a fallback.");
                return;
            }

            int updated = 0;
            for (int i = 0; i < blackjackFonts.Count; i++)
            {
                TMP_FontAsset target = blackjackFonts[i];
                if (target == null || target == cjkFallback) continue;
                if (target.fallbackFontAssetTable == null)
                {
                    target.fallbackFontAssetTable = new List<TMP_FontAsset>();
                }
                if (!target.fallbackFontAssetTable.Contains(cjkFallback))
                {
                    target.fallbackFontAssetTable.Add(cjkFallback);
                    EditorUtility.SetDirty(target);
                    updated++;
                }
            }

            if (updated > 0)
            {
                Debug.Log($"[VRCBlackjack] Added '{cjkFallback.name}' as Simplified Chinese fallback font on {updated} VRCBlackjack TMP font asset(s).");
            }
        }
    }
}
