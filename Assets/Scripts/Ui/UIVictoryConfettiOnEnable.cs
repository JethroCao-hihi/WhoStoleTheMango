using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Drop-in Victory celebration trigger for Online GameScene Victory panels
    /// (ThiefVictory / OwnerVictory) — zero changes needed to Photon netcode!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIVictoryConfettiOnEnable : MonoBehaviour
    {
        [SerializeField, Range(20, 70)] private int confettiCount = 46;

        private void OnEnable()
        {
            if (Application.isPlaying)
                UIVictoryCelebration.PlayConfetti(transform, confettiCount);
        }
    }
}
