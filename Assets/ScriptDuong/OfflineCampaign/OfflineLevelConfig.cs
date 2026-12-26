using System;
using UnityEngine;

namespace OfflineCampaign
{
    [Serializable]
    public sealed class OfflineLevelConfig
    {
        public int levelNumber = 1;
        public string sceneName = "OfflineLevel_01";
        public string levelName = "Màn 1";
        [TextArea(1, 2)] public string description = "";

        [Header("Objectives")]
        [Min(1)] public int targetMangoes = 4;
        [Tooltip("Số quả xoài tối đa người chơi có thể mang trong 1 lần trước khi phải về xe đẩy.")]
        [Min(1)] public int maxCarryMangoes = 3;
        [Min(30f)] public float timeLimitSeconds = 180f;

        [Header("Garden Owner AI")]
        public float ownerWalkSpeed = 2.8f;
        public float ownerRunSpeed = 5.2f;
        public float ownerSightRadius = 13f;
        public float ownerHearingRadius = 7f;
        public bool ownerCanThrowSlipper = false;
        public bool ownerCanPlaceTrap = false;
        public bool ownerCanSummonDog = false;

        [Header("Watchtowers & Spotlights")]
        [Range(0, 4)] public int activeWatchtowers = 0;
        public float watchtowerRange = 20f;
        public float watchtowerSweepSpeed = 0.4f;

        [Header("Roaming Guard Dogs")]
        [Range(0, 4)] public int roamingDogCount = 0;
        public float dogDetectionRadius = 16f;
        public float dogMoveSpeed = 4.6f;

        [Header("Atmosphere (0 = Golden Afternoon, 1 = Moonlit Night)")]
        [Range(0f, 1f)] public float nightFactor = 0f;

        public static int GetDefaultCarryLimit(int levelNumber)
        {
            if (levelNumber <= 1) return 2;
            if (levelNumber <= 4) return 3;
            if (levelNumber <= 8) return 4;
            return 5;
        }

        public static OfflineLevelConfig[] CreateDefault10Levels()
        {
            return new OfflineLevelConfig[]
            {
                new OfflineLevelConfig
                {
                    levelNumber = 1,
                    sceneName = "OfflineLevel_01",
                    levelName = "Khởi động vườn xoài",
                    description = "Chủ vườn chỉ đi tuần chậm. Hái xoài (E, tối đa 2 quả/lần), núp bụi (F) và đi theo cột sáng về xe đẩy.",
                    targetMangoes = 4, maxCarryMangoes = 2, timeLimitSeconds = 180f,
                    ownerWalkSpeed = 2.6f, ownerRunSpeed = 5.0f, ownerSightRadius = 13f, ownerHearingRadius = 6.5f,
                    ownerCanThrowSlipper = false, ownerCanPlaceTrap = false, ownerCanSummonDog = false,
                    activeWatchtowers = 0, watchtowerRange = 18f, watchtowerSweepSpeed = 0.35f,
                    roamingDogCount = 0, dogDetectionRadius = 15f, dogMoveSpeed = 4.2f,
                    nightFactor = 0.05f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 2,
                    sceneName = "OfflineLevel_02",
                    levelName = "Ánh đèn đầu tiên",
                    description = "1 chòi canh có người gác bật đèn rọi quét vườn. Tránh luồng đèn hoặc núp bụi!",
                    targetMangoes = 6, maxCarryMangoes = 3, timeLimitSeconds = 180f,
                    ownerWalkSpeed = 2.9f, ownerRunSpeed = 5.4f, ownerSightRadius = 14.5f, ownerHearingRadius = 7.5f,
                    ownerCanThrowSlipper = false, ownerCanPlaceTrap = false, ownerCanSummonDog = false,
                    activeWatchtowers = 1, watchtowerRange = 20f, watchtowerSweepSpeed = 0.42f,
                    roamingDogCount = 0, dogDetectionRadius = 15f, dogMoveSpeed = 4.3f,
                    nightFactor = 0.18f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 3,
                    sceneName = "OfflineLevel_03",
                    levelName = "Dép bay trong vườn",
                    description = "Chủ vườn bắt đầu ném dép từ xa và 2 chòi canh đối xứng cùng quan sát.",
                    targetMangoes = 8, maxCarryMangoes = 3, timeLimitSeconds = 185f,
                    ownerWalkSpeed = 3.1f, ownerRunSpeed = 5.7f, ownerSightRadius = 16f, ownerHearingRadius = 8f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = false, ownerCanSummonDog = false,
                    activeWatchtowers = 2, watchtowerRange = 22f, watchtowerSweepSpeed = 0.48f,
                    roamingDogCount = 0, dogDetectionRadius = 16f, dogMoveSpeed = 4.5f,
                    nightFactor = 0.30f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 4,
                    sceneName = "OfflineLevel_04",
                    levelName = "Cẩn thận bẫy rập",
                    description = "Chủ vườn đặt bẫy dọc đường tuần tra. Quan sát kỹ mặt đất và tận dụng đá tảng!",
                    targetMangoes = 10, maxCarryMangoes = 3, timeLimitSeconds = 190f,
                    ownerWalkSpeed = 3.3f, ownerRunSpeed = 6.0f, ownerSightRadius = 17f, ownerHearingRadius = 8.5f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = true, ownerCanSummonDog = false,
                    activeWatchtowers = 2, watchtowerRange = 23.5f, watchtowerSweepSpeed = 0.54f,
                    roamingDogCount = 0, dogDetectionRadius = 16f, dogMoveSpeed = 4.6f,
                    nightFactor = 0.42f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 5,
                    sceneName = "OfflineLevel_05",
                    levelName = "Ba góc canh gác",
                    description = "3 chòi canh cùng quét đèn báo động. Tận dụng cây xoài (V) và cúi người (C/Ctrl).",
                    targetMangoes = 12, maxCarryMangoes = 4, timeLimitSeconds = 200f,
                    ownerWalkSpeed = 3.5f, ownerRunSpeed = 6.2f, ownerSightRadius = 18f, ownerHearingRadius = 9f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = true, ownerCanSummonDog = false,
                    activeWatchtowers = 3, watchtowerRange = 25f, watchtowerSweepSpeed = 0.60f,
                    roamingDogCount = 0, dogDetectionRadius = 17f, dogMoveSpeed = 4.8f,
                    nightFactor = 0.55f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 6,
                    sceneName = "OfflineLevel_06",
                    levelName = "Bốn tháp sáng đèn",
                    description = "Cả 4 chòi canh đều hoạt động giữa đêm mờ. Đèn chiếu trúng sẽ gọi ngay Chủ vườn!",
                    targetMangoes = 14, maxCarryMangoes = 4, timeLimitSeconds = 210f,
                    ownerWalkSpeed = 3.7f, ownerRunSpeed = 6.4f, ownerSightRadius = 19f, ownerHearingRadius = 9.5f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = true, ownerCanSummonDog = false,
                    activeWatchtowers = 4, watchtowerRange = 26f, watchtowerSweepSpeed = 0.65f,
                    roamingDogCount = 0, dogDetectionRadius = 17f, dogMoveSpeed = 4.9f,
                    nightFactor = 0.68f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 7,
                    sceneName = "OfflineLevel_07",
                    levelName = "Tiếng sủa trong vườn",
                    description = "Xuất hiện 1 chú chó canh tuần tra quanh các luống xoài. Đi lén để giảm tầm đánh hơi!",
                    targetMangoes = 15, maxCarryMangoes = 4, timeLimitSeconds = 210f,
                    ownerWalkSpeed = 3.8f, ownerRunSpeed = 6.5f, ownerSightRadius = 20f, ownerHearingRadius = 10f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = true, ownerCanSummonDog = false,
                    activeWatchtowers = 4, watchtowerRange = 26.5f, watchtowerSweepSpeed = 0.70f,
                    roamingDogCount = 1, dogDetectionRadius = 16f, dogMoveSpeed = 4.7f,
                    nightFactor = 0.76f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 8,
                    sceneName = "OfflineLevel_08",
                    levelName = "Đôi chó săn",
                    description = "2 chó canh chia nhau tuần tra 2 nửa Đông - Tây, Chủ vườn có thể gọi thêm chó!",
                    targetMangoes = 17, maxCarryMangoes = 4, timeLimitSeconds = 220f,
                    ownerWalkSpeed = 4.0f, ownerRunSpeed = 6.7f, ownerSightRadius = 21f, ownerHearingRadius = 10.5f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = true, ownerCanSummonDog = true,
                    activeWatchtowers = 4, watchtowerRange = 27.5f, watchtowerSweepSpeed = 0.76f,
                    roamingDogCount = 2, dogDetectionRadius = 17.5f, dogMoveSpeed = 4.9f,
                    nightFactor = 0.84f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 9,
                    sceneName = "OfflineLevel_09",
                    levelName = "Vòng vây siết chặt",
                    description = "3 chó canh + 4 tháp đèn quét nhanh + Chủ vườn tốc độ cao. Mọi bước đi đều phải tính kỹ!",
                    targetMangoes = 19, maxCarryMangoes = 5, timeLimitSeconds = 230f,
                    ownerWalkSpeed = 4.2f, ownerRunSpeed = 6.9f, ownerSightRadius = 22f, ownerHearingRadius = 11f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = true, ownerCanSummonDog = true,
                    activeWatchtowers = 4, watchtowerRange = 28.5f, watchtowerSweepSpeed = 0.84f,
                    roamingDogCount = 3, dogDetectionRadius = 19f, dogMoveSpeed = 5.1f,
                    nightFactor = 0.92f
                },
                new OfflineLevelConfig
                {
                    levelNumber = 10,
                    sceneName = "OfflineLevel_10",
                    levelName = "Phi vụ cuối cùng",
                    description = "Màn cuối! 4 chòi canh tinh mắt, 4 chó canh 4 góc vườn và Chủ vườn tinh nhuệ.",
                    targetMangoes = 22, maxCarryMangoes = 5, timeLimitSeconds = 240f,
                    ownerWalkSpeed = 4.4f, ownerRunSpeed = 7.1f, ownerSightRadius = 24f, ownerHearingRadius = 12f,
                    ownerCanThrowSlipper = true, ownerCanPlaceTrap = true, ownerCanSummonDog = true,
                    activeWatchtowers = 4, watchtowerRange = 30f, watchtowerSweepSpeed = 0.92f,
                    roamingDogCount = 4, dogDetectionRadius = 20f, dogMoveSpeed = 5.3f,
                    nightFactor = 1.0f
                }
            };
        }
    }
}
