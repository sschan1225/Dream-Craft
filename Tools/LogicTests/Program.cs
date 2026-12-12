using System;
using DreamCraft.Core;

internal static class Program
{
    private static int _failed, _passed;

    private static void Check(bool cond, string name)
    {
        if (cond) { _passed++; } else { _failed++; Console.WriteLine("FAIL: " + name); }
    }

    private static DateTime T(int day, int h, int m = 0) => new DateTime(2026, 12, day, h, m, 0);

    private static int Main()
    {
        // --- 스케줄 ---
        var sch = new SleepSchedule(23, 30, 7, 30);
        Check(sch.Duration == TimeSpan.FromHours(8), "duration crosses midnight");
        Check(sch.IsValid, "8h valid");
        Check(!new SleepSchedule(23, 0, 3, 30).IsValid, "4.5h invalid (min 5h)");
        Check(new SleepSchedule(23, 0, 4, 0).IsValid, "exactly 5h valid");
        Check(!new SleepSchedule(20, 0, 9, 0).IsValid, "13h invalid (max 12h)");
        Check(sch.TryGetWindowContaining(T(13, 2), out var ws, out var we) && ws == T(12, 23, 30) && we == T(13, 7, 30), "window after midnight");
        Check(!sch.TryGetWindowContaining(T(13, 12), out _, out _), "no window at noon");
        Check(sch.NextStartAfter(T(13, 12)) == T(13, 23, 30), "next start");

        // --- 새 데이터: 설치 시점 구간은 건너뜀 ---
        var fresh = PlayerData.CreateNew(T(13, 1));
        var fc = new SleepController(fresh);
        Check(fc.Tick(T(13, 1, 1)) == SleepController.TickEvent.None, "no lock right after install");

        // --- 성공 흐름 ---
        var data = PlayerData.CreateNew(T(12, 12));
        var c = new SleepController(data);
        Check(c.Tick(T(12, 23, 0)) == SleepController.TickEvent.None, "before bedtime: nothing");
        Check(c.Tick(T(12, 23, 30)) == SleepController.TickEvent.LockStarted, "auto lock at bedtime");
        Check(c.State == SleepState.Locked, "locked");
        Check(c.Tick(T(13, 3)) == SleepController.TickEvent.None, "still locked");
        Check(c.Tick(T(13, 7, 30)) == SleepController.TickEvent.LockCompleted, "complete at wake");
        Check(c.HasPendingReward, "reward pending");
        int woodBefore = Inventory.Get(data.materials, MaterialIds.Wood);
        Check(c.ClaimReward(), "claim");
        Check(Inventory.Get(data.materials, MaterialIds.Wood) >= woodBefore + 3, "got wood");
        Check(!c.ClaimReward(), "cannot claim twice");
        Check(c.Tick(T(13, 8)) == SleepController.TickEvent.None, "same window not restarted");

        // --- 포기 흐름 ---
        Check(c.Tick(T(13, 23, 30)) == SleepController.TickEvent.LockStarted, "next night lock");
        c.GiveUp(T(14, 1));
        Check(c.State == SleepState.Waiting && !c.HasPendingReward, "give up: no reward");
        Check(c.Tick(T(14, 1, 5)) == SleepController.TickEvent.None, "give up: no relock same night");
        Check(!data.sleepLog[data.sleepLog.Count - 1].success, "log failure");

        // --- 늦게 켬: 남은 시간만큼 그대로 잠금, 5시간 미만이면 보상 없음 ---
        var late = PlayerData.CreateNew(T(15, 12));
        var lc = new SleepController(late);
        Check(lc.Tick(T(16, 4)) == SleepController.TickEvent.LockStarted, "late open: still lock");
        Check(lc.LockEnd == T(16, 7, 30), "late open: ends at wake time");
        lc.Tick(T(16, 7, 30));
        Check(!lc.HasPendingReward, "late open: <5h locked, no reward");
        var mid = PlayerData.CreateNew(T(15, 12));
        var mc = new SleepController(mid);
        Check(mc.Tick(T(16, 1)) == SleepController.TickEvent.LockStarted, "6.5h remaining: lock");
        mc.Tick(T(16, 7, 30));
        Check(mc.HasPendingReward, "6.5h locked: reward");

        // --- 하루 1회: 같은 날 두 번 성공해도 보상 1번 ---
        var d2 = PlayerData.CreateNew(T(12, 12));
        var c2 = new SleepController(d2);
        c2.Tick(T(12, 23, 30)); c2.Tick(T(13, 7, 30)); c2.ClaimReward();
        // 같은 날 낮잠 스케줄(08:00~12:00)로 바꿔서 또 성공
        Check(c2.TrySetSchedule(new SleepSchedule(8, 0, 13, 0), out _), "set nap schedule");
        Check(c2.Tick(T(13, 8)) == SleepController.TickEvent.LockStarted, "nap lock");
        c2.Tick(T(13, 13));
        Check(!c2.HasPendingReward, "max 1 reward per day");

        // --- 잠금 중 스케줄 변경 불가 ---
        c2.TrySetSchedule(new SleepSchedule(23, 30, 7, 30), out _);
        c2.Tick(T(13, 23, 30));
        Check(!c2.TrySetSchedule(new SleepSchedule(23, 30, 3, 30), out _), "cannot edit while locked");

        // --- 시계가 뒤로 가면 잠금 취소 (보상 없음) ---
        var d4 = PlayerData.CreateNew(T(12, 12));
        var c4 = new SleepController(d4);
        c4.Tick(T(12, 23, 30));
        Check(c4.Tick(T(9, 23, 30)) == SleepController.TickEvent.LockCancelled, "clock moved back: cancel");
        Check(c4.State == SleepState.Waiting && !c4.HasPendingReward, "cancel: no reward");

        // --- 보상 결정성 / 길이 ---
        var r1 = RewardCalculator.Calculate(TimeSpan.FromHours(8), "2026-12-13");
        var r2 = RewardCalculator.Calculate(TimeSpan.FromHours(8), "2026-12-13");
        Check(Total(r1) == Total(r2) && Inventory.Get(r1, MaterialIds.Moonshard) == Inventory.Get(r2, MaterialIds.Moonshard), "deterministic reward");
        Check(Total(RewardCalculator.Calculate(TimeSpan.FromHours(5), "x")) >= 8, "5h base 8 common");
        Check(Total(RewardCalculator.Calculate(TimeSpan.FromHours(4.9), "x")) == 0, "<5h nothing");

        // --- 제작 / 배치 ---
        var d3 = PlayerData.CreateNew(T(12, 12)); // 나무 2, 잎 2
        Check(CraftingDatabase.TryCraft(d3, "pine_tree"), "craft pine with starter mats");
        Check(!CraftingDatabase.TryCraft(d3, "pine_tree"), "not enough for second");
        Check(WorldEditor.TryPlace(d3, ThemeIds.Forest, "pine_tree", 1, 2, 0, out var pl), "place");
        Check(Inventory.Get(d3.items, "pine_tree") == 0, "item consumed");
        Check(!WorldEditor.TryPlace(d3, ThemeIds.Forest, "pine_tree", 1, 2, 0, out _), "no item to place");
        Check(WorldEditor.TryRemove(d3, ThemeIds.Forest, pl) && Inventory.Get(d3.items, "pine_tree") == 1, "remove returns item");

        // --- 연속 보상 / 보너스 / 토템 ---
        Check(Inventory.Get(RewardCalculator.StreakMaterials(7, "a"), MaterialIds.Soul) == 1, "streak 7: soul");
        Check(Inventory.Get(RewardCalculator.StreakMaterials(14, "a"), MaterialIds.Soul) == 1, "streak 14: soul again");
        Check(Total(RewardCalculator.StreakMaterials(3, "a")) == 3 && Inventory.Get(RewardCalculator.StreakMaterials(3, "a"), MaterialIds.Soul) == 0, "streak 3: +3 materials");
        Check(Total(RewardCalculator.StreakMaterials(10, "a")) == 3, "streak 10: +3 materials (cycle)");
        Check(RewardCalculator.StreakMaterials(5, "a").Count == 0, "streak 5: nothing extra");
        Check(RewardCalculator.BonusItems(30, "a")[0].id == SpecialItems.MoonLantern, "streak 30: lantern");
        bool allAnimalsNeedSoul = true;
        foreach (var r in CraftingDatabase.All)
            if (r.ItemId == "panda" || r.ItemId == "tiger" || r.ItemId == "horse") allAnimalsNeedSoul &= CraftingDatabase.IsAnimal(r);
        Check(allAnimalsNeedSoul, "animals need soul");
        int bonusHits = 0;
        for (int i = 0; i < 2000; i++) if (RewardCalculator.BonusItems(1, "day" + i).Count > 0) bonusHits++;
        Check(bonusHits > 130 && bonusHits < 280, "bonus ~10% (" + bonusHits + "/2000)");
        Check(RewardCalculator.Visitor(false, "x") == "", "no totem: no visitor");
        int vis = 0;
        for (int i = 0; i < 2000; i++) if (RewardCalculator.Visitor(true, "v" + i) != "") vis++;
        Check(vis > 600 && vis < 800, "visitor ~35% (" + vis + "/2000)");

        var sd = PlayerData.CreateNew(T(1, 12));
        var sc = new SleepController(sd);
        for (int day = 1; day <= 3; day++)
        {
            sc.Tick(T(day, 23, 30)); sc.Tick(T(day + 1, 7, 30)); sc.ClaimReward();
        }
        Check(sd.streak == 3, "3 nights in a row: streak 3");
        sc.Tick(T(4, 23, 30)); sc.GiveUp(T(5, 1));
        Check(sd.streak == 0, "give up resets streak");
        sc.Tick(T(5, 23, 30)); sc.Tick(T(6, 7, 30));
        Check(sd.streak == 1 && sd.pendingReward.streak == 1, "restart streak at 1");
        sc.ClaimReward();
        sc.Tick(T(7, 23, 30)); sc.Tick(T(8, 7, 30)); // 6일 밤은 건너뜀
        Check(sd.streak == 1, "missed night resets streak");
        var ad = PlayerData.CreateNew(T(1, 12));
        ad.visitorItemId = "deer";
        Check(!RewardCalculator.TryAdopt(ad), "adopt needs materials");
        Inventory.Add(ad.materials, MaterialIds.Wood, 4); Inventory.Add(ad.materials, MaterialIds.Leaf, 4); Inventory.Add(ad.materials, MaterialIds.Moonshard, 1);
        Check(RewardCalculator.TryAdopt(ad) && Inventory.Get(ad.items, "deer") == 1 && ad.visitorItemId == "", "adopt visitor");
        Check(CraftingDatabase.Find(SpecialItems.Totem) != null && CraftingDatabase.DisplayName(SpecialItems.MoonLantern) == "달빛 랜턴", "specials findable");

        Console.WriteLine($"passed {_passed}, failed {_failed}");
        return _failed == 0 ? 0 : 1;
    }

    private static int Total(System.Collections.Generic.List<CountEntry> l)
    {
        int t = 0;
        foreach (var e in l) if (e.id != MaterialIds.Moonshard) t += e.count;
        return t;
    }
}
