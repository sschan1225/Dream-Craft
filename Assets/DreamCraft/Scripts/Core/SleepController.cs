using System.Collections.Generic;
using System;

namespace DreamCraft.Core
{
    public enum SleepState
    {
        Waiting,   // 다음 잠금 시각을 기다리는 중
        Locked,    // 잠금 중
    }

    /// <summary>
    /// 수면 잠금의 핵심 규칙 (Unity와 무관한 순수 로직).
    /// 1) 스케줄 시각이 되면 자동으로 잠금 시작. 잠금 구간 중간에 앱을 켜도 남은 시간만큼 그대로 잠금.
    /// 2) 끝까지 지키고 실제 잠금이 5시간 이상이면 보상 대기(pendingReward) 생성.
    ///    하루 최대 1번 (스케줄을 바꿔서 두 번 받는 것 방지).
    /// 3) 중간에 포기하면 그날 재료 없음.
    /// </summary>
    public class SleepController
    {
        public enum TickEvent { None, LockStarted, LockCompleted, LockCancelled }

        private readonly PlayerData _data;

        public SleepController(PlayerData data) { _data = data; }

        public SleepState State => _data.session.active ? SleepState.Locked : SleepState.Waiting;
        public DateTime LockEnd => new DateTime(_data.session.endTicks);
        public DateTime LockStart => new DateTime(_data.session.startTicks);

        /// <summary>주기적으로(예: 1초마다, 앱 복귀 시) 호출.</summary>
        public TickEvent Tick(DateTime now)
        {
            var s = _data.session;
            if (s.active)
            {
                // 시계가 뒤로 갔거나(폰 시간 변경, 테스트 시간 되감기) 저장 값이 이상하면 잠금 취소 (보상 없음)
                if (new DateTime(s.endTicks) - now > SleepRules.MaxLockDuration + TimeSpan.FromMinutes(1))
                {
                    s.active = false;
                    return TickEvent.LockCancelled;
                }
                if (now >= new DateTime(s.endTicks))
                {
                    Complete();
                    return TickEvent.LockCompleted;
                }
                return TickEvent.None;
            }

            if (!_data.scheduleEnabled) return TickEvent.None;
            var schedule = _data.Schedule;
            if (!schedule.IsValid) return TickEvent.None;
            if (!schedule.TryGetWindowContaining(now, out var winStart, out var winEnd)) return TickEvent.None;
            if (winStart.Ticks <= _data.lastHandledWindowStartTicks) return TickEvent.None; // 이미 처리한 구간

            _data.lastHandledWindowStartTicks = winStart.Ticks;

            s.active = true;
            _data.visitorItemId = ""; // 놀러 온 동물은 밤이 되면 돌아가요
            s.startTicks = now.Ticks;
            s.endTicks = winEnd.Ticks;
            s.windowStartTicks = winStart.Ticks;
            return TickEvent.LockStarted;
        }

        /// <summary>사용자가 잠금을 포기. 그날은 재료 없음.</summary>
        public void GiveUp(DateTime now)
        {
            var s = _data.session;
            if (!s.active) return;
            s.active = false;
            _data.streak = 0; // 포기하면 연속 기록이 끊겨요
            AddLog(new DateTime(s.startTicks), now, success: false, rewarded: false);
        }

        private void Complete()
        {
            var s = _data.session;
            s.active = false;
            var start = new DateTime(s.startTicks);
            var end = new DateTime(s.endTicks);
            var day = SleepRules.RewardDayKey(end);

            bool eligible = (end - start) >= SleepRules.MinLockDuration
                            && _data.lastRewardDay != day
                            && string.CompareOrdinal(day, _data.lastRewardDay ?? "") > 0
                            && !_data.rewardBoxes.Exists(b => b.day == day);

            if (eligible)
            {
                // 연속 성공: 어제도 성공했으면 +1, 아니면 1부터
                string yesterday = DateTime.ParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
                    .AddDays(-1).ToString("yyyy-MM-dd");
                _data.streak = _data.lastSuccessDay == yesterday ? _data.streak + 1 : 1;
                _data.lastSuccessDay = day;

                string visitor = RewardCalculator.Visitor(HasTotemPlaced(), day);
                _data.visitorItemId = visitor;
                Mailbox.SendStreakReward(_data, _data.streak, day); // 연속 보상은 우편함으로
                _data.rewardBoxes.Add(new PendingReward
                {
                    day = day,
                    materials = RewardCalculator.Calculate(end - start, day),
                    items = RewardCalculator.BoxItems(end - start, day),
                    tableVersion = RewardCalculator.TableVersion,
                    streak = _data.streak,
                    visitorItemId = visitor,
                });
            }
            AddLog(start, end, success: true, rewarded: eligible);
        }

        public bool HasPendingReward => _data.rewardBoxes.Count > 0;
        public int PendingBoxCount => _data.rewardBoxes.Count;
        /// <summary>다음에 열 상자 (가장 오래된 것). 없으면 null</summary>
        public PendingReward NextBox => _data.rewardBoxes.Count > 0 ? _data.rewardBoxes[0] : null;

        private static List<CountEntry> Merge(List<CountEntry> a, List<CountEntry> b)
        {
            foreach (var e in b) Inventory.Add(a, e.id, e.count);
            return a;
        }

        private bool HasTotemPlaced()
        {
            foreach (var w in _data.worlds)
                foreach (var p in w.placements) if (p.itemId == SpecialItems.Totem) return true;
            return false;
        }

        /// <summary>"상자 열기": 가장 오래된 상자 하나를 받아요.</summary>
        public bool ClaimReward()
        {
            if (_data.rewardBoxes.Count == 0) return false;
            var p = _data.rewardBoxes[0];
            _data.rewardBoxes.RemoveAt(0);
            foreach (var m in p.materials) Inventory.Add(_data.materials, m.id, m.count);
            if (p.items != null) foreach (var it in p.items) Inventory.Add(_data.items, it.id, it.count);
            if (string.CompareOrdinal(p.day, _data.lastRewardDay ?? "") > 0) _data.lastRewardDay = p.day;
            return true;
        }

        /// <summary>"한번에 열기": 쌓인 상자를 모두 받아요. 받은 상자 수를 돌려줘요.</summary>
        public int ClaimAll()
        {
            int n = 0;
            while (ClaimReward()) n++;
            return n;
        }

        /// <summary>잠금 중에는 스케줄을 바꿀 수 없어요 (꼼수 방지).</summary>
        public bool TrySetSchedule(SleepSchedule schedule, out string error)
        {
            error = "";
            if (_data.session.active) { error = "잠금 중에는 스케줄을 바꿀 수 없어요."; return false; }
            if (!schedule.IsValid) { error = schedule.ValidationMessage; return false; }
            _data.Schedule = schedule;
            return true;
        }

        private void AddLog(DateTime start, DateTime end, bool success, bool rewarded)
        {
            _data.sleepLog.Add(new SleepLogEntry
            {
                day = SleepRules.RewardDayKey(end),
                startTicks = start.Ticks,
                endTicks = end.Ticks,
                success = success,
                rewarded = rewarded,
            });
            while (_data.sleepLog.Count > 60) _data.sleepLog.RemoveAt(0);
        }
    }
}
