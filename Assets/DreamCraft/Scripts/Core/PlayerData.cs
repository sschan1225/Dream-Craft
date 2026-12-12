using System;
using System.Collections.Generic;

namespace DreamCraft.Core
{
    // 저장 데이터. Unity의 JsonUtility로 저장하기 위해 public 필드 + [Serializable] 사용.
    // 나중에 Firebase(Firestore)에 올릴 때도 이 구조를 그대로 씁니다.

    [Serializable]
    public class CountEntry
    {
        public string id;
        public int count;
    }

    [Serializable]
    public class Placement
    {
        public string itemId;
        public float x;
        public float z;
        public float rotY;
    }

    [Serializable]
    public class WorldSave
    {
        public string worldId = ThemeIds.Forest; // 테마별 월드 (나중에 "main" 월드도 추가)
        public List<Placement> placements = new List<Placement>();
    }

    [Serializable]
    public class SessionSave
    {
        public bool active;
        public long startTicks;        // 실제 잠금 시작 시각
        public long endTicks;          // 잠금 종료(기상) 시각
        public long windowStartTicks;  // 스케줄상 시작 시각 (같은 구간 재시작 방지)
    }

    [Serializable]
    public class PendingReward
    {
        public string day = "";        // 보상 날짜 (yyyy-MM-dd)
        public List<CountEntry> materials = new List<CountEntry>();
        public List<CountEntry> items = new List<CountEntry>();   // 보너스/연속 보상으로 받은 완성 아이템
        public int streak;                                         // 이 보상으로 몇 일 연속 성공인지
        public string visitorItemId = "";                          // 토템 덕분에 놀러 온 동물 (없으면 빈 값)
        public bool HasValue => !string.IsNullOrEmpty(day);
    }

    [Serializable]
    public class SleepLogEntry
    {
        public string day;
        public long startTicks;
        public long endTicks;
        public bool success;           // 끝까지 지켰는지
        public bool rewarded;          // 보상 대상이었는지
    }

    [Serializable]
    public class PlayerData
    {
        public int version = 1;

        // 스케줄 (기본 23:30 → 07:30)
        public bool scheduleEnabled = true;
        public int bedHour = 23, bedMinute = 30;
        public int wakeHour = 7, wakeMinute = 30;

        public List<CountEntry> materials = new List<CountEntry>();
        public List<CountEntry> items = new List<CountEntry>();   // 제작했지만 아직 배치하지 않은 아이템

        public SessionSave session = new SessionSave();
        public long lastHandledWindowStartTicks;                   // 이미 처리한 잠금 구간
        public string lastRewardDay = "";                          // 마지막으로 보상 받은 날
        public PendingReward pendingReward = new PendingReward();   // (예전 저장 형식, 불러올 때 rewardBoxes로 옮김)
        /// <summary>아직 열지 않은 보상 상자들 (오래된 것부터). 하루 한 상자, 쌓이면 따로따로 열어요.</summary>
        public List<PendingReward> rewardBoxes = new List<PendingReward>();

        public List<SleepLogEntry> sleepLog = new List<SleepLogEntry>();

        // 연속 성공 (보상을 받은 날 기준)
        public int streak;
        public string lastSuccessDay = "";

        // 처음 접속 선물 (동물 하나 무료). 받았으면 true
        public bool starterGiven;

        // 꿈 토템으로 놀러 온 동물 (다음 잠금이 시작되면 돌아감)
        public string visitorItemId = "";
        public float visitorX, visitorZ, visitorRotY;

        /// <summary>테스트 도구로 시간을 앞으로 감은 양 (개발용). 저장해둬야 다시 실행해도 잠금 시간이 꼬이지 않아요.</summary>
        public long debugOffsetTicks;
        public List<WorldSave> worlds = new List<WorldSave>();

        public SleepSchedule Schedule
        {
            get => new SleepSchedule(bedHour, bedMinute, wakeHour, wakeMinute);
            set { bedHour = value.BedHour; bedMinute = value.BedMinute; wakeHour = value.WakeHour; wakeMinute = value.WakeMinute; }
        }

        public static PlayerData CreateNew(DateTime now)
        {
            var d = new PlayerData();
            // 설치 직후 바로 잠기지 않도록, 지금 진행 중인 구간은 건너뛰고 다음 스케줄부터 시작
            if (d.Schedule.TryGetWindowContaining(now, out var winStart, out _))
                d.lastHandledWindowStartTicks = winStart.Ticks;
            // 첫날에도 제작을 체험할 수 있게 조금 줌
            Inventory.Add(d.materials, MaterialIds.Wood, 2);
            Inventory.Add(d.materials, MaterialIds.Leaf, 2);
            d.worlds.Add(new WorldSave { worldId = ThemeIds.Forest });
            return d;
        }

        /// <summary>오래된/빠진 필드 보정 (JSON 로드 직후 호출)</summary>
        public void Sanitize()
        {
            materials ??= new List<CountEntry>();
            items ??= new List<CountEntry>();
            session ??= new SessionSave();
            pendingReward ??= new PendingReward();
            sleepLog ??= new List<SleepLogEntry>();
            worlds ??= new List<WorldSave>();
            lastRewardDay ??= "";
            lastSuccessDay ??= "";
            visitorItemId ??= "";
            pendingReward.items ??= new List<CountEntry>();
            pendingReward.visitorItemId ??= "";
            rewardBoxes ??= new List<PendingReward>();
            if (pendingReward.HasValue) { rewardBoxes.Insert(0, pendingReward); pendingReward = new PendingReward(); }
            rewardBoxes.RemoveAll(b => b == null || !b.HasValue);
            foreach (var b in rewardBoxes) { b.materials ??= new List<CountEntry>(); b.items ??= new List<CountEntry>(); b.visitorItemId ??= ""; }
            if (GetWorld(ThemeIds.Forest) == null) worlds.Add(new WorldSave { worldId = ThemeIds.Forest });
        }

        /// <summary>처음 접속했을 때 동물 하나를 무료로 줘요 (무작위). 이미 줬으면 빈 문자열.</summary>
        public string GiveStarterAnimal(int seed)
        {
            if (starterGiven) return "";
            var pool = new List<string>();
            foreach (var r in CraftingDatabase.All) if (CraftingDatabase.IsAnimal(r)) pool.Add(r.ItemId);
            starterGiven = true;
            if (pool.Count == 0) return "";
            var id = pool[new Random(seed).Next(pool.Count)];
            Inventory.Add(items, id, 1);
            return id;
        }

        public WorldSave GetWorld(string worldId)
        {
            foreach (var w in worlds) if (w.worldId == worldId) return w;
            return null;
        }
    }
}
