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
    public class Dealer : UdonSharpBehaviour
    {
        [Header("Dealer Controller")]
        [Space(20)]
        public bool IsBust;
        [Space]
        [UdonSynced] public int TotalDeckValue;
        private int localDeckValue;
        public int[] DeckValue = new int[11];
        private Animator[] DeckAnimators = new Animator[11];
        [Space]
        public int NextDeckPosition = 0;

        public Transform[] DeckPositions;
        [Space(20)]
        public Controller GameController;
        public DeckManager Deck;
        [Space]
        public DealerUIController DealerUI;

        // Authoritative synced cards (owned by table owner)
        [UdonSynced] public int[] SyncedCardIndices = new int[11];
        [UdonSynced] public int SyncedCardCount = 0;
        [UdonSynced] public bool HoleCardRevealed = false;
        [UdonSynced] public bool SyncedDealsHoleUpfront = true;

        private GameObject[] _spawnedCards = new GameObject[11];
        private int _spawnedCount = 0;
        private GameObject flippedCard;
        private bool _localHoleRevealed = false;
        private bool _holeCardCounted = false;
        private int _dealerGen = 0;
        private int _pendingDealerPlayGen = 0;

        private void Start()
        {
            ClearCardIndicesArray();
        }

        private void ClearCardIndicesArray()
        {
            if (SyncedCardIndices == null || SyncedCardIndices.Length != 11)
            {
                SyncedCardIndices = new int[11];
            }
            for (int i = 0; i < 11; i++)
            {
                SyncedCardIndices[i] = -1;
            }
        }

        public int[] GetRules()
        {
            if (GameController != null)
            {
                return GameController.GetActiveRules();
            }
            return BlackjackRuleConfig.CreateClassicRules();
        }

        public int GetDeckValue()
        {
            return BlackjackRulesEngine.EvaluateHandTotal(SyncedCardIndices, 0, SyncedCardCount);
        }

        public bool IsSoft()
        {
            return BlackjackRulesEngine.IsSoftHand(SyncedCardIndices, 0, SyncedCardCount);
        }

        public int GetUpcardIndex()
        {
            if (SyncedCardCount <= 0 || SyncedCardIndices == null) return -1;
            if (SyncedDealsHoleUpfront)
            {
                return SyncedCardCount >= 2 ? SyncedCardIndices[1] : -1;
            }
            return SyncedCardIndices[0];
        }

        public int GetVisibleValue()
        {
            if (HoleCardRevealed || !SyncedDealsHoleUpfront)
            {
                return GetDeckValue();
            }
            int upcard = GetUpcardIndex();
            return upcard >= 0 ? BlackjackCard.GetValue(upcard) : 0;
        }

        public bool HasNaturalBlackjack()
        {
            return BlackjackRulesEngine.IsNaturalBlackjack(SyncedCardIndices, 0, SyncedCardCount, false, GetRules());
        }

        public void GlobalStartFirstCard()
        {
            if (Networking.IsOwner(gameObject) && GameController != null && GameController.RoundPhase == Controller.PHASE_DEALING)
            {
                if (SyncedCardCount != 0) return;
                SyncedDealsHoleUpfront = BlackjackRulesEngine.DealerDealsHoleCardUpfront(GetRules());
                HoleCardRevealed = !SyncedDealsHoleUpfront;
                OwnerDrawCard();
            }
        }

        public void GlobalStartSecondCard()
        {
            if (Networking.IsOwner(gameObject) && GameController != null && GameController.RoundPhase == Controller.PHASE_DEALING)
            {
                if (!SyncedDealsHoleUpfront) return; // ENHC: dealer does not take 2nd card upfront
                if (SyncedCardCount != 1) return;
                OwnerDrawCard();
            }
        }

        public void RevealHoleCard()
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (!HoleCardRevealed)
            {
                HoleCardRevealed = true;
                if (!_holeCardCounted && SyncedDealsHoleUpfront && SyncedCardCount > 0 && SyncedCardIndices[0] >= 0 && Deck != null)
                {
                    _holeCardCounted = true;
                    Deck.RevealHiddenCard(SyncedCardIndices[0]);
                }
                ReconcileVisualCards();
                RequestSerialization();
                if (GameController != null && GameController.AudioController != null)
                {
                    GameController.AudioController.PlayFlipCard();
                }
            }
        }

        public void StartDealerPlay()
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (GameController == null || GameController.RoundPhase != Controller.PHASE_DEALER_TURN) return;
            _dealerGen++;
            DealerPlay();
        }

        private void ScheduleDealerPlayStep(float delaySeconds)
        {
            _pendingDealerPlayGen = _dealerGen;
            SendCustomEventDelayedSeconds(nameof(_DealerPlayDelayedStep), delaySeconds);
        }

        public void _DealerPlayDelayedStep()
        {
            if (_pendingDealerPlayGen != _dealerGen) return;
            DealerPlay();
        }

        public void DealerPlay()
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (GameController == null || GameController.RoundPhase != Controller.PHASE_DEALER_TURN) return;

            int[] rules = GetRules();

            // 1) Reveal face-down hole card first in American Peek
            if (SyncedDealsHoleUpfront && SyncedCardCount >= 2 && !HoleCardRevealed)
            {
                RevealHoleCard();
                ScheduleDealerPlayStep(1f);
                return;
            }

            // 2) Check whether dealer actually needs to draw any more cards
            bool anyLiveNonBj = GameController.AnyLiveNonBjNonSurrenderedHand();
            bool anyNaturalBj = GameController.AnyNaturalBjHand();
            bool anyInsurance = GameController.AnyInsuranceBet();

            if (!BlackjackRulesEngine.ShouldDealerDrawCards(anyLiveNonBj, anyNaturalBj, anyInsurance, rules))
            {
                FinishDealerSequence();
                return;
            }

            // 3) In ENHC / ENHC-OBO, dealer still has only 1 card so must draw card #2 for natural BJs or insurance
            if (SyncedCardCount == 1)
            {
                OwnerDrawCard();
                if (GameController.AudioController != null)
                {
                    GameController.AudioController.PlayDrawCard();
                }
                ScheduleDealerPlayStep(0.7f);
                return;
            }

            // 4) Draw according to S17 / H17 only if at least one live non-BJ hand needs beating
            if (anyLiveNonBj &&
                !IsBust &&
                SyncedCardCount < 11 &&
                BlackjackRulesEngine.ShouldDealerHit(SyncedCardIndices, SyncedCardCount, rules))
            {
                OwnerDrawCard();
                if (GameController.AudioController != null)
                {
                    GameController.AudioController.PlayDrawCard();
                }
                ScheduleDealerPlayStep(0.55f);
                return;
            }

            FinishDealerSequence();
        }

        private void FinishDealerSequence()
        {
            if (IsBust && DealerUI != null)
            {
                DealerUI.SendCustomNetworkEvent(NetworkEventTarget.All, "Bust");
            }

            if (GameController != null)
            {
                GameController.FinishMatch();
            }
        }

        public void OwnerDrawCard()
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (SyncedCardCount >= 11 || Deck == null) return;

            bool isHiddenHole = (SyncedCardCount == 0 && SyncedDealsHoleUpfront && !HoleCardRevealed);
            int cardIndex = isHiddenHole ? Deck.DrawHiddenCard() : Deck.DrawNextCard();
            if (cardIndex < 0 || cardIndex >= Deck.CardReferences.Length) return;

            if (isHiddenHole)
            {
                _holeCardCounted = false;
            }

            if (SyncedCardIndices == null || SyncedCardIndices.Length != 11)
            {
                ClearCardIndicesArray();
            }

            SyncedCardIndices[SyncedCardCount] = cardIndex;
            SyncedCardCount++;
            NextDeckPosition = SyncedCardCount;

            RecalculateTotals();
            ReconcileVisualCards();
            RequestSerialization();
        }

        private void RecalculateTotals()
        {
            localDeckValue = BlackjackRulesEngine.EvaluateHandTotal(SyncedCardIndices, 0, SyncedCardCount);
            TotalDeckValue = localDeckValue;
            IsBust = localDeckValue > 21;

            for (int i = 0; i < 11; i++)
            {
                if (i < SyncedCardCount && SyncedCardIndices[i] >= 0)
                {
                    DeckValue[i] = BlackjackCard.GetValue(SyncedCardIndices[i]);
                }
                else
                {
                    DeckValue[i] = 0;
                }
            }
        }

        private void ReconcileVisualCards()
        {
            if (Deck == null || Deck.CardReferences == null || DeckPositions == null) return;

            // If a reset happened remotely, clear old cards first
            if (SyncedCardCount < _spawnedCount)
            {
                DestroySpawnedCards();
            }

            while (_spawnedCount < SyncedCardCount && _spawnedCount < DeckPositions.Length)
            {
                int pos = _spawnedCount;
                int cardIndex = SyncedCardIndices[pos];
                if (cardIndex < 0 || cardIndex >= Deck.CardReferences.Length) break;

                Transform card = Instantiate(Deck.CardReferences[cardIndex]).transform;
                card.SetParent(DeckPositions[pos]);
                card.SetPositionAndRotation(DeckPositions[pos].position, DeckPositions[pos].rotation);

                Animator anim = card.GetComponent<Animator>();
                _spawnedCards[pos] = card.gameObject;
                DeckAnimators[pos] = anim;

                if (pos == 0 && SyncedDealsHoleUpfront && !HoleCardRevealed)
                {
                    flippedCard = card.gameObject;
                }
                else if (anim != null)
                {
                    anim.SetTrigger("NotHidden");
                }

                if (GameController != null && GameController.AudioController != null)
                {
                    GameController.AudioController.PlayDrawCard();
                }

                _spawnedCount++;
            }

            if (HoleCardRevealed && !_localHoleRevealed)
            {
                _localHoleRevealed = true;
                if (flippedCard != null)
                {
                    Animator holeAnim = flippedCard.GetComponent<Animator>();
                    if (holeAnim != null)
                    {
                        holeAnim.SetTrigger("Flip");
                    }
                }
            }
        }

        private void DestroySpawnedCards()
        {
            if (_spawnedCards != null)
            {
                for (int i = 0; i < _spawnedCards.Length; i++)
                {
                    if (_spawnedCards[i] != null)
                    {
                        Destroy(_spawnedCards[i]);
                        _spawnedCards[i] = null;
                    }
                }
            }
            if (DeckAnimators != null)
            {
                for (int i = 0; i < DeckAnimators.Length; i++)
                {
                    DeckAnimators[i] = null;
                }
            }
            _spawnedCount = 0;
            flippedCard = null;
            _localHoleRevealed = false;
        }

        public override void OnPreSerialization()
        {
            RecalculateTotals();
        }

        public override void OnDeserialization()
        {
            if (Networking.IsOwner(gameObject)) return;
            RecalculateTotals();
            ReconcileVisualCards();
        }

        public void ResetEverything()
        {
            Debug.Log("Resetting Dealer!");
            _dealerGen++;

            DestroySpawnedCards();
            ClearCardIndicesArray();

            IsBust = false;
            for (int i = 0; i < DeckValue.Length; i++)
            {
                DeckValue[i] = 0;
            }

            NextDeckPosition = 0;
            SyncedCardCount = 0;
            HoleCardRevealed = false;
            _holeCardCounted = false;
            localDeckValue = 0;
            TotalDeckValue = 0;

            if (Networking.IsOwner(gameObject))
            {
                SyncedDealsHoleUpfront = BlackjackRulesEngine.DealerDealsHoleCardUpfront(GetRules());
                RequestSerialization();
            }

            if (DealerUI != null)
            {
                DealerUI.ResetTableUI();
            }
        }
    }
}
