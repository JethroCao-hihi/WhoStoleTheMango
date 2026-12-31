using System.Collections.Generic;
using System.Linq;
using Fusion;
using MangoHeist.Networking;
using UnityEngine;

namespace MangoHeist.UI
{
    [DisallowMultipleComponent]
    public sealed class LobbyRoleSlotColorController : MonoBehaviour
    {
        [Header("Owner - Left Side")]
        [SerializeField] private Renderer[] ownerSlotRenderers;

        [Header("Thieves - Right Side")]
        [SerializeField] private Renderer[] thiefSlotRenderers;

        [Header("Role Colors")]
        [SerializeField] private Color ownerColor = new(0.15f, 0.65f, 0.25f);
        [SerializeField, HideInInspector] private Color ownerLocalColor = new(0.25f, 1f, 0.35f);
        [SerializeField] private Color thiefColor = new(0.85f, 0.35f, 0.08f);
        [SerializeField, HideInInspector] private Color thiefLocalColor = new(1f, 0.65f, 0.1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private PhotonLobbyManager lobbyManager;
        private string lastLoggedRoster;
        private MaterialPropertyBlock propertyBlock;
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
                    lobbyManager.Changed -= RefreshSlotColors;
                lobbyManager = currentManager;
            }

            if (lobbyManager != null)
            {
                lobbyManager.Changed -= RefreshSlotColors;
                lobbyManager.Changed += RefreshSlotColors;
                Debug.Log(
                    $"[RoleRoster][SlotColors] Subscribed. Controller={GetHashCode()}, Manager={lobbyManager.GetHashCode()}, " +
                    $"IsSingleton={lobbyManager == PhotonLobbyManager.Existing}.", this);
            }

            RefreshSlotColors();
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= RefreshSlotColors;

            ResetAllSlots();
        }

        private void RefreshSlotColors()
        {
            if (lobbyManager == null || !lobbyManager.IsInRoom)
            {
                ResetAllSlots();
                return;
            }

            lobbyManager.CollectAcceptedPlayers(NetworkPlayerTeam.OrchardOwner, ownerPlayers);
            lobbyManager.CollectAcceptedPlayers(NetworkPlayerTeam.Thief, thiefPlayers);

            string roster = $"Revision={lobbyManager.RoleRosterRevision}; " +
                            $"Owner=[{FormatPlayers(ownerPlayers)}];Thief=[{FormatPlayers(thiefPlayers)}]";
            if (roster != lastLoggedRoster)
            {
                lastLoggedRoster = roster;
                Debug.Log(
                    $"[RoleRoster][SlotColors] Refreshed. Controller={GetHashCode()}, Manager={lobbyManager.GetHashCode()}, " +
                    $"IsSingleton={lobbyManager == PhotonLobbyManager.Existing}, {roster}.", this);
                LogSlotMapping(ownerSlotRenderers, ownerPlayers, NetworkPlayerTeam.OrchardOwner, ownerColor);
                LogSlotMapping(thiefSlotRenderers, thiefPlayers, NetworkPlayerTeam.Thief, thiefColor);
            }

            // Do not highlight the local player: each peer must render a given Role identically.
            ApplyRoleColors(ownerSlotRenderers, ownerPlayers, ownerColor);
            ApplyRoleColors(thiefSlotRenderers, thiefPlayers, thiefColor);
        }

        private void ApplyRoleColors(Renderer[] slots, List<PlayerRef> players, Color occupiedColor)
        {
            if (slots == null)
                return;

            for (int index = 0; index < slots.Length; index++)
            {
                Renderer slot = slots[index];
                if (slot == null)
                    continue;

                if (index >= players.Count)
                {
                    slot.SetPropertyBlock(null);
                    continue;
                }

                SetRendererColor(slot, occupiedColor);
            }
        }

        private void LogSlotMapping(
            Renderer[] slots,
            List<PlayerRef> players,
            NetworkPlayerTeam role,
            Color occupiedColor)
        {
            if (slots == null)
            {
                Debug.LogWarning(
                    $"[RoleRoster][CapsuleSlot] SnapshotRevision={lobbyManager.RoleRosterRevision}, Role={role}, RendererArray=null.", this);
                return;
            }

            for (int index = 0; index < slots.Length; index++)
            {
                Renderer renderer = slots[index];
                string assignment = index < players.Count
                    ? $"PlayerRef={players[index]}, PlayerId={players[index].PlayerId}, Role={role}"
                    : "PlayerRef=<empty>, Role=Not selected";
                string appliedColor = index < players.Count
                    ? $"#{ColorUtility.ToHtmlStringRGBA(occupiedColor)}"
                    : "<default material color>";

                Debug.Log(
                    $"[RoleRoster][CapsuleSlot] SnapshotRevision={lobbyManager.RoleRosterRevision}, Role={role}, " +
                    $"SlotIndex={index}, {assignment}, Renderer={(renderer == null ? "<null>" : renderer.name)}, " +
                    $"AppliedColor={appliedColor}.", this);
            }
        }

        private static string FormatPlayers(List<PlayerRef> players) =>
            string.Join(",", players.Select(player => $"{player}(PlayerId={player.PlayerId})"));

        private void SetRendererColor(Renderer target, Color color)
        {
            propertyBlock ??= new MaterialPropertyBlock();
            propertyBlock.Clear();
            target.GetPropertyBlock(propertyBlock);

            bool hasBaseColor = false;
            bool hasColor = false;
            foreach (Material material in target.sharedMaterials)
            {
                if (material == null)
                    continue;
                if (material.HasProperty(BaseColorId))
                    hasBaseColor = true;
                if (material.HasProperty(ColorId))
                    hasColor = true;
            }

            if (hasBaseColor)
                propertyBlock.SetColor(BaseColorId, color);
            if (hasColor)
                propertyBlock.SetColor(ColorId, color);

            target.SetPropertyBlock(propertyBlock);
        }

        private void ResetAllSlots()
        {
            ResetSlots(ownerSlotRenderers);
            ResetSlots(thiefSlotRenderers);
        }

        private static void ResetSlots(Renderer[] slots)
        {
            if (slots == null)
                return;

            foreach (Renderer slot in slots)
            {
                if (slot != null)
                    slot.SetPropertyBlock(null);
            }
        }
    }
}
