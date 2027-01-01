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
        public const int ACTION_OPT_IN = 10;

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
        [Space]
        [UdonSynced] public bool HelpersEnabled;

        [HideInInspector] public bool CanChangeSettings;
        [HideInInspector] public int TableIndex;
        public Camera Camera;
        public Renderer CameraRenderer;
        [HideInInspector] public Material RendererMaterial;
        [HideInInspector] public Texture RenderTexture;

        [Header("Phase Timeouts (Seconds)")]
        public float CutDeckTimeoutSeconds = BlackjackRuleConfig.DEFAULT_CUT_DECK_TIMEOUT_SECONDS;
        public float EarlySurrenderTimeoutSeconds = BlackjackRuleConfig.DEFAULT_EARLY_SURRENDER_TIMEOUT_SECONDS;
        public float InsuranceTimeoutSeconds = BlackjackRuleConfig.DEFAULT_INSURANCE_TIMEOUT_SECONDS;
        public float PlayerTurnTimeoutSeconds = BlackjackRuleConfig.DEFAULT_PLAYER_TURN_TIMEOUT_SECONDS;
        public float OwnerHeartbeatIntervalSeconds = BlackjackRuleConfig.DEFAULT_OWNER_HEARTBEAT_INTERVAL_SECONDS;
        public float OwnerHeartbeatStaleSeconds = BlackjackRuleConfig.DEFAULT_OWNER_HEARTBEAT_STALE_SECONDS;

        [Header("Optional External World Hooks")]
        public UdonSharpBehaviour OccupancyGuard;
        public CountIndicatorUI CountIndicator;
        public StrategyWallUI StrategyWall;

        // Authoritative round & multi-hand state synced by Table Owner
        [UdonSynced] public int RoundId = 0;
        [UdonSynced] public int RoundPhase = PHASE_IDLE;
        [UdonSynced] public int CutterSeatIndex = -1;
        [UdonSynced] public double PhaseDeadlineServerTime = 0.0;
        [UdonSynced] public double[] SeatTurnDeadlineServerTime = new double[MAX_SEATS];
        [UdonSynced] public double OwnerHeartbeatServerTime = 0.0;
        [UdonSynced] public int[] SeatHandCards = new int[MAX_SEATS * CARDS_PER_SEAT];
        [UdonSynced] public int[] SeatHandCardCounts = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
        [UdonSynced] public int[] SeatHandBetsHalfChips = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
        [UdonSynced] public int[] SeatOriginalBetsHalfChips = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatHandFlags = new int[MAX_SEATS * BlackjackRulesEngine.MAX_HANDS];
        [UdonSynced] public int[] SeatActiveHandCount = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatCurrentHandIndex = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatInsuranceBetHalfChips = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatFlags = new int[MAX_SEATS];
        [UdonSynced] public int[] SeatAckActionSeq = new int[MAX_SEATS];
        [UdonSynced] public bool[] SeatSatOut = new bool[MAX_SEATS];
        [UdonSynced] public int[] SettledDealerCards = new int[11];
        [UdonSynced] public int SettledDealerCardCount = 0;
        [UdonSynced] public int SettledRoundId = -1;

        private int[] _seatProcessedSeq = new int[MAX_SEATS];
        private int[] _dealSeatOrder = new int[MAX_SEATS];
        private int _dealActiveCount = 0;
        private int _dealStage = 0;
        private int _dealCursor = 0;
        private VRCPlayerApi _localPlayer;
        private bool justReset = false;
        private float _resetCooldownUntil;
        private bool _isResetting = false;
        private int _roundGen = 0;
        private int _pendingStartGen = 0;
        private int _dealGen = 0;
        private int _pendingDealGen = 0;
        private int _pollGen = 0;
        private int _pendingPollGen = 0;
        private int _dealerTurnDelayGen = 0;
        private int _pendingDealerTurnGen = 0;
        private bool _waitingForDealerTurnDelay = false;
        private float _nextHeartbeatTime = 0f;
        private int _localLanguage = 0;
        private bool _hasExternalLanguage = false;
        private string _localNotice = "";
        private float _localNoticeUntil = 0f;

        private void Start()
        {
            _localPlayer = Networking.LocalPlayer;
            EnsureArraysInitialized();

            if (RulesManager == null)
            {
                RulesManager = GetComponentInChildren<BlackjackRulesManager>(true);
            }

            if (Players != null)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    Players[i].PlayerNum = i;
                }
            }
        }

        private void Update()
        {
            if (GameActive && Networking.IsOwner(gameObject))
            {
                float now = Time.unscaledTime;
                if (now >= _nextHeartbeatTime)
                {
                    float interval = OwnerHeartbeatIntervalSeconds > 0.25f
                        ? OwnerHeartbeatIntervalSeconds
                        : BlackjackRuleConfig.DEFAULT_OWNER_HEARTBEAT_INTERVAL_SECONDS;
                    _nextHeartbeatTime = now + interval;
                    OwnerHeartbeatServerTime = Networking.GetServerTimeInSeconds();
                    RequestSerialization();
                }
            }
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
            if (SeatOriginalBetsHalfChips == null || SeatOriginalBetsHalfChips.Length != MAX_SEATS)
            {
                SeatOriginalBetsHalfChips = new int[MAX_SEATS];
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
            if (SeatAckActionSeq == null || SeatAckActionSeq.Length != MAX_SEATS)
            {
                SeatAckActionSeq = new int[MAX_SEATS];
            }
            if (SeatSatOut == null || SeatSatOut.Length != MAX_SEATS)
            {
                SeatSatOut = new bool[MAX_SEATS];
            }
            if (SeatTurnDeadlineServerTime == null || SeatTurnDeadlineServerTime.Length != MAX_SEATS)
            {
                SeatTurnDeadlineServerTime = new double[MAX_SEATS];
            }
            if (SettledDealerCards == null || SettledDealerCards.Length != 11)
            {
                SettledDealerCards = new int[11];
                for (int i = 0; i < SettledDealerCards.Length; i++) SettledDealerCards[i] = -1;
            }
            if (_seatProcessedSeq == null || _seatProcessedSeq.Length != MAX_SEATS)
            {
                _seatProcessedSeq = new int[MAX_SEATS];
            }
            if (_dealSeatOrder == null || _dealSeatOrder.Length != MAX_SEATS)
            {
                _dealSeatOrder = new int[MAX_SEATS];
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

        public float GetConfiguredThinkingTimeoutSeconds()
        {
            int[] rules = GetActiveRules();
            if (rules != null && rules.Length > BlackjackRuleConfig.RULE_THINKING_TIMEOUT)
            {
                return rules[BlackjackRuleConfig.RULE_THINKING_TIMEOUT];
            }
            return PlayerTurnTimeoutSeconds;
        }

        public void SetLocalLanguage(int lang)
        {
            int clamped = BlackjackLocalization.ClampLanguage(lang);
            _hasExternalLanguage = true;
            if (_localLanguage == clamped) return;
            _localLanguage = clamped;
            RefreshAllLocalizedUI();
        }

        public int GetLocalLanguage()
        {
            if (_hasExternalLanguage) return _localLanguage;
            VRCPlayerApi lp = Networking.LocalPlayer;
            string code = lp != null ? lp.GetPlayerTag("hez.ui.language") : "";
            if (string.IsNullOrEmpty(code)) code = VRCPlayerApi.GetCurrentLanguage();
            return BlackjackLocalization.ResolveLanguageFromCode(code);
        }

        public void RefreshAllLocalizedUI()
        {
            if (RulesManager != null && RulesManager.RulesUI != null)
                RulesManager.RulesUI.RefreshView();
            if (CountIndicator != null)
                CountIndicator.RefreshDisplay(true);
            if (StrategyWall != null)
                StrategyWall.RefreshChart(true);
            if (Dealer != null && Dealer.DealerUI != null)
                Dealer.DealerUI.RefreshLanguage();
            if (Players != null)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    if (Players[i] == null) continue;
                    if (Players[i].PlayerUI != null) Players[i].PlayerUI.RefreshLanguage();
                    if (Players[i].ActionUI != null) Players[i].ActionUI.RefreshView();
                    CutDeckVisual cut = Players[i].GetComponentInChildren<CutDeckVisual>(true);
                    if (cut != null) cut.RefreshVisual(true);
                }
            }
        }

        public bool CanLocalPlayerEnter()
        {
            if (OccupancyGuard == null) return true;
            VRCPlayerApi lp = Networking.LocalPlayer;
            if (lp == null) return true;
            OccupancyGuard.SetProgramVariable("CheckPlayerId", lp.playerId);
            OccupancyGuard.SetProgramVariable("CheckGameId", 1);
            OccupancyGuard.SendCustomEvent("_CanEnterGame");
            object result = OccupancyGuard.GetProgramVariable("CanEnterResult");
            if (result != null) return (bool)result;
            return true;
        }

        public void ShowLocalNotice(string msg, float durationSeconds)
        {
            _localNotice = msg != null ? msg : "";
            _localNoticeUntil = Time.unscaledTime + durationSeconds;
        }

        public string GetLocalNotice()
        {
            if (string.IsNullOrEmpty(_localNotice) || Time.unscaledTime >= _localNoticeUntil) return "";
            return _localNotice;
        }

        public void CheckEmptyTableAndReset()
        {
            if (!Networking.IsOwner(gameObject) || _isResetting) return;
            bool anyActive = false;
            if (Players != null)
            {
                for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
                {
                    if (Players[i] != null && Players[i].IsActive)
                    {
                        anyActive = true;
                        break;
                    }
                }
            }
            if (anyActive) return;
            bool dirtyState = GameActive || RoundPhase != PHASE_IDLE || (Deck != null && Deck.ShoeDrawIndex > 0);
            if (!dirtyState) return;
            if (Deck != null) Deck.ForceReshuffleShoe();
            ResetTable();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetTable));
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            if (Networking.IsOwner(gameObject))
            {
                SendCustomEventDelayedFrames(nameof(CheckEmptyTableAndReset), 2);
            }
        }

        public void _TakeOwnership()
        {
            if (_localPlayer == null) _localPlayer = Networking.LocalPlayer;
            Networking.SetOwner(_localPlayer, gameObject);
            if (Dealer != null) Networking.SetOwner(_localPlayer, Dealer.gameObject);
            if (Deck != null) Networking.SetOwner(_localPlayer, Deck.gameObject);
            if (RulesManager != null) Networking.SetOwner(_localPlayer, RulesManager.gameObject);
        }

        public bool IsOwnerHeartbeatStale()
        {
            if (!GameActive) return false;
            if (OwnerHeartbeatServerTime <= 0.0) return false;
            float threshold = OwnerHeartbeatStaleSeconds > 2f
                ? OwnerHeartbeatStaleSeconds
                : BlackjackRuleConfig.DEFAULT_OWNER_HEARTBEAT_STALE_SECONDS;
            return (Networking.GetServerTimeInSeconds() - OwnerHeartbeatServerTime) >= threshold;
        }

        public void _EmergencyTakeOverAndReset()
        {
            if (Networking.IsOwner(gameObject)) return;
            if (GameActive && !IsOwnerHeartbeatStale()) return;

            _isResetting = true;
            _TakeOwnership();
            _isResetting = false;
            ResetTable();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetTable));
        }

        private void SetPhaseDeadline(float timeoutSeconds)
        {
            if (timeoutSeconds > 0f)
            {
                PhaseDeadlineServerTime = Networking.GetServerTimeInSeconds() + timeoutSeconds;
            }
            else
            {
                PhaseDeadlineServerTime = 0.0;
            }
        }

        private void ResetSeatTurnDeadline(int seat)
        {
            EnsureArraysInitialized();
            if (seat < 0 || seat >= SeatTurnDeadlineServerTime.Length) return;
            float timeout = GetConfiguredThinkingTimeoutSeconds();
            SeatTurnDeadlineServerTime[seat] = timeout > 0f
                ? Networking.GetServerTimeInSeconds() + timeout
                : 0.0;
        }

        private bool IsSeatTurnDeadlineExpired(int seat)
        {
            if (SeatTurnDeadlineServerTime == null || seat < 0 || seat >= SeatTurnDeadlineServerTime.Length)
                return false;
            double deadline = SeatTurnDeadlineServerTime[seat];
            return deadline > 0.0 && Networking.GetServerTimeInSeconds() >= deadline;
        }

        private bool IsPhaseDeadlineExpired()
        {
            return PhaseDeadlineServerTime > 0.0 && Networking.GetServerTimeInSeconds() >= PhaseDeadlineServerTime;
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

            if (!GameActive && (RoundPhase == PHASE_IDLE || RoundPhase == PHASE_SETTLEMENT))
            {
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetDelayStart));
            }
        }

        public void ResetEverything()
        {
            _dealGen++;
            _pollGen++;
            _dealerTurnDelayGen++;
            _waitingForDealerTurnDelay = false;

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
            _roundGen++;
            _pendingStartGen = _roundGen;

            Debug.Log("Resetting Table for Match Start!");
            ResetEverything();
            SendCustomEventDelayedFrames(nameof(StartMatch), 5);
        }

        public void StartMatch()
        {
            if (_pendingStartGen != _roundGen) return;

            _dealGen++;
            _pollGen++;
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
            RoundId++;
            SettledDealerCardCount = 0;
            for (int d = 0; d < SettledDealerCards.Length; d++) SettledDealerCards[d] = -1;

            // Count eligible seats (active and not sat-out). If someone sat out is the only seat, clear sat-out so they can start.
            int activeCount = 0;
            int totalActiveSeats = 0;
            for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
            {
                if (Players[i].IsActive)
                {
                    totalActiveSeats++;
                    if (!SeatSatOut[i]) activeCount++;
                }
            }

            if (activeCount == 0 && totalActiveSeats > 0)
            {
                for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
                {
                    if (Players[i].IsActive)
                    {
                        SeatSatOut[i] = false;
                        activeCount++;
                    }
                }
            }

            bool needsCut = Deck != null && Deck.EnsureShoeReadyForNewRound(activeCount);

            for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
            {
                if (!Players[i].IsActive)
                {
                    SeatSatOut[i] = false;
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
                PhaseDeadlineServerTime = 0.0;
                RequestSerialization();
                return;
            }

            ActivePlayers = new Player[activeCount];
            int idx = 0;
            for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
            {
                if (Players[i].IsActive && !SeatSatOut[i])
                {
                    ActivePlayers[idx] = Players[i];
                    idx++;

                    int initialBet = Players[i].GetEffectiveBetHalfChips();
                    SeatFlags[i] = SEAT_FLAG_ACTIVE_IN_ROUND;
                    SeatActiveHandCount[i] = 1;
                    SeatCurrentHandIndex[i] = 0;
                    SeatInsuranceBetHalfChips[i] = 0;
                    SeatOriginalBetsHalfChips[i] = initialBet;
                    SeatHandBetsHalfChips[i * BlackjackRulesEngine.MAX_HANDS] = initialBet;
                    _seatProcessedSeq[i] = Players[i].PendingActionSeq;
                    SeatAckActionSeq[i] = Players[i].PendingActionSeq;
                }
            }

            GameActive = true;
            OwnerHeartbeatServerTime = Networking.GetServerTimeInSeconds();
            _nextHeartbeatTime = Time.unscaledTime + (OwnerHeartbeatIntervalSeconds > 0.25f ? OwnerHeartbeatIntervalSeconds : BlackjackRuleConfig.DEFAULT_OWNER_HEARTBEAT_INTERVAL_SECONDS);

            if (needsCut)
            {
                int chosenCutter = FindEligibleCutterSeat(-1);
                if (chosenCutter < 0)
                {
                    // Runtime fallback: if no active seat has a CutDeckVisual, auto-cut at 50% instead of soft-locking.
                    if (Deck != null) Deck.ApplyCutAndBurnFirstCard(50);
                    BeginDealingRound();
                    return;
                }

                CutterSeatIndex = chosenCutter;
                RoundPhase = PHASE_CUT_DECK;
                SetPhaseDeadline(GetConfiguredThinkingTimeoutSeconds());
                RequestSerialization();
                SyncAllSeatsFromController();
                SchedulePoll(nameof(PollCutDeckPhase), 0.2f);
                return;
            }

            BeginDealingRound();
        }

        private int FindEligibleCutterSeat(int excludeSeat)
        {
            if (ActivePlayers == null || ActivePlayers.Length == 0) return -1;

            int countWithVisual = 0;
            int[] seatsWithVisual = new int[MAX_SEATS];
            for (int i = 0; i < ActivePlayers.Length; i++)
            {
                Player p = ActivePlayers[i];
                if (p == null || !p.IsActive || p.PlayerNum == excludeSeat) continue;
                if ((SeatFlags[p.PlayerNum] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                if (p.GetComponentInChildren<CutDeckVisual>(true) != null)
                {
                    seatsWithVisual[countWithVisual] = p.PlayerNum;
                    countWithVisual++;
                }
            }

            if (countWithVisual == 0) return -1;
            int randomIdx = countWithVisual > 1 ? UnityEngine.Random.Range(0, countWithVisual) : 0;
            return seatsWithVisual[randomIdx];
        }

        private void SchedulePoll(string eventName, float delaySeconds)
        {
            _pollGen++;
            _pendingPollGen = _pollGen;
            SendCustomEventDelayedSeconds(eventName, delaySeconds);
        }

        public void PollCutDeckPhase()
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_CUT_DECK) return;
            if (_pendingPollGen != _pollGen) return;

            PollRemotePlayerActions();

            if (RoundPhase != PHASE_CUT_DECK) return;

            if (IsPhaseDeadlineExpired())
            {
                if (CutterSeatIndex >= 0 && CutterSeatIndex < MAX_SEATS)
                {
                    SeatSatOut[CutterSeatIndex] = true;
                }
                if (Deck != null) Deck.ApplyCutAndBurnFirstCard(50);
                if (AudioController != null) AudioController.PlayFlipCard();
                BeginDealingRound();
                return;
            }

            // Reassign cutter if the designated player left their seat or lacks CutDeckVisual
            if (CutterSeatIndex < 0 || CutterSeatIndex >= Players.Length || !Players[CutterSeatIndex].IsActive ||
                Players[CutterSeatIndex].GetComponentInChildren<CutDeckVisual>(true) == null)
            {
                int nextCutter = FindEligibleCutterSeat(CutterSeatIndex);
                if (nextCutter < 0)
                {
                    bool anyActive = false;
                    for (int s = 0; s < Players.Length && s < MAX_SEATS; s++)
                    {
                        if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) != 0 && Players[s].IsActive)
                        {
                            anyActive = true;
                            break;
                        }
                    }
                    if (!anyActive)
                    {
                        ResetTable();
                        return;
                    }
                    if (Deck != null) Deck.ApplyCutAndBurnFirstCard(50);
                    BeginDealingRound();
                    return;
                }
                CutterSeatIndex = nextCutter;
                SetPhaseDeadline(GetConfiguredThinkingTimeoutSeconds());
                RequestSerialization();
                SyncAllSeatsFromController();
            }

            SchedulePoll(nameof(PollCutDeckPhase), 0.2f);
        }

        private void BeginDealingRound()
        {
            if (!Networking.IsOwner(gameObject) || ActivePlayers == null || ActivePlayers.Length < 1) return;

            EnsureArraysInitialized();
            CutterSeatIndex = -1;
            PhaseDeadlineServerTime = 0.0;
            RoundPhase = PHASE_DEALING;
            _dealActiveCount = 0;
            for (int i = 0; i < ActivePlayers.Length && i < MAX_SEATS; i++)
            {
                if (ActivePlayers[i] != null && (SeatFlags[ActivePlayers[i].PlayerNum] & SEAT_FLAG_ACTIVE_IN_ROUND) != 0)
                {
                    _dealSeatOrder[_dealActiveCount] = ActivePlayers[i].PlayerNum;
                    _dealActiveCount++;
                }
            }

            _dealStage = 0;
            _dealCursor = 0;
            _dealGen++;
            _pendingDealGen = _dealGen;
            RequestSerialization();

            SendCustomEventDelayedSeconds(nameof(_StepDealStateMachine), 0.2f);
        }

        public void _StepDealStateMachine()
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_DEALING) return;
            if (_pendingDealGen != _dealGen) return;

            if (_dealStage == 0)
            {
                if (_dealCursor < _dealActiveCount)
                {
                    OwnerDealInitialCard(_dealSeatOrder[_dealCursor]);
                    _dealCursor++;
                    _pendingDealGen = _dealGen;
                    SendCustomEventDelayedSeconds(nameof(_StepDealStateMachine), 0.3f);
                    return;
                }
                _dealStage = 1;
                _dealCursor = 0;
            }

            if (_dealStage == 1)
            {
                if (Dealer != null) Dealer.GlobalStartFirstCard();
                _dealStage = 2;
                _dealCursor = 0;
                _pendingDealGen = _dealGen;
                SendCustomEventDelayedSeconds(nameof(_StepDealStateMachine), 0.35f);
                return;
            }

            if (_dealStage == 2)
            {
                if (_dealCursor < _dealActiveCount)
                {
                    OwnerDealInitialCard(_dealSeatOrder[_dealCursor]);
                    _dealCursor++;
                    _pendingDealGen = _dealGen;
                    SendCustomEventDelayedSeconds(nameof(_StepDealStateMachine), 0.3f);
                    return;
                }
                _dealStage = 3;
                _dealCursor = 0;
            }

            if (_dealStage == 3)
            {
                int[] rules = GetActiveRules();
                if (BlackjackRulesEngine.DealerDealsHoleCardUpfront(rules) && Dealer != null)
                {
                    Dealer.GlobalStartSecondCard();
                    _dealStage = 4;
                    _pendingDealGen = _dealGen;
                    SendCustomEventDelayedSeconds(nameof(_StepDealStateMachine), 0.6f);
                    return;
                }
                _dealStage = 4;
            }

            EnterPostDealPhase();
        }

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
                    SetPhaseDeadline(GetConfiguredThinkingTimeoutSeconds());
                    RequestSerialization();
                    SyncAllSeatsFromController();
                    SchedulePoll(nameof(PollEarlySurrenderPhase), 0.25f);
                    return;
                }
            }

            EnterInsuranceOrPeekPhase();
        }

        public void PollEarlySurrenderPhase()
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_EARLY_SURRENDER) return;
            if (_pendingPollGen != _pollGen) return;

            PollRemotePlayerActions();

            bool expired = IsPhaseDeadlineExpired();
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
                    if (expired)
                    {
                        SeatFlags[s] |= SEAT_FLAG_EARLY_SURR_DECIDED;
                        SeatSatOut[s] = true;
                    }
                    else
                    {
                        allDecided = false;
                        break;
                    }
                }
            }

            if (allDecided)
            {
                PhaseDeadlineServerTime = 0.0;
                EnterInsuranceOrPeekPhase();
                return;
            }

            SchedulePoll(nameof(PollEarlySurrenderPhase), 0.2f);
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
                    SetPhaseDeadline(GetConfiguredThinkingTimeoutSeconds());
                    RequestSerialization();
                    SyncAllSeatsFromController();
                    SchedulePoll(nameof(PollInsurancePhase), 0.25f);
                    return;
                }
            }

            EnterDealerPeekOrPlayerTurns();
        }

        public void PollInsurancePhase()
        {
            if (!Networking.IsOwner(gameObject) || RoundPhase != PHASE_INSURANCE) return;
            if (_pendingPollGen != _pollGen) return;

            PollRemotePlayerActions();

            bool expired = IsPhaseDeadlineExpired();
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
                    if (expired)
                    {
                        SeatInsuranceBetHalfChips[s] = 0;
                        SeatFlags[s] |= SEAT_FLAG_INSURANCE_DECIDED;
                        SeatSatOut[s] = true;
                    }
                    else
                    {
                        allDecided = false;
                        break;
                    }
                }
            }

            if (allDecided)
            {
                PhaseDeadlineServerTime = 0.0;
                EnterDealerPeekOrPlayerTurns();
                return;
            }

            SchedulePoll(nameof(PollInsurancePhase), 0.2f);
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
                PhaseDeadlineServerTime = 0.0;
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

            if (!anyRemainingTurn)
            {
                PhaseDeadlineServerTime = 0.0;
                RoundPhase = PHASE_DEALER_TURN;
                RequestSerialization();
                SyncAllSeatsFromController();
                if (Dealer != null) Dealer.StartDealerPlay();
                return;
            }

            float turnTimeout = GetConfiguredThinkingTimeoutSeconds();
            double nowServer = Networking.GetServerTimeInSeconds();
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) != 0 && (SeatFlags[s] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    SeatTurnDeadlineServerTime[s] = turnTimeout > 0f ? nowServer + turnTimeout : 0.0;
                }
                else
                {
                    SeatTurnDeadlineServerTime[s] = 0.0;
                }
            }
            PhaseDeadlineServerTime = 0.0;
            RequestSerialization();
            SyncAllSeatsFromController();

            StartActivePlay();
            SchedulePoll(nameof(GameActiveRefresh), 0.25f);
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
            if (_pendingPollGen != _pollGen) return;
            if (_waitingForDealerTurnDelay) return;

            PollRemotePlayerActions();

            bool isReady = true;
            for (int s = 0; s < MAX_SEATS; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                if ((SeatFlags[s] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    bool expired = IsSeatTurnDeadlineExpired(s);
                    bool leftSeat = s < Players.Length && !Players[s].IsActive;
                    bool finishedThisRound = s < Players.Length && Players[s].HasFinishedTurn && Players[s].FinishedRoundId == RoundId;
                    if (expired || leftSeat || finishedThisRound)
                    {
                        if (expired) SeatSatOut[s] = true;
                        AutoStandRemainingHandsAndFinish(s);
                    }
                    else
                    {
                        isReady = false;
                    }
                }
            }

            if (!isReady)
            {
                SchedulePoll(nameof(GameActiveRefresh), 0.2f);
                return;
            }

            PhaseDeadlineServerTime = 0.0;
            RequestSerialization();

            // Pause briefly after the final player stands so their 1.0s strategy blink is clearly visible before dealer play starts.
            _waitingForDealerTurnDelay = true;
            _dealerTurnDelayGen++;
            _pendingDealerTurnGen = _dealerTurnDelayGen;
            SendCustomEventDelayedSeconds(nameof(_BeginDelayedDealerTurn), 1.15f);
        }

        private void AutoStandRemainingHandsAndFinish(int seat)
        {
            int activeHands = SeatActiveHandCount[seat];
            int flagsOffset = seat * BlackjackRulesEngine.MAX_HANDS;
            for (int h = 0; h < activeHands && h < BlackjackRulesEngine.MAX_HANDS; h++)
            {
                int slot = flagsOffset + h;
                if (SeatHandCardCounts[slot] == 1 && Deck != null)
                {
                    // Deal a 2nd card to any 1-card split hand before standing so no incomplete split is settled.
                    AddCardToSeatHand(seat, h, Deck.DrawNextCard());
                }
                SeatHandFlags[slot] |= HAND_FLAG_STOOD;
            }
            ForceFinishSeatTurn(seat);
            RequestSerialization();
            SyncSeatFromController(seat);
        }

        public void _BeginDelayedDealerTurn()
        {
            if (!Networking.IsOwner(gameObject) || !GameActive) return;
            if (!_waitingForDealerTurnDelay || _dealerTurnDelayGen != _pendingDealerTurnGen) return;

            _waitingForDealerTurnDelay = false;
            PhaseDeadlineServerTime = 0.0;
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
            bool ackChanged = false;
            for (int s = 0; s < Players.Length && s < MAX_SEATS; s++)
            {
                Player p = Players[s];
                if (p == null) continue;
                if (p.PendingActionSeq != _seatProcessedSeq[s])
                {
                    _seatProcessedSeq[s] = p.PendingActionSeq;
                    SeatAckActionSeq[s] = p.PendingActionSeq;
                    ackChanged = true;

                    if (p.PendingAction == ACTION_OPT_IN)
                    {
                        SeatSatOut[s] = false;
                        continue;
                    }

                    if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;

                    bool tagMatches = p.PendingActionRoundId == RoundId && p.PendingActionPhase == RoundPhase;
                    if (tagMatches && RoundPhase == PHASE_PLAYER_TURNS)
                    {
                        int curHand = SeatCurrentHandIndex[s];
                        int curSlot = s * BlackjackRulesEngine.MAX_HANDS + curHand;
                        int curCount = (curSlot >= 0 && curSlot < SeatHandCardCounts.Length) ? SeatHandCardCounts[curSlot] : 0;
                        tagMatches = (p.PendingActionHandIndex == curHand && p.PendingActionCardCount == curCount);
                    }

                    if (tagMatches)
                    {
                        SeatSatOut[s] = false;
                        ProcessSeatAction(s, p.PendingAction);
                    }
                }
            }
            if (ackChanged)
            {
                RequestSerialization();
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
                    SeatAckActionSeq[seat] = player.PendingActionSeq;
                    SeatSatOut[seat] = false;
                    if (action == ACTION_OPT_IN)
                    {
                        RequestSerialization();
                        return;
                    }
                    ProcessSeatAction(seat, action);
                }
            }
        }

        public void OwnerApproveManualHit(int seat, int expectedRoundId, int expectedHandIndex, int expectedCardCount)
        {
            if (!Networking.IsOwner(gameObject) || !GameActive || !ManualPlay) return;
            if (RoundPhase != PHASE_PLAYER_TURNS || RoundId != expectedRoundId) return;
            if (seat < 0 || seat >= MAX_SEATS || Players == null || seat >= Players.Length) return;
            if ((SeatFlags[seat] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) return;
            if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) != 0) return;
            if (SeatCurrentHandIndex[seat] != expectedHandIndex) return;

            int slot = seat * BlackjackRulesEngine.MAX_HANDS + expectedHandIndex;
            if (slot < 0 || slot >= SeatHandCardCounts.Length) return;
            if (SeatHandCardCounts[slot] != expectedCardCount) return;

            Player p = Players[seat];
            if (p == null || !p.CanSeatHitCurrentHand()) return;

            p.SendCustomNetworkEvent(NetworkEventTarget.All, nameof(Player.ClearWantToHitMarkers));
            SeatSatOut[seat] = false;
            ProcessSeatAction(seat, ACTION_HIT);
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
                if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    ResetSeatTurnDeadline(seat);
                }

                RequestSerialization();
                SyncSeatFromController(seat);
            }
            else if (action == ACTION_STAND)
            {
                SeatHandFlags[hSlot] |= HAND_FLAG_STOOD;
                if (AudioController != null) AudioController.PlayStand();
                AdvanceSeatHandOrFinish(seat, rules);
                if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    ResetSeatTurnDeadline(seat);
                }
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
                if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    ResetSeatTurnDeadline(seat);
                }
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
                if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    ResetSeatTurnDeadline(seat);
                }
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
                if ((SeatFlags[seat] & SEAT_FLAG_TURN_FINISHED) == 0)
                {
                    ResetSeatTurnDeadline(seat);
                }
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
            if (SeatTurnDeadlineServerTime != null && seat >= 0 && seat < SeatTurnDeadlineServerTime.Length)
            {
                SeatTurnDeadlineServerTime[seat] = 0.0;
            }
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
            for (int i = 0; i < SeatOriginalBetsHalfChips.Length; i++) SeatOriginalBetsHalfChips[i] = 0;
            for (int i = 0; i < SeatHandFlags.Length; i++) SeatHandFlags[i] = 0;
            for (int i = 0; i < SeatActiveHandCount.Length; i++) SeatActiveHandCount[i] = 0;
            for (int i = 0; i < SeatCurrentHandIndex.Length; i++) SeatCurrentHandIndex[i] = 0;
            for (int i = 0; i < SeatInsuranceBetHalfChips.Length; i++) SeatInsuranceBetHalfChips[i] = 0;
            for (int i = 0; i < SeatFlags.Length; i++) SeatFlags[i] = 0;
            for (int i = 0; i < SeatTurnDeadlineServerTime.Length; i++) SeatTurnDeadlineServerTime[i] = 0.0;
        }

        public bool AnyInsuranceBet()
        {
            if (SeatInsuranceBetHalfChips == null) return false;
            for (int s = 0; s < MAX_SEATS && s < SeatInsuranceBetHalfChips.Length; s++)
            {
                if ((SeatFlags[s] & SEAT_FLAG_ACTIVE_IN_ROUND) == 0) continue;
                if (SeatInsuranceBetHalfChips[s] > 0) return true;
            }
            return false;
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

            EnsureArraysInitialized();
            if (Dealer != null && Dealer.SyncedCardIndices != null)
            {
                int count = Dealer.SyncedCardCount;
                if (count > SettledDealerCards.Length) count = SettledDealerCards.Length;
                for (int i = 0; i < SettledDealerCards.Length; i++)
                {
                    SettledDealerCards[i] = i < count ? Dealer.SyncedCardIndices[i] : -1;
                }
                SettledDealerCardCount = count;
            }
            else
            {
                SettledDealerCardCount = 0;
                for (int i = 0; i < SettledDealerCards.Length; i++) SettledDealerCards[i] = -1;
            }

            SettledRoundId = RoundId;
            PhaseDeadlineServerTime = 0.0;
            GameActive = false;
            localGameActive = false;
            RoundPhase = PHASE_SETTLEMENT;
            CutterSeatIndex = -1;
            RequestSerialization();

            TriggerSettlementLocal();
        }

        private void TriggerSettlementLocal()
        {
            _dealGen++;
            _pollGen++;
            _dealerTurnDelayGen++;
            _waitingForDealerTurnDelay = false;
            localGameActive = false;
            SyncAllSeatsFromController();

            if (Players != null && SettledRoundId > 0)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    Players[i].SetWinState();
                }
            }
        }

        public void GlobalFinishMatch()
        {
            TriggerSettlementLocal();
        }

        public void ResetTable()
        {
            if (_isResetting) return;
            _isResetting = true;

            _roundGen++;
            _dealGen++;
            _pollGen++;
            _dealerTurnDelayGen++;
            _waitingForDealerTurnDelay = false;
            localGameActive = false;

            if (Networking.IsOwner(gameObject))
            {
                EnsureArraysInitialized();
                RoundId++;
                GameActive = false;
                RoundPhase = PHASE_IDLE;
                CutterSeatIndex = -1;
                PhaseDeadlineServerTime = 0.0;
                OwnerHeartbeatServerTime = 0.0;
                SettledDealerCardCount = 0;
                for (int d = 0; d < SettledDealerCards.Length; d++) SettledDealerCards[d] = -1;
                ClearAllSeatStates();
                for (int s = 0; s < SeatSatOut.Length; s++) SeatSatOut[s] = false;

                // Reclaim ownership of any still-active remote seats and clear them authoritatively.
                if (Players != null)
                {
                    if (_localPlayer == null) _localPlayer = Networking.LocalPlayer;
                    for (int i = 0; i < Players.Length && i < MAX_SEATS; i++)
                    {
                        Player p = Players[i];
                        if (p == null) continue;
                        if (p.IsActive || !p.HasFinishedTurn)
                        {
                            Networking.SetOwner(_localPlayer, p.gameObject);
                            if (p.NormalDeck != null) Networking.SetOwner(_localPlayer, p.NormalDeck.gameObject);
                            if (p.SplitDeck != null) Networking.SetOwner(_localPlayer, p.SplitDeck.gameObject);
                            if (p.PlayerUI != null) Networking.SetOwner(_localPlayer, p.PlayerUI.gameObject);
                            p.IsActive = false;
                            p.HasFinishedTurn = true;
                            p.FinishedRoundId = RoundId;
                            p.SyncedBetHalfChips = 0;
                            p.PendingAction = ACTION_NONE;
                            p.RequestSerialization();
                        }
                        SeatAckActionSeq[i] = p.PendingActionSeq;
                        _seatProcessedSeq[i] = p.PendingActionSeq;
                    }
                }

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

            _isResetting = false;
        }

        public void ForceGlobalReset()
        {
            if (justReset || !Networking.IsOwner(gameObject)) return;
            justReset = true;
            _resetCooldownUntil = Time.time + 2f;

            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetTable));
            SendCustomEventDelayedSeconds(nameof(ResetReset), 2f);
        }

        public void ForceGlobalResetNoTimer()
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetTable));
        }

        public void ResetReset()
        {
            if (Time.time + 0.01f < _resetCooldownUntil) return;
            justReset = false;
        }

        public override void OnOwnershipTransferred(VRCPlayerApi player)
        {
            if (_isResetting) return;
            if (player != null && player.isLocal)
            {
                _localPlayer = player;
                if (Dealer != null) Networking.SetOwner(_localPlayer, Dealer.gameObject);
                if (Deck != null) Networking.SetOwner(_localPlayer, Deck.gameObject);
                if (RulesManager != null) Networking.SetOwner(_localPlayer, RulesManager.gameObject);
            }
            ResetTable();
        }

        public override void OnPreSerialization()
        {
            localGameActive = GameActive;
            if (GameActive && Networking.IsOwner(gameObject))
            {
                OwnerHeartbeatServerTime = Networking.GetServerTimeInSeconds();
            }
        }

        public override void OnDeserialization()
        {
            localGameActive = GameActive;
            SyncAllSeatsFromController();

            if (RoundPhase == PHASE_SETTLEMENT && SettledRoundId > 0)
            {
                TriggerSettlementLocal();
            }
        }

        public void ResetChips()
        {
            if (ChipController == null) return;
            ChipController.ResetChips();
        }
    }
}
