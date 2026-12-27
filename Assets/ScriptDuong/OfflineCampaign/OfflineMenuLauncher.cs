using UnityEngine;
using UnityEngine.SceneManagement;

namespace OfflineCampaign
{
    /// <summary>
    /// Attached to Panel/PlayOfflineMenu in MenuScene.
    /// Automatically displays the 10-Level Offline Campaign Selector when the user
    /// clicks "Play Offline", without modifying any Online/MenuPanelController scripts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OfflineMenuLauncher : MonoBehaviour
    {
        private const string PrefUnlockedLevelKey = "MangoOffline_UnlockedLevel";

        private OfflineLevelConfig[] levels;
        private int unlockedCount = 1;

        private Texture2D solidTex;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle badgeStyle;
        private GUIStyle buttonStyle;

        private void OnEnable()
        {
            if (levels == null || levels.Length == 0)
                levels = OfflineLevelConfig.CreateDefault10Levels();

            unlockedCount = Mathf.Clamp(PlayerPrefs.GetInt(PrefUnlockedLevelKey, 1), 1, levels.Length);
            Time.timeScale = 1f;
        }

        private void EnsureStyles()
        {
            if (solidTex == null)
            {
                solidTex = new Texture2D(1, 1);
                solidTex.SetPixel(0, 0, Color.white);
                solidTex.Apply();
            }

            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 24,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                titleStyle.normal.textColor = new Color(1f, 0.88f, 0.38f);
            }

            if (subtitleStyle == null)
            {
                subtitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
                subtitleStyle.normal.textColor = Color.white;
            }

            if (bodyStyle == null)
            {
                bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    richText = true
                };
                bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.96f);
            }

            if (badgeStyle == null)
            {
                badgeStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    richText = true
                };
                badgeStyle.normal.textColor = Color.white;
            }

            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
            }
        }

        private void OnGUI()
        {
            if (levels == null || levels.Length == 0) return;
            EnsureStyles();

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.05f, 0.08f, 0.78f));

            float w = Mathf.Min(880f, Screen.width - 40f);
            float h = Mathf.Min(540f, Screen.height - 40f);
            Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(panel, new Color(0.08f, 0.11f, 0.16f, 0.96f));

            GUI.Label(new Rect(panel.x, panel.y + 14f, panel.width, 34f), "CHẾ ĐỘ OFFLINE — 10 MÀN TRỘM XOÀI", titleStyle);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 48f, panel.width - 40f, 24f),
                "Chọn màn chơi bên dưới để bắt đầu phi vụ. Độ khó tăng dần từ Màn 1 đến Màn 10!",
                bodyStyle);

            int cols = 5;
            float pad = 12f;
            float cardW = (panel.width - 40f - pad * (cols - 1)) / cols;
            float cardH = 165f;
            float startX = panel.x + 20f;
            float startY = panel.y + 84f;

            for (int i = 0; i < levels.Length; i++)
            {
                OfflineLevelConfig cfg = levels[i];
                int row = i / cols;
                int col = i % cols;
                Rect card = new Rect(startX + col * (cardW + pad), startY + row * (cardH + pad), cardW, cardH);

                bool unlocked = (i + 1) <= unlockedCount;
                DrawRect(card, unlocked ? new Color(0.14f, 0.20f, 0.28f, 0.96f) : new Color(0.10f, 0.11f, 0.14f, 0.85f));

                GUI.Label(new Rect(card.x + 6f, card.y + 8f, card.width - 12f, 22f),
                    $"<b>MÀN {cfg.levelNumber}</b>", subtitleStyle);
                GUI.Label(new Rect(card.x + 6f, card.y + 30f, card.width - 12f, 34f),
                    $"<color=#FFD966>{cfg.levelName}</color>", badgeStyle);
                int cardCarry = cfg.maxCarryMangoes > 0 ? cfg.maxCarryMangoes : OfflineLevelConfig.GetDefaultCarryLimit(cfg.levelNumber);
                GUI.Label(new Rect(card.x + 6f, card.y + 66f, card.width - 12f, 52f),
                    $"Xoài: <b>{cfg.targetMangoes}</b> (túi <b>{cardCarry}</b>) | {Mathf.RoundToInt(cfg.timeLimitSeconds)}s\nTháp: <b>{cfg.activeWatchtowers}</b> | Chó: <b>{cfg.roamingDogCount}</b>",
                    badgeStyle);

                GUI.enabled = unlocked;
                if (GUI.Button(new Rect(card.x + 12f, card.y + card.height - 40f, card.width - 24f, 30f),
                    unlocked ? "Chơi" : "Chưa mở", buttonStyle))
                {
                    Time.timeScale = 1f;
                    SceneManager.LoadScene(cfg.sceneName);
                }
                GUI.enabled = true;
            }

            float btnY = panel.y + panel.height - 46f;
            if (GUI.Button(new Rect(panel.x + 20f, btnY, 150f, 32f), "← Quay lại Menu", buttonStyle))
            {
                MangoHeist.UI.MenuPanelController menuController = FindAnyObjectByType<MangoHeist.UI.MenuPanelController>(FindObjectsInactive.Include);
                if (menuController != null)
                    menuController.ShowMainPanel();
                else
                    gameObject.SetActive(false);
            }

            if (unlockedCount < levels.Length)
            {
                if (GUI.Button(new Rect(panel.x + 184f, btnY, 215f, 32f), "Mở khóa cả 10 màn (Test)", buttonStyle))
                {
                    unlockedCount = levels.Length;
                    PlayerPrefs.SetInt(PrefUnlockedLevelKey, unlockedCount);
                    PlayerPrefs.Save();
                }
            }

            if (GUI.Button(new Rect(panel.x + panel.width - 180f, btnY, 160f, 32f), "Chơi Màn 1 ngay", buttonStyle))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(levels[0].sceneName);
            }
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, solidTex);
            GUI.color = prev;
        }

        private void OnDestroy()
        {
            if (solidTex != null) Destroy(solidTex);
        }
    }
}
