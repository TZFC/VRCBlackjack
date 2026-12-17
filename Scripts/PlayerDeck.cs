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

        // Visual tracking for up to MAX_HANDS (4) hands on NormalDeck in a unified non-overlapping layout.
        private const int MAX_SLOTS_PER_DECK = BlackjackRulesEngine.MAX_HANDS;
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
        /// Legacy single-hand wrapper forwarding to SyncVisualForHand.
        /// </summary>
        public void SyncVisualForSlot(int visualSlot, int[] flatCards, int handOffset, int cardCount, bool isActiveHand)
        {
            SyncVisualForHand(visualSlot, 1, flatCards, handOffset, cardCount, isActiveHand, false);
        }

        /// <summary>
        /// Renders up to 4 hands cleanly side-by-side without overlapping. When totalActiveHands >= 2,
        /// all hands fan horizontally relative to the card layout root and the active hand slides slightly forward.
        /// When a hand is doubled, its final drawn card is laid sideways (rotated 90 degrees).
        /// </summary>
        public void SyncVisualForHand(int visualSlot, int totalActiveHands, int[] flatCards, int handOffset, int cardCount, bool isActiveHand, bool isDoubled)
        {
            EnsureInitialized();
            if (visualSlot < 0 || visualSlot >= MAX_SLOTS_PER_DECK) return;
            if (Deck == null || Deck.CardReferences == null || DeckPositions == null) return;

            Transform layoutRoot = (DeckPositions.Length > 0 && DeckPositions[0] != null && DeckPositions[0].parent != null)
                ? DeckPositions[0].parent
                : transform;

            int baseIdx = visualSlot * BlackjackRulesEngine.MAX_CARDS_PER_HAND;

            // Update card slot visuals and always reconcile transforms so split/hand transitions never overlap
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
                        Transform card = Instantiate(Deck.CardReferences[desiredCardId]).transform;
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

                if (_spawnedCards[slotIdx] != null && c < DeckPositions.Length && DeckPositions[c] != null)
                {
                    Transform card = _spawnedCards[slotIdx].transform;
                    bool isDoubleCard = isDoubled && c == cardCount - 1 && c >= 2;
                    Quaternion desiredRot = isDoubleCard ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                    if (totalActiveHands <= 1)
                    {
                        Transform anchor = DeckPositions[c];
                        if (card.parent != anchor)
                        {
                            card.SetParent(anchor, false);
                        }
                        card.localPosition = isDoubleCard ? new Vector3(-0.015f, 0.002f, -0.015f) : Vector3.zero;
                        card.localRotation = desiredRot;
                    }
                    else
                    {
                        if (card.parent != layoutRoot)
                        {
                            card.SetParent(layoutRoot, false);
                        }
                        float spacing = totalActiveHands == 2 ? 0.24f : (totalActiveHands == 3 ? 0.19f : 0.155f);
                        float handCenterX = ((totalActiveHands - 1) * 0.5f - visualSlot) * spacing;
                        float cardX = handCenterX - c * 0.018f;
                        float cardY = (isActiveHand ? 0.004f : 0f) + c * 0.0012f;
                        float cardZ = (isActiveHand ? 0.032f : 0f) - c * 0.026f;
                        if (isDoubleCard)
                        {
                            cardY += 0.002f;
                            cardZ -= 0.015f;
                        }
                        card.localPosition = new Vector3(cardX, cardY, cardZ);
                        card.localRotation = desiredRot;
                    }
                }
            }

            // Primary slot drives localDeckValue, IsBust, and DealerValueDisplay for single-hand display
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

                if (DealerValueDisplay != null && totalActiveHands <= 1)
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

        public void SetMultiHandValueDisplay(string summaryText, int primaryTotal, bool anyBust)
        {
            localDeckValue = primaryTotal > 0 ? primaryTotal : 1;
            TotalDeckValue = localDeckValue;
            IsBust = anyBust;
            if (DealerValueDisplay != null)
            {
                DealerValueDisplay.text = summaryText;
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
