using UnityEngine;
using UnityEngine.InputSystem;
using MangoThiefAI;

namespace ThiefPlayer
{
    /// <summary>
    /// On-screen HUD for the human Thief player:
    /// Health, Stamina, Backpack/Delivered Mangoes, Stealth status,
    /// context-sensitive interaction prompts, and toggleable controls hint.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ThiefPlayerHUD : MonoBehaviour
    {
        [Header("Display")]
        public bool showHUD = true;
        public bool showControlsHint = true;

        private ThiefPlayerController thiefController;
        private GardenPlayer gardenPlayer;
        private ThiefInventory inventory;

        private Texture2D solidTex;
        private GUIStyle boxStyle;
        private GUIStyle labelStyle;
        private GUIStyle boldLabelStyle;
        private GUIStyle promptStyle;
        private GUIStyle hintStyle;

        private void Awake()
        {
            thiefController = GetComponent<ThiefPlayerController>();
            gardenPlayer = GetComponent<GardenPlayer>();
            inventory = GetComponent<ThiefInventory>();
        }

        private void Update()
        {
            if (thiefController == null || !thiefController.isActiveAndEnabled) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame)
                showControlsHint = !showControlsHint;
        }

        private void EnsureStyles()
        {
            if (solidTex == null)
            {
                solidTex = new Texture2D(1, 1);
                solidTex.SetPixel(0, 0, Color.white);
                solidTex.Apply();
            }

            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box);
                boxStyle.normal.background = solidTex;
            }

            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    richText = true
                };
                labelStyle.normal.textColor = Color.white;
            }

            if (boldLabelStyle == null)
            {
                boldLabelStyle = new GUIStyle(labelStyle)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold
                };
            }

            if (promptStyle == null)
            {
                promptStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                promptStyle.normal.textColor = Color.white;
            }

            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(labelStyle)
                {
                    fontSize = 12
                };
                hintStyle.normal.textColor = new Color(0.9f, 0.92f, 0.95f, 0.95f);
            }
        }

        private void OnGUI()
        {
            if (!showHUD || thiefController == null || !thiefController.isActiveAndEnabled) return;
            EnsureStyles();

            DrawTopLeftStatus();
            DrawContextPrompt();
            DrawControlsHint();
        }

        private void DrawTopLeftStatus()
        {
            float panelW = 270f;
            float panelH = 142f;
            Rect panelRect = new Rect(16f, 16f, panelW, panelH);

            Color prevBg = GUI.color;
            GUI.color = new Color(0.08f, 0.1f, 0.14f, 0.82f);
            GUI.DrawTexture(panelRect, solidTex);
            GUI.color = prevBg;

            float x = panelRect.x + 12f;
            float y = panelRect.y + 10f;
            float barW = panelW - 24f;

            // Stealth state badge
            string stateText;
            Color stateColor;
            if (gardenPlayer != null && (gardenPlayer.IsKnockedOut || gardenPlayer.IsCarried))
            {
                stateText = "BỊ CHOÁNG / ĐANG BỊ BẾ!";
                stateColor = new Color(1f, 0.35f, 0.35f);
            }
            else if (thiefController.IsHiddenInBush)
            {
                stateText = "ĐANG NÚP BỤI (Ẩn thân)";
                stateColor = new Color(0.45f, 0.95f, 0.55f);
            }
            else if (thiefController.IsPerchedInTree)
            {
                stateText = "TRÊN CÂY (Ẩn thân)";
                stateColor = new Color(0.45f, 0.95f, 0.8f);
            }
            else if (thiefController.IsCrouching)
            {
                stateText = "ĐANG CÚI (Đi lén)";
                stateColor = new Color(0.55f, 0.85f, 1f);
            }
            else if (thiefController.IsRunning)
            {
                stateText = "ĐANG CHẠY (Gây tiếng động)";
                stateColor = new Color(1f, 0.82f, 0.35f);
            }
            else
            {
                stateText = "Bình thường";
                stateColor = Color.white;
            }

            GUI.color = stateColor;
            GUI.Label(new Rect(x, y, barW, 20f), stateText, boldLabelStyle);
            GUI.color = Color.white;
            y += 24f;

            // Health Bar
            float hpNorm = gardenPlayer != null && gardenPlayer.maxHealth > 0f
                ? Mathf.Clamp01(gardenPlayer.Health / gardenPlayer.maxHealth)
                : 1f;
            string hpText = gardenPlayer != null
                ? $"Máu: {Mathf.CeilToInt(gardenPlayer.Health)} / {Mathf.CeilToInt(gardenPlayer.maxHealth)}"
                : "Máu: 100 / 100";
            DrawBar(new Rect(x, y, barW, 18f), hpNorm, new Color(0.22f, 0.78f, 0.35f), hpText);
            y += 24f;

            // Stamina Bar
            Color stamColor = thiefController.IsExhausted
                ? new Color(0.95f, 0.38f, 0.25f)
                : new Color(0.95f, 0.78f, 0.2f);
            string stamText = thiefController.IsExhausted
                ? $"Thể lực: HẾT ({Mathf.CeilToInt(thiefController.CurrentStamina)}%)"
                : $"Thể lực: {Mathf.CeilToInt(thiefController.CurrentStamina)}%";
            DrawBar(new Rect(x, y, barW, 18f), thiefController.StaminaNormalized, stamColor, stamText);
            y += 26f;

            // Mangoes carrying + delivered
            int carrying = inventory != null ? inventory.MangoCount : 0;
            int cap = inventory != null ? inventory.capacity : 0;
            int delivered = thiefController.cartTarget != null ? thiefController.cartTarget.TotalMangoes : 0;
            string capStr = cap > 0 ? $"{carrying} / {cap}" : $"{carrying}";
            GUI.Label(new Rect(x, y, barW, 20f), $"Túi xoài: <b>{capStr}</b>   |   Đã giao: <b>{delivered}</b>", labelStyle);
        }

        private void DrawBar(Rect rect, float fill, Color fillColor, string text)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.18f, 0.2f, 0.24f, 1f);
            GUI.DrawTexture(rect, solidTex);

            if (fill > 0.001f)
            {
                GUI.color = fillColor;
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), solidTex);
            }

            GUI.color = Color.white;
            GUIStyle centered = new GUIStyle(labelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(rect, text, centered);
            GUI.color = prev;
        }

        private void DrawContextPrompt()
        {
            string prompt = thiefController.CurrentPromptText;
            if (string.IsNullOrEmpty(prompt)) return;

            float w = Mathf.Clamp(prompt.Length * 9.5f + 40f, 240f, 520f);
            float h = 38f;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 96f, w, h);

            Color prev = GUI.color;
            GUI.color = new Color(0.06f, 0.08f, 0.12f, 0.85f);
            GUI.DrawTexture(r, solidTex);
            GUI.color = new Color(1f, 0.9f, 0.45f, 1f);
            GUI.Label(r, prompt, promptStyle);
            GUI.color = prev;
        }

        private void DrawControlsHint()
        {
            if (!showControlsHint)
            {
                Rect mini = new Rect(16f, Screen.height - 34f, 160f, 22f);
                GUI.Label(mini, "[H] Hiện hướng dẫn phím", hintStyle);
                return;
            }

            Rect box = new Rect(16f, Screen.height - 78f, 570f, 62f);
            Color prev = GUI.color;
            GUI.color = new Color(0.08f, 0.1f, 0.14f, 0.72f);
            GUI.DrawTexture(box, solidTex);
            GUI.color = prev;

            string text =
                "<b>Điều khiển Trộm:</b>  WASD: Di chuyển  |  Shift: Chạy  |  Space: Nhảy\n" +
                "C / Ctrl: Cúi đi lén  |  E: Hái xoài  |  F: Núp bụi  |  V: Trèo cây  |  [H] Ẩn gợi ý";
            GUI.Label(new Rect(box.x + 10f, box.y + 8f, box.width - 20f, box.height - 14f), text, hintStyle);
        }

        private void OnDestroy()
        {
            if (solidTex != null) Destroy(solidTex);
        }
    }
}
