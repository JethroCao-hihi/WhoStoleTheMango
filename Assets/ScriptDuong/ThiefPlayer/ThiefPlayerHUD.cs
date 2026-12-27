using UnityEngine;
using UnityEngine.InputSystem;
using MangoThiefAI;

namespace ThiefPlayer
{
    /// <summary>
    /// On-screen HUD for the human Thief player:
    /// Health, Stamina, Backpack/Delivered Mangoes with carry-limit slots,
    /// Cart waypoint indicator when carrying mangoes, Stealth status,
    /// toast notifications, context-sensitive interaction prompts, and controls hint.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ThiefPlayerHUD : MonoBehaviour
    {
        [Header("Display")]
        public bool showHUD = true;
        public bool showControlsHint = true;
        public bool showCartWaypoint = true;

        private ThiefPlayerController thiefController;
        private GardenPlayer gardenPlayer;
        private ThiefInventory inventory;

        private Texture2D solidTex;
        private GUIStyle boxStyle;
        private GUIStyle labelStyle;
        private GUIStyle boldLabelStyle;
        private GUIStyle promptStyle;
        private GUIStyle toastStyle;
        private GUIStyle hintStyle;
        private GUIStyle waypointStyle;
        private GUIStyle centeredBarStyle;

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

            if (centeredBarStyle == null)
            {
                centeredBarStyle = new GUIStyle(labelStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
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

            if (toastStyle == null)
            {
                toastStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
                toastStyle.normal.textColor = Color.white;
            }

            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(labelStyle)
                {
                    fontSize = 12
                };
                hintStyle.normal.textColor = new Color(0.9f, 0.92f, 0.95f, 0.95f);
            }

            if (waypointStyle == null)
            {
                waypointStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
                waypointStyle.normal.textColor = new Color(1f, 0.92f, 0.45f);
            }
        }

        private void OnGUI()
        {
            if (!showHUD || thiefController == null || !thiefController.isActiveAndEnabled) return;
            EnsureStyles();

            DrawTopLeftStatus();
            DrawCartWaypointMarker();
            DrawStatusToast();
            DrawContextPrompt();
            DrawControlsHint();
        }

        private void DrawTopLeftStatus()
        {
            float panelW = 284f;
            float panelH = 166f;
            Rect panelRect = new Rect(16f, 16f, panelW, panelH);

            Color prevBg = GUI.color;
            GUI.color = new Color(0.08f, 0.1f, 0.14f, 0.84f);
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

            // Backpack Carry Limit Slots + Delivered count
            int carrying = inventory != null ? inventory.MangoCount : 0;
            int cap = inventory != null ? inventory.capacity : 0;
            bool isFull = inventory != null && inventory.IsFull;
            int delivered = thiefController.cartTarget != null ? thiefController.cartTarget.TotalMangoes : 0;

            string bagHeader = cap > 0
                ? (isFull
                    ? $"Túi xoài: <b><color=#FFAE33>{carrying}/{cap} (ĐẦY TÚI!)</color></b>  |  Đã giao: <b><color=#7CFC88>{delivered}</color></b>"
                    : $"Túi xoài: <b><color=#FFE066>{carrying}/{cap}</color></b>  |  Đã giao: <b><color=#7CFC88>{delivered}</color></b>")
                : $"Túi xoài: <b>{carrying}</b>  |  Đã giao: <b>{delivered}</b>";
            GUI.Label(new Rect(x, y, barW, 20f), bagHeader, labelStyle);
            y += 22f;

            // Draw visual mango slots for carry limit
            if (cap > 0)
            {
                DrawCarrySlots(new Rect(x, y, barW, 16f), carrying, cap, isFull);
                y += 20f;
            }

            if (carrying > 0 && thiefController.cartTarget != null)
            {
                float dist = thiefController.cartTarget.GetHorizontalDistance(thiefController.transform.position);
                string cartHint = isFull
                    ? $"<color=#FFD94D>★ Cột sáng xe đẩy cách {Mathf.CeilToInt(dist)}m — Mang về giao!</color>"
                    : $"<color=#DCE6F2>Cột sáng xe đẩy đang bật — cách {Mathf.CeilToInt(dist)}m</color>";
                GUI.Label(new Rect(x, y, barW, 18f), cartHint, hintStyle);
            }
        }

        private void DrawCarrySlots(Rect rect, int carrying, int capacity, bool isFull)
        {
            int slotCount = Mathf.Clamp(capacity, 1, 10);
            float gap = 5f;
            float slotW = (rect.width - gap * (slotCount - 1)) / slotCount;

            float pulse = isFull ? (0.75f + 0.25f * Mathf.Sin(Time.time * 7f)) : 1f;
            if (thiefController.BagFullPulseTimer > 0f)
                pulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 14f));

            Color prev = GUI.color;
            for (int i = 0; i < slotCount; i++)
            {
                Rect slotRect = new Rect(rect.x + i * (slotW + gap), rect.y, slotW, rect.height);
                bool filled = i < carrying;

                // Slot frame
                GUI.color = new Color(0.18f, 0.21f, 0.26f, 0.95f);
                GUI.DrawTexture(slotRect, solidTex);

                if (filled)
                {
                    Rect inner = new Rect(slotRect.x + 2f, slotRect.y + 2f, slotRect.width - 4f, slotRect.height - 4f);
                    GUI.color = isFull
                        ? new Color(1f * pulse, 0.68f * pulse, 0.16f, 1f)
                        : new Color(0.96f, 0.80f, 0.22f, 1f);
                    GUI.DrawTexture(inner, solidTex);
                }
            }
            GUI.color = prev;
        }

        private void DrawCartWaypointMarker()
        {
            if (!showCartWaypoint || inventory == null || inventory.MangoCount <= 0) return;
            if (thiefController.cartTarget == null) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 worldPos = thiefController.cartTarget.GetDeliveryTransform().position + Vector3.up * 3.2f;
            Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
            bool behind = screenPos.z < 0f;

            if (behind)
            {
                screenPos.x = Screen.width - screenPos.x;
                screenPos.y = Screen.height - screenPos.y;
            }

            float guiX = screenPos.x;
            float guiY = Screen.height - screenPos.y;

            const float marginX = 68f;
            const float marginTop = 86f;
            const float marginBottom = 115f;

            bool offscreen = behind
                || guiX < marginX || guiX > Screen.width - marginX
                || guiY < marginTop || guiY > Screen.height - marginBottom;

            string arrow = "▼";
            if (offscreen)
            {
                Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                Vector2 dir = new Vector2(guiX - center.x, guiY - center.y);
                if (dir.sqrMagnitude < 0.001f) dir = Vector2.down;
                dir.Normalize();

                float maxX = Screen.width * 0.5f - marginX;
                float maxY = Screen.height * 0.5f - marginTop;
                float scaleX = Mathf.Abs(dir.x) > 0.001f ? maxX / Mathf.Abs(dir.x) : float.MaxValue;
                float scaleY = Mathf.Abs(dir.y) > 0.001f ? maxY / Mathf.Abs(dir.y) : float.MaxValue;
                float scale = Mathf.Min(scaleX, scaleY);

                guiX = Mathf.Clamp(center.x + dir.x * scale, marginX, Screen.width - marginX);
                guiY = Mathf.Clamp(center.y + dir.y * scale, marginTop, Screen.height - marginBottom);

                if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
                    arrow = dir.x > 0f ? "►" : "◄";
                else
                    arrow = dir.y > 0f ? "▼" : "▲";
            }

            float dist = thiefController.cartTarget.GetHorizontalDistance(thiefController.transform.position);
            bool isFull = inventory.IsFull;
            float pulse = isFull ? (0.80f + 0.20f * Mathf.Sin(Time.time * 6f)) : 1f;

            float w = 104f;
            float h = 40f;
            Rect box = new Rect(guiX - w * 0.5f, guiY - h * 0.5f, w, h);

            Color prev = GUI.color;
            GUI.color = isFull
                ? new Color(0.24f, 0.16f, 0.03f, 0.90f * pulse)
                : new Color(0.08f, 0.10f, 0.14f, 0.80f);
            GUI.DrawTexture(box, solidTex);

            // Top accent stripe
            GUI.color = isFull ? new Color(1f, 0.78f, 0.18f, 1f) : new Color(1f, 0.88f, 0.35f, 0.92f);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, 3f), solidTex);

            GUI.color = Color.white;
            string title = isFull ? "<color=#FFD54F>XE ĐẨY</color>" : "<color=#FFF0A6>Xe đẩy</color>";
            GUI.Label(box, $"{arrow} {title}\n<b>{Mathf.CeilToInt(dist)}m</b>", waypointStyle);
            GUI.color = prev;
        }

        private void DrawStatusToast()
        {
            if (!thiefController.HasActiveToast) return;

            string msg = thiefController.StatusToastText;
            float alpha = Mathf.Clamp01(thiefController.StatusToastNormalized * 3f);

            float w = Mathf.Clamp(msg.Length * 8.6f + 44f, 280f, 620f);
            float h = 34f;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 142f, w, h);

            Color prev = GUI.color;
            GUI.color = new Color(0.08f, 0.10f, 0.14f, 0.88f * alpha);
            GUI.DrawTexture(r, solidTex);

            Color accent = thiefController.StatusToastColor;
            accent.a = alpha;
            GUI.color = accent;
            GUI.DrawTexture(new Rect(r.x, r.y, 4f, r.height), solidTex);
            GUI.Label(r, msg, toastStyle);
            GUI.color = prev;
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
            GUI.Label(rect, text, centeredBarStyle);
            GUI.color = prev;
        }

        private void DrawContextPrompt()
        {
            string prompt = thiefController.CurrentPromptText;
            if (string.IsNullOrEmpty(prompt)) return;

            float w = Mathf.Clamp(prompt.Length * 9.0f + 44f, 260f, 620f);
            float h = 38f;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 96f, w, h);

            Color prev = GUI.color;
            GUI.color = new Color(0.06f, 0.08f, 0.12f, 0.86f);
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
