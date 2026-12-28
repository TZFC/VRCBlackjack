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
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class Player : UdonSharpBehaviour
    {
        [FieldChangeCallback(nameof(isRunningProperty))] public bool Running;
        public Controller BlackjackController;

        [Header("Player Controller")]
        [Space(20)]
        public int PlayerNum = 0;
        [UdonSynced] public bool IsActive = false;
        [UdonSynced] public bool HasFinishedTurn;
        [UdonSynced] public int currentOwnerID;
        [UdonSynced] public int SyncedBetHalfChips = 0;
        [UdonSynced] public int PendingAction = 0;
        [UdonSynced] public int PendingActionSeq = 0;
        [UdonSynced] public int PendingCutPercent = 50;
        [Space]
        public bool CanSplit;
        public bool HasSplit;
        public PlayerDeck NormalDeck;
        public PlayerDeck SplitDeck;
        public GameObject SecondCard;
        public int SecondCardValue;
        [Space]
        public DeckManager Deck;
        [Space]
        public bool isOwner;
        [HideInInspector] public bool ImInThis;
        public PlayerUIController PlayerUI;
        public PlayerActionUI ActionUI;
        public CutDeckVisual CutVisual;
        [Space]
        public TextMeshProUGUI PlayerName;
        [Space(20)] [Header("Chip Stuff")]
        public GameObject BetPanel;
        public Animator ChipAnimator;
        public TextMeshProUGUI CurrentBet;
        public int TotalBet;
        public TextMeshProUGUI TotalChips;
        public TextMeshProUGUI Timer;

        private VRCPlayerApi _localPlayer;
        private bool justReleasedControl;
        private ChipController ChipController;
        private bool CanBet = true;
        [HideInInspector] public bool myTurn = false;
        private bool _settledThisRound = false;
        private int _turnVisualGen = 0;
        private int _hiddenTurnTargetGen = 0;
        private int _bustVisualGen = 0;
        private int _bustVisualTargetGen = 0;
        private int _bustedHandsMask = 0;
        private bool _pendingBustVisual = false;
        private bool _pendingBustAudio = false;
        private int _lastBaseBetHalfChips = 0;
        private float _lastActionTime = -10f;
        private const float ACTION_DEBOUNCE_SECONDS = 0.40f;

        public bool isRunningProperty
        {
            get => Running;
            set
            {
                Running = value;
                if (PlayerUI != null) PlayerUI.Running = value;
                if (ActionUI != null) ActionUI.Running = value;
            }
        }

        private void Start()
        {
            _localPlayer = Networking.LocalPlayer;
            if (SplitDeck != null) SplitDeck.isSplitDeck = true;
            if (NormalDeck != null) NormalDeck.isSplitDeck = false;
            HasFinishedTurn = true;
            if (BlackjackController != null)
            {
                ChipController = BlackjackController.ChipController;
            }
            if (ActionUI == null)
            {
                ActionUI = GetComponentInChildren<PlayerActionUI>(true);
            }
            if (CutVisual == null)
            {
                CutVisual = GetComponentInChildren<CutDeckVisual>(true);
            }
            if (BlackjackController != null)
            {
                ApplyLanguage(BlackjackController.Language);
            }
        }

        public void ApplyLanguage(int lang)
        {
            if (PlayerUI != null) PlayerUI.ApplyLanguage(lang);
            if (ActionUI != null) ActionUI.ApplyLanguage(lang);
            if (CutVisual != null) CutVisual.ApplyLanguage(lang);
        }

        private void Update()
        {
            isOwner = Networking.IsOwner(gameObject) && ImInThis;

            if (!Running) return;

            if (PlayerName != null)
            {
                VRCPlayerApi seatOwner = Networking.GetOwner(gameObject);
                PlayerName.text = seatOwner != null ? seatOwner.displayName : "";
            }

            if (ChipController == null && BlackjackController != null)
            {
                ChipController = BlackjackController.ChipController;
            }

            if (CurrentBet != null)
            {
                if (BlackjackController != null && BlackjackController.localGameActive)
                {
                    CurrentBet.text = BlackjackRuleConfig.FormatHalfChips(GetTotalActiveWagerHalfChips());
                }
                else
                {
                    CurrentBet.text = ChipController != null
                        ? BlackjackRuleConfig.FormatHalfChips(ChipController.GetBetHalfUnits(BlackjackController.TableIndex))
                        : "0";
                }
            }

            if (TotalChips != null && ChipController != null)
            {
                TotalChips.text = ChipController.GetFormattedChipCount();
            }

            if (BetPanel != null && BlackjackController != null)
            {
                BetPanel.SetActive(isOwner && BlackjackController.UsingChips);
            }

            if (ChipAnimator != null && BlackjackController != null)
            {
                ChipAnimator.SetBool("Active", !BlackjackController.localGameActive);
            }

            if (isOwner && BlackjackController != null)
            {
                if (ChipController != null)
                {
                    TotalBet = ChipController.GetBetHalfUnits(BlackjackController.TableIndex) / 2;
                }
            }

            if (Timer != null)
            {
                Timer.text = "";
                if (Timer.gameObject.activeSelf) Timer.gameObject.SetActive(false);
            }
        }

        public int GetEffectiveBetHalfChips()
        {
            return SyncedBetHalfChips < 0 ? 0 : SyncedBetHalfChips;
        }

        public int GetTotalActiveWagerHalfChips()
        {
            if (BlackjackController == null) return GetEffectiveBetHalfChips();
            int activeHands = GetActiveHandCount();
            if (activeHands <= 0) return GetEffectiveBetHalfChips();

            int total = BlackjackController.SeatInsuranceBetHalfChips[PlayerNum];
            for (int h = 0; h < activeHands; h++)
            {
                total += BlackjackController.SeatHandBetsHalfChips[PlayerNum * BlackjackRulesEngine.MAX_HANDS + h];
            }
            return total;
        }

        public int GetAvailableHalfChipsForAction()
        {
            if (ChipController == null || BlackjackController == null) return 0;
            int baseBet = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
            int totalWagered = GetTotalActiveWagerHalfChips();
            int extraCommitted = totalWagered > baseBet ? (totalWagered - baseBet) : 0;
            int avail = ChipController.GetAvailableHalfChips() - extraCommitted;
            return avail < 0 ? 0 : avail;
        }

        public int GetActiveHandCount()
        {
            if (BlackjackController == null || BlackjackController.SeatActiveHandCount == null) return 0;
            return BlackjackController.SeatActiveHandCount[PlayerNum];
        }

        public int GetCurrentHandIndex()
        {
            if (BlackjackController == null || BlackjackController.SeatCurrentHandIndex == null) return 0;
            return BlackjackController.SeatCurrentHandIndex[PlayerNum];
        }

        public bool IsSeatActiveInRound()
        {
            if (BlackjackController == null || BlackjackController.SeatFlags == null) return false;
            return (BlackjackController.SeatFlags[PlayerNum] & Controller.SEAT_FLAG_ACTIVE_IN_ROUND) != 0;
        }

        public void SyncFromController()
        {
            if (BlackjackController == null) return;
            BlackjackController.EnsureArraysInitialized();

            int activeHands = GetActiveHandCount();
            int curHand = GetCurrentHandIndex();
            bool hasSplit = activeHands > 1;
            HasSplit = hasSplit;

            // Render ALL hands (0..3) side-by-side inside NormalDeck; keep SplitDeck clear so cards never overlap.
            if (NormalDeck != null)
            {
                for (int h = 0; h < BlackjackRulesEngine.MAX_HANDS; h++)
                {
                    int slotH = PlayerNum * BlackjackRulesEngine.MAX_HANDS + h;
                    int countH = h < activeHands ? BlackjackController.SeatHandCardCounts[slotH] : 0;
                    bool isDoubledH = h < activeHands && (BlackjackController.SeatHandFlags[slotH] & Controller.HAND_FLAG_DOUBLED) != 0;
                    NormalDeck.SyncVisualForHand(h, activeHands, BlackjackController.SeatHandCards, PlayerNum * 44 + h * 11, countH, curHand == h && myTurn, isDoubledH);
                }

                if (activeHands > 1)
                {
                    string summary = "";
                    int primaryTotal = 0;
                    bool anyBust = false;
                    for (int h = 0; h < activeHands; h++)
                    {
                        int slotH = PlayerNum * BlackjackRulesEngine.MAX_HANDS + h;
                        int countH = BlackjackController.SeatHandCardCounts[slotH];
                        int[] cardsH = BlackjackController.GetSeatCardsCopy(PlayerNum, h);
                        int totH = BlackjackRulesEngine.EvaluateHandTotal(cardsH, 0, countH);
                        bool softH = BlackjackRulesEngine.IsSoftHand(cardsH, 0, countH);
                        if (h == 0) primaryTotal = totH;
                        if (totH > 21) anyBust = true;
                        if (h > 0) summary += " | ";
                        string valText = countH <= 0 ? "0" : ((softH && totH < 21) ? (totH - 10).ToString() + "/" + totH.ToString() : totH.ToString());
                        summary += (h == curHand && myTurn) ? ("[" + valText + "]") : valText;
                    }
                    NormalDeck.SetMultiHandValueDisplay(summary, primaryTotal, anyBust);
                }
            }

            if (SplitDeck != null && (SplitDeck.NextDeckPosition > 0 || SplitDeck.localDeckValue > 0))
            {
                SplitDeck.Reset();
            }

            // Update split & bust UI flags (keep legacy Animator SPLIT/HIT SPLIT disabled; play all hands through the unified action bar)
            CanSplit = CanSplitCurrentHand();
            if (PlayerUI != null)
            {
                PlayerUI.CanSplit(false);

                // Trigger start animation when initial 2 cards arrive
                if (activeHands >= 1 && BlackjackController.SeatHandCardCounts[PlayerNum * BlackjackRulesEngine.MAX_HANDS] >= 2)
                {
                    PlayerUI.StartGame();
                }
            }

            if (activeHands >= 1)
            {
                bool anyNewBust = false;
                bool newH0Bust = false;
                for (int h = 0; h < activeHands; h++)
                {
                    int bit = 1 << h;
                    if ((_bustedHandsMask & bit) == 0)
                    {
                        int[] cardsH = BlackjackController.GetSeatCardsCopy(PlayerNum, h);
                        int countH = BlackjackController.SeatHandCardCounts[PlayerNum * BlackjackRulesEngine.MAX_HANDS + h];
                        if (BlackjackRulesEngine.IsBust(cardsH, 0, countH))
                        {
                            _bustedHandsMask |= bit;
                            anyNewBust = true;
                            if (h == 0) newH0Bust = true;
                        }
                    }
                }

                if (anyNewBust)
                {
                    if (ActionUI != null && ActionUI.IsBlinking())
                    {
                        _bustVisualTargetGen = _bustVisualGen;
                        if (newH0Bust) _pendingBustVisual = true;
                        if (isOwner) _pendingBustAudio = true;
                        SendCustomEventDelayedSeconds(nameof(_DelayedShowBust), 1.05f);
                    }
                    else
                    {
                        if (newH0Bust && PlayerUI != null)
                        {
                            PlayerUI.NormalBust();
                        }
                        if (isOwner && BlackjackController.AudioController != null)
                        {
                            BlackjackController.AudioController.PlayBust();
                        }
                    }
                }
            }

            if ((BlackjackController.SeatFlags[PlayerNum] & Controller.SEAT_FLAG_TURN_FINISHED) != 0)
            {
                if (!HasFinishedTurn && isOwner)
                {
                    HasFinishedTurn = true;
                    RequestSerialization();
                }
                myTurn = false;
                if (PlayerUI != null)
                {
                    PlayerUI.Stand();
                    if (ActionUI != null && ActionUI.IsBlinking())
                    {
                        _turnVisualGen++;
                        _hiddenTurnTargetGen = _turnVisualGen;
                        SendCustomEventDelayedSeconds(nameof(_DelayedHideTurnButtons), 1.05f);
                    }
                    else
                    {
                        PlayerUI.Active(false);
                        PlayerUI.MyTurn(false);
                    }
                }
            }

            if (ActionUI != null)
            {
                ActionUI.RefreshView();
            }
        }

        #region Action Legality Queries (used by InteractableController & PlayerActionUI)

        public bool CanHitCurrentHand()
        {
            if (!isOwner || BlackjackController == null || !BlackjackController.localGameActive) return false;
            if (BlackjackController.RoundPhase != Controller.PHASE_PLAYER_TURNS || !myTurn || HasFinishedTurn) return false;
            int activeHands = GetActiveHandCount();
            int h = GetCurrentHandIndex();
            if (h < 0 || h >= activeHands) return false;

            int slot = PlayerNum * BlackjackRulesEngine.MAX_HANDS + h;
            int flags = BlackjackController.SeatHandFlags[slot];
            int[] cards = BlackjackController.GetSeatCardsCopy(PlayerNum, h);
            int count = BlackjackController.SeatHandCardCounts[slot];

            return BlackjackRulesEngine.CanHit(
                cards, 0, count,
                (flags & Controller.HAND_FLAG_SPLIT_ACE) != 0,
                (flags & Controller.HAND_FLAG_DOUBLED) != 0,
                (flags & Controller.HAND_FLAG_SURRENDERED) != 0,
                (flags & Controller.HAND_FLAG_STOOD) != 0,
                BlackjackController.GetActiveRules());
        }

        public bool CanDoubleCurrentHand()
        {
            if (!isOwner || BlackjackController == null || !BlackjackController.localGameActive) return false;
            if (BlackjackController.RoundPhase != Controller.PHASE_PLAYER_TURNS || !myTurn || HasFinishedTurn) return false;
            int activeHands = GetActiveHandCount();
            int h = GetCurrentHandIndex();
            if (h < 0 || h >= activeHands) return false;

            int slot = PlayerNum * BlackjackRulesEngine.MAX_HANDS + h;
            int flags = BlackjackController.SeatHandFlags[slot];
            int[] cards = BlackjackController.GetSeatCardsCopy(PlayerNum, h);
            int count = BlackjackController.SeatHandCardCounts[slot];
            int handBet = BlackjackController.SeatHandBetsHalfChips[slot];

            return BlackjackRulesEngine.CanDouble(
                cards, 0, count,
                (flags & Controller.HAND_FLAG_FROM_SPLIT) != 0,
                (flags & Controller.HAND_FLAG_SPLIT_ACE) != 0,
                (flags & Controller.HAND_FLAG_DOUBLED) != 0,
                (flags & Controller.HAND_FLAG_SURRENDERED) != 0,
                (flags & Controller.HAND_FLAG_STOOD) != 0,
                handBet,
                GetAvailableHalfChipsForAction(),
                BlackjackController.UsingChips,
                BlackjackController.GetActiveRules());
        }

        public bool CanSplitCurrentHand()
        {
            if (!isOwner || BlackjackController == null || !BlackjackController.localGameActive) return false;
            if (BlackjackController.RoundPhase != Controller.PHASE_PLAYER_TURNS || !myTurn || HasFinishedTurn) return false;
            int activeHands = GetActiveHandCount();
            int h = GetCurrentHandIndex();
            if (h < 0 || h >= activeHands) return false;

            int slot = PlayerNum * BlackjackRulesEngine.MAX_HANDS + h;
            int flags = BlackjackController.SeatHandFlags[slot];
            int[] cards = BlackjackController.GetSeatCardsCopy(PlayerNum, h);
            int count = BlackjackController.SeatHandCardCounts[slot];
            int handBet = BlackjackController.SeatHandBetsHalfChips[slot];

            return BlackjackRulesEngine.CanSplit(
                cards, 0, count,
                (flags & Controller.HAND_FLAG_SPLIT_ACE) != 0,
                activeHands,
                (flags & Controller.HAND_FLAG_DOUBLED) != 0,
                (flags & Controller.HAND_FLAG_SURRENDERED) != 0,
                (flags & Controller.HAND_FLAG_STOOD) != 0,
                handBet,
                GetAvailableHalfChipsForAction(),
                BlackjackController.UsingChips,
                BlackjackController.GetActiveRules());
        }

        public bool CanSurrenderCurrentHand()
        {
            if (!isOwner || BlackjackController == null || !BlackjackController.localGameActive) return false;
            int phase = BlackjackController.RoundPhase;
            bool isBeforePeek = phase == Controller.PHASE_EARLY_SURRENDER;
            if (!isBeforePeek && (phase != Controller.PHASE_PLAYER_TURNS || !myTurn || HasFinishedTurn)) return false;
            if (isBeforePeek && (BlackjackController.SeatFlags[PlayerNum] & Controller.SEAT_FLAG_EARLY_SURR_DECIDED) != 0) return false;

            int activeHands = GetActiveHandCount();
            int h = GetCurrentHandIndex();
            if (h < 0 || h >= activeHands) return false;

            int slot = PlayerNum * BlackjackRulesEngine.MAX_HANDS + h;
            int flags = BlackjackController.SeatHandFlags[slot];
            int[] cards = BlackjackController.GetSeatCardsCopy(PlayerNum, h);
            int count = BlackjackController.SeatHandCardCounts[slot];
            int dealerUpcard = BlackjackController.Dealer != null ? BlackjackController.Dealer.GetUpcardIndex() : -1;

            return BlackjackRulesEngine.CanSurrender(
                cards, 0, count,
                (flags & Controller.HAND_FLAG_FROM_SPLIT) != 0,
                (flags & Controller.HAND_FLAG_DOUBLED) != 0,
                (flags & Controller.HAND_FLAG_SURRENDERED) != 0,
                (flags & Controller.HAND_FLAG_STOOD) != 0,
                dealerUpcard,
                isBeforePeek,
                BlackjackController.GetActiveRules());
        }

        public bool CanDecideInsurance()
        {
            if (!isOwner || BlackjackController == null || !BlackjackController.localGameActive) return false;
            if (BlackjackController.RoundPhase != Controller.PHASE_INSURANCE) return false;
            return (BlackjackController.SeatFlags[PlayerNum] & Controller.SEAT_FLAG_INSURANCE_DECIDED) == 0;
        }

        public bool CanBuyInsurance()
        {
            if (!CanDecideInsurance()) return false;
            int dealerUpcard = BlackjackController.Dealer != null ? BlackjackController.Dealer.GetUpcardIndex() : -1;
            int baseBet = BlackjackController.SeatHandBetsHalfChips[PlayerNum * BlackjackRulesEngine.MAX_HANDS];
            return BlackjackRulesEngine.CanTakeInsurance(
                dealerUpcard,
                false,
                baseBet,
                GetAvailableHalfChipsForAction(),
                BlackjackController.UsingChips,
                BlackjackController.GetActiveRules());
        }

        public bool CanDeclineEarlySurrender()
        {
            if (!isOwner || BlackjackController == null || !BlackjackController.localGameActive) return false;
            if (BlackjackController.RoundPhase != Controller.PHASE_EARLY_SURRENDER) return false;
            return (BlackjackController.SeatFlags[PlayerNum] & Controller.SEAT_FLAG_EARLY_SURR_DECIDED) == 0;
        }

        #endregion

        #region Control & Turn Lifecycle

        public void LockPlayer()
        {
            if (ImInThis && !Networking.IsOwner(gameObject))
            {
                ImInThis = false;
            }
        }

        public void _TakeControl()
        {
            if (BlackjackController.localGameActive || justReleasedControl) return;
            if (_localPlayer == null) _localPlayer = Networking.LocalPlayer;

            Networking.SetOwner(_localPlayer, gameObject);
            if (NormalDeck != null) Networking.SetOwner(_localPlayer, NormalDeck.gameObject);
            if (SplitDeck != null) Networking.SetOwner(_localPlayer, SplitDeck.gameObject);
            if (PlayerUI != null) Networking.SetOwner(_localPlayer, PlayerUI.gameObject);

            if (ChipController == null && BlackjackController != null)
            {
                ChipController = BlackjackController.ChipController;
            }
            isOwner = true;
            CanBet = true;
            ImInThis = true;
            IsActive = true;
            currentOwnerID = _localPlayer.playerId;
            if (BlackjackController != null && BlackjackController.UsingChips && ChipController != null)
            {
                if (ChipController.GetBetHalfUnits(BlackjackController.TableIndex) <= 0)
                {
                    EnsureDefaultOrCarryoverBet(_lastBaseBetHalfChips);
                }
                else
                {
                    SyncedBetHalfChips = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
                    TotalBet = SyncedBetHalfChips / 2;
                    _lastBaseBetHalfChips = SyncedBetHalfChips;
                }
            }
            else if (ChipController != null && BlackjackController != null)
            {
                SyncedBetHalfChips = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
            }
            RequestSerialization();

            if (BlackjackController.AudioController != null)
            {
                BlackjackController.AudioController.PlayTakeControl();
            }
        }

        public void ReleaseControl()
        {
            if (justReleasedControl) return;
            justReleasedControl = true;

            ImInThis = false;

            if (BlackjackController != null && BlackjackController.AudioController != null)
            {
                BlackjackController.AudioController.PlayReleaseControl();
            }

            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(GlobalReleaseControl));
            SendCustomEventDelayedSeconds(nameof(ResetJustReleasedControl), 2f);
        }

        public void ResetJustReleasedControl()
        {
            justReleasedControl = false;
        }

        public void GlobalReleaseControl()
        {
            bool wasLocalOwner = isOwner || (ImInThis && Networking.IsOwner(gameObject));
            if (IsActive && !HasFinishedTurn && isOwner)
            {
                Stand();
            }

            if (wasLocalOwner && ChipController != null && BlackjackController != null)
            {
                ChipController.ResetBet(BlackjackController.TableIndex);
            }

            ImInThis = false;
            isOwner = false;
            myTurn = false;

            if (BlackjackController != null && Networking.IsOwner(BlackjackController.gameObject))
            {
                if (_localPlayer == null) _localPlayer = Networking.LocalPlayer;
                Networking.SetOwner(_localPlayer, gameObject);
                if (NormalDeck != null) Networking.SetOwner(_localPlayer, NormalDeck.gameObject);
                if (SplitDeck != null) Networking.SetOwner(_localPlayer, SplitDeck.gameObject);
                if (PlayerUI != null) Networking.SetOwner(_localPlayer, PlayerUI.gameObject);

                IsActive = false;
                HasFinishedTurn = true;
                RequestSerialization();
            }
        }

        public void StartTurn()
        {
            if (isOwner)
            {
                _turnVisualGen++;
                if (PlayerUI != null && PlayerUI.PlayerUIAnimator != null)
                {
                    PlayerUI.PlayerUIAnimator.ResetTrigger("Reset");
                }
                if (PlayerUI != null)
                {
                    PlayerUI.Active(true);
                    PlayerUI.MyTurn(true);
                }
                myTurn = true;
                CanBet = false;
                CanSplit = CanSplitCurrentHand();
                if (PlayerUI != null)
                {
                    PlayerUI.CanSplit(false);
                }
            }

            if (BlackjackController != null && Networking.IsOwner(BlackjackController.gameObject) && PlayerUI != null)
            {
                PlayerUI.ActivateDealerUI();
            }

            if (BlackjackController != null && BlackjackController.AudioController != null)
            {
                BlackjackController.AudioController.PlayStartActivePlay();
            }

            if (ActionUI != null) ActionUI.RefreshView();
        }

        public void EndTurn()
        {
            if (isOwner)
            {
                HasFinishedTurn = true;
                RequestSerialization();
            }

            _turnVisualGen++;
            _hiddenTurnTargetGen = _turnVisualGen;
            myTurn = false;

            if (PlayerUI != null)
            {
                PlayerUI.Stand();
                if (ActionUI != null && ActionUI.IsBlinking())
                {
                    SendCustomEventDelayedSeconds(nameof(_DelayedHideTurnButtons), 1.05f);
                }
                else
                {
                    PlayerUI.Active(false);
                    PlayerUI.MyTurn(false);
                }
            }
            if (ActionUI != null) ActionUI.RefreshView();
        }

        public void _DelayedHideTurnButtons()
        {
            if (!myTurn && _turnVisualGen == _hiddenTurnTargetGen && PlayerUI != null)
            {
                PlayerUI.Active(false);
                PlayerUI.MyTurn(false);
            }
        }

        public void _DelayedShowBust()
        {
            if (_bustVisualGen != _bustVisualTargetGen) return;
            if (_pendingBustVisual && PlayerUI != null)
            {
                _pendingBustVisual = false;
                PlayerUI.NormalBust();
            }
            if (_pendingBustAudio && isOwner && BlackjackController != null && BlackjackController.AudioController != null)
            {
                _pendingBustAudio = false;
                BlackjackController.AudioController.PlayBust();
            }
        }

        #endregion

        #region Player Actions (Hit, Stand, Double, Split, Surrender, Insurance)

        private void SendPlayerAction(int action)
        {
            if (!isOwner || BlackjackController == null) return;

            if (action != Controller.ACTION_CUT_DECK)
            {
                float now = Time.unscaledTime;
                if (now - _lastActionTime < ACTION_DEBOUNCE_SECONDS) return;
                _lastActionTime = now;
            }

            if (action != Controller.ACTION_CUT_DECK && ActionUI != null)
            {
                int[] rules = BlackjackController.GetActiveRules();
                float tc = BlackjackController.Deck != null ? BlackjackController.Deck.GetTrueCount() : 0f;
                int phase = BlackjackController.RoundPhase;
                int dealerUp = BlackjackController.Dealer != null ? BlackjackController.Dealer.GetUpcardIndex() : -1;

                int handIdx = GetCurrentHandIndex();
                int[] handCards = BlackjackController.GetSeatCardsCopy(PlayerNum, handIdx);
                int slot = PlayerNum * BlackjackRulesEngine.MAX_HANDS + handIdx;
                int cardCount = BlackjackController.SeatHandCardCounts != null && slot < BlackjackController.SeatHandCardCounts.Length
                    ? BlackjackController.SeatHandCardCounts[slot]
                    : 0;

                int bestAction;
                if (phase == Controller.PHASE_INSURANCE)
                {
                    bestAction = BlackjackStrategyAdvisor.GetBestInsuranceAction(rules, tc);
                }
                else if (phase == Controller.PHASE_EARLY_SURRENDER)
                {
                    bestAction = BlackjackStrategyAdvisor.GetBestEarlySurrenderAction(handCards, 0, cardCount, dealerUp, rules, tc);
                }
                else
                {
                    bestAction = BlackjackStrategyAdvisor.GetBestTurnAction(
                        handCards,
                        0,
                        cardCount,
                        dealerUp,
                        rules,
                        tc,
                        CanHitCurrentHand(),
                        true,
                        CanDoubleCurrentHand(),
                        CanSplitCurrentHand(),
                        CanSurrenderCurrentHand());
                }

                ActionUI.TriggerStrategyFeedback(action, bestAction, false, phase == Controller.PHASE_EARLY_SURRENDER);
            }

            PendingAction = action;
            PendingActionSeq++;
            RequestSerialization();
            BlackjackController.SubmitLocalOrOwnerAction(this, action);
        }

        public void _ManualNormalHitMe()
        {
            if (CanHitCurrentHand())
            {
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(HitMeNormal));
            }
            if (PlayerUI != null) PlayerUI.SetWantToHitNormal(false);
        }

        public void _ManualSplitHitMe()
        {
            if (CanHitCurrentHand())
            {
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(HitMeSplit));
            }
            if (PlayerUI != null) PlayerUI.SetWantToHitSplit(false);
        }

        public void _AutoNormalHitMe()
        {
            if (BlackjackController != null && BlackjackController.ManualPlay)
            {
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(MarkNormalHit));
            }
            else
            {
                HitMeNormal();
            }
        }

        public void _AutoSplitHitMe()
        {
            if (BlackjackController != null && BlackjackController.ManualPlay)
            {
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(MarkSplitHit));
            }
            else
            {
                HitMeSplit();
            }
        }

        public void MarkNormalHit()
        {
            if (PlayerUI != null) PlayerUI.SetWantToHitNormal(true);
            if (BlackjackController != null && BlackjackController.AudioController != null)
            {
                BlackjackController.AudioController.PlayDealerWantToHit();
            }
        }

        public void MarkSplitHit()
        {
            if (PlayerUI != null) PlayerUI.SetWantToHitSplit(true);
            if (BlackjackController != null && BlackjackController.AudioController != null)
            {
                BlackjackController.AudioController.PlayDealerWantToHit();
            }
        }

        public void HitMeNormal()
        {
            if (PlayerUI != null) PlayerUI.SetWantToHitNormal(false);
            if (!isOwner || !CanHitCurrentHand()) return;
            SendPlayerAction(Controller.ACTION_HIT);
        }

        public void HitMeSplit()
        {
            if (PlayerUI != null) PlayerUI.SetWantToHitSplit(false);
            if (!isOwner || !CanHitCurrentHand()) return;
            SendPlayerAction(Controller.ACTION_HIT);
        }

        public void Split()
        {
            if (!isOwner || !CanSplitCurrentHand()) return;
            SendPlayerAction(Controller.ACTION_SPLIT);
        }

        public void DoubleDown()
        {
            if (!isOwner || !CanDoubleCurrentHand()) return;
            SendPlayerAction(Controller.ACTION_DOUBLE);
        }

        public void Surrender()
        {
            if (!isOwner || !CanSurrenderCurrentHand()) return;
            SendPlayerAction(Controller.ACTION_SURRENDER);
        }

        public void DeclineEarlySurrender()
        {
            if (!isOwner || !CanDeclineEarlySurrender()) return;
            SendPlayerAction(Controller.ACTION_EARLY_SURRENDER_DECLINE);
        }

        public void TakeInsurance()
        {
            if (!isOwner || !CanBuyInsurance()) return;
            SendPlayerAction(Controller.ACTION_INSURANCE_YES);
        }

        public void DeclineInsurance()
        {
            if (!isOwner || !CanDecideInsurance()) return;
            SendPlayerAction(Controller.ACTION_INSURANCE_NO);
        }

        public void Stand()
        {
            if (!isOwner || !myTurn || HasFinishedTurn || BlackjackController == null) return;
            if (BlackjackController.RoundPhase != Controller.PHASE_PLAYER_TURNS) return;
            SendPlayerAction(Controller.ACTION_STAND);
        }

        public void _DecreaseCutPercent()
        {
            if (!isOwner) return;
            PendingCutPercent = BlackjackShoe.ClampCutPercent(PendingCutPercent - 10);
            RequestSerialization();
            if (ActionUI != null) ActionUI.RefreshView();
        }

        public void _IncreaseCutPercent()
        {
            if (!isOwner) return;
            PendingCutPercent = BlackjackShoe.ClampCutPercent(PendingCutPercent + 10);
            RequestSerialization();
            if (ActionUI != null) ActionUI.RefreshView();
        }

        public void CutDeck()
        {
            if (!isOwner || BlackjackController == null) return;
            if (BlackjackController.RoundPhase != Controller.PHASE_CUT_DECK) return;
            if (BlackjackController.CutterSeatIndex != PlayerNum) return;
            SendPlayerAction(Controller.ACTION_CUT_DECK);
        }

        public void CutDeckAtPercent(int cutPercent)
        {
            if (!isOwner || BlackjackController == null) return;
            if (BlackjackController.RoundPhase != Controller.PHASE_CUT_DECK) return;
            if (BlackjackController.CutterSeatIndex != PlayerNum) return;
            PendingCutPercent = BlackjackShoe.ClampCutPercent(cutPercent);
            RequestSerialization();
            SendPlayerAction(Controller.ACTION_CUT_DECK);
        }

        public void NextHand()
        {
            if (!isOwner || BlackjackController == null) return;
            float now = Time.unscaledTime;
            if (now - _lastActionTime < ACTION_DEBOUNCE_SECONDS) return;
            if (BlackjackController.localGameActive || BlackjackController.GameActive) return;
            if (BlackjackController.RoundPhase != Controller.PHASE_IDLE) return;
            _lastActionTime = now;

            if (BlackjackController.UsingChips && ChipController != null && ChipController.GetBetHalfUnits(BlackjackController.TableIndex) <= 0)
            {
                EnsureDefaultOrCarryoverBet(_lastBaseBetHalfChips);
            }

            BlackjackController.GlobalStartMatch();
        }

        #endregion

        #region Settlement & Reset

        public void ResetPlayer()
        {
            Debug.Log($"Resetting Player {PlayerNum}");
            bool localOwns = isOwner || (ImInThis && Networking.IsOwner(gameObject));
            _turnVisualGen++;
            _bustVisualGen++;
            _bustedHandsMask = 0;
            _pendingBustVisual = false;
            _pendingBustAudio = false;
            _lastActionTime = -10f;
            HasSplit = false;
            CanSplit = false;
            _settledThisRound = false;

            if (PlayerUI != null) PlayerUI.ResetAnimator();
            if (NormalDeck != null) NormalDeck.Reset();
            if (SplitDeck != null) SplitDeck.Reset();

            if (localOwns)
            {
                HasFinishedTurn = false;
                if (ChipController == null && BlackjackController != null)
                {
                    ChipController = BlackjackController.ChipController;
                }
                if (ChipController != null && BlackjackController != null)
                {
                    if (BlackjackController.UsingChips && ChipController.GetBetHalfUnits(BlackjackController.TableIndex) <= 0)
                    {
                        EnsureDefaultOrCarryoverBet(_lastBaseBetHalfChips);
                    }
                    int curBet = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
                    if (curBet > 0) _lastBaseBetHalfChips = curBet;
                    SyncedBetHalfChips = curBet;
                    TotalBet = curBet / 2;
                }
                RequestSerialization();
            }
            CanBet = false;
            if (ActionUI != null)
            {
                ActionUI.ClearBlink();
                ActionUI.RefreshView();
            }
        }

        public override void OnOwnershipTransferred(VRCPlayerApi player)
        {
            if (IsActive && BlackjackController != null && BlackjackController.localGameActive && !HasFinishedTurn)
            {
                GlobalReleaseControl();
            }
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            if (player != null && player.playerId == currentOwnerID)
            {
                GlobalReleaseControl();
            }
        }

        public void SetWinState()
        {
            CanBet = true;
            if (_settledThisRound) return;
            if (!IsActive && !IsSeatActiveInRound()) return;
            if (BlackjackController == null || BlackjackController.Dealer == null) return;

            _settledThisRound = true;

            int[] rules = BlackjackController.GetActiveRules();
            int[] dealerCards = BlackjackController.Dealer.SyncedCardIndices;
            int dealerCardCount = BlackjackController.Dealer.SyncedCardCount;
            bool dealerHasBj = BlackjackController.Dealer.HasNaturalBlackjack();

            int activeHands = GetActiveHandCount();
            if (activeHands <= 0) return;

            int originalBet = BlackjackController.SeatHandBetsHalfChips[PlayerNum * BlackjackRulesEngine.MAX_HANDS];
            int totalNetHalfChips = 0;
            bool allHandsBusted = true;

            for (int h = 0; h < activeHands; h++)
            {
                int slot = PlayerNum * BlackjackRulesEngine.MAX_HANDS + h;
                int flags = BlackjackController.SeatHandFlags[slot];
                int[] pCards = BlackjackController.GetSeatCardsCopy(PlayerNum, h);
                int pCount = BlackjackController.SeatHandCardCounts[slot];
                int handBet = BlackjackController.SeatHandBetsHalfChips[slot];

                bool isFromSplit = (flags & Controller.HAND_FLAG_FROM_SPLIT) != 0;
                bool isDoubled = (flags & Controller.HAND_FLAG_DOUBLED) != 0;
                bool isSurrendered = (flags & Controller.HAND_FLAG_SURRENDERED) != 0;
                bool handBusted = BlackjackRulesEngine.IsBust(pCards, 0, pCount);
                if (!handBusted) allHandsBusted = false;

                int outcome = BlackjackRulesEngine.GetHandOutcome(
                    pCards, 0, pCount, isFromSplit, isSurrendered, dealerCards, dealerCardCount, rules);

                int handDelta = BlackjackRulesEngine.SettleHand(
                    pCards, 0, pCount, isFromSplit, h > 0, isDoubled, isSurrendered,
                    originalBet, handBet, dealerCards, dealerCardCount, rules);

                totalNetHalfChips += handDelta;

                // Visual outcome for Hand 0 and Hand 1 (skip redundant Lose after Bust)
                if (h == 0 && PlayerUI != null)
                {
                    if (outcome == BlackjackRulesEngine.OUTCOME_WIN ||
                        outcome == BlackjackRulesEngine.OUTCOME_BLACKJACK ||
                        outcome == BlackjackRulesEngine.OUTCOME_SUITED_BLACKJACK ||
                        outcome == BlackjackRulesEngine.OUTCOME_FIVE_CARD_CHARLIE)
                    {
                        PlayerUI.SetWin();
                    }
                    else if (outcome == BlackjackRulesEngine.OUTCOME_PUSH)
                    {
                        PlayerUI.SetDraw();
                    }
                    else if (!handBusted)
                    {
                        PlayerUI.SetLose();
                    }
                }
                else if (h == 1 && PlayerUI != null)
                {
                    if (outcome == BlackjackRulesEngine.OUTCOME_WIN ||
                        outcome == BlackjackRulesEngine.OUTCOME_BLACKJACK ||
                        outcome == BlackjackRulesEngine.OUTCOME_SUITED_BLACKJACK ||
                        outcome == BlackjackRulesEngine.OUTCOME_FIVE_CARD_CHARLIE)
                    {
                        PlayerUI.SplitWin();
                    }
                    else if (outcome == BlackjackRulesEngine.OUTCOME_PUSH)
                    {
                        PlayerUI.SplitDraw();
                    }
                    else if (!handBusted)
                    {
                        PlayerUI.SplitLose();
                    }
                }
            }

            // Insurance settlement
            int insBet = BlackjackController.SeatInsuranceBetHalfChips[PlayerNum];
            if (insBet > 0)
            {
                totalNetHalfChips += BlackjackRulesEngine.SettleInsurance(insBet, dealerHasBj);
            }

            if (isOwner)
            {
                if (BlackjackController.AudioController != null)
                {
                    if (totalNetHalfChips > 0) BlackjackController.AudioController.PlayWinMatch();
                    else if (totalNetHalfChips == 0) BlackjackController.AudioController.PlayDrawMatch();
                    else if (!allHandsBusted) BlackjackController.AudioController.PlayLoseMatch();
                }

                if (BlackjackController.UsingChips && ChipController != null)
                {
                    if (totalNetHalfChips >= 0) ChipController.AddHalfChips(totalNetHalfChips);
                    else ChipController.RemoveHalfChips(-totalNetHalfChips);
                }
            }

            SendCustomEventDelayedFrames(nameof(DelayedResetBet), 5);
            if (ActionUI != null) ActionUI.RefreshView();
        }

        public void ForceResetPlayer()
        {
            Debug.Log($"Resetting Player {PlayerNum}");
            bool localOwns = isOwner || (ImInThis && Networking.IsOwner(gameObject));
            _turnVisualGen++;
            _bustVisualGen++;
            _bustedHandsMask = 0;
            _pendingBustVisual = false;
            _pendingBustAudio = false;
            HasSplit = false;
            CanSplit = false;
            _settledThisRound = false;
            CanBet = true;

            if (PlayerUI != null) PlayerUI.ResetAnimator();
            if (NormalDeck != null) NormalDeck.Reset();
            if (SplitDeck != null) SplitDeck.Reset();

            if (Networking.IsOwner(gameObject))
            {
                GlobalReleaseControl();
            }

            if (localOwns && ChipController != null && BlackjackController != null)
            {
                ChipController.ResetBet(BlackjackController.TableIndex);
            }
            if (ActionUI != null) ActionUI.RefreshView();
        }

        public void DelayedResetBet()
        {
            bool localOwns = isOwner || (ImInThis && Networking.IsOwner(gameObject));
            if (!localOwns) return;

            if (ChipController == null && BlackjackController != null)
            {
                ChipController = BlackjackController.ChipController;
            }

            if (ChipController != null && BlackjackController != null)
            {
                ChipController.ResetBet(BlackjackController.TableIndex);
                if (BlackjackController.UsingChips)
                {
                    EnsureDefaultOrCarryoverBet(_lastBaseBetHalfChips);
                    return;
                }
            }

            SyncedBetHalfChips = 0;
            TotalBet = 0;
            RequestSerialization();
        }

        private void EnsureDefaultOrCarryoverBet(int desiredHalfChips)
        {
            bool localOwns = isOwner || (ImInThis && Networking.IsOwner(gameObject));
            if (!localOwns || BlackjackController == null || !BlackjackController.UsingChips) return;
            if (ChipController == null) ChipController = BlackjackController.ChipController;
            if (ChipController == null) return;

            ChipController.EnsureInitialized();
            if (ChipController.CurrentChipHalfUnits <= 0)
            {
                ChipController.ResetChips();
            }

            int target = desiredHalfChips > 0 ? desiredHalfChips : ChipController.GetDefaultBaseBetHalfUnits();
            int available = ChipController.GetAvailableHalfChips();
            if (target > available)
            {
                target = (available / 2) * 2;
                if (target <= 0 && available > 0) target = available;
            }

            if (target > 0)
            {
                ChipController.AddHalfChipsToBetSilent(BlackjackController.TableIndex, target);
            }

            SyncedBetHalfChips = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
            TotalBet = SyncedBetHalfChips / 2;
            if (SyncedBetHalfChips > 0) _lastBaseBetHalfChips = SyncedBetHalfChips;
            RequestSerialization();
        }

        #endregion

        #region Chip Stuff

        public void _Add5ToBet()
        {
            if (!isOwner || !CanBet || BlackjackController == null || BlackjackController.localGameActive || ChipController == null) return;
            ChipController.AddToBet(BlackjackController.TableIndex, 5);
            SyncedBetHalfChips = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
            TotalBet = SyncedBetHalfChips / 2;
            if (SyncedBetHalfChips > 0) _lastBaseBetHalfChips = SyncedBetHalfChips;
            RequestSerialization();
        }

        public void _Add10ToBet()
        {
            if (!isOwner || !CanBet || BlackjackController == null || BlackjackController.localGameActive || ChipController == null) return;
            ChipController.AddToBet(BlackjackController.TableIndex, 10);
            SyncedBetHalfChips = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
            TotalBet = SyncedBetHalfChips / 2;
            if (SyncedBetHalfChips > 0) _lastBaseBetHalfChips = SyncedBetHalfChips;
            RequestSerialization();
        }

        public void _Remove5FromBet()
        {
            if (!isOwner || !CanBet || BlackjackController == null || BlackjackController.localGameActive || ChipController == null) return;
            ChipController.TakeFromBet(BlackjackController.TableIndex, 5);
            SyncedBetHalfChips = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
            TotalBet = SyncedBetHalfChips / 2;
            if (SyncedBetHalfChips > 0) _lastBaseBetHalfChips = SyncedBetHalfChips;
            RequestSerialization();
        }

        public void _Remove10FromBet()
        {
            if (!isOwner || !CanBet || BlackjackController == null || BlackjackController.localGameActive || ChipController == null) return;
            ChipController.TakeFromBet(BlackjackController.TableIndex, 10);
            SyncedBetHalfChips = ChipController.GetBetHalfUnits(BlackjackController.TableIndex);
            TotalBet = SyncedBetHalfChips / 2;
            if (SyncedBetHalfChips > 0) _lastBaseBetHalfChips = SyncedBetHalfChips;
            RequestSerialization();
        }

        #endregion
    }
}
