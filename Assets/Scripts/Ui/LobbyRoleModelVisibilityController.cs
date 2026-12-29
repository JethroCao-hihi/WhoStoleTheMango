using System.Collections;
using System.Collections.Generic;
using Fusion;
using MangoHeist.Networking;
using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Shows 3D character models in LobbyScene ONLY when players actually select that role.
    /// - Keeps all unoccupied Owner/Thief slot models hidden.
    /// - Plays a smooth EaseOutBack pop-in tween whenever a newly occupied slot appears.
    /// - Preserves each model's exact authored scale (e.g., Owner_Model 0.85, Thief_Model 1.0).
    /// - Driven purely by PhotonLobbyManager.Changed (zero polling, zero netcode coupling).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyRoleModelVisibilityController : MonoBehaviour
    {
        [Header("Owner Slot Models")]
        [SerializeField] private GameObject[] ownerModels;

        [Header("Thief Slot Models (Order 1..4)")]
        [SerializeField] private GameObject[] thiefModels;

        [Header("Pop-In Animation")]
        [SerializeField, Range(0.1f, 0.8f)] private float popDuration = 0.34f;

        private PhotonLobbyManager lobbyManager;
        private readonly List<PlayerRef> ownerPlayers = new();
        private readonly List<PlayerRef> thiefPlayers = new();
        private readonly Dictionary<GameObject, Vector3> baseScales = new();
        private readonly Dictionary<GameObject, Coroutine> activePopRoutines = new();
        private bool initialized;

        private void Awake()
        {
            CacheBaseScalesAndHideAll();
            lobbyManager = PhotonLobbyManager.EnsureInstance();
        }

        private void CacheBaseScalesAndHideAll()
        {
            if (initialized)
                return;

            initialized = true;
            AutoResolveModelsIfMissing();
            CacheArray(ownerModels);
            CacheArray(thiefModels);
        }

        private void AutoResolveModelsIfMissing()
        {
            if (ownerModels == null || ownerModels.Length == 0)
            {
                Transform ownerTr = transform.Find("OwnerArea/OwnerSlot_01/Owner_Model");
                if (ownerTr != null)
                    ownerModels = new[] { ownerTr.gameObject };
            }

            if (thiefModels == null || thiefModels.Length == 0)
            {
                var found = new List<GameObject>();
                for (int i = 1; i <= 4; i++)
                {
                    Transform t = transform.Find($"ThiefArea/ThiefSlot_0{i}/Thief_Model_0{i}");
                    if (t != null)
                        found.Add(t.gameObject);
                }
                if (found.Count > 0)
                    thiefModels = found.ToArray();
            }
        }

        private void CacheArray(GameObject[] models)
        {
            if (models == null)
                return;

            for (int i = 0; i < models.Length; i++)
            {
                GameObject model = models[i];
                if (model == null)
                    continue;

                Vector3 authoredScale = model.transform.localScale;
                if (authoredScale.sqrMagnitude < 0.0001f)
                    authoredScale = Vector3.one;

                baseScales[model] = authoredScale;
                model.SetActive(false);
            }
        }

        private void OnEnable()
        {
            CacheBaseScalesAndHideAll();

            PhotonLobbyManager currentManager = PhotonLobbyManager.EnsureInstance();
            if (lobbyManager != currentManager)
            {
                if (lobbyManager != null)
                    lobbyManager.Changed -= RefreshModels;
                lobbyManager = currentManager;
            }

            if (lobbyManager != null)
            {
                lobbyManager.Changed -= RefreshModels;
                lobbyManager.Changed += RefreshModels;
            }

            RefreshModels();
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= RefreshModels;

            StopAllPopRoutines();
        }

        private void RefreshModels()
        {
            if (lobbyManager == null || !lobbyManager.IsInRoom)
            {
                ApplyVisibleCount(ownerModels, 0, animate: false);
                ApplyVisibleCount(thiefModels, 0, animate: false);
                return;
            }

            lobbyManager.CollectAcceptedPlayers(NetworkPlayerTeam.OrchardOwner, ownerPlayers);
            lobbyManager.CollectAcceptedPlayers(NetworkPlayerTeam.Thief, thiefPlayers);

            ApplyVisibleCount(ownerModels, ownerPlayers.Count, animate: true);
            ApplyVisibleCount(thiefModels, thiefPlayers.Count, animate: true);
        }

        /// <summary>
        /// Preview helper for Editor/QA verification without an active Photon room.
        /// </summary>
        public void PreviewVisibleCounts(int ownerCount, int thiefCount, bool animate = false)
        {
            CacheBaseScalesAndHideAll();
            ApplyVisibleCount(ownerModels, ownerCount, animate);
            ApplyVisibleCount(thiefModels, thiefCount, animate);
        }

        private void ApplyVisibleCount(GameObject[] models, int occupiedCount, bool animate)
        {
            if (models == null)
                return;

            for (int i = 0; i < models.Length; i++)
            {
                GameObject model = models[i];
                if (model == null)
                    continue;

                bool shouldBeVisible = i < occupiedCount;
                bool wasVisible = model.activeSelf;

                if (shouldBeVisible && !wasVisible)
                {
                    StopPopRoutineFor(model);
                    model.SetActive(true);
                    Vector3 targetScale = GetBaseScale(model);

                    if (animate && gameObject.activeInHierarchy)
                    {
                        activePopRoutines[model] = StartCoroutine(PopInRoutine(model, targetScale));
                    }
                    else
                    {
                        model.transform.localScale = targetScale;
                    }
                }
                else if (!shouldBeVisible && wasVisible)
                {
                    StopPopRoutineFor(model);
                    model.transform.localScale = GetBaseScale(model);
                    model.SetActive(false);
                }
            }
        }

        private Vector3 GetBaseScale(GameObject model)
        {
            return baseScales.TryGetValue(model, out Vector3 s) ? s : Vector3.one;
        }

        private IEnumerator PopInRoutine(GameObject model, Vector3 targetScale)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.08f, popDuration);
            Vector3 startScale = targetScale * 0.05f;
            model.transform.localScale = startScale;

            while (elapsed < duration)
            {
                if (model == null || !model.activeSelf)
                    yield break;

                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float t = Mathf.Clamp01(elapsed / duration);
                // EaseOutBack overshoot for crisp character entrance feel
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                float eased = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                model.transform.localScale = Vector3.LerpUnclamped(startScale, targetScale, eased);
                yield return null;
            }

            if (model != null)
                model.transform.localScale = targetScale;

            activePopRoutines.Remove(model);
        }

        private void StopPopRoutineFor(GameObject model)
        {
            if (activePopRoutines.TryGetValue(model, out Coroutine routine) && routine != null)
                StopCoroutine(routine);
            activePopRoutines.Remove(model);
        }

        private void StopAllPopRoutines()
        {
            foreach (Coroutine routine in activePopRoutines.Values)
            {
                if (routine != null)
                    StopCoroutine(routine);
            }
            activePopRoutines.Clear();
        }
    }
}
