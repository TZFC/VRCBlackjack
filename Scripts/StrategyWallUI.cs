using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class StrategyWallUI : UdonSharpBehaviour
    {
        public BlackjackRulesManager RulesManager;
        public DeckManager Deck;
        public Controller GameController;

        [Header("UI Hierarchy")]
        public GameObject WallContentRoot;
        public TextMeshProUGUI ToggleButtonLabel;
        public CanvasGroup ToggleButtonCanvasGroup;
        public TextMeshProUGUI HeaderInfoLabel;

        [Header("Localization")]
        public TextMeshProUGUI[] LocalizedLabels;
        public string[] LocalizedLabelKeys;

        // Row-major flattened arrays of length 290:
        // Hard Totals: 11 rows (17+, 16, 15, 14, 13, 12, 11, 10, 9, 8, 5-7) x 10 cols = 110 [0..109]
        // Soft Totals: 8 rows  (A9, A8, A7, A6, A5, A4, A3, A2)                x 10 cols = 80  [110..189]
        // Pair Splits: 10 rows (AA, 10-10, 99, 88, 77, 66, 55, 44, 33, 22)     x 10 cols = 100 [190..289]
        public Image[] CellBackgrounds;
        public TextMeshProUGUI[] CellLabels;

        private const int COLS = 10;
        private const int HARD_ROWS = 11;
        private const int SOFT_ROWS = 8;
        private const int PAIR_ROWS = 10;
        private const int TOTAL_CELLS = (HARD_ROWS + SOFT_ROWS + PAIR_ROWS) * COLS;
        private const float HIDDEN_TOGGLE_ALPHA = 0.05f;

        // Strictly local to each player; default OFF.
        private bool _visible = false;
        private float _nextCheckTime = 0f;
        private string _lastRuleSig = "";
        private int _lastTrueTenths = -99999;
        private int _lastLanguage = -1;

        private void Start()
        {
            gameObject.layer = 0;
            if (WallContentRoot != null) WallContentRoot.layer = 0;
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
            ApplyLanguage(GetCurrentLanguage());
            ApplyVisibility();
            if (_visible) RefreshChart(true);
        }

        private int GetCurrentLanguage()
        {
            Controller ctrl = GameController != null ? GameController : (RulesManager != null ? RulesManager.GameController : null);
            return ctrl != null ? ctrl.Language : BlackjackLocalization.LANG_EN;
        }

        public void ApplyLanguage(int lang)
        {
            if (LocalizedLabels != null && LocalizedLabelKeys != null)
            {
                int count = LocalizedLabels.Length < LocalizedLabelKeys.Length ? LocalizedLabels.Length : LocalizedLabelKeys.Length;
                for (int i = 0; i < count; i++)
                {
                    if (LocalizedLabels[i] != null)
                    {
                        LocalizedLabels[i].text = BlackjackLocalization.TranslateStaticText(LocalizedLabelKeys[i], lang);
                    }
                }
            }
            if (ToggleButtonLabel != null)
            {
                ToggleButtonLabel.text = BlackjackLocalization.GetStrategyToggleText(_visible, lang);
            }
            if (_visible)
            {
                RefreshChart(true);
            }
        }

        private void Update()
        {
            if (!_visible) return;
            float now = Time.unscaledTime;
            if (now < _nextCheckTime) return;
            _nextCheckTime = now + 0.2f;
            RefreshChart(false);
        }

        public void _ToggleVisibility()
        {
            _visible = !_visible;
            ApplyVisibility();
            if (_visible)
            {
                RefreshChart(true);
            }
        }

        private void ApplyVisibility()
        {
            if (WallContentRoot != null)
            {
                WallContentRoot.SetActive(_visible);
            }
            if (ToggleButtonLabel != null)
            {
                ToggleButtonLabel.text = BlackjackLocalization.GetStrategyToggleText(_visible, GetCurrentLanguage());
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

        public void RefreshChart(bool force)
        {
            if (CellBackgrounds == null || CellLabels == null || CellBackgrounds.Length < TOTAL_CELLS || CellLabels.Length < TOTAL_CELLS)
            {
                return;
            }

            int[] rules = RulesManager != null ? RulesManager.GetRules() : BlackjackRuleConfig.CreateClassicRules();
            string presetName = RulesManager != null && !string.IsNullOrEmpty(RulesManager.ActivePresetName)
                ? RulesManager.ActivePresetName
                : BlackjackRuleConfig.PRESET_CLASSIC_NAME;

            int lang = GetCurrentLanguage();
            float tc = Deck != null ? Deck.GetTrueCount() : 0f;
            int trueTenths = Mathf.RoundToInt(tc * 10f);
            string ruleSig = presetName + "|" + BlackjackRuleConfig.SerializeRules(rules);

            if (!force && trueTenths == _lastTrueTenths && ruleSig == _lastRuleSig && lang == _lastLanguage)
            {
                return;
            }

            _lastTrueTenths = trueTenths;
            _lastRuleSig = ruleSig;
            _lastLanguage = lang;

            UpdateHeaderLabel(presetName, rules, tc, trueTenths, lang);

            // 1. Hard Totals (rows 0..10): 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 6
            for (int r = 0; r < HARD_ROWS; r++)
            {
                int hardTotal = r <= 9 ? (17 - r) : 6;
                for (int c = 0; c < COLS; c++)
                {
                    int up = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(c);
                    int code = BlackjackStrategyAdvisor.GetHardCellCode(hardTotal, up, rules, tc);
                    SetCell(r * COLS + c, code, lang);
                }
            }

            // 2. Soft Totals (rows 0..7): A9 (rank 9) down to A2 (rank 2)
            int softBase = HARD_ROWS * COLS;
            for (int r = 0; r < SOFT_ROWS; r++)
            {
                int otherRank = BlackjackCard.RANK_9 - r;
                for (int c = 0; c < COLS; c++)
                {
                    int up = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(c);
                    int code = BlackjackStrategyAdvisor.GetSoftCellCode(otherRank, up, rules, tc);
                    SetCell(softBase + r * COLS + c, code, lang);
                }
            }

            // 3. Pair Splits (rows 0..9): AA (14), 10-10 (10), 99 (9), ..., 22 (2)
            int pairBase = (HARD_ROWS + SOFT_ROWS) * COLS;
            for (int r = 0; r < PAIR_ROWS; r++)
            {
                int pairRank = r == 0 ? BlackjackCard.RANK_ACE : (BlackjackCard.RANK_10 - (r - 1));
                for (int c = 0; c < COLS; c++)
                {
                    int up = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(c);
                    int code = BlackjackStrategyAdvisor.GetPairCellCode(pairRank, up, rules, tc);
                    SetCell(pairBase + r * COLS + c, code, lang);
                }
            }
        }

        private void SetCell(int index, int code, int lang)
        {
            Color bg = GetCellBackgroundColor(code);
            Color fg = code == BlackjackStrategyAdvisor.CELL_SURRENDER ? Color.white : new Color(0.08f, 0.08f, 0.08f, 1f);
            string text = BlackjackLocalization.GetStrategyCellText(code, lang);

            if (CellBackgrounds[index] != null)
            {
                CellBackgrounds[index].color = bg;
            }
            if (CellLabels[index] != null)
            {
                CellLabels[index].text = text;
                CellLabels[index].color = fg;
            }
        }

        public static Color GetCellBackgroundColor(int code)
        {
            if (code == BlackjackStrategyAdvisor.CELL_STAND)
            {
                return new Color(1.0f, 0.88f, 0.22f, 1f); // Yellow: Stand
            }
            if (code == BlackjackStrategyAdvisor.CELL_DOUBLE || code == BlackjackStrategyAdvisor.CELL_SPLIT_YES)
            {
                return new Color(0.28f, 0.82f, 0.36f, 1f); // Green: Double / Split
            }
            if (code == BlackjackStrategyAdvisor.CELL_SURRENDER)
            {
                return new Color(0.26f, 0.56f, 0.96f, 1f); // Blue: Surrender
            }
            return new Color(0.95f, 0.95f, 0.95f, 1f); // White: Hit / Don't Split
        }

        private void UpdateHeaderLabel(string presetName, int[] rules, float tc, int trueTenths, int lang)
        {
            if (HeaderInfoLabel == null || rules == null) return;
            HeaderInfoLabel.text = BlackjackLocalization.FormatStrategyHeader(presetName, rules, tc, FormatSignedTenths(trueTenths), lang);
        }

        private string FormatSignedTenths(int tenths)
        {
            if (tenths == 0) return "0.0";
            string sign = tenths > 0 ? "+" : "-";
            int abs = tenths < 0 ? -tenths : tenths;
            return sign + (abs / 10) + "." + (abs % 10);
        }
    }
}
