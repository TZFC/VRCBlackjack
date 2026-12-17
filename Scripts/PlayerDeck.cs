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

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class PlayerDeck : UdonSharpBehaviour
    {
        public Player PlayerController;
        [Space]
        public bool IsBust;
        [Space]
        [UdonSynced] public int TotalDeckValue;
        [HideInInspector] public int localDeckValue;
        public int[] DeckValue = new int[11];
        public Animator[] DeckAnimators = new Animator[11];
        [Space]
        public int NextDeckPosition = 0;
        public Transform[] DeckPositions;

        private DeckManager Deck;
        [HideInInspector] public bool isSplitDeck;
        public TextMeshProUGUI DealerValueDisplay;

        // Visual tracking for primary hand (slot 0) and extra split hands (slots 1..2 on SplitDeck for hands 2 & 3)
        private const int MAX_SLOTS_PER_DECK = 3;
        private GameObject[] _spawnedCards = new GameObject[MAX_SLOTS_PER_DECK * BlackjackRulesEngine.MAX_CARDS_PER_HAND];
        private int[] _spawnedCardIds = new int[MAX_SLOTS_PER_DECK * BlackjackRulesEngine.MAX_CARDS_PER_HAND];
        private bool _idsInitialized = false;

        private void Start()
        {
            Deck = PlayerController != null ? PlayerController.Deck : null;
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (Deck == null && PlayerController != null)
            {
                Deck = PlayerController.Deck;
            }
            if (!_idsInitialized)
            {
                for (int i = 0; i < _spawnedCardIds.Length; i++)
                {
                    _spawnedCardIds[i] = -1;
                }
                _idsInitialized = true;
            }
        }

        /// <summary>
        /// Renders up to 3 hands on this deck (NormalDeck renders hand 0 in slot 0;
        /// SplitDeck renders hand 1 in slot 0, hand 2 in slot 1, hand 3 in slot 2).
        /// </summary>
        public void SyncVisualForSlot(int visualSlot, int[] flatCards, int handOffset, int cardCount, bool isActiveHand)
        {
            EnsureInitialized();
            if (visualSlot < 0 || visualSlot >= MAX_SLOTS_PER_DECK) return;
            if (Deck == null || Deck.CardReferences == null || DeckPositions == null) return;

            int baseIdx = visualSlot * BlackjackRulesEngine.MAX_CARDS_PER_HAND;

            // Update card slot visuals
            for (int c = 0; c < BlackjackRulesEngine.MAX_CARDS_PER_HAND; c++)
            {
                int slotIdx = baseIdx + c;
                int desiredCardId = (c < cardCount && flatCards != null && handOffset + c < flatCards.Length)
                    ? flatCards[handOffset + c]
                    : -1;

                if (_spawnedCardIds[slotIdx] != desiredCardId)
                {
                    if (_spawnedCards[slotIdx] != null)
                    {
                        Destroy(_spawnedCards[slotIdx]);
                        _spawnedCards[slotIdx] = null;
                    }

                    _spawnedCardIds[slotIdx] = desiredCardId;

                    if (desiredCardId >= 0 && desiredCardId < Deck.CardReferences.Length && c < DeckPositions.Length)
                    {
                        Transform anchor = DeckPositions[c];
                        Transform card = Instantiate(Deck.CardReferences[desiredCardId]).transform;
                        card.SetParent(anchor);

                        Vector3 posOffset = Vector3.zero;
                        if (visualSlot > 0)
                        {
                            // Place extra split hands (Hand 3 and Hand 4) neatly offset next to Hand 2
                            posOffset = transform.right * (0.16f * visualSlot) + transform.up * (0.004f * visualSlot);
                        }
                        card.SetPositionAndRotation(anchor.position + posOffset, anchor.rotation);

                        Animator anim = card.GetComponent<Animator>();
                        if (anim != null)
                        {
                            anim.SetTrigger("NotHidden");
                        }

                        _spawnedCards[slotIdx] = card.gameObject;
                        if (visualSlot == 0)
                        {
                            DeckAnimators[c] = anim;
                        }
                    }
                    else if (visualSlot == 0)
                    {
                        DeckAnimators[c] = null;
                    }
                }
            }

            // Primary slot drives localDeckValue, IsBust, and DealerValueDisplay
            if (visualSlot == 0)
            {
                int total = BlackjackRulesEngine.EvaluateHandTotal(flatCards, handOffset, cardCount);
                bool soft = BlackjackRulesEngine.IsSoftHand(flatCards, handOffset, cardCount);
                localDeckValue = total;
                TotalDeckValue = total;
                IsBust = total > 21;
                NextDeckPosition = cardCount;

                for (int c = 0; c < BlackjackRulesEngine.MAX_CARDS_PER_HAND; c++)
                {
                    if (c < cardCount && flatCards != null && handOffset + c < flatCards.Length)
                    {
                        DeckValue[c] = BlackjackCard.GetValue(flatCards[handOffset + c]);
                    }
                    else
                    {
                        DeckValue[c] = 0;
                    }
                }

                if (DealerValueDisplay != null)
                {
                    if (cardCount <= 0)
                    {
                        DealerValueDisplay.text = "0";
                    }
                    else if (soft && total < 21)
                    {
                        DealerValueDisplay.text = (total - 10).ToString() + "/" + total.ToString();
                    }
                    else
                    {
                        DealerValueDisplay.text = total.ToString();
                    }
                }
            }
        }

        public void SetAnimatorArray()
        {
            if (DeckPositions == null) return;
            for (int i = 0; i < DeckAnimators.Length && i < DeckPositions.Length; i++)
            {
                if (DeckPositions[i].childCount > 0)
                {
                    DeckAnimators[i] = DeckPositions[i].GetChild(0).GetComponent<Animator>();
                }
            }
        }

        public void Reset()
        {
            EnsureInitialized();

            if (_spawnedCards != null)
            {
                for (int i = 0; i < _spawnedCards.Length; i++)
                {
                    if (_spawnedCards[i] != null)
                    {
                        Destroy(_spawnedCards[i]);
                        _spawnedCards[i] = null;
                    }
                    _spawnedCardIds[i] = -1;
                }
            }

            if (DeckAnimators != null)
            {
                for (int i = 0; i < DeckAnimators.Length; i++)
                {
                    DeckAnimators[i] = null;
                }
            }

            IsBust = false;
            for (int i = 0; i < DeckValue.Length; i++)
            {
                DeckValue[i] = 0;
            }

            NextDeckPosition = 0;
            localDeckValue = 0;
            TotalDeckValue = 0;

            if (DealerValueDisplay != null)
            {
                DealerValueDisplay.text = "0";
            }
        }
    }
}
