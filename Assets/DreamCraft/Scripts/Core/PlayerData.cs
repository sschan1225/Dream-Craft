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
        public int tableVersion;                                   // 어떤 상자 확률표로 뽑았는지 (예전 표면 다시 뽑음)
        public bool HasValue => !string.IsNullOrEmpty(day);
    }

    /// <summary>기본 설정 (소리, 진동, 알림, 언어)</summary>
    [Serializable]
    public class GameSettings
    {
        public bool sfx = true;          // 효과음
        public bool music = true;        // 배경 음악
        public float volume = 0.8f;      // 전체 음량 0~1
        public bool vibration = true;    // 진동
        public bool bedtimeReminder = true; // 잠들기 30분 전 알림
        public string language = "ko";   // "ko" / "en" (영어는 준비 중)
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

        // 처음 접속 선물 (동물 하나 무료). 보냈으면 true
        public bool starterGiven;

        // 우편함 (연속 보상, 환영 선물 …)
        public List<MailItem> mail = new List<MailItem>();
        public int mailSerial;

        // 설정
        public GameSettings settings = new GameSettings();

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
            Inventory.Add(d.materials, MaterialIds.Pinecone, 2);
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
            mail ??= new List<MailItem>();
            mail.RemoveAll(m => m == null);
            foreach (var m in mail) { m.materials ??= new List<CountEntry>(); m.items ??= new List<CountEntry>(); }
            RemoveRetiredItems();
            foreach (var w in worlds) WorldEditor.ResolveOverlaps(this, w); // 예전에 겹쳐 놓인 물건 정리
            settings ??= new GameSettings();
            settings.language ??= "ko";
            if (pendingReward.HasValue) { rewardBoxes.Insert(0, pendingReward); pendingReward = new PendingReward(); }
            rewardBoxes.RemoveAll(b => b == null || !b.HasValue);
            foreach (var b in rewardBoxes)
            {
                b.materials ??= new List<CountEntry>(); b.items ??= new List<CountEntry>(); b.visitorItemId ??= "";
                // 확률표가 바뀌기 전에 뽑아둔 상자는 새 표로 다시 뽑아요 (예전 10% 보너스 아이템 등이 남지 않게)
                if (b.tableVersion < RewardCalculator.TableVersion) RewardCalculator.Reroll(b);
            }
            if (GetWorld(ThemeIds.Forest) == null) worlds.Add(new WorldSave { worldId = ThemeIds.Forest });
        }

        /// <summary>처음 접속했을 때 동물 하나를 무료로 우편함에 보내요 (무작위). 이미 보냈으면 빈 문자열.</summary>
        public string GiveStarterAnimal(int seed, string day = "")
        {
            if (starterGiven) return "";
            var pool = new List<string>();
            foreach (var r in CraftingDatabase.All) if (CraftingDatabase.IsAnimal(r)) pool.Add(r.ItemId);
            starterGiven = true;
            if (pool.Count == 0) return "";
            var id = pool[new Random(seed).Next(pool.Count)];
            var gift = new List<CountEntry>();
            Inventory.Add(gift, id, 1);
            Mailbox.Send(this, MailKinds.Welcome, "환영 선물", $"Dream Craft에 온 걸 환영해요! 첫 친구 {CraftingDatabase.DisplayName(id)}를 보내드려요.", day, null, gift);
            return id;
        }

        /// <summary>더 이상 없는 아이템(판다) 정리: 가방/섬/우편/상자에서 빼고, 가진 만큼 만들 때 쓴 재료를 돌려줘요.</summary>
        public static readonly string[] RetiredItems = { "panda" };
        private static readonly CountEntry[] PandaRefund =
        {
            new CountEntry { id = MaterialIds.Leaf, count = 5 }, new CountEntry { id = MaterialIds.Wood, count = 2 }, new CountEntry { id = MaterialIds.Soul, count = 1 },
        };

        private void RemoveRetiredItems()
        {
            foreach (var id in RetiredItems)
            {
                int owned = Inventory.Get(items, id);
                items.RemoveAll(e => e.id == id);
                foreach (var w in worlds)
                {
                    if (w.placements == null) continue;
                    owned += w.placements.RemoveAll(p => p.itemId == id);
                }
                foreach (var b in rewardBoxes) owned += RemoveAll(b.items, id);
                foreach (var m in mail) owned += RemoveAll(m.items, id);
                if (visitorItemId == id) visitorItemId = "";
                for (int i = 0; i < owned; i++) foreach (var c in PandaRefund) Inventory.Add(materials, c.id, c.count);
            }
        }

        private static int RemoveAll(List<CountEntry> list, string id)
        {
            if (list == null) return 0;
            int n = Inventory.Get(list, id);
            list.RemoveAll(e => e.id == id);
            return n;
        }

        public WorldSave GetWorld(string worldId)
        {
            foreach (var w in worlds) if (w.worldId == worldId) return w;
            return null;
        }
    }
}
