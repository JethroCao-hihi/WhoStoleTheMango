
using System.Collections.Generic;
using System.Linq;
using Fusion;
using MangoHeist.Networking;
using TMPro;
using UnityEngine;

namespace MangoHeist.UI
{
    [DisallowMultipleComponent]
    public sealed class LobbyRoleSlotLabelController : MonoBehaviour
    {
        [Header("Owner Slot")]
        [SerializeField] private TMP_Text[] ownerSlotLabels;

        [Header("Thief Slots")]
        [SerializeField] private TMP_Text[] thiefSlotLabels;

        private PhotonLobbyManager lobbyManager;
        private string lastLoggedRoster;

        private readonly List<PlayerRef> ownerPlayers = new();
        private readonly List<PlayerRef> thiefPlayers = new();

        private void Awake()
        {
            lobbyManager = PhotonLobbyManager.EnsureInstance();
        }

        private void OnEnable()
        {
            PhotonLobbyManager currentManager = PhotonLobbyManager.EnsureInstance();
            if (lobbyManager != currentManager)
            {
                if (lobbyManager != null)
                    lobbyManager.Changed -= RefreshLabels;
                lobbyManager = currentManager;
            }

            if (lobbyManager != null)
            {
                lobbyManager.Changed -= RefreshLabels;
                lobbyManager.Changed += RefreshLabels;
                Debug.Log($"[RoleRoster][SlotLabels] Subscribed. Controller={GetHashCode()}, Manager={lobbyManager.GetHashCode()}, IsSingleton={lobbyManager == PhotonLobbyManager.Existing}.", this);
            }

            RefreshLabels();
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= RefreshLabels;

            ResetLabels(ownerSlotLabels);
            ResetLabels(thiefSlotLabels);
        }

        private void RefreshLabels()
        {
            if (lobbyManager == null)
                return;

            ResetLabels(ownerSlotLabels);
            ResetLabels(thiefSlotLabels);

            if (!lobbyManager.IsInRoom)
                return;

            lobbyManager.CollectAcceptedPlayers(
                NetworkPlayerTeam.OrchardOwner,
                ownerPlayers);

            lobbyManager.CollectAcceptedPlayers(
                NetworkPlayerTeam.Thief,
                thiefPlayers);

            string roster = $"Revision={lobbyManager.RoleRosterRevision}; " +
                            $"PlayerLabels=[{string.Join(" | ", lobbyManager.PlayerLabels)}]; " +
                            $"Owner=[{FormatPlayers(ownerPlayers)}];Thief=[{FormatPlayers(thiefPlayers)}]";
            if (roster != lastLoggedRoster)
            {
                lastLoggedRoster = roster;
                Debug.Log($"[RoleRoster][SlotLabels] Refreshed. Controller={GetHashCode()}, Manager={lobbyManager.GetHashCode()}, {roster}.", this);
            }

            ApplyLabels(
                ownerSlotLabels,
                ownerPlayers,
                "OWNER");

            ApplyLabels(
                thiefSlotLabels,
                thiefPlayers,
                "THIEF");
        }

        private static void ResetLabels(TMP_Text[] labels)
        {
            if (labels == null)
                return;

            foreach (TMP_Text label in labels)
            {
                if (label != null)
                    label.gameObject.SetActive(false);
            }
        }

        private static void ApplyLabels(
            TMP_Text[] labels,
            List<PlayerRef> players,
            string roleName)
        {
            if (labels == null)
                return;

            int count = Mathf.Min(labels.Length, players.Count);

            for (int i = 0; i < count; i++)
            {
                if (labels[i] == null)
                    continue;

                PlayerRef player = players[i];
                labels[i].fontSize = 0.55f;
                labels[i].enableAutoSizing = false;
                labels[i].textWrappingMode = TextWrappingModes.NoWrap;
                labels[i].alignment = TextAlignmentOptions.Center;
                labels[i].overflowMode = TextOverflowModes.Truncate;
                labels[i].text = $"P{player.PlayerId} - {roleName}";
                labels[i].gameObject.SetActive(true);
            }
        }

        private static string FormatPlayers(List<PlayerRef> players) =>
            string.Join(",", players.Select(player => $"{player}(PlayerId={player.PlayerId})"));
    }
}
