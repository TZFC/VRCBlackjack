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
using VRC.Udon.Common.Interfaces;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class Controller : UdonSharpBehaviour
    {
        public const int PHASE_IDLE = 0;
        public const int PHASE_DEALING = 1;
        public const int PHASE_EARLY_SURRENDER = 2;
        public const int PHASE_INSURANCE = 3;
        public const int PHASE_PLAYER_TURNS = 4;
        public const int PHASE_DEALER_TURN = 5;
        public const int PHASE_SETTLEMENT = 6;
        public const int PHASE_CUT_DECK = 7;

        public const int ACTION_NONE = 0;
        public const int ACTION_HIT = 1;
        public const int ACTION_STAND = 2;
        public const int ACTION_DOUBLE = 3;
        public const int ACTION_SPLIT = 4;
        public const int ACTION_SURRENDER = 5;
        public const int ACTION_INSURANCE_YES = 6;
        public const int ACTION_INSURANCE_NO = 7;
        public const int ACTION_EARLY_SURRENDER_DECLINE = 8;
        public const int ACTION_CUT_DECK = 9;

        public const int HAND_FLAG_FROM_SPLIT = 1;
        public const int HAND_FLAG_SPLIT_ACE = 2;
        public const int HAND_FLAG_DOUBLED = 4;
        public const int HAND_FLAG_SURRENDERED = 8;
        public const int HAND_FLAG_STOOD = 16;

        public const int SEAT_FLAG_INSURANCE_DECIDED = 1;
        public const int SEAT_FLAG_EARLY_SURR_DECIDED = 2;
        public const int SEAT_FLAG_TURN_FINISHED = 4;
        public const int SEAT_FLAG_ACTIVE_IN_ROUND = 8;

        private const int MAX_SEATS = 7;
        private const int CARDS_PER_SEAT = BlackjackRulesEngine.MAX_HANDS * BlackjackRulesEngine.MAX_CARDS_PER_HAND; // 44

        [UdonSynced] public bool UsingChips;
        public ChipController ChipController;
        [Space]
        [UdonSynced] public bool GameActive;
        [HideInInspector] public bool localGameActive;
        [UdonSynced] public bool ManualPlay = false;
        [Space]
        public AudioController AudioController;
        [Space]
        public Dealer Dealer;
        public Player[] Players;
        [SerializeField] private Player[] ActivePlayers;
        public DeckManager Deck;
        public BlackjackRulesManager RulesManager;
        public CountIndicatorUI CountIndicator;
        public StrategyWallUI StrategyWall;
        [Space]
        [UdonSynced] public bool HelpersEnabled;
        [UdonSynced] public int Language = BlackjackLocalization.LANG_EN;

        [HideInInspector] public bool CanChangeSettings;
        [HideInInspector] public int TableIndex;
        public Camera Camera;
        public Renderer CameraRenderer;
        [HideInInspector] public Material RendererMaterial;
        [HideInInspector] public Texture RenderTexture;

        // Authoritative round & multi-hand state synced by Table Owner
        [UdonSynced] public int RoundPhase = PHASE_IDLE;
        [UdonSynced] public int CutterSeatIndex = -1;
        [UdonSynced] public int[] SeatHandCards = new int[MAX_SEATS * CARDS_PER_SEAT];
        [UdonSynced] public int[] SeatHandCardCounts = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
        [UdonSynced] public int[] SeatHandBetsHalfChips = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
        [UdonSynced] public int[] SeatHandFlags = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
        [UdonSynced] public int[] SeatActiveHandCount = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatCurrentHandIndex = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatInsuranceBetHalfChips = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatFlags = new int[MAX_SEATS];

        private int[] _seatProcessedSeq = new int[MAX_SEATS];
        private VRCPlayerApi _localPlayer;
        private bool justReset = false;
        private int _dealerTurnDelayGen = 0;
        private int _pendingDealerTurnGen = 0;
        private bool _waitingForDealerTurnDelay = false;

        private void Start()
        {
            _localPlayer = Networking.LocalPlayer;
            EnsureArraysInitialized();

            if (RulesManager == null)
            {
                RulesManager = GetComponentInChildren<BlackjackRulesManager>(true);
            }
            if (CountIndicator == null)
            {
                CountIndicator = GetComponentInChildren<CountIndicatorUI>(true);
            }
            if (StrategyWall == null)
            {
                StrategyWall = GetComponentInChildren<StrategyWallUI>(true);
            }

            if (Players != null)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    Players[i].PlayerNum = i;
                }
            }

            ApplyLanguageToAllUI();
        }

        public void EnsureArraysInitialized()
        {
            if (SeatHandCards == null || SeatHandCards.Length != MAX_SEATS * CARDS_PER_SEAT)
            {
                SeatHandCards = new int[MAX_SEATS * CARDS_PER_SEAT];
                for (int i = 0; i < SeatHandCards.Length; i++) SeatHandCards[i] = -1;
            }
            if (SeatHandCardCounts == null || SeatHandCardCounts.Length != MAX_SEATS * BlackjackRulesEngine.MAX_HANDS)
            {
                SeatHandCardCounts = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
            }
            if (SeatHandBetsHalfChips == null || SeatHandBetsHalfChips.Length != MAX_SEATS * BlackjackRulesEngine.MAX_HANDS)
            {
                SeatHandBetsHalfChips = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
            }
            if (SeatHandFlags == null || SeatHandFlags.Length != MAX_SEATS * BlackjackRulesEngine.MAX_HANDS)
            {
                SeatHandFlags = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
            }
            if (SeatActiveHandCount == null || SeatActiveHandCount.Length != MAX_SEATS)
            {
                SeatActiveHandCount = new int[MAX_SEATS];
            }
            if (SeatCurrentHandIndex == null || SeatCurrentHandIndex.Length != MAX_SEATS)
            {
                SeatCurrentHandIndex = new int[MAX_SEATS];
            }
            if (SeatInsuranceBetHalfChips == null || SeatInsuranceBetHalfChips.Length != MAX_SEATS)
            {
                SeatInsuranceBetHalfChips = new int[MAX_SEATS];
            }
            if (SeatFlags == null || SeatFlags.Length != MAX_SEATS)
            {
                SeatFlags = new int[MAX_SEATS];
            }
            if (_seatProcessedSeq == null || _seatProcessedSeq.Length != MAX_SEATS)
            {
                _seatProcessedSeq = new int[MAX_SEATS];
            }
        }

        public int[] GetActiveRules()
        {
            if (RulesManager != null)
            {
                return RulesManager.GetRules();
            }
            return BlackjackRuleConfig.CreateClassicRules();
        }

        public void _TakeOwnership()
        {
            if (_localPlayer == null) _localPlayer = Networking.LocalPlayer;
            Networking.SetOwner(_localPlayer, gameObject);
            if (Dealer != null) Networking.SetOwner(_localPlayer, Dealer.gameObject);
            if (Deck != null) Networking.SetOwner(_localPlayer, Deck.gameObject);
            if (RulesManager != null) Networking.SetOwner(_localPlayer, RulesManager.gameObject);
        }

        public void _ToggleManualPlay()
        {
            ManualPlay = !ManualPlay;
            RequestSerialization();
        }

        public void _ActivateHelpers()
        {
            HelpersEnabled = true;
            RequestSerialization();
        }

        public void _DeactivateHelpers()
        {
            HelpersEnabled = false;
            RequestSerialization();
        }

        public void _ActivateChips()
        {
            if (ChipController == null || !ChipController.UseChipSystem) return;
            UsingChips = true;
            RequestSerialization();
        }

        public void _DeactivateChips()
        {
            if (ChipController == null || !ChipController.UseChipSystem) return;
            UsingChips = false;
            RequestSerialization();
        }

        public void _ToggleLanguage()
        {
            Language = BlackjackLocalization.ToggleLanguage(Language);
            ApplyLanguageToAllUI();
            if (Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }
        }

        public void ApplyLanguageToAllUI()
        {
            if (Dealer != null && Dealer.DealerUI != null)
            {
                Dealer.DealerUI.ApplyLanguage(Language);
            }

            if (Players != null)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    if (Players[i] != null)
                    {
                        Players[i].ApplyLanguage(Language);
                    }
                }
            }

            if (RulesManager != null)
            {
                RulesManager.ApplyLanguage(Language);
            }

            if (CountIndicator != null)
            {
                CountIndicator.ApplyLanguage(Language);
            }

            if (StrategyWall != null)
            {
                StrategyWall.ApplyLanguage(Language);
            }
        }

        public void GlobalStartMatch()
        {
            bool canStart = false;
            for (int i = 0; i < Players.Length; i++)
            {
                if (Players[i].IsActive)
                {
                    canStart = true;
                    break;
                }
            }

            if (!canStart) return;

            if (!GameActive && RoundPhase == PHASE_IDLE)
            {
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetDelayStart));
            }
        }

        public void ResetEverything()
        {
            if (Dealer != null) Dealer.ResetEverything();

            if (Players != null)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    Players[i].ResetPlayer();
                }
            }
        }

        public void ResetDelayStart()
        {
            if (localGameActive || GameActive) return;
            localGameActive = true;

            Debug.Log("Resetting Table for Match Start!");
            ResetEverything();
            SendCustomEventDelayedFrames(nameof(StartMatch), 5);
        }

        public void StartMatch()
        {
            _dealerTurnDelayGen++;
            _waitingForDealerTurnDelay = false;
            if (AudioController != null) AudioController.PlayStartMatch();

            if (!Networking.IsOwner(gameObject))
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    if (!Players[i].IsActive)
                    {
                        Players[i].LockPlayer();
                    }
                }
                return;
            }

            EnsureArraysInitialized();
            ClearAllSeatStates();

            bool needsCut = Deck != null && Deck.EnsureShoeReadyForNewRound();

            int activeCount = 0;
            for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
            {
                if (Players[i].IsActive)
                {
                    activeCount++;
                }
                else
                {
                    Players[i].LockPlayer();
                }
                if (Players[i].PlayerUI != null && Players[i].PlayerUI.DealerUIAnimator != null)
                {
                    Players[i].PlayerUI.DealerUIAnimator.CrossFadeInFixedTime("Active.PlayerDealerIdleOff", 0f);
                }
            }

            if (activeCount < 1)
            {
                ActivePlayers = null;
                localGameActive = false;
                GameActive = false;
                RoundPhase = PHASE_IDLE;
                CutterSeatIndex = -1;
                RequestSerialization();
                return;
            }

            ActivePlayers = new Player[activeCount];
            int idx = 0;
            for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
            {
                if (Players[i].IsActive)
                {
                    ActivePlayers[idx] = Players[i];
                    idx++;

                    SeatFlags[i] = SEAT_FLAG_ACTIVE_IN_ROUND;
                    SeatActiveHandCount[i] = 1;
                    SeatCurrentHandIndex[i] = 0;
                    SeatInsuranceBetHalfChips[i] = 0;
                    SeatHandBetsHalfChips[i * BlackjackRulesEngine.MAX_HANDS] = Players[i].GetEffectiveBetHalfChips();
                    _seatProcessedSeq[i] = Players[i].PendingActionSeq;
                }
            }

            GameActive = true;

            if (needsCut)
            {
                int randomIdx = ActivePlayers.Length > 1 ? UnityEngine.Random.Range(0, ActivePlayers.Length) : 0;
                CutterSeatIndex = ActivePlayers[randomIdx].PlayerNum;
                RoundPhase = PHASE_CUT_DECK;
                RequestSerialization();
                SyncAllSeatsFromController();
                SendCustomEventDelayedSeconds(nameof(PollCutDeckPhase), 0.2f);
                return;
            }

            BeginDealingRound();
        }

        public void PollCutDeckPhase()
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_CUT_DECK) return;

            PollRemotePlayerActions();

            if (RoundPhase != PHASE_CUT_DECK) return;

            // Only reassign cutter if the designated player left their seat (no timeout)
            if (CutterSeatIndex < 0 || CutterSeatIndex >= Players.Length || !Players[CutterSeatIndex].IsActive)
            {
                int nextCutter = -1;
                for (int s = 0; s < Players.Length && s < MAX_SEATS; s++)
                {
                    if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) != 0 && Players[s].IsActive)
                    {
                        nextCutter = s;
                        break;
                    }
                }
                if (nextCutter < 0)
                {
                    ResetTable();
                    return;
                }
                CutterSeatIndex = nextCutter;
                RequestSerialization();
                SyncAllSeatsFromController();
            }

            SendCustomEventDelayedSeconds(nameof(PollCutDeckPhase), 0.2f);
        }

        private void BeginDealingRound()
        {
            if (!Networking.IsOwner(gameObject) || ActivePlayers == null || ActivePlayers.Length < 1) return;

            CutterSeatIndex = -1;
            RoundPhase = PHASE_DEALING;
            RequestSerialization();

            // Staggered initial deal: Player card 1 -> Dealer card 1 -> Player card 2 -> Dealer card 2 (if American Peek)
            int[] rules = GetActiveRules();
            float delay = 0.2f;
            for (int i = 0; i < ActivePlayers.Length; i++)
            {
                int seat = ActivePlayers[i].PlayerNum;
                ScheduleSeatDeal(seat, delay);
                delay += 0.3f;
            }

            Dealer.SendCustomEventDelayedSeconds(nameof(Dealer.GlobalStartFirstCard), delay);
            delay += 0.35f;

            for (int i = 0; i < ActivePlayers.Length; i++)
            {
                int seat = ActivePlayers[i].PlayerNum;
                ScheduleSeatDeal(seat, delay);
                delay += 0.3f;
            }

            if (BlackjackRulesEngine.DealerDealsHoleCardUpfront(rules))
            {
                Dealer.SendCustomEventDelayedSeconds(nameof(Dealer.GlobalStartSecondCard), delay);
                delay += 0.4f;
            }

            SendCustomEventDelayedSeconds(nameof(EnterPostDealPhase), delay + 0.2f);
        }

        private void ScheduleSeatDeal(int seat, float delaySeconds)
        {
            if (seat == 0) SendCustomEventDelayedSeconds(nameof(OwnerDealInitialCardSeat0), delaySeconds);
            else if (seat == 1) SendCustomEventDelayedSeconds(nameof(OwnerDealInitialCardSeat1), delaySeconds);
            else if (seat == 2) SendCustomEventDelayedSeconds(nameof(OwnerDealInitialCardSeat2), delaySeconds);
            else if (seat == 3) SendCustomEventDelayedSeconds(nameof(OwnerDealInitialCardSeat3), delaySeconds);
            else if (seat == 4) SendCustomEventDelayedSeconds(nameof(OwnerDealInitialCardSeat4), delaySeconds);
            else if (seat == 5) SendCustomEventDelayedSeconds(nameof(OwnerDealInitialCardSeat5), delaySeconds);
            else if (seat == 6) SendCustomEventDelayedSeconds(nameof(OwnerDealInitialCardSeat6), delaySeconds);
        }

        public void OwnerDealInitialCardSeat0() { OwnerDealInitialCard(0); }
        public void OwnerDealInitialCardSeat1() { OwnerDealInitialCard(1); }
        public void OwnerDealInitialCardSeat2() { OwnerDealInitialCard(2); }
        public void OwnerDealInitialCardSeat3() { OwnerDealInitialCard(3); }
        public void OwnerDealInitialCardSeat4() { OwnerDealInitialCard(4); }
        public void OwnerDealInitialCardSeat5() { OwnerDealInitialCard(5); }
        public void OwnerDealInitialCardSeat6() { OwnerDealInitialCard(6); }

        private void OwnerDealInitialCard(int seat)
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_DEALING) return;
            if (Deck == null) return;
            int cardIndex = Deck.DrawNextCard();
            AddCardToSeatHand(seat, 0, cardIndex);
            SyncSeatFromController(seat);
            RequestSerialization();
        }

        public void EnterPostDealPhase()
        {
            if (!Networking.IsOwner(gameObject) || !GameActive) return;

            int[] rules = GetActiveRules();
            int dealerUpcard = Dealer != null ? Dealer.GetUpcardIndex() : -1;

            // 1) Early Surrender window (if enabled and at least one non-BJ seat is eligible)
            if (rules[BlackjackRuleConfig.RULE_SURRENDER] == BlackjackRuleConfig.SURRENDER_EARLY)
            {
                bool anyEligible = false;
                for (int s = 0; s < MAX_SEATS; s++)
                {
                    if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                    int[] handCards = GetSeatCardsCopy(s, 0);
                    int count = SeatHandCardCounts[s * BlackjackRulesEngine.MAX_HANDS];
                    bool canSurr = BlackjackRulesEngine.CanSurrender(handCards, 0, count, false, false, false, false, dealerUpcard, true, rules);
                    if (canSurr)
                    {
                        anyEligible = true;
                    }
                    else
                    {
                        SeatFlags[s] |= SEAT_FLAG_EARLY_SURR_DECIDED;
                    }
                }

                if (anyEligible)
                {
                    RoundPhase = PHASE_EARLY_SURRENDER;
                    RequestSerialization();
                    SyncAllSeatsFromController();
                    SendCustomEventDelayedSeconds(nameof(PollEarlySurrenderPhase), 0.25f);
                    return;
                }
            }

            EnterInsuranceOrPeekPhase();
        }

        public void PollEarlySurrenderPhase()
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_EARLY_SURRENDER) return;

            PollRemotePlayerActions();

            bool allDecided = true;
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                if (s < Players.Length && !Players[s].IsActive)
                {
                    SeatFlags[s] |= SEAT_FLAG_EARLY_SURR_DECIDED;
                    continue;
                }
                if ((SeatFlags[s] & SEAT_FLAG_EARLY_SURR_DECIDED) == 0)
                {
                    allDecided = false;
                    break;
                }
            }

            if (allDecided)
            {
                EnterInsuranceOrPeekPhase();
                return;
            }

            SendCustomEventDelayedSeconds(nameof(PollEarlySurrenderPhase), 0.2f);
        }

        private void EnterInsuranceOrPeekPhase()
        {
            if (!Networking.IsOwner(gameObject) || !GameActive) return;

            int[] rules = GetActiveRules();
            int dealerUpcard = Dealer != null ? Dealer.GetUpcardIndex() : -1;

            // Check if Insurance is offered (Dealer shows Ace and insurance enabled)
            if (rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] != 0 && BlackjackCard.IsAce(dealerUpcard))
            {
                bool anyEligible = false;
                for (int s = 0; s < MAX_SEATS; s++)
                {
                    if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                    // Early-surrendered seats do not take insurance
                    if ((SeatHandFlags[s * BlackjackRulesEngine.MAX_HANDS] & HAND_FLAG_SURRENDERED) != 0)
                    {
                        SeatFlags[s] |= SEAT_FLAG_INSURANCE_DECIDED;
                        continue;
                    }
                    int baseBet = SeatHandBetsHalfChips[s * BlackjackRulesEngine.MAX_HANDS];
                    if (!UsingChips || BlackjackRulesEngine.GetInsuranceBetHalfChips(baseBet) > 0)
                    {
                        anyEligible = true;
                    }
                    else
                    {
                        SeatFlags[s] |= SEAT_FLAG_INSURANCE_DECIDED;
                    }
                }

                if (anyEligible)
                {
                    RoundPhase = PHASE_INSURANCE;
                    RequestSerialization();
                    SyncAllSeatsFromController();
                    SendCustomEventDelayedSeconds(nameof(PollInsurancePhase), 0.25f);
                    return;
                }
            }

            EnterDealerPeekOrPlayerTurns();
        }

        public void PollInsurancePhase()
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_INSURANCE) return;

            PollRemotePlayerActions();

            bool allDecided = true;
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                if (s < Players.Length && !Players[s].IsActive)
                {
                    SeatFlags[s] |= SEAT_FLAG_INSURANCE_DECIDED;
                    continue;
                }
                if ((SeatFlags[s] & SEAT_FLAG_INSURANCE_DECIDED) == 0)
                {
                    allDecided = false;
                    break;
                }
            }

            if (allDecided)
            {
                EnterDealerPeekOrPlayerTurns();
                return;
            }

            SendCustomEventDelayedSeconds(nameof(PollInsurancePhase), 0.2f);
        }

        private void EnterDealerPeekOrPlayerTurns()
        {
            if (!Networking.IsOwner(gameObject) || !GameActive) return;

            int[] rules = GetActiveRules();
            int dealerUpcard = Dealer != null ? Dealer.GetUpcardIndex() : -1;

            // American Peek: if dealer upcard is 10 or Ace and dealer has natural BJ, end player turns immediately
            if (BlackjackRulesEngine.ShouldDealerPeek(dealerUpcard, rules) &&
                Dealer != null &&
                Dealer.HasNaturalBlackjack())
            {
                for (int s = 0; s < MAX_SEATS; s++)
                {
                    if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                    SeatHandFlags[s * BlackjackRulesEngine.MAX_HANDS] |= HAND_FLAG_STOOD;
                    SeatFlags[s] |= SEAT_FLAG_TURN_FINISHED;
                }
                RoundPhase = PHASE_DEALER_TURN;
                RequestSerialization();
                SyncAllSeatsFromController();
                Dealer.StartDealerPlay();
                return;
            }

            // Enter Player Turns
            RoundPhase = PHASE_PLAYER_TURNS;

            bool anyRemainingTurn = false;
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;

                int handIdx = s * BlackjackRulesEngine.MAX_HANDS;
                int[] cards = GetSeatCardsCopy(s, 0);
                int count = SeatHandCardCounts[handIdx];

                if ((SeatHandFlags[handIdx] & HAND_FLAG_SURRENDERED) != 0 ||
                    BlackjackRulesEngine.IsNaturalBlackjack(cards, 0, count, false, rules))
                {
                    SeatHandFlags[handIdx] |= HAND_FLAG_STOOD;
                    SeatFlags[s] |= SEAT_FLAG_TURN_FINISHED;
                }
                else
                {
                    anyRemainingTurn = true;
                }
            }

            RequestSerialization();
            SyncAllSeatsFromController();

            if (!anyRemainingTurn)
            {
                RoundPhase = PHASE_DEALER_TURN;
                RequestSerialization();
                if (Dealer != null) Dealer.StartDealerPlay();
                return;
            }

            StartActivePlay();
            SendCustomEventDelayedSeconds(nameof(GameActiveRefresh), 0.25f);
        }

        public void StartActivePlay()
        {
            if (ActivePlayers == null) return;
            for (int i = 0; i < ActivePlayers.Length; i++)
            {
                int seat = ActivePlayers[i].PlayerNum;
                if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    ActivePlayers[i].SendCustomNetworkEvent(NetworkEventTarget.All, "StartTurn");
                }
            }
        }

        public void GameActiveRefresh()
        {
            if (!Networking.IsOwner(gameObject) || !GameActive || RoundPhase != PHASE_PLAYER_TURNS) return;
            if (_waitingForDealerTurnDelay) return;

            PollRemotePlayerActions();

            bool isReady = true;
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                if ((SeatFlags[s] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    // Also check if seated player marked HasFinishedTurn (e.g. timer expired or left seat)
                    if (s < Players.Length && (!Players[s].IsActive || Players[s].HasFinishedTurn))
                    {
                        ForceFinishSeatTurn(s);
                    }
                    else
                    {
                        isReady = false;
                    }
                }
            }

            if (!isReady)
            {
                SendCustomEventDelayedSeconds(nameof(GameActiveRefresh), 0.2f);
                return;
            }

            // Pause briefly after the final player stands so their 1.0s strategy blink is clearly visible before dealer play starts.
            _waitingForDealerTurnDelay = true;
            _dealerTurnDelayGen++;
            _pendingDealerTurnGen = _dealerTurnDelayGen;
            SendCustomEventDelayedSeconds(nameof(_BeginDelayedDealerTurn), 1.15f);
        }

        public void _BeginDelayedDealerTurn()
        {
            if (!Networking.IsOwner(gameObject) || !GameActive) return;
            if (!_waitingForDealerTurnDelay || _dealerTurnDelayGen != _pendingDealerTurnGen) return;

            _waitingForDealerTurnDelay = false;
            RoundPhase = PHASE_DEALER_TURN;
            RequestSerialization();
            if (Dealer != null)
            {
                Dealer.StartDealerPlay();
            }
        }

        private void PollRemotePlayerActions()
        {
            if (Players == null) return;
            for (int s = 0; s < Players.Length && s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                Player p = Players[s];
                if (p.PendingActionSeq != _seatProcessedSeq[s])
                {
                    _seatProcessedSeq[s] = p.PendingActionSeq;
                    ProcessSeatAction(s, p.PendingAction);
                }
            }
        }

        public void SubmitLocalOrOwnerAction(Player player, int action)
        {
            if (player == null) return;
            if (Networking.IsOwner(gameObject))
            {
                int seat = player.PlayerNum;
                if (seat >= 0 && seat < MAX_SEATS)
                {
                    _seatProcessedSeq[seat] = player.PendingActionSeq;
                    ProcessSeatAction(seat, action);
                }
            }
        }

        private void ProcessSeatAction(int seat, int action)
        {
            if (!Networking.IsOwner(gameObject) || !GameActive) return;
            if (seat < 0 || seat >= MAX_SEATS) return;
            if ((SeatFlags[seat] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) return;

            int[] rules = GetActiveRules();
            int dealerUpcard = Dealer != null ? Dealer.GetUpcardIndex() : -1;

            if (RoundPhase == PHASE_CUT_DECK)
            {
                if (action == ACTION_CUT_DECK && seat == CutterSeatIndex)
                {
                    int cutPct = (seat < Players.Length && Players[seat] != null) ? Players[seat].PendingCutPercent : 50;
                    if (Deck != null)
                    {
                        Deck.ApplyCutAndBurnFirstCard(cutPct);
                    }
                    if (AudioController != null)
                    {
                        AudioController.PlayFlipCard();
                    }
                    BeginDealingRound();
                }
                return;
            }

            if (RoundPhase == PHASE_EARLY_SURRENDER)
            {
                if ((SeatFlags[seat] & SEAT_FLAG_EARLY_SURR_DECIDED) != 0) return;

                if (action == ACTION_SURRENDER)
                {
                    int handIdx = seat * BlackjackRulesEngine.MAX_HANDS;
                    int[] earlyCards = GetSeatCardsCopy(seat, 0);
                    int earlyCount = SeatHandCardCounts[handIdx];
                    if (BlackjackRulesEngine.CanSurrender(earlyCards, 0, earlyCount, false, false, false, false, dealerUpcard, true, rules))
                    {
                        SeatHandFlags[handIdx] |= HAND_FLAG_SURRENDERED | HAND_FLAG_STOOD;
                        SeatFlags[seat] |= SEAT_FLAG_EARLY_SURR_DECIDED | SEAT_FLAG_INSURANCE_DECIDED | SEAT_FLAG_TURN_FINISHED;
                        if (AudioController != null) AudioController.PlayStand();
                        RequestSerialization();
                        SyncSeatFromController(seat);
                    }
                }
                else if (action == ACTION_EARLY_SURRENDER_DECLINE || action == ACTION_STAND)
                {
                    SeatFlags[seat] |= SEAT_FLAG_EARLY_SURR_DECIDED;
                    RequestSerialization();
                    SyncSeatFromController(seat);
                }
                return;
            }

            if (RoundPhase == PHASE_INSURANCE)
            {
                if ((SeatFlags[seat] & SEAT_FLAG_INSURANCE_DECIDED) != 0) return;

                if (action == ACTION_INSURANCE_YES)
                {
                    int baseBet = SeatHandBetsHalfChips[seat * BlackjackRulesEngine.MAX_HANDS];
                    if (BlackjackRulesEngine.CanTakeInsurance(dealerUpcard, false, baseBet, int.MaxValue, false, rules))
                    {
                        SeatInsuranceBetHalfChips[seat] = BlackjackRulesEngine.GetInsuranceBetHalfChips(baseBet);
                    }
                    SeatFlags[seat] |= SEAT_FLAG_INSURANCE_DECIDED;
                    RequestSerialization();
                    SyncSeatFromController(seat);
                }
                else if (action == ACTION_INSURANCE_NO || action == ACTION_STAND)
                {
                    SeatInsuranceBetHalfChips[seat] = 0;
                    SeatFlags[seat] |= SEAT_FLAG_INSURANCE_DECIDED;
                    RequestSerialization();
                    SyncSeatFromController(seat);
                }
                return;
            }

            if (RoundPhase != PHASE_PLAYER_TURNS) return;
            if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) != 0) return;

            int activeHands = SeatActiveHandCount[seat];
            int h = SeatCurrentHandIndex[seat];
            if (h < 0 || h >= activeHands)
            {
                ForceFinishSeatTurn(seat);
                return;
            }

            int hSlot = seat * BlackjackRulesEngine.MAX_HANDS + h;
            int[] handCards = GetSeatCardsCopy(seat, h);
            int count = SeatHandCardCounts[hSlot];
            int flags = SeatHandFlags[hSlot];
            bool isFromSplit = (flags & HAND_FLAG_FROM_SPLIT) != 0;
            bool isSplitAce = (flags & HAND_FLAG_SPLIT_ACE) != 0;
            bool isDoubled = (flags & HAND_FLAG_DOUBLED) != 0;
            bool isSurrendered = (flags & HAND_FLAG_SURRENDERED) != 0;
            bool isStood = (flags & HAND_FLAG_STOOD) != 0;
            int handBet = SeatHandBetsHalfChips[hSlot];

            if (action == ACTION_HIT)
            {
                if (!BlackjackRulesEngine.CanHit(handCards, 0, count, isSplitAce, isDoubled, isSurrendered, isStood, rules)) return;
                int card = Deck.DrawNextCard();
                AddCardToSeatHand(seat, h, card);

                int[] updated = GetSeatCardsCopy(seat, h);
                int newCount = SeatHandCardCounts[hSlot];
                int newTotal = BlackjackRulesEngine.EvaluateHandTotal(updated, 0, newCount);

                if (AudioController != null) AudioController.PlayDrawCard();

                if (newTotal >= 21 || BlackjackRulesEngine.IsFiveCardCharlie(updated, 0, newCount, rules))
                {
                    SeatHandFlags[hSlot] |= HAND_FLAG_STOOD;
                    AdvanceSeatHandOrFinish(seat, rules);
                }

                RequestSerialization();
                SyncSeatFromController(seat);
            }
            else if (action == ACTION_STAND)
            {
                SeatHandFlags[hSlot] |= HAND_FLAG_STOOD;
                if (AudioController != null) AudioController.PlayStand();
                AdvanceSeatHandOrFinish(seat, rules);
                RequestSerialization();
                SyncSeatFromController(seat);
            }
            else if (action == ACTION_DOUBLE)
            {
                if (!BlackjackRulesEngine.CanDouble(handCards, 0, count, isFromSplit, isSplitAce, isDoubled, isSurrendered, isStood, handBet, int.MaxValue, false, rules))
                {
                    return;
                }

                SeatHandBetsHalfChips[hSlot] = handBet * 2;
                SeatHandFlags[hSlot] |= HAND_FLAG_DOUBLED | HAND_FLAG_STOOD;
                int card = Deck.DrawNextCard();
                AddCardToSeatHand(seat, h, card);

                if (AudioController != null)
                {
                    AudioController.PlayDrawCard();
                }

                AdvanceSeatHandOrFinish(seat, rules);
                RequestSerialization();
                SyncSeatFromController(seat);
            }
            else if (action == ACTION_SPLIT)
            {
                if (!BlackjackRulesEngine.CanSplit(handCards, 0, count, isSplitAce, activeHands, isDoubled, isSurrendered, isStood, handBet, int.MaxValue, false, rules))
                {
                    return;
                }

                int newH = activeHands;
                int newSlot = seat * BlackjackRulesEngine.MAX_HANDS + newH;
                SeatActiveHandCount[seat] = activeHands + 1;

                int card0 = handCards[0];
                int card1 = handCards[1];
                bool splittingAces = BlackjackCard.IsAce(card0);

                // Reset hand h to [card0] and newH to [card1]
                int offsetH = seat * CARDS_PER_SEAT + h * BlackjackRulesEngine.MAX_CARDS_PER_HAND;
                int offsetNew = seat * CARDS_PER_SEAT + newH * BlackjackRulesEngine.MAX_CARDS_PER_HAND;

                for (int c = 0; c < BlackjackRulesEngine.MAX_CARDS_PER_HAND; c++)
                {
                    SeatHandCards[offsetH + c] = -1;
                    SeatHandCards[offsetNew + c] = -1;
                }

                SeatHandCards[offsetH] = card0;
                SeatHandCardCounts[hSlot] = 1;
                SeatHandFlags[hSlot] = HAND_FLAG_FROM_SPLIT | (splittingAces ? HAND_FLAG_SPLIT_ACE : 0);

                SeatHandCards[offsetNew] = card1;
                SeatHandCardCounts[newSlot] = 1;
                SeatHandBetsHalfChips[newSlot] = handBet;
                SeatHandFlags[newSlot] = HAND_FLAG_FROM_SPLIT | (splittingAces ? HAND_FLAG_SPLIT_ACE : 0);

                // Deal 2nd card to the active split hand h; the new split hand waits at 1 card until play reaches it.
                AddCardToSeatHand(seat, h, Deck.DrawNextCard());

                if (AudioController != null) AudioController.PlaySplitDeck();

                // Check auto-stand on the active split hand (e.g. split Aces when HASA/DASA/RSA disabled, or natural 21)
                EvaluateSplitHandAutoStand(seat, h, rules);

                AdvanceSeatHandOrFinish(seat, rules);
                RequestSerialization();
                SyncSeatFromController(seat);
            }
            else if (action == ACTION_SURRENDER)
            {
                if (!BlackjackRulesEngine.CanSurrender(handCards, 0, count, isFromSplit, isDoubled, isSurrendered, isStood, dealerUpcard, false, rules))
                {
                    return;
                }

                SeatHandFlags[hSlot] |= HAND_FLAG_SURRENDERED | HAND_FLAG_STOOD;
                if (AudioController != null) AudioController.PlayStand();
                AdvanceSeatHandOrFinish(seat, rules);
                RequestSerialization();
                SyncSeatFromController(seat);
            }
        }

        private void EvaluateSplitHandAutoStand(int seat, int handIdx, int[] rules)
        {
            int slot = seat * BlackjackRulesEngine.MAX_HANDS + handIdx;
            int[] cards = GetSeatCardsCopy(seat, handIdx);
            int count = SeatHandCardCounts[slot];
            bool isSplitAce = (SeatHandFlags[slot] & HAND_FLAG_SPLIT_ACE) != 0;
            int total = BlackjackRulesEngine.EvaluateHandTotal(cards, 0, count);

            if (total >= 21)
            {
                SeatHandFlags[slot] |= HAND_FLAG_STOOD;
                return;
            }

            if (isSplitAce)
            {
                // Note: pass usingChips=false to check rule-level legality (client already enforces chip affordability)
                if (BlackjackRulesEngine.ShouldAutoStandAfterSplitAceDeal(
                    cards, 0, count, true, SeatActiveHandCount[seat], SeatHandBetsHalfChips[slot], int.MaxValue, false, rules))
                {
                    SeatHandFlags[slot] |= HAND_FLAG_STOOD;
                }
            }
        }

        private void AdvanceSeatHandOrFinish(int seat, int[] rules)
        {
            int activeHands = SeatActiveHandCount[seat];
            int flagsOffset = seat * BlackjackRulesEngine.MAX_HANDS;
            int finishedMask = HAND_FLAG_STOOD | HAND_FLAG_SURRENDERED;

            while (true)
            {
                int nextH = BlackjackRulesEngine.FindNextUnfinishedHand(activeHands, SeatHandFlags, flagsOffset, finishedMask);
                if (nextH < 0)
                {
                    break;
                }

                int slot = flagsOffset + nextH;
                if (SeatHandCardCounts[slot] == 1)
                {
                    AddCardToSeatHand(seat, nextH, Deck.DrawNextCard());
                    if (AudioController != null) AudioController.PlayDrawCard();
                    EvaluateSplitHandAutoStand(seat, nextH, rules);
                    if ((SeatHandFlags[slot] & finishedMask) != 0)
                    {
                        continue;
                    }
                }

                int[] cards = GetSeatCardsCopy(seat, nextH);
                int count = SeatHandCardCounts[slot];
                if (BlackjackRulesEngine.EvaluateHandTotal(cards, 0, count) < 21 &&
                    !BlackjackRulesEngine.IsFiveCardCharlie(cards, 0, count, rules))
                {
                    SeatCurrentHandIndex[seat] = nextH;
                    return;
                }

                SeatHandFlags[slot] |= HAND_FLAG_STOOD;
            }

            ForceFinishSeatTurn(seat);
        }

        private void ForceFinishSeatTurn(int seat)
        {
            SeatFlags[seat] |= SEAT_FLAG_TURN_FINISHED;
            if (Players != null && seat >= 0 && seat < Players.Length)
            {
                Players[seat].SendCustomNetworkEvent(NetworkEventTarget.All, nameof(Player.EndTurn));
            }
        }

        private void AddCardToSeatHand(int seat, int handIdx, int cardIndex)
        {
            int slot = seat * BlackjackRulesEngine.MAX_HANDS + handIdx;
            int count = SeatHandCardCounts[slot];
            if (count >= BlackjackRulesEngine.MAX_CARDS_PER_HAND) return;

            int flatIdx = seat * CARDS_PER_SEAT + handIdx * BlackjackRulesEngine.MAX_CARDS_PER_HAND + count;
            SeatHandCards[flatIdx] = cardIndex;
            SeatHandCardCounts[slot] = count + 1;
        }

        public int[] GetSeatCardsCopy(int seat, int handIdx)
        {
            int[] arr = new int[BlackjackRulesEngine.MAX_CARDS_PER_HAND];
            int baseOffset = seat * CARDS_PER_SEAT + handIdx * BlackjackRulesEngine.MAX_CARDS_PER_HAND;
            for (int i = 0; i < BlackjackRulesEngine.MAX_CARDS_PER_HAND; i++)
            {
                if (SeatHandCards != null && baseOffset + i < SeatHandCards.Length)
                {
                    arr[i] = SeatHandCards[baseOffset + i];
                }
                else
                {
                    arr[i] = -1;
                }
            }
            return arr;
        }

        private void ClearAllSeatStates()
        {
            for (int i = 0; i < SeatHandCards.Length; i++) SeatHandCards[i] = -1;
            for (int i = 0; i < SeatHandCardCounts.Length; i++) SeatHandCardCounts[i] = 0;
            for (int i = 0; i < SeatHandBetsHalfChips.Length; i++) SeatHandBetsHalfChips[i] = 0;
            for (int i = 0; i < SeatHandFlags.Length; i++) SeatHandFlags[i] = 0;
            for (int i = 0; i < SeatActiveHandCount.Length; i++) SeatActiveHandCount[i] = 0;
            for (int i = 0; i < SeatCurrentHandIndex.Length; i++) SeatCurrentHandIndex[i] = 0;
            for (int i = 0; i < SeatInsuranceBetHalfChips.Length; i++) SeatInsuranceBetHalfChips[i] = 0;
            for (int i = 0; i < SeatFlags.Length; i++) SeatFlags[i] = 0;
        }

        public bool AnyLiveNonBjNonSurrenderedHand()
        {
            int[] rules = GetActiveRules();
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                int hands = SeatActiveHandCount[s];
                for (int h = 0; h < hands; h++)
                {
                    int slot = s * BlackjackRulesEngine.MAX_HANDS + h;
                    if ((SeatHandFlags[slot] & HAND_FLAG_SURRENDERED) != 0) continue;
                    int[] cards = GetSeatCardsCopy(s, h);
                    int count = SeatHandCardCounts[slot];
                    if (BlackjackRulesEngine.IsBust(cards, 0, count)) continue;
                    bool fromSplit = (SeatHandFlags[slot] & HAND_FLAG_FROM_SPLIT) != 0;
                    if (BlackjackRulesEngine.IsNaturalBlackjack(cards, 0, count, fromSplit, rules)) continue;
                    return true;
                }
            }
            return false;
        }

        public bool AnyNaturalBjHand()
        {
            int[] rules = GetActiveRules();
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                int hands = SeatActiveHandCount[s];
                for (int h = 0; h < hands; h++)
                {
                    int slot = s * BlackjackRulesEngine.MAX_HANDS + h;
                    if ((SeatHandFlags[slot] & HAND_FLAG_SURRENDERED) != 0) continue;
                    int[] cards = GetSeatCardsCopy(s, h);
                    int count = SeatHandCardCounts[slot];
                    bool fromSplit = (SeatHandFlags[slot] & HAND_FLAG_FROM_SPLIT) != 0;
                    if (BlackjackRulesEngine.IsNaturalBlackjack(cards, 0, count, fromSplit, rules)) return true;
                }
            }
            return false;
        }

        private void SyncSeatFromController(int seat)
        {
            if (Players != null && seat >= 0 && seat < Players.Length)
            {
                Players[seat].SyncFromController();
            }
        }

        private void SyncAllSeatsFromController()
        {
            if (Players == null) return;
            for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
            {
                Players[i].SyncFromController();
            }
        }

        public void FinishMatch()
        {
            if (!Networking.IsOwner(gameObject)) return;

            GameActive = false;
            RoundPhase = PHASE_SETTLEMENT;
            RequestSerialization();
            if (Dealer != null) Dealer.RequestSerialization();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(GlobalFinishMatch));
        }

        public void GlobalFinishMatch()
        {
            _dealerTurnDelayGen++;
            _waitingForDealerTurnDelay = false;
            localGameActive = false;
            RoundPhase = PHASE_IDLE;
            CutterSeatIndex = -1;
            SyncAllSeatsFromController();

            if (Players != null)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    Players[i].SetWinState();
                }
            }

            if (Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }
        }

        public void ResetTable()
        {
            _dealerTurnDelayGen++;
            _waitingForDealerTurnDelay = false;
            if (Networking.IsOwner(gameObject))
            {
                GameActive = false;
                RoundPhase = PHASE_IDLE;
                CutterSeatIndex = -1;
                EnsureArraysInitialized();
                ClearAllSeatStates();
                RequestSerialization();
            }

            localGameActive = false;

            if (Dealer != null)
            {
                Dealer.ResetEverything();
            }

            if (Players != null)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    Players[i].ForceResetPlayer();
                }
            }
        }

        public void ForceGlobalReset()
        {
            if (justReset || !Networking.IsOwner(gameObject)) return;
            justReset = true;

            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetTable));
            SendCustomEventDelayedSeconds(nameof(ResetReset), 2f);
        }

        public void ForceGlobalResetNoTimer()
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetTable));
        }

        public void ResetReset()
        {
            justReset = false;
        }

        public override void OnOwnershipTransferred(VRCPlayerApi player)
        {
            ResetTable();
        }

        public override void OnPreSerialization()
        {
            localGameActive = GameActive;
        }

        public override void OnDeserialization()
        {
            localGameActive = GameActive;
            SyncAllSeatsFromController();
            ApplyLanguageToAllUI();
        }

        public void ResetChips()
        {
            if (ChipController == null) return;
            ChipController.ResetChips();
        }
    }
}
