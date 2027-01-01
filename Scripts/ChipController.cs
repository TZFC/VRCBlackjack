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

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class ChipController : UdonSharpBehaviour
    {
        public const int MAX_SEATS = 7;

        public bool UseChipSystem;
        public bool AllowNegativeBank = true;
        public UdonSharpBehaviour ExternalWalletBridge;
        public Controller[] BlackjackTables;
        [Space(20)]
        public int CurrentChipCount;
        public int StartingChips = 100;
        public int[] CurrentBet;
        [Space(20)]
        public AudioSource Audio;
        public AudioClip NotEnoughChipsClip;
        public AudioClip AddToBetClip;

        [HideInInspector] public bool isInGame;

        // Exact half-chip units (1 chip = 2 half-units) so 3:2 and surrender pay exact values.
        // Indexed per (tableIndex, seatIndex) as flat array of size tableCount * MAX_SEATS.
        [HideInInspector] public int CurrentChipHalfUnits;
        [HideInInspector] public int[] CurrentBetHalfUnits;
        private int _localHalfRemainder = 0;

        private const int MIN_HALF_CHIPS = -200000000;
        private const int MAX_HALF_CHIPS = 200000000;

        private bool HasExternalWallet()
        {
            if (ExternalWalletBridge == null) return false;
            object flag = ExternalWalletBridge.GetProgramVariable("BridgeHasWallet");
            return flag != null && (bool)flag;
        }

        private void SyncFromExternalWallet()
        {
            if (!HasExternalWallet()) return;
            ExternalWalletBridge.SendCustomEvent("_SyncWalletFromBridge");
            object balObj = ExternalWalletBridge.GetProgramVariable("BridgeBalance");
            if (balObj != null)
            {
                int whole = (int)balObj;
                long combined = (long)whole * 2L + _localHalfRemainder;
                if (combined < MIN_HALF_CHIPS) combined = MIN_HALF_CHIPS;
                if (combined > MAX_HALF_CHIPS) combined = MAX_HALF_CHIPS;
                CurrentChipHalfUnits = (int)combined;
                CurrentChipCount = whole;
            }
        }

        private void Start()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            int tableCount = BlackjackTables != null ? BlackjackTables.Length : 0;
            if (CurrentBet == null || CurrentBet.Length != tableCount)
            {
                CurrentBet = new int[tableCount];
            }
            int expectedSlots = tableCount * MAX_SEATS;
            if (CurrentBetHalfUnits == null || CurrentBetHalfUnits.Length != expectedSlots)
            {
                CurrentBetHalfUnits = new int[expectedSlots];
            }
            if (HasExternalWallet())
            {
                SyncFromExternalWallet();
            }
            else if (CurrentChipHalfUnits == 0 && CurrentChipCount == 0 && StartingChips > 0)
            {
                CurrentChipHalfUnits = StartingChips * 2;
                CurrentChipCount = StartingChips;
            }
        }

        private int GetSlotIndex(int tableIndex, int seatIndex)
        {
            int tableCount = BlackjackTables != null ? BlackjackTables.Length : 0;
            if (tableIndex < 0 || tableIndex >= tableCount) return -1;
            if (seatIndex < 0 || seatIndex >= MAX_SEATS) return -1;
            return tableIndex * MAX_SEATS + seatIndex;
        }

        private void Update()
        {
            if (Audio != null && Networking.LocalPlayer != null)
            {
                Audio.transform.position = Networking.LocalPlayer.GetPosition();
            }
            if (HasExternalWallet())
            {
                SyncFromExternalWallet();
            }
        }

        private void SyncWholeChipDisplay()
        {
            if (HasExternalWallet())
            {
                object balObj = ExternalWalletBridge.GetProgramVariable("BridgeBalance");
                if (balObj != null) CurrentChipCount = (int)balObj;
            }
            else
            {
                CurrentChipCount = CurrentChipHalfUnits / 2;
            }
            if (CurrentBet != null && CurrentBetHalfUnits != null)
            {
                for (int t = 0; t < CurrentBet.Length; t++)
                {
                    int tableSum = 0;
                    int baseIdx = t * MAX_SEATS;
                    for (int s = 0; s < MAX_SEATS && baseIdx + s < CurrentBetHalfUnits.Length; s++)
                    {
                        tableSum += CurrentBetHalfUnits[baseIdx + s];
                    }
                    CurrentBet[t] = tableSum / 2;
                }
            }
        }

        public string GetFormattedChipCount()
        {
            EnsureInitialized();
            return BlackjackRuleConfig.FormatHalfChips(CurrentChipHalfUnits);
        }

        public int GetTotalCommittedHalfUnits()
        {
            EnsureInitialized();
            int total = 0;
            for (int i = 0; i < CurrentBetHalfUnits.Length; i++)
            {
                total += CurrentBetHalfUnits[i];
            }
            return total;
        }

        public int GetAvailableHalfChips()
        {
            EnsureInitialized();
            int available = CurrentChipHalfUnits - GetTotalCommittedHalfUnits();
            if (!AllowNegativeBank && available < 0) return 0;
            return available;
        }

        public void AddHalfChips(int halfUnits)
        {
            EnsureInitialized();
            if (HasExternalWallet())
            {
                int totalHalf = _localHalfRemainder + halfUnits;
                int wholeDelta;
                if (totalHalf >= 0)
                {
                    wholeDelta = totalHalf / 2;
                    _localHalfRemainder = totalHalf % 2;
                }
                else
                {
                    // Floor division toward negative infinity so remainder stays 0 or +1
                    wholeDelta = -((-totalHalf + 1) / 2);
                    _localHalfRemainder = totalHalf - wholeDelta * 2;
                }
                if (wholeDelta != 0)
                {
                    ExternalWalletBridge.SetProgramVariable("BridgeDelta", wholeDelta);
                    ExternalWalletBridge.SendCustomEvent("_CommitDeltaToBridge");
                }
                long next = (long)CurrentChipHalfUnits + halfUnits;
                if (next < MIN_HALF_CHIPS) next = MIN_HALF_CHIPS;
                if (next > MAX_HALF_CHIPS) next = MAX_HALF_CHIPS;
                CurrentChipHalfUnits = (int)next;
                SyncWholeChipDisplay();
                return;
            }
            long val = (long)CurrentChipHalfUnits + halfUnits;
            if (!AllowNegativeBank && val < 0) val = 0;
            if (val < MIN_HALF_CHIPS) val = MIN_HALF_CHIPS;
            if (val > MAX_HALF_CHIPS) val = MAX_HALF_CHIPS;
            CurrentChipHalfUnits = (int)val;
            SyncWholeChipDisplay();
        }

        public void RemoveHalfChips(int halfUnits)
        {
            AddHalfChips(-halfUnits);
        }

        public void AddChips(int value)
        {
            AddHalfChips(value * 2);
            Debug.Log($"Adding {value} chips!");
        }

        public void RemoveChips(int value)
        {
            RemoveHalfChips(value * 2);
            Debug.Log($"Removing {value} chips!");
        }

        public void ResetChips()
        {
            EnsureInitialized();
            if (HasExternalWallet())
            {
                SyncFromExternalWallet();
                return;
            }
            CurrentChipHalfUnits = StartingChips * 2;
            _localHalfRemainder = 0;
            for (int i = 0; i < CurrentBetHalfUnits.Length; i++)
            {
                CurrentBetHalfUnits[i] = 0;
            }
            SyncWholeChipDisplay();
        }

        public bool CanAffordAdditionalHalfChips(int extraHalfUnits)
        {
            if (AllowNegativeBank) return true;
            return GetAvailableHalfChips() >= extraHalfUnits;
        }

        public int GetDefaultBaseBetHalfUnits()
        {
            return (StartingChips >= 500 ? 10 : 5) * 2;
        }

        public bool AddHalfChipsToBet(int tableIndex, int halfUnits)
        {
            return AddHalfChipsToBet(tableIndex, 0, halfUnits);
        }

        public bool AddHalfChipsToBet(int tableIndex, int seatIndex, int halfUnits)
        {
            if (!AddHalfChipsToBetSilent(tableIndex, seatIndex, halfUnits))
            {
                return false;
            }

            if (Audio != null && AddToBetClip != null && !Audio.isPlaying)
            {
                Audio.PlayOneShot(AddToBetClip);
            }
            return true;
        }

        public bool AddHalfChipsToBetSilent(int tableIndex, int halfUnits)
        {
            return AddHalfChipsToBetSilent(tableIndex, 0, halfUnits);
        }

        public bool AddHalfChipsToBetSilent(int tableIndex, int seatIndex, int halfUnits)
        {
            EnsureInitialized();
            int slot = GetSlotIndex(tableIndex, seatIndex);
            if (slot < 0 || slot >= CurrentBetHalfUnits.Length) return false;
            if (halfUnits <= 0) return false;

            if (!CanAffordAdditionalHalfChips(halfUnits))
            {
                NotEnoughChips();
                return false;
            }

            CurrentBetHalfUnits[slot] += halfUnits;
            SyncWholeChipDisplay();
            return true;
        }

        public void AddToBet(int tableIndex, int value)
        {
            AddHalfChipsToBet(tableIndex, 0, value * 2);
        }

        public void AddToBet(int tableIndex, int seatIndex, int value)
        {
            AddHalfChipsToBet(tableIndex, seatIndex, value * 2);
        }

        public void TakeFromBet(int tableIndex, int value)
        {
            TakeFromBet(tableIndex, 0, value);
        }

        public void TakeFromBet(int tableIndex, int seatIndex, int value)
        {
            EnsureInitialized();
            int slot = GetSlotIndex(tableIndex, seatIndex);
            if (slot < 0 || slot >= CurrentBetHalfUnits.Length) return;

            int halfUnits = value * 2;
            if (CurrentBetHalfUnits[slot] - halfUnits < 0)
            {
                NotEnoughChips();
                return;
            }

            CurrentBetHalfUnits[slot] -= halfUnits;
            SyncWholeChipDisplay();

            if (Audio != null && AddToBetClip != null)
            {
                Audio.PlayOneShot(AddToBetClip);
            }
        }

        public int GetBetHalfUnits(int tableIndex)
        {
            return GetBetHalfUnits(tableIndex, 0);
        }

        public int GetBetHalfUnits(int tableIndex, int seatIndex)
        {
            EnsureInitialized();
            int slot = GetSlotIndex(tableIndex, seatIndex);
            if (slot < 0 || slot >= CurrentBetHalfUnits.Length) return 0;
            return CurrentBetHalfUnits[slot];
        }

        public void ResetBet(int tableIndex)
        {
            ResetBet(tableIndex, 0);
        }

        public void ResetBet(int tableIndex, int seatIndex)
        {
            EnsureInitialized();
            int slot = GetSlotIndex(tableIndex, seatIndex);
            if (slot < 0 || slot >= CurrentBetHalfUnits.Length) return;
            CurrentBetHalfUnits[slot] = 0;
            SyncWholeChipDisplay();
        }

        public void NotEnoughChips()
        {
            if (Audio == null || NotEnoughChipsClip == null || Audio.isPlaying) return;
            Debug.Log("Not enough chips!");
            Audio.PlayOneShot(NotEnoughChipsClip);
        }
    }
}
