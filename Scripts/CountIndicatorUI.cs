using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class CountIndicatorUI : UdonSharpBehaviour
    {
        public DeckManager Deck;

        [Header("UI Elements")]
        public TextMeshProUGUI CardsRemainingLabel;
        public TextMeshProUGUI RunningCountLabel;
        public TextMeshProUGUI TrueCountLabel;
        public TextMeshProUGUI ToggleButtonLabel;
        public CanvasGroup ToggleButtonCanvasGroup;

        private const float HIDDEN_TOGGLE_ALPHA = 0.05f;

        // Strictly local to each player.
        private bool _showCounts = true;
        private int _lastRemaining = -999;
        private int _lastRunning = -99999;
        private int _lastTrueTenths = -99999;
        private bool _lastShowCounts = true;
        private bool _initialized = false;

        private void Start()
        {
            gameObject.layer = 0;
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
            RefreshDisplay(true);
        }

        private void Update()
        {
            RefreshDisplay(false);
        }

        public void _ToggleShowCounts()
        {
            _showCounts = !_showCounts;
            RefreshDisplay(true);
        }

        public bool IsShowingCounts()
        {
            return _showCounts;
        }

        public void RefreshDisplay(bool force)
        {
            if (Deck == null) return;

            int remaining = Deck.GetCardsRemaining();
            int total = Deck.GetTotalShoeCards();
            int running = Deck.RunningCount;
            float trueCount = Deck.GetTrueCount();
            int trueTenths = BlackjackShoe.TruncateTrueCountTenths(trueCount);

            if (!force
                && _initialized
                && remaining == _lastRemaining
                && running == _lastRunning
                && trueTenths == _lastTrueTenths
                && _showCounts == _lastShowCounts)
            {
                return;
            }

            _initialized = true;
            _lastRemaining = remaining;
            _lastRunning = running;
            _lastTrueTenths = trueTenths;
            _lastShowCounts = _showCounts;

            if (CardsRemainingLabel != null)
            {
                CardsRemainingLabel.text = "Cards Left: " + remaining + " / " + total;
            }

            if (_showCounts)
            {
                if (RunningCountLabel != null)
                {
                    RunningCountLabel.text = "Running Count: " + FormatSignedInt(running);
                }

                if (TrueCountLabel != null)
                {
                    TrueCountLabel.text = "True Count: " + FormatSignedTenths(trueTenths);
                }

                if (ToggleButtonLabel != null)
                {
                    ToggleButtonLabel.text = "HIDE COUNTS";
                }
            }
            else
            {
                if (RunningCountLabel != null)
                {
                    RunningCountLabel.text = "Running Count: HIDDEN";
                }

                if (TrueCountLabel != null)
                {
                    TrueCountLabel.text = "True Count: HIDDEN";
                }

                if (ToggleButtonLabel != null)
                {
                    ToggleButtonLabel.text = "SHOW COUNTS";
                }
            }

            ApplyToggleButtonAlpha(_showCounts);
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

        private string FormatSignedInt(int val)
        {
            if (val > 0) return "+" + val;
            return val.ToString();
        }

        private string FormatSignedTenths(int tenths)
        {
            if (tenths == 0) return "0.0";
            string sign = tenths > 0 ? "+" : "-";
            int abs = tenths < 0 ? -tenths : tenths;
            int whole = abs / 10;
            int frac = abs % 10;
            return sign + whole + "." + frac;
        }
    }
}
