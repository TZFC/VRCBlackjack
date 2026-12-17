using TMPro;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class CutDeckVisual : UdonSharpBehaviour
    {
        public Player SeatPlayer;
        public Controller GameController;
        public DeckManager Deck;

        [Header("Visual Hierarchy")]
        public GameObject VisualRoot;
        public Transform StackContainer;
        public GameObject HoleCardPrefab;
        public RectTransform CutZonesCanvasRect;
        public TextMeshProUGUI PromptLabel;

        private const int CARDS_PER_DECK_VISUAL = 6;
        private const float CARD_THICKNESS = 0.0024f;
        private const float MIN_CANVAS_HEIGHT_METERS = 0.09f;

        private GameObject[] _spawnedCards = new GameObject[48];
        private int _spawnedDeckCount = -1;
        private bool _lastVisible = false;
        private int _lastCutterSeat = -999;

        private void Start()
        {
            RefreshVisual(true);
        }

        private void Update()
        {
            RefreshVisual(false);
        }

        public void RefreshVisual(bool forceRebuild)
        {
            Controller ctrl = GameController != null ? GameController : (SeatPlayer != null ? SeatPlayer.BlackjackController : null);
            DeckManager dm = Deck != null ? Deck : (ctrl != null ? ctrl.Deck : null);

            bool shouldShow = ctrl != null
                && SeatPlayer != null
                && ctrl.RoundPhase == Controller.PHASE_CUT_DECK
                && ctrl.CutterSeatIndex == SeatPlayer.PlayerNum;

            int decks = dm != null ? BlackjackShoe.ClampDeckCount(dm.NumberOfDecks) : 6;
            int cutterSeat = ctrl != null ? ctrl.CutterSeatIndex : -1;

            if (!forceRebuild && shouldShow == _lastVisible && (!shouldShow || decks == _spawnedDeckCount) && cutterSeat == _lastCutterSeat)
            {
                return;
            }

            _lastVisible = shouldShow;
            _lastCutterSeat = cutterSeat;

            if (VisualRoot != null)
            {
                VisualRoot.SetActive(shouldShow);
            }

            if (CutZonesCanvasRect != null)
            {
                bool localCanCut = shouldShow && IsLocalPlayerCutter();
                CutZonesCanvasRect.gameObject.SetActive(localCanCut);
            }

            if (PromptLabel != null)
            {
                if (IsLocalPlayerCutter())
                {
                    PromptLabel.text = "CUT THE DECK\nClick middle of stack";
                }
                else
                {
                    PromptLabel.text = "Waiting for Player " + (SeatPlayer != null ? SeatPlayer.PlayerNum + 1 : 1) + " to cut...";
                }
            }

            if (shouldShow && (forceRebuild || decks != _spawnedDeckCount))
            {
                RebuildCardStack(decks);
            }
        }

        private bool IsLocalPlayerCutter()
        {
            if (SeatPlayer == null) return false;
            if (SeatPlayer.isOwner) return true;
            VRCPlayerApi owner = Networking.GetOwner(SeatPlayer.gameObject);
            return owner != null && owner.isLocal && SeatPlayer.ImInThis;
        }

        private void RebuildCardStack(int decks)
        {
            ClearSpawnedStack();
            _spawnedDeckCount = decks;

            if (StackContainer == null || HoleCardPrefab == null) return;

            int visualCount = decks * CARDS_PER_DECK_VISUAL;
            if (visualCount > _spawnedCards.Length)
            {
                visualCount = _spawnedCards.Length;
            }

            for (int i = 0; i < visualCount; i++)
            {
                GameObject card = Instantiate(HoleCardPrefab);
                card.transform.SetParent(StackContainer, false);
                // StackContainer is rotated Euler(90, 0, 0), so local -Z lifts each card upward in World +Y.
                card.transform.localPosition = new Vector3(0f, 0f, -i * CARD_THICKNESS);
                _spawnedCards[i] = card;
            }

            if (CutZonesCanvasRect != null)
            {
                float stackHeight = visualCount * CARD_THICKNESS;
                float canvasWorldHeight = Mathf.Max(MIN_CANVAS_HEIGHT_METERS, stackHeight);
                float canvasScaleY = CutZonesCanvasRect.localScale.y > 0.00001f ? CutZonesCanvasRect.localScale.y : 0.001f;
                CutZonesCanvasRect.sizeDelta = new Vector2(120f, canvasWorldHeight / canvasScaleY);
                CutZonesCanvasRect.localPosition = new Vector3(0f, stackHeight * 0.5f, 0.06f);
            }
        }

        private void ClearSpawnedStack()
        {
            if (_spawnedCards == null) return;
            for (int i = 0; i < _spawnedCards.Length; i++)
            {
                if (_spawnedCards[i] != null)
                {
                    Destroy(_spawnedCards[i]);
                    _spawnedCards[i] = null;
                }
            }
        }

        private void SubmitCut(int cutPercent)
        {
            if (SeatPlayer != null)
            {
                SeatPlayer.CutDeckAtPercent(cutPercent);
            }
        }

        public void _Cut10() { SubmitCut(10); }
        public void _Cut20() { SubmitCut(20); }
        public void _Cut30() { SubmitCut(30); }
        public void _Cut40() { SubmitCut(40); }
        public void _Cut50() { SubmitCut(50); }
        public void _Cut60() { SubmitCut(60); }
        public void _Cut70() { SubmitCut(70); }
        public void _Cut80() { SubmitCut(80); }
        public void _Cut90() { SubmitCut(90); }
    }
}
