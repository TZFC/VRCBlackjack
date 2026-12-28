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
        public TextMeshProUGUI CutMiddleLabel;

        private const int CARDS_PER_DECK_VISUAL = 12;
        private const float CARD_SPACING = 0.0045f;
        private const float CARD_HALF_HEIGHT = 0.044f;
        private const float MIN_CANVAS_WIDTH_METERS = 0.14f;
        private const float CANVAS_HEIGHT_PIXELS = 130f;
        private const float CANVAS_TOP_Y = 0.095f;

        private GameObject[] _spawnedCards = new GameObject[96];
        private int _spawnedDeckCount = -1;
        private bool _lastVisible = false;
        private int _lastCutterSeat = -999;
        private int _lastLanguage = -1;

        private void Start()
        {
            EnsureCutCanvasInteractable();
            RefreshVisual(true);
        }

        private void Update()
        {
            RefreshVisual(false);
        }

        public void ApplyLanguage(int lang)
        {
            RefreshVisual(true);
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
            int lang = ctrl != null ? ctrl.Language : BlackjackLocalization.LANG_EN;

            if (!forceRebuild && shouldShow == _lastVisible && (!shouldShow || decks == _spawnedDeckCount) && cutterSeat == _lastCutterSeat && lang == _lastLanguage)
            {
                return;
            }

            _lastVisible = shouldShow;
            _lastCutterSeat = cutterSeat;
            _lastLanguage = lang;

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
                int seatNum = SeatPlayer != null ? SeatPlayer.PlayerNum + 1 : 1;
                PromptLabel.text = BlackjackLocalization.FormatCutDeckPrompt(IsLocalPlayerCutter(), seatNum, lang);
            }

            if (CutMiddleLabel != null)
            {
                CutMiddleLabel.text = BlackjackLocalization.TranslateStaticText("CUT", lang);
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

            float totalWidth = (visualCount - 1) * CARD_SPACING;
            float startX = totalWidth * 0.5f;
            Quaternion cardRot = Quaternion.Euler(0f, 90f, 90f);

            for (int i = 0; i < visualCount; i++)
            {
                GameObject card = Instantiate(HoleCardPrefab);
                card.transform.SetParent(StackContainer, false);
                // In Player 0 space +X is left and -X is right; Euler(0, 90, 90) stands cards on their long edge facing left.
                card.transform.localPosition = new Vector3(startX - i * CARD_SPACING, CARD_HALF_HEIGHT, 0f);
                card.transform.localRotation = cardRot;
                _spawnedCards[i] = card;
            }

            if (CutZonesCanvasRect != null)
            {
                float canvasWorldWidth = Mathf.Max(MIN_CANVAS_WIDTH_METERS, totalWidth + 0.02f);
                float canvasScaleX = CutZonesCanvasRect.localScale.x > 0.00001f ? CutZonesCanvasRect.localScale.x : 0.001f;
                CutZonesCanvasRect.sizeDelta = new Vector2(canvasWorldWidth / canvasScaleX, CANVAS_HEIGHT_PIXELS);
                CutZonesCanvasRect.localPosition = new Vector3(0f, CANVAS_TOP_Y, 0f);
                EnsureCutCanvasInteractable();
            }
        }

        private void EnsureCutCanvasInteractable()
        {
            if (CutZonesCanvasRect == null) return;
            GameObject go = CutZonesCanvasRect.gameObject;
            go.layer = 0;
            BoxCollider bc = go.GetComponent<BoxCollider>();
            if (bc != null)
            {
                bc.isTrigger = true;
                bc.center = Vector3.zero;
                bc.size = new Vector3(CutZonesCanvasRect.sizeDelta.x, CutZonesCanvasRect.sizeDelta.y, 8f);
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
