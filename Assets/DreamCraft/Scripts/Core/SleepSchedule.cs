using System;

namespace DreamCraft.Core
{
    /// <summary>
    /// 사용자가 정한 취침/기상 시각. 자정을 넘기는 스케줄(23:30 → 07:30)도 지원해요.
    /// </summary>
    public readonly struct SleepSchedule
    {
        public readonly int BedHour, BedMinute, WakeHour, WakeMinute;

        public SleepSchedule(int bedHour, int bedMinute, int wakeHour, int wakeMinute)
        {
            BedHour = Mod(bedHour, 24); BedMinute = Mod(bedMinute, 60);
            WakeHour = Mod(wakeHour, 24); WakeMinute = Mod(wakeMinute, 60);
        }

        public TimeSpan BedTime => new TimeSpan(BedHour, BedMinute, 0);
        public TimeSpan WakeTime => new TimeSpan(WakeHour, WakeMinute, 0);

        /// <summary>잠금 길이. 기상 시각이 취침 시각보다 이르면 다음 날로 계산.</summary>
        public TimeSpan Duration
        {
            get
            {
                var d = WakeTime - BedTime;
                if (d <= TimeSpan.Zero) d += TimeSpan.FromDays(1);
                return d;
            }
        }

        public bool IsValid => Duration >= SleepRules.MinLockDuration && Duration <= SleepRules.MaxLockDuration;

        public string ValidationMessage
        {
            get
            {
                if (Duration < SleepRules.MinLockDuration) return "잠금 시간은 최소 5시간이어야 해요.";
                if (Duration > SleepRules.MaxLockDuration) return "잠금 시간은 최대 12시간까지 설정할 수 있어요.";
                return "";
            }
        }

        /// <summary>now가 포함된 잠금 구간을 찾아요. 없으면 false.</summary>
        public bool TryGetWindowContaining(DateTime now, out DateTime start, out DateTime end)
        {
            // 오늘 시작 구간과 어제 시작 구간(자정을 넘긴 경우)을 확인
            for (int dayOffset = 0; dayOffset >= -1; dayOffset--)
            {
                var s = now.Date.AddDays(dayOffset) + BedTime;
                var e = s + Duration;
                if (now >= s && now < e) { start = s; end = e; return true; }
            }
            start = end = default;
            return false;
        }

        /// <summary>now 이후 가장 가까운 잠금 시작 시각.</summary>
        public DateTime NextStartAfter(DateTime now)
        {
            var s = now.Date + BedTime;
            if (s <= now) s = s.AddDays(1);
            return s;
        }

        public static string Format(int hour, int minute) => $"{hour:00}:{minute:00}";

        private static int Mod(int v, int m) => ((v % m) + m) % m;
    }
}
