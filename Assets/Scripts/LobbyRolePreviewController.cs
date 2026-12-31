
using System.Collections.Generic;
using Fusion;
using MangoHeist.Networking;
using TMPro;
using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Creates local-only character previews in the Lobby.
    /// The authoritative role roster comes from PhotonLobbyManager.
    /// Preview objects must not contain NetworkObjects.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyRolePreviewController : MonoBehaviour
    {
        [Header("Thief Area")]
        [SerializeField] private Transform[] thiefSlots;
        [SerializeField] private GameObject thiefVisualPrefab;
        [SerializeField] private TMP_Text[] thiefSlotLabels;

        [Header("OrchardOwner Area")]
        [SerializeField] private Transform[] ownerSlots;
        [SerializeField] private GameObject ownerVisualPrefab;
        [SerializeField] private TMP_Text[] ownerSlotLabels;

        private sealed class PreviewEntry
        {
            public NetworkPlayerTeam Role;
            public GameObject Instance;
        }

        private PhotonLobbyManager lobbyManager;

        private readonly Dictionary<PlayerRef, PreviewEntry> activePreviews = new();

        private readonly List<PlayerRef> thiefPlayers = new();
        private readonly List<PlayerRef> ownerPlayers = new();

        private readonly HashSet<PlayerRef> visiblePlayers = new();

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
                    lobbyManager.Changed -= RefreshPreviews;
                lobbyManager = currentManager;
            }

            if (lobbyManager != null)
            {
                lobbyManager.Changed -= RefreshPreviews;
                lobbyManager.Changed += RefreshPreviews;
            }

            RefreshPreviews();
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= RefreshPreviews;

            ClearPreviews();
        }

        private void RefreshPreviews()
        {
            if (lobbyManager == null)
                return;

            visiblePlayers.Clear();

            // Read the Host-confirmed role roster.
            lobbyManager.CollectAcceptedPlayers(
                NetworkPlayerTeam.Thief,
                thiefPlayers);

            lobbyManager.CollectAcceptedPlayers(
                NetworkPlayerTeam.OrchardOwner,
                ownerPlayers);

            // Reset all slot labels before filling occupied slots.
            ResetSlotLabels(thiefSlotLabels);
            ResetSlotLabels(ownerSlotLabels);

            // Display each role in its own area.
            RefreshRoleArea(
                NetworkPlayerTeam.Thief,
                thiefPlayers,
                thiefSlots,
                thiefVisualPrefab,
                thiefSlotLabels);

            RefreshRoleArea(
                NetworkPlayerTeam.OrchardOwner,
                ownerPlayers,
                ownerSlots,
                ownerVisualPrefab,
                ownerSlotLabels);

            // Remove previews for players who changed or left the room.
            List<PlayerRef> stalePlayers = new();

            foreach (KeyValuePair<PlayerRef, PreviewEntry> entry in activePreviews)
            {
                if (!visiblePlayers.Contains(entry.Key))
                    stalePlayers.Add(entry.Key);
            }

            foreach (PlayerRef player in stalePlayers)
                RemovePreview(player);
        }

        private void RefreshRoleArea(
            NetworkPlayerTeam role,
            List<PlayerRef> players,
            Transform[] slots,
            GameObject visualPrefab,
            TMP_Text[] slotLabels)
        {
            if (slots == null)
                return;

            for (int i = 0; i < players.Count && i < slots.Length; i++)
            {
                PlayerRef player = players[i];
                Transform slot = slots[i];

                if (slot == null)
                    continue;

                visiblePlayers.Add(player);

                SetSlotLabel(
                    slotLabels,
                    i,
                    $"Player {player.PlayerId}");

                if (activePreviews.TryGetValue(
                        player, out PreviewEntry existing))
                {
                    // Recreate the preview if the player changed Role.
                    if (existing.Role != role)
                    {
                        RemovePreview(player);
                        existing = null;
                    }
                }

                if (existing != null && existing.Instance != null)
                {
                    PlacePreview(existing.Instance, slot);
                    continue;
                }

                if (visualPrefab == null)
                    continue;

                // A Lobby preview must be visual-only.
                if (visualPrefab.GetComponentInChildren<NetworkObject>(true) != null)
                {
                    Debug.LogError(
                        $"Preview prefab '{visualPrefab.name}' contains a NetworkObject. " +
                        "Assign a visual-only prefab instead.",
                        this);
                    continue;
                }

                GameObject preview = Instantiate(visualPrefab, slot);

                PlacePreview(preview, slot);

                activePreviews[player] = new PreviewEntry
                {
                    Role = role,
                    Instance = preview
                };
            }
        }

        private static void PlacePreview(
            GameObject preview,
            Transform slot)
        {
            preview.transform.SetParent(slot, false);
            preview.transform.localPosition = Vector3.zero;
            preview.transform.localRotation = Quaternion.identity;
        }

        private static void ResetSlotLabels(TMP_Text[] labels)
        {
            if (labels == null)
                return;

            foreach (TMP_Text label in labels)
            {
                if (label != null)
                    label.text = "Empty";
            }
        }

        private static void SetSlotLabel(
            TMP_Text[] labels,
            int index,
            string value)
        {
            if (labels == null ||
                index < 0 ||
                index >= labels.Length)
                return;

            if (labels[index] != null)
                labels[index].text = value;
        }

        private void RemovePreview(PlayerRef player)
        {
            if (!activePreviews.TryGetValue(
                    player, out PreviewEntry entry))
                return;

            if (entry.Instance != null)
                Destroy(entry.Instance);

            activePreviews.Remove(player);
        }

        private void ClearPreviews()
        {
            foreach (PreviewEntry entry in activePreviews.Values)
            {
                if (entry.Instance != null)
                    Destroy(entry.Instance);
            }

            activePreviews.Clear();
        }
    }
}
