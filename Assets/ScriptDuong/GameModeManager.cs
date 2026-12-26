using UnityEngine;
using UnityEngine.InputSystem;
using MangoThiefAI;
using GardenOwnerAI;
using ThiefPlayer;

public enum GameRoleMode
{
    [Tooltip("Player controls Garden Owner, AI controls Thief")]
    PlayerIsOwner_AIIsThief = 0,

    [Tooltip("Player controls Thief, AI controls Garden Owner")]
    PlayerIsThief_AIIsOwner = 1
}

/// <summary>
/// Manages switching between game modes:
/// 1) Player = Garden Owner, AI = Thief
/// 2) Player = Thief, AI = Garden Owner
/// Can be toggled in Inspector or in-game via F1 key or on-screen button.
/// </summary>
public class GameModeManager : MonoBehaviour
{
    [Header("Game Mode")]
    public GameRoleMode currentMode = GameRoleMode.PlayerIsThief_AIIsOwner;

    [Header("References (Auto-detected if unassigned)")]
    public gardenOwner owner;
    public ThiefAI thiefAI;
    public CameraFollow cameraFollow;

    [Header("In-Game Controls")]
    public bool allowRuntimeToggle = true;
    public bool showModeUI = true;

    private OwnerAI ownerAI;
    private ThiefPlayerController thiefPlayer;
    private GardenPlayer thiefGardenPlayer;
    private GardenPlayer ownerGardenPlayer;
    private Texture2D barTexture;

    private void Awake()
    {
        FindReferences();
    }

    private void Start()
    {
        ApplyMode(currentMode);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (allowRuntimeToggle && kb != null && kb.f1Key.wasPressedThisFrame)
        {
            GameRoleMode nextMode = (currentMode == GameRoleMode.PlayerIsOwner_AIIsThief)
                ? GameRoleMode.PlayerIsThief_AIIsOwner
                : GameRoleMode.PlayerIsOwner_AIIsThief;

            ApplyMode(nextMode);
        }
    }

    private void FindReferences()
    {
        if (owner == null) owner = FindFirstObjectByType<gardenOwner>();
        if (thiefAI == null) thiefAI = FindFirstObjectByType<ThiefAI>();
        if (cameraFollow == null)
        {
            if (Camera.main != null)
            {
                cameraFollow = Camera.main.GetComponent<CameraFollow>();
                if (cameraFollow == null)
                    cameraFollow = Camera.main.gameObject.AddComponent<CameraFollow>();
            }
        }

        if (owner != null)
        {
            ownerAI = owner.GetComponent<OwnerAI>();
            if (ownerAI == null)
                ownerAI = owner.gameObject.AddComponent<OwnerAI>();
            ownerGardenPlayer = owner.GetComponent<GardenPlayer>();
        }

        if (thiefAI != null)
        {
            thiefPlayer = thiefAI.GetComponent<ThiefPlayerController>();
            if (thiefPlayer == null)
                thiefPlayer = thiefAI.gameObject.AddComponent<ThiefPlayerController>();
            thiefGardenPlayer = thiefAI.GetComponent<GardenPlayer>();
        }
        else if (thiefPlayer == null)
        {
            thiefPlayer = FindFirstObjectByType<ThiefPlayerController>();
            if (thiefPlayer != null)
                thiefGardenPlayer = thiefPlayer.GetComponent<GardenPlayer>();
        }
    }

    [ContextMenu("Apply Current Mode")]
    public void ApplyMode(GameRoleMode mode)
    {
        currentMode = mode;
        FindReferences();

        if (mode == GameRoleMode.PlayerIsThief_AIIsOwner)
        {
            // Mode: Player is Thief, AI is Owner
            if (owner != null)
            {
                owner.readKeyboardInput = false;
            }
            if (ownerAI != null)
            {
                ownerAI.enabled = true;
            }

            if (thiefAI != null)
            {
                thiefAI.enabled = false;
            }
            if (thiefPlayer != null)
            {
                thiefPlayer.enabled = true;
            }

            if (cameraFollow != null && thiefAI != null)
            {
                cameraFollow.SetTarget(thiefAI.transform);
            }

            Debug.Log("[GameModeManager] Switched to: Player is THIEF | AI is GARDEN OWNER");
        }
        else
        {
            // Mode: Player is Owner, AI is Thief
            if (owner != null)
            {
                owner.readKeyboardInput = true;
            }
            if (ownerAI != null)
            {
                ownerAI.enabled = false;
            }

            if (thiefAI != null)
            {
                thiefAI.enabled = true;
            }
            if (thiefPlayer != null)
            {
                thiefPlayer.enabled = false;
            }

            if (cameraFollow != null && owner != null)
            {
                cameraFollow.SetTarget(owner.transform);
            }

            Debug.Log("[GameModeManager] Switched to: Player is GARDEN OWNER | AI is THIEF");
        }
    }

    private void OnGUI()
    {
        if (!showModeUI) return;

        if (barTexture == null)
        {
            barTexture = new Texture2D(1, 1);
            barTexture.SetPixel(0, 0, Color.white);
            barTexture.Apply();
        }

        DrawTopLeftPanel();
        DrawCenterStatusBanner();
        DrawTrapAlarmIndicatorForOwner();
    }

    private void DrawTopLeftPanel()
    {
        GUILayout.BeginArea(new Rect(10, 10, 460, 175), GUI.skin.box);
        GUILayout.Label($"<b>GAME MODE:</b> {(currentMode == GameRoleMode.PlayerIsThief_AIIsOwner ? "<color=lime>Người chơi là TRỘM (AI Chủ vườn)</color>" : "<color=yellow>Người chơi là CHỦ VƯỜN (AI Trộm)</color>")}");

        if (currentMode == GameRoleMode.PlayerIsThief_AIIsOwner)
        {
            GUILayout.Label("Điều khiển: WASD (Đi), Shift (Chạy), Space (Nhảy), E (Hái xoài)");
            GUILayout.Label("Khi bị đánh ngất: Nhấn liên tục [A] - [D] để nhanh dậy & làm choáng chủ vườn!");
        }
        else
        {
            GUILayout.Label("Điều khiển: WASD (Đi), Chuột trái / F (Đánh thường), G (Bế / Trói vào gốc cây)");
            GUILayout.Label("Kỹ năng: Q (Bẫy báo động), E (Gọi chó), R (Ném dép)");
        }

        if (thiefGardenPlayer != null)
        {
            string stateText = thiefGardenPlayer.CaptureState switch
            {
                PlayerCaptureState.KnockedOut => "<color=orange>ĐANG NGẤT</color>",
                PlayerCaptureState.Carried => "<color=red>ĐANG BỊ VÁC</color>",
                PlayerCaptureState.TiedToTree => "<color=#FF5555>BỊ TRÓI VÀO CÂY</color>",
                _ => "<color=lime>Bình thường</color>"
            };
            GUILayout.Label($"<b>Trộm HP:</b> {thiefGardenPlayer.Health:F0}/{thiefGardenPlayer.maxHealth:F0}  |  <b>Trạng thái:</b> {stateText}");
        }

        if (owner != null)
        {
            string atk = owner.AttackCooldownRemaining > 0f ? $"{owner.AttackCooldownRemaining:F1}s" : "<color=lime>Sẵn sàng</color>";
            string trap = owner.TrapCooldownRemaining > 0f ? $"{owner.TrapCooldownRemaining:F1}s" : "OK";
            string dog = owner.DogCooldownRemaining > 0f ? $"{owner.DogCooldownRemaining:F1}s" : "OK";
            string slipper = owner.SlipperCooldownRemaining > 0f ? $"{owner.SlipperCooldownRemaining:F1}s" : "OK";
            GUILayout.Label($"<b>Chủ vườn:</b> Đánh thường: {atk} | Bẫy báo động: {trap} | Chó: {dog} | Dép: {slipper}");
        }

        GUILayout.BeginHorizontal();
        if (allowRuntimeToggle)
        {
            if (GUILayout.Button("Đổi vai (F1)", GUILayout.Height(24)))
            {
                GameRoleMode next = (currentMode == GameRoleMode.PlayerIsOwner_AIIsThief)
                    ? GameRoleMode.PlayerIsThief_AIIsOwner
                    : GameRoleMode.PlayerIsOwner_AIIsThief;
                ApplyMode(next);
            }
        }
        if (thiefGardenPlayer != null && thiefGardenPlayer.IsIncapacitated)
        {
            if (GUILayout.Button("Gỡ trói / Hồi phục Trộm", GUILayout.Height(24)))
            {
                thiefGardenPlayer.UntieAndRestore();
            }
        }
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    private void DrawCenterStatusBanner()
    {
        float panelWidth = 480f;
        float x = (Screen.width - panelWidth) * 0.5f;

        // 1. Owner stunned alert
        if (ownerGardenPlayer != null && ownerGardenPlayer.IsStunned)
        {
            GUILayout.BeginArea(new Rect(x, 18f, panelWidth, 56f), GUI.skin.box);
            GUILayout.Label($"<size=16><b><color=yellow>CHỦ VƯỜN ĐANG BỊ CHOÁNG! ({ownerGardenPlayer.StunRemaining:F1}s)</color></b></size>");
            GUILayout.Label("Trộm vừa vùng dậy thoát thân — hãy tranh thủ chạy ngay!");
            GUILayout.EndArea();
        }

        if (thiefGardenPlayer == null) return;

        // 2. Knocked out / Carried struggle bar
        if (thiefGardenPlayer.IsKnockedOut || thiefGardenPlayer.IsCarried)
        {
            float y = Screen.height - 135f;
            GUILayout.BeginArea(new Rect(x, y, panelWidth, 115f), GUI.skin.box);

            string title = thiefGardenPlayer.IsCarried
                ? "<color=red>TRỘM ĐANG BỊ VÁC RA CÂY!</color>"
                : "<color=orange>TRỘM ĐÃ BỊ ĐÁNH NGẤT!</color>";
            GUILayout.Label($"<size=15><b>{title}</b></size>  (Tự dậy sau: {thiefGardenPlayer.KnockoutRemaining:F1}s)");

            if (currentMode == GameRoleMode.PlayerIsThief_AIIsOwner)
            {
                string keyA = (!thiefGardenPlayer.HasStruggleStarted || !thiefGardenPlayer.ExpectedNextKeyIsD)
                    ? "<color=yellow><b>[ A ]</b></color>" : "[ A ]";
                string keyD = (!thiefGardenPlayer.HasStruggleStarted || thiefGardenPlayer.ExpectedNextKeyIsD)
                    ? "<color=yellow><b>[ D ]</b></color>" : "[ D ]";
                GUILayout.Label($"<size=14>Nhấn luân phiên {keyA} - {keyD} liên tục để nhanh dậy và làm choáng chủ vườn!</size>");
            }
            else
            {
                string prompt = owner != null && owner.IsCarryingThief
                    ? "Mang trộm lại gần gốc cây và nhấn <b>[G]</b> để trói!"
                    : "Lại gần trộm đang ngất và nhấn <b>[G]</b> để bế lên!";
                GUILayout.Label($"<size=13><color=cyan>{prompt}</color></size>");
            }

            // Progress bar
            Rect barRect = GUILayoutUtility.GetRect(panelWidth - 20f, 22f);
            Color prev = GUI.color;
            GUI.color = new Color(0.15f, 0.15f, 0.15f, 0.9f);
            GUI.DrawTexture(barRect, barTexture);
            GUI.color = new Color(0.25f, 0.85f, 0.35f, 0.95f);
            Rect fillRect = new Rect(barRect.x + 2f, barRect.y + 2f, (barRect.width - 4f) * thiefGardenPlayer.KnockoutProgress, barRect.height - 4f);
            GUI.DrawTexture(fillRect, barTexture);
            GUI.color = prev;

            GUI.Label(new Rect(barRect.x + 8f, barRect.y + 2f, barRect.width, barRect.height),
                $"Tiến độ vùng dậy: {(thiefGardenPlayer.KnockoutProgress * 100f):F0}%");

            GUILayout.EndArea();
        }
        // 3. Tied to tree banner
        else if (thiefGardenPlayer.IsTiedToTree)
        {
            float y = Screen.height - 105f;
            GUILayout.BeginArea(new Rect(x, y, panelWidth, 85f), GUI.skin.box);
            GUILayout.Label("<size=16><b><color=#FF5555>TRỘM ĐÃ BỊ TRÓI VÀO CÂY!</color></b></size>");
            GUILayout.Label("Chủ vườn đã bắt thành công. Bấm nút bên dưới để thả trộm và test lại.");
            if (GUILayout.Button("Thả trộm & Chơi lại", GUILayout.Height(26)))
            {
                thiefGardenPlayer.UntieAndRestore();
            }
            GUILayout.EndArea();
        }
    }

    private void DrawTrapAlarmIndicatorForOwner()
    {
        if (currentMode != GameRoleMode.PlayerIsOwner_AIIsThief) return;
        float elapsed = Time.time - GardenTrap.LastGlobalAlarmTime;
        if (elapsed < 0f || elapsed > 4.5f) return;

        Vector3 alarmPos = GardenTrap.LastAlarmPosition;
        float dist = owner != null ? Vector3.Distance(owner.transform.position, alarmPos) : 0f;
        float pulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 10f));

        // Top-center urgent alarm banner
        float bw = 520f;
        Rect banner = new Rect((Screen.width - bw) * 0.5f, 82f, bw, 40f);
        Color prev = GUI.color;
        GUI.color = new Color(0.55f * pulse, 0.06f, 0.06f, 0.92f);
        GUI.DrawTexture(banner, barTexture);
        GUI.color = Color.white;
        GUIStyle centerStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            richText = true
        };
        GUI.Label(banner, $"<color=#FFE066>⚠ BẪY BÁO ĐỘNG ĐANG KÊU!</color> Trộm ở cách <b>{Mathf.CeilToInt(dist)}m</b>", centerStyle);

        // Screen-space / edge waypoint marker pointing directly to the triggered alarm trap
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(alarmPos + Vector3.up * 1.4f);
            bool behind = sp.z < 0f;
            if (behind)
            {
                sp.x = Screen.width - sp.x;
                sp.y = Screen.height - sp.y;
            }

            float gx = sp.x;
            float gy = Screen.height - sp.y;
            const float margin = 72f;
            bool offscreen = behind || gx < margin || gx > Screen.width - margin || gy < margin || gy > Screen.height - margin;

            string arrow = "▼";
            if (offscreen)
            {
                Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                Vector2 dir = new Vector2(gx - center.x, gy - center.y);
                if (dir.sqrMagnitude < 0.001f) dir = Vector2.down;
                dir.Normalize();

                float maxX = Screen.width * 0.5f - margin;
                float maxY = Screen.height * 0.5f - margin;
                float s = Mathf.Min(
                    Mathf.Abs(dir.x) > 0.001f ? maxX / Mathf.Abs(dir.x) : float.MaxValue,
                    Mathf.Abs(dir.y) > 0.001f ? maxY / Mathf.Abs(dir.y) : float.MaxValue);
                gx = Mathf.Clamp(center.x + dir.x * s, margin, Screen.width - margin);
                gy = Mathf.Clamp(center.y + dir.y * s, margin, Screen.height - margin);
                arrow = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x > 0f ? "►" : "◄") : (dir.y > 0f ? "▼" : "▲");
            }

            Rect marker = new Rect(gx - 68f, gy - 22f, 136f, 44f);
            GUI.color = new Color(0.65f * pulse, 0.06f, 0.06f, 0.92f);
            GUI.DrawTexture(marker, barTexture);
            GUI.color = Color.white;
            GUIStyle markerStyle = new GUIStyle(centerStyle) { fontSize = 12 };
            GUI.Label(marker, $"{arrow} <color=#FFDD55>BÁO ĐỘNG!</color>\n<b>{Mathf.CeilToInt(dist)}m</b>", markerStyle);
        }

        GUI.color = prev;
    }

    private void OnDestroy()
    {
        if (barTexture != null)
        {
            Destroy(barTexture);
            barTexture = null;
        }
    }
}
