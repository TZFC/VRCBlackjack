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

        [Header("UI Hierarchy")]
        public GameObject WallContentRoot;
        public TextMeshProUGUI ToggleButtonLabel;
        public CanvasGroup ToggleButtonCanvasGroup;
        public TextMeshProUGUI HeaderInfoLabel;
        public TextMeshProUGUI[] StaticLabels;
        public string[] StaticLabelKeys;

        // Row-major flattened arrays of length 300:
        // Hard Totals: 12 rows (18+, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 5-7) x 10 cols = 120 [0..119]
        // Soft Totals: 8 rows  (A9, A8, A7, A6, A5, A4, A3, A2)                x 10 cols = 80  [120..199]
        // Pair Splits: 10 rows (AA, 10-10, 99, 88, 77, 66, 55, 44, 33, 22)     x 10 cols = 100 [200..299]
        public Image[] CellBackgrounds;
        public TextMeshProUGUI[] CellLabels;

        private const int COLS = 10;
        private const int HARD_ROWS = 12;
        private const int SOFT_ROWS = 8;
        private const int PAIR_ROWS = 10;
        private const int TOTAL_CELLS = (HARD_ROWS + SOFT_ROWS + PAIR_ROWS) * COLS;
        private const float HIDDEN_TOGGLE_ALPHA = 0.05f;

        // Strictly local to each player; default OFF.
        private bool _visible = false;
        private float _nextCheckTime = 0f;
        private string _lastRuleSig = "";
        private int _lastRunningCount = -99999;
        private int _lastVisibleDealt = -99999;
        private int _lastTotalShoeCards = -99999;
        private int _lastLang = -1;
        private bool _hasCachedState = false;

        private int GetLang()
        {
            if (RulesManager != null && RulesManager.GameController != null)
                return RulesManager.GameController.GetLocalLanguage();
            if (Deck != null && Deck.GameController != null)
                return Deck.GameController.GetLocalLanguage();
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
                        StaticLabels[i].text = BlackjackLocalization.TranslateStaticText(StaticLabelKeys[i], lang);
                }
            }
        }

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
            ApplyVisibility();
            if (_visible) RefreshChart(true);
        }

        private void Update()
        {
            int lang = GetLang();
            if (lang != _lastLang)
            {
                _lastLang = lang;
                ApplyVisibility();
                if (_visible) RefreshChart(true);
            }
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
                ToggleButtonLabel.text = BlackjackLocalization.TranslateStaticText(
                    _visible ? "HIDE STRATEGY CHART" : "SHOW STRATEGY CHART", GetLang());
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

            int runningCount = Deck != null ? Deck.RunningCount : 0;
            int visibleDealt = Deck != null ? Deck.VisibleCardsDealt : 0;
            int totalShoeCards = Deck != null ? Deck.GetTotalShoeCards() : 0;
            float tc = Deck != null ? Deck.GetTrueCount() : 0f;
            int truncTenths = BlackjackShoe.TruncateTrueCountTenths(tc);
            string ruleSig = presetName + "|" + BlackjackRuleConfig.SerializeRules(rules);

            int lang = GetLang();
            if (!force
                && _hasCachedState
                && lang == _lastLang
                && runningCount == _lastRunningCount
                && visibleDealt == _lastVisibleDealt
                && totalShoeCards == _lastTotalShoeCards
                && ruleSig == _lastRuleSig)
            {
                return;
            }

            _hasCachedState = true;
            _lastLang = lang;
            _lastRunningCount = runningCount;
            _lastVisibleDealt = visibleDealt;
            _lastTotalShoeCards = totalShoeCards;
            _lastRuleSig = ruleSig;
            ApplyStaticLabels(lang);

            UpdateHeaderLabel(presetName, rules, tc, truncTenths);

            // 1. Hard Totals (rows 0..11): 18+, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 6
            for (int r = 0; r < HARD_ROWS; r++)
            {
                int hardTotal = r <= 10 ? (18 - r) : 6;
                for (int c = 0; c < COLS; c++)
                {
                    int up = BlackjackStrategyAdvisor.GetDealerUpcardIndexForColumn(c);
                    int code = BlackjackStrategyAdvisor.GetHardCellCode(hardTotal, up, rules, tc);
                    SetCell(r * COLS + c, code);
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
                    SetCell(softBase + r * COLS + c, code);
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
                    SetCell(pairBase + r * COLS + c, code);
                }
            }
        }

        private void SetCell(int index, int code)
        {
            Color bg = GetCellBackgroundColor(code);
            Color fg = code == BlackjackStrategyAdvisor.CELL_SURRENDER ? Color.white : new Color(0.08f, 0.08f, 0.08f, 1f);
            string text = BlackjackStrategyAdvisor.GetCellText(code);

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

        private void UpdateHeaderLabel(string presetName, int[] rules, float tc, int trueTenths)
        {
            if (HeaderInfoLabel == null || rules == null) return;

            string s17 = rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0 ? "H17" : "S17";
            string das = rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0 ? "DAS" : "NDAS";
            int surrMode = rules[BlackjackRuleConfig.RULE_SURRENDER];
            string surrStr = surrMode == BlackjackRuleConfig.SURRENDER_EARLY
                ? "ES"
                : (surrMode == BlackjackRuleConfig.SURRENDER_LATE ? "LS" : "NoSUR");
            int decks = rules[BlackjackRuleConfig.RULE_DECK_COUNT];

            bool insEnabled = rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] != 0;
            bool insTake = insEnabled && BlackjackStrategyAdvisor.GetBestInsuranceAction(rules, tc) == BlackjackStrategyAdvisor.ACTION_INSURANCE_YES;
            HeaderInfoLabel.text = BlackjackLocalization.FormatStrategyHeader(
                presetName, s17, das, surrStr, decks, FormatSignedTenths(trueTenths), insEnabled, insTake, GetLang());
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
