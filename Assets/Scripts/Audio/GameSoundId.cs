using System;
using System.Collections.Generic;

/// <summary>
/// Central enum of all 47 sound IDs matching audio_catalog.md.
/// To replace any sound, overwrite the corresponding file in Assets/Audio/...
/// </summary>
public enum GameSoundId
{
    None = 0,

    // 1. Thief SFX (1-18)
    ThiefStepWalk = 1,
    ThiefStepRun = 2,
    ThiefStepCrouch = 3,
    ThiefJump = 4,
    ThiefLand = 5,
    ThiefWaterSplash = 6,
    ThiefClimb = 7,
    ThiefBushHide = 8,
    ThiefHarvest = 9,
    ThiefMangoDrop = 10,
    ThiefMangoDeliver = 11,
    ThiefHurt = 12,
    ThiefShieldBlock = 13,
    ThiefCaptured = 14,
    ThiefStruggle = 15,
    ThiefRescued = 16,
    ThiefEliminated = 17,
    ThiefExhausted = 18,

    // 2. Owner & AI SFX (19-30)
    OwnerStepWalk = 19,
    OwnerStepRun = 20,
    OwnerSlipperThrow = 21,
    OwnerSlipperHit = 22,
    OwnerSlipperMiss = 23,
    OwnerTrapPlace = 24,
    OwnerTrapSnap = 25,
    OwnerDogSummon = 26,
    OwnerDogBark = 27,
    OwnerDogBite = 28,
    OwnerAlertSpot = 29,
    WatchtowerAlarm = 30,

    // 3. Match Events SFX (31-36)
    MatchCountdownTick = 31,
    MatchStart = 32,
    MatchGoalReached = 33,
    MatchThiefEscaped = 34,
    MatchVictory = 35,
    MatchDefeat = 36,

    // 4. UI SFX (37-42)
    UiClick = 37,
    UiHover = 38,
    UiCardSelect = 39,
    UiReady = 40,
    UiNotify = 41,
    UiError = 42,

    // 5. Music & Ambience Loops (43-47)
    BgmMenu = 43,
    BgmGameplayStealth = 44,
    BgmGameplayChase = 45,
    AmbOrchardDay = 46,
    AmbOrchardNight = 47
}

public enum GameAudioCategory
{
    Sfx,
    Music,
    Ambience,
    Ui
}

public readonly struct GameSoundSpec
{
    public readonly GameSoundId Id;
    public readonly string RelativePathNoExt;
    public readonly string CategoryLabel;
    public readonly string Description;
    public readonly GameAudioCategory Category;
    public readonly bool Is3D;
    public readonly bool IsLoop;
    public readonly float DefaultVolume;
    public readonly float PitchMin;
    public readonly float PitchMax;
    public readonly float MaxDistance;
    public readonly float MinInterval;

    public GameSoundSpec(
        GameSoundId id,
        string relativePathNoExt,
        string categoryLabel,
        string description,
        GameAudioCategory category,
        bool is3D,
        bool isLoop = false,
        float defaultVolume = 0.85f,
        float pitchMin = 0.96f,
        float pitchMax = 1.04f,
        float maxDistance = 28f,
        float minInterval = 0.05f)
    {
        Id = id;
        RelativePathNoExt = relativePathNoExt;
        CategoryLabel = categoryLabel;
        Description = description;
        Category = category;
        Is3D = is3D;
        IsLoop = isLoop;
        DefaultVolume = defaultVolume;
        PitchMin = pitchMin;
        PitchMax = pitchMax;
        MaxDistance = maxDistance;
        MinInterval = minInterval;
    }
}

public static class GameSoundCatalog
{
    public static readonly GameSoundSpec[] AllSpecs =
    {
        // 1. Thief
        new(GameSoundId.ThiefStepWalk,     "SFX/Thief/thief_step_walk",     "Thief", "Trộm đi bộ",                       GameAudioCategory.Sfx, true,  false, 0.55f, 0.92f, 1.08f, 18f, 0.22f),
        new(GameSoundId.ThiefStepRun,      "SFX/Thief/thief_step_run",      "Thief", "Trộm chạy nhanh",                  GameAudioCategory.Sfx, true,  false, 0.78f, 1.04f, 1.14f, 24f, 0.16f),
        new(GameSoundId.ThiefStepCrouch,   "SFX/Thief/thief_step_crouch",   "Thief", "Trộm đi rón rén / ngồi",           GameAudioCategory.Sfx, true,  false, 0.35f, 0.94f, 1.06f, 10f, 0.28f),
        new(GameSoundId.ThiefJump,         "SFX/Thief/thief_jump",          "Thief", "Nhảy / vượt rào",                  GameAudioCategory.Sfx, true,  false, 0.70f, 0.95f, 1.08f, 20f, 0.15f),
        new(GameSoundId.ThiefLand,         "SFX/Thief/thief_land",          "Thief", "Tiếp đất sau khi nhảy",            GameAudioCategory.Sfx, true,  false, 0.72f, 0.92f, 1.06f, 20f, 0.15f),
        new(GameSoundId.ThiefWaterSplash,  "SFX/Thief/thief_water_splash",  "Thief", "Lội / nhảy vào nước",              GameAudioCategory.Sfx, true,  false, 0.80f, 0.90f, 1.10f, 24f, 0.22f),
        new(GameSoundId.ThiefClimb,        "SFX/Thief/thief_climb",         "Thief", "Leo cây",                          GameAudioCategory.Sfx, true,  false, 0.65f, 0.92f, 1.08f, 18f, 0.28f),
        new(GameSoundId.ThiefBushHide,     "SFX/Thief/thief_bush_hide",     "Thief", "Chui vào / ra bụi rậm",            GameAudioCategory.Sfx, true,  false, 0.68f, 0.92f, 1.08f, 16f, 0.25f),
        new(GameSoundId.ThiefHarvest,      "SFX/Thief/thief_harvest",       "Thief", "Hái xoài trên cây",                GameAudioCategory.Sfx, true,  false, 0.78f, 0.94f, 1.08f, 22f, 0.18f),
        new(GameSoundId.ThiefMangoDrop,    "SFX/Thief/thief_mango_drop",    "Thief", "Làm rơi xoài",                     GameAudioCategory.Sfx, true,  false, 0.75f, 0.92f, 1.08f, 20f, 0.12f),
        new(GameSoundId.ThiefMangoDeliver, "SFX/Thief/thief_mango_deliver", "Thief", "Giao xoài vào xe / điểm tập kết",  GameAudioCategory.Sfx, true,  false, 0.85f, 0.98f, 1.05f, 26f, 0.15f),
        new(GameSoundId.ThiefHurt,         "SFX/Thief/thief_hurt",          "Thief", "Bị trúng đòn mất tim",             GameAudioCategory.Sfx, true,  false, 0.88f, 0.94f, 1.06f, 26f, 0.18f),
        new(GameSoundId.ThiefShieldBlock,  "SFX/Thief/thief_shield_block",  "Thief", "Thẻ OneHitGuard chặn đòn",         GameAudioCategory.Sfx, true,  false, 0.85f, 0.98f, 1.04f, 24f, 0.15f),
        new(GameSoundId.ThiefCaptured,     "SFX/Thief/thief_captured",      "Thief", "Bị đánh gục / bị bắt",             GameAudioCategory.Sfx, true,  false, 0.90f, 0.97f, 1.03f, 28f, 0.25f),
        new(GameSoundId.ThiefStruggle,     "SFX/Thief/thief_struggle",      "Thief", "Nhấn A/D vùng vẫy",                GameAudioCategory.Sfx, false, false, 0.65f, 0.90f, 1.12f, 20f, 0.12f),
        new(GameSoundId.ThiefRescued,      "SFX/Thief/thief_rescued",       "Thief", "Được đồng đội giải cứu",           GameAudioCategory.Sfx, false, false, 0.85f, 1.00f, 1.00f, 28f, 0.20f),
        new(GameSoundId.ThiefEliminated,   "SFX/Thief/thief_eliminated",    "Thief", "Bị loại khỏi trận",                GameAudioCategory.Sfx, false, false, 0.85f, 1.00f, 1.00f, 28f, 0.25f),
        new(GameSoundId.ThiefExhausted,    "SFX/Thief/thief_exhausted",     "Thief", "Cạn thể lực (Stamina = 0)",        GameAudioCategory.Sfx, false, false, 0.65f, 0.96f, 1.04f, 20f, 1.50f),

        // 2. Owner & AI
        new(GameSoundId.OwnerStepWalk,     "SFX/Owner/owner_step_walk",     "Owner", "Chủ vườn đi tuần",                 GameAudioCategory.Sfx, true,  false, 0.68f, 0.92f, 1.06f, 22f, 0.25f),
        new(GameSoundId.OwnerStepRun,      "SFX/Owner/owner_step_run",      "Owner", "Chủ vườn chạy đuổi",               GameAudioCategory.Sfx, true,  false, 0.86f, 1.03f, 1.12f, 28f, 0.18f),
        new(GameSoundId.OwnerSlipperThrow, "SFX/Owner/owner_slipper_throw", "Owner", "Ném dép",                          GameAudioCategory.Sfx, true,  false, 0.80f, 0.94f, 1.08f, 24f, 0.15f),
        new(GameSoundId.OwnerSlipperHit,   "SFX/Owner/owner_slipper_hit",   "Owner", "Dép đập trúng trộm",               GameAudioCategory.Sfx, true,  false, 0.90f, 0.93f, 1.07f, 26f, 0.10f),
        new(GameSoundId.OwnerSlipperMiss,  "SFX/Owner/owner_slipper_miss",  "Owner", "Dép rơi trúng đất / tường",        GameAudioCategory.Sfx, true,  false, 0.65f, 0.92f, 1.08f, 20f, 0.10f),
        new(GameSoundId.OwnerTrapPlace,    "SFX/Owner/owner_trap_place",    "Owner", "Đặt bẫy xuống đất",                GameAudioCategory.Sfx, true,  false, 0.78f, 0.95f, 1.05f, 20f, 0.20f),
        new(GameSoundId.OwnerTrapSnap,     "SFX/Owner/owner_trap_snap",     "Owner", "Trộm dẫm trúng bẫy",               GameAudioCategory.Sfx, true,  false, 0.92f, 0.94f, 1.06f, 28f, 0.15f),
        new(GameSoundId.OwnerDogSummon,    "SFX/Owner/owner_dog_summon",    "Owner", "Huýt sáo gọi chó",                 GameAudioCategory.Sfx, true,  false, 0.85f, 0.96f, 1.04f, 32f, 0.30f),
        new(GameSoundId.OwnerDogBark,      "SFX/Owner/owner_dog_bark",      "Owner", "Chó sủa phát hiện / đuổi",         GameAudioCategory.Sfx, true,  false, 0.82f, 0.90f, 1.12f, 32f, 1.20f),
        new(GameSoundId.OwnerDogBite,      "SFX/Owner/owner_dog_bite",      "Owner", "Chó cắn trúng trộm",               GameAudioCategory.Sfx, true,  false, 0.85f, 0.93f, 1.08f, 24f, 0.25f),
        new(GameSoundId.OwnerAlertSpot,    "SFX/Owner/owner_alert_spot",    "Owner", "AI Chủ vườn phát hiện trộm",       GameAudioCategory.Sfx, true,  false, 0.85f, 0.98f, 1.04f, 35f, 1.50f),
        new(GameSoundId.WatchtowerAlarm,   "SFX/Owner/watchtower_alarm",    "Owner", "Còi báo động chòi canh",           GameAudioCategory.Sfx, true,  false, 0.90f, 0.98f, 1.02f, 45f, 1.50f),

        // 3. Match
        new(GameSoundId.MatchCountdownTick,"SFX/Match/match_countdown_tick","Match", "Đếm ngược 5 giây cuối",            GameAudioCategory.Sfx, false, false, 0.72f, 1.00f, 1.00f, 28f, 0.40f),
        new(GameSoundId.MatchStart,        "SFX/Match/match_start",         "Match", "Bắt đầu trận đấu",                 GameAudioCategory.Sfx, false, false, 0.85f, 1.00f, 1.00f, 28f, 0.50f),
        new(GameSoundId.MatchGoalReached,  "SFX/Match/match_goal_reached",  "Match", "Đủ 20 xoài — mở cổng thoát",       GameAudioCategory.Sfx, false, false, 0.90f, 1.00f, 1.00f, 28f, 0.50f),
        new(GameSoundId.MatchThiefEscaped, "SFX/Match/match_thief_escaped", "Match", "Trộm tẩu thoát thành công",        GameAudioCategory.Sfx, false, false, 0.88f, 1.00f, 1.00f, 28f, 0.30f),
        new(GameSoundId.MatchVictory,      "SFX/Match/match_victory",       "Match", "Kết thúc trận — Thắng",            GameAudioCategory.Sfx, false, false, 0.90f, 1.00f, 1.00f, 28f, 1.00f),
        new(GameSoundId.MatchDefeat,       "SFX/Match/match_defeat",        "Match", "Kết thúc trận — Thua",             GameAudioCategory.Sfx, false, false, 0.90f, 1.00f, 1.00f, 28f, 1.00f),

        // 4. UI
        new(GameSoundId.UiClick,           "SFX/UI/ui_click",               "UI",    "Bấm nút UI",                       GameAudioCategory.Ui,  false, false, 0.65f, 0.97f, 1.03f, 20f, 0.04f),
        new(GameSoundId.UiHover,           "SFX/UI/ui_hover",               "UI",    "Di chuột qua nút",                 GameAudioCategory.Ui,  false, false, 0.35f, 0.98f, 1.03f, 20f, 0.05f),
        new(GameSoundId.UiCardSelect,      "SFX/UI/ui_card_select",         "UI",    "Chọn thẻ nâng cấp",                GameAudioCategory.Ui,  false, false, 0.78f, 0.98f, 1.03f, 20f, 0.08f),
        new(GameSoundId.UiReady,           "SFX/UI/ui_ready",               "UI",    "Sẵn sàng / đổi phe Lobby",         GameAudioCategory.Ui,  false, false, 0.75f, 1.00f, 1.00f, 20f, 0.08f),
        new(GameSoundId.UiNotify,          "SFX/UI/ui_notify",              "UI",    "Hiện thông báo HUD",               GameAudioCategory.Ui,  false, false, 0.65f, 1.00f, 1.00f, 20f, 0.35f),
        new(GameSoundId.UiError,           "SFX/UI/ui_error",               "UI",    "Báo lỗi / đang hồi chiêu",         GameAudioCategory.Ui,  false, false, 0.72f, 0.98f, 1.02f, 20f, 0.15f),

        // 5. Music & Ambience
        new(GameSoundId.BgmMenu,           "Music/bgm_menu",                "Music",    "Nhạc nền Menu / Lobby",         GameAudioCategory.Music,    false, true, 0.42f, 1.00f, 1.00f, 20f, 0.0f),
        new(GameSoundId.BgmGameplayStealth,"Music/bgm_gameplay_stealth",    "Music",    "Nhạc nền lén lút trong trận",   GameAudioCategory.Music,    false, true, 0.36f, 1.00f, 1.00f, 20f, 0.0f),
        new(GameSoundId.BgmGameplayChase,  "Music/bgm_gameplay_chase",      "Music",    "Nhạc nền rượt đuổi / cao trào", GameAudioCategory.Music,    false, true, 0.45f, 1.00f, 1.00f, 20f, 0.0f),
        new(GameSoundId.AmbOrchardDay,     "Ambience/amb_orchard_day",      "Ambience", "Nền vườn xoài ban ngày",        GameAudioCategory.Ambience, false, true, 0.32f, 1.00f, 1.00f, 20f, 0.0f),
        new(GameSoundId.AmbOrchardNight,   "Ambience/amb_orchard_night",    "Ambience", "Nền vườn xoài ban đêm",         GameAudioCategory.Ambience, false, true, 0.34f, 1.00f, 1.00f, 20f, 0.0f),
    };

    private static Dictionary<GameSoundId, GameSoundSpec> specMap;

    public static bool TryGetSpec(GameSoundId id, out GameSoundSpec spec)
    {
        if (specMap == null)
        {
            specMap = new Dictionary<GameSoundId, GameSoundSpec>(AllSpecs.Length);
            foreach (GameSoundSpec s in AllSpecs)
                specMap[s.Id] = s;
        }
        return specMap.TryGetValue(id, out spec);
    }
}
