using GardenOwnerAI;
using ThiefPlayer;
using UnityEngine;
using UnityEngine.UI;

namespace MangoUI
{
    /// <summary>
    /// Purely visual: pulses a red screen-edge vignette while a Watchtower spotlight
    /// is on the (player-controlled) Thief. Only READS WatchtowerAlert state —
    /// never changes gameplay. Lives in OfflineCampaignHUD.prefab.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class WatchtowerAlertVignetteUI : MonoBehaviour
    {
        [Tooltip("Keep the warning visible this long after the last spotlight hit.")]
        [Min(0f)] public float holdAfterAlert = 0.6f;
        [Range(0f, 1f)] public float maxAlpha = 0.85f;
        [Range(0f, 1f)] public float minPulseAlpha = 0.45f;
        [Min(0.1f)] public float pulseSpeed = 7f;
        [Min(0.1f)] public float fadeInSpeed = 10f;
        [Min(0.1f)] public float fadeOutSpeed = 3f;
        public Color tint = new Color(1f, 0.12f, 0.08f, 1f);

        const float RescanInterval = 1f;

        Image image;
        WatchtowerAlert[] towers = new WatchtowerAlert[0];
        bool playerIsThief;
        float nextRescan;
        float level;

        void Awake()
        {
            image = GetComponent<Image>();
            image.raycastTarget = false;
            Apply(0f);
        }

        void OnEnable()
        {
            level = 0f;
            nextRescan = 0f;
            Apply(0f);
        }

        void Update()
        {
            if (Time.unscaledTime >= nextRescan)
            {
                nextRescan = Time.unscaledTime + RescanInterval;
                towers = FindObjectsByType<WatchtowerAlert>();
                playerIsThief = FindAnyObjectByType<ThiefPlayerController>() != null;
            }

            bool alert = false;
            if (playerIsThief && towers.Length > 0)
            {
                for (int i = 0; i < towers.Length; i++)
                {
                    var t = towers[i];
                    if (t != null && t.isActiveAndEnabled && t.watchtowerActive && t.IsAlerting) { alert = true; break; }
                }
                if (!alert && Time.time - WatchtowerAlert.LastGlobalAlertTime <= holdAfterAlert) alert = true;
            }

            float speed = alert ? fadeInSpeed : fadeOutSpeed;
            level = Mathf.MoveTowards(level, alert ? 1f : 0f, Time.unscaledDeltaTime * speed);

            float pulse = Mathf.Lerp(minPulseAlpha, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
            Apply(level * pulse * maxAlpha);
        }

        void Apply(float alpha)
        {
            if (image == null) return;
            var c = tint; c.a = alpha;
            image.color = c;
            image.enabled = alpha > 0.001f;
        }
    }
}
