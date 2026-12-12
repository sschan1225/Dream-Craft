using System;

namespace DreamCraft.Core
{
    /// <summary>베타 규칙 (2026-12-12 Chan 결정)</summary>
    public static class SleepRules
    {
        /// <summary>최소 잠금 시간: 5시간 (스케줄 설정 최소값이자, 보상을 받기 위한 최소 실제 잠금 시간)</summary>
        public static readonly TimeSpan MinLockDuration = TimeSpan.FromHours(5);

        /// <summary>너무 긴 스케줄 방지용 최대 잠금 시간: 12시간</summary>
        public static readonly TimeSpan MaxLockDuration = TimeSpan.FromHours(12);

        /// <summary>하루에 받을 수 있는 보상 횟수: 1회 (스케줄을 바꿔 두 번 받는 꼼수 방지)</summary>
        public const int RewardsPerDay = 1;

        /// <summary>잠금 중 허용되는 앱: 전화, 문자, 알람</summary>
        public static readonly string[] AllowedApps = { "phone", "messages", "alarm" };

        /// <summary>보상 "날짜"는 잠금이 끝난(일어난) 날 기준. 예: 2026-12-13</summary>
        public static string RewardDayKey(DateTime sessionEnd)
        {
            return sessionEnd.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
