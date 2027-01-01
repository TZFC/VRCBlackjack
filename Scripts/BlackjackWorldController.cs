
using System;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace CentauriCore.Blackjack
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class BlackjackWorldController : UdonSharpBehaviour
    {
        public GameObject TablePrefab;
        public ChipController ChipController;
        public Controller[] BlackjackTables;
        public GameObject[] TableGameObjects;
        public Material[] TableCameraMaterials;
        public Texture[] TableRenderTextures;


        private void Start() // Initializes table indices, ChipController links, and global chip setting
        {
            if (BlackjackTables == null) return;

            for (int i = 0; i < BlackjackTables.Length; i++)
            {
                Controller table = BlackjackTables[i];
                if (table == null) continue;

                table.TableIndex = i;

                if (ChipController != null)
                {
                    if (table.ChipController == null)
                    {
                        table.ChipController = ChipController;
                    }

                    if (!ChipController.UseChipSystem)
                    {
                        table.UsingChips = false;
                        if (Networking.IsOwner(table.gameObject))
                        {
                            table.RequestSerialization();
                        }
                    }
                }
            }
        }
    }
}
