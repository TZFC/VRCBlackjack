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
        public bool UseChipSystem;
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
        [HideInInspector] public int CurrentChipHalfUnits;
        [HideInInspector] public int[] CurrentBetHalfUnits;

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
            if (CurrentBetHalfUnits == null || CurrentBetHalfUnits.Length != tableCount)
            {
                CurrentBetHalfUnits = new int[tableCount];
            }
            if (CurrentChipHalfUnits == 0 && CurrentChipCount == 0 && StartingChips > 0)
            {
                CurrentChipHalfUnits = StartingChips * 2;
                CurrentChipCount = StartingChips;
            }
        }

        private void Update()
        {
            if (Audio != null && Networking.LocalPlayer != null)
            {
                Audio.transform.position = Networking.LocalPlayer.GetPosition();
            }
        }

        private void SyncWholeChipDisplay()
        {
            CurrentChipCount = CurrentChipHalfUnits / 2;
            if (CurrentBet != null && CurrentBetHalfUnits != null)
            {
                int len = CurrentBet.Length < CurrentBetHalfUnits.Length ? CurrentBet.Length : CurrentBetHalfUnits.Length;
                for (int i = 0; i < len; i++)
                {
                    CurrentBet[i] = CurrentBetHalfUnits[i] / 2;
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
            return available < 0 ? 0 : available;
        }

        public void AddHalfChips(int halfUnits)
        {
            EnsureInitialized();
            CurrentChipHalfUnits += halfUnits;
            if (CurrentChipHalfUnits < 0) CurrentChipHalfUnits = 0;
            SyncWholeChipDisplay();
        }

        public void RemoveHalfChips(int halfUnits)
        {
            EnsureInitialized();
            CurrentChipHalfUnits -= halfUnits;
            if (CurrentChipHalfUnits < 0) CurrentChipHalfUnits = 0;
            SyncWholeChipDisplay();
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
            CurrentChipHalfUnits = StartingChips * 2;
            for (int i = 0; i < CurrentBetHalfUnits.Length; i++)
            {
                CurrentBetHalfUnits[i] = 0;
            }
            SyncWholeChipDisplay();
        }

        public bool CanAffordAdditionalHalfChips(int extraHalfUnits)
        {
            return GetAvailableHalfChips() >= extraHalfUnits;
        }

        public int GetDefaultBaseBetHalfUnits()
        {
            return (StartingChips >= 500 ? 10 : 5) * 2;
        }

        public bool AddHalfChipsToBet(int tableIndex, int halfUnits)
        {
            if (!AddHalfChipsToBetSilent(tableIndex, halfUnits))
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
            EnsureInitialized();
            if (tableIndex < 0 || tableIndex >= CurrentBetHalfUnits.Length) return false;
            if (halfUnits <= 0) return false;

            if (!CanAffordAdditionalHalfChips(halfUnits))
            {
                NotEnoughChips();
                return false;
            }

            CurrentBetHalfUnits[tableIndex] += halfUnits;
            SyncWholeChipDisplay();
            return true;
        }

        public void AddToBet(int tableIndex, int value)
        {
            AddHalfChipsToBet(tableIndex, value * 2);
        }

        public void TakeFromBet(int tableIndex, int value)
        {
            EnsureInitialized();
            if (tableIndex < 0 || tableIndex >= CurrentBetHalfUnits.Length) return;

            int halfUnits = value * 2;
            if (CurrentBetHalfUnits[tableIndex] - halfUnits < 0)
            {
                NotEnoughChips();
                return;
            }

            CurrentBetHalfUnits[tableIndex] -= halfUnits;
            SyncWholeChipDisplay();

            if (Audio != null && AddToBetClip != null)
            {
                Audio.PlayOneShot(AddToBetClip);
            }
        }

        public int GetBetHalfUnits(int tableIndex)
        {
            EnsureInitialized();
            if (tableIndex < 0 || tableIndex >= CurrentBetHalfUnits.Length) return 0;
            return CurrentBetHalfUnits[tableIndex];
        }

        public void ResetBet(int tableIndex)
        {
            EnsureInitialized();
            if (tableIndex < 0 || tableIndex >= CurrentBetHalfUnits.Length) return;
            CurrentBetHalfUnits[tableIndex] = 0;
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
