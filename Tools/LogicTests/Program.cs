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
        int matsBefore = Total(data.materials), itemsBefore = Total(data.items);
        Check(c.ClaimReward(), "claim");
        Check(Total(data.materials) + Total(data.items) > matsBefore + itemsBefore, "got something from box");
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
        Check(Total(RewardCalculator.Calculate(TimeSpan.FromHours(4.9), "x")) == 0, "under 5h: empty box");

        // --- 새 상자 확률표 ---
        double sum = 0; foreach (var e in RewardCalculator.BoxTable) sum += e.percent;
        Check(Math.Abs(sum - 100.0) < 1e-9, "box table sums to 100%");
        Check(RewardCalculator.RollBox(0.0) == RewardCalculator.BoxOutcome.One, "roll 0 -> 1 mat");
        Check(RewardCalculator.RollBox(0.7499) == RewardCalculator.BoxOutcome.One, "roll 74.99% -> 1 mat");
        Check(RewardCalculator.RollBox(0.75) == RewardCalculator.BoxOutcome.Two, "roll 75% -> 2 mats");
        Check(RewardCalculator.RollBox(0.95) == RewardCalculator.BoxOutcome.Three, "roll 95% -> 3 mats");
        Check(RewardCalculator.RollBox(0.98) == RewardCalculator.BoxOutcome.Soul, "roll 98% -> soul");
        Check(RewardCalculator.RollBox(0.99) == RewardCalculator.BoxOutcome.Moonshard, "roll 99% -> moonshard");
        Check(RewardCalculator.RollBox(0.9930) == RewardCalculator.BoxOutcome.Item, "roll 99.30% -> finished item");
        Check(RewardCalculator.RollBox(0.9925) == RewardCalculator.BoxOutcome.Moonshard, "roll 99.25% -> moonshard");
        Check(RewardCalculator.RollBox(0.99996) == RewardCalculator.BoxOutcome.Legendary, "roll 99.996% -> legendary");
        {
            int n = 200000, one = 0, two = 0, soulMat = 0, legend = 0, totalMats = 0, itemBoxes = 0, itemWithMats = 0;
            for (int i = 0; i < n; i++)
            {
                var key = "d" + i;
                var m = RewardCalculator.Calculate(TimeSpan.FromHours(8), key);
                int t = Total(m); totalMats += t;
                if (t == 1) one++; if (t == 2) two++;
                var bi = RewardCalculator.BoxItems(TimeSpan.FromHours(8), key);
                if (bi.Count > 0) { if (t != 0) itemWithMats++; if (bi[0].id == SpecialItems.WhiteTiger) legend++; else itemBoxes++; }
                soulMat += Inventory.Get(m, MaterialIds.Soul);
            }
            Check(Math.Abs(one / (double)n - 0.763) < 0.01, $"~76.3% one (1 mat 75 + soul 1 + moonshard 0.295) ({one / (double)n:P1})");
            Check(Math.Abs(two / (double)n - 0.20) < 0.01, $"~20% two ({two / (double)n:P1})");
            Check(itemWithMats == 0, "item box has no mats");
            Check(legend < 20, $"legendary very rare ({legend})");
            Check(Math.Abs(itemBoxes / (double)n - 0.007) < 0.001, $"finished item ~0.7% ({itemBoxes / (double)n:P2})");
            Check(totalMats / (double)n < 1.4, $"avg mats per box low ({totalMats / (double)n:F2})");
            Console.WriteLine($"  box: avg {totalMats / (double)n:F3} mats, soul {soulMat}, legendary {legend} / {n}");
        }
        {
            var rng = new Random(1); int s2 = 0, w = 0, n = 100000;
            for (int i = 0; i < n; i++) { var id = RewardCalculator.RollMaterial(rng); if (id == MaterialIds.Soul) s2++; if (id == MaterialIds.Wood) w++; }
            Check(Math.Abs(s2 / (double)n - 0.01) < 0.003, "material pool soul ~1%");
            int pw = 0; foreach (var e in RewardCalculator.MaterialPool) pw += e.weight;
            Check(pw == 1000, "material pool sums to 100%");
            Check(Array.Exists(RewardCalculator.MaterialPool, e => e.id == MaterialIds.Petal) && Array.Exists(RewardCalculator.MaterialPool, e => e.id == MaterialIds.Pinecone), "petal + pinecone in pool");
            Check(Math.Abs(w / (double)n - 0.198) < 0.01, "material pool wood ~19.8%");
        }

        // --- 처음 접속 선물 ---
        {
            var newbie = PlayerData.CreateNew(T(12, 12));
            var gift = newbie.GiveStarterAnimal(42);
            Check(CraftingDatabase.IsAnimal(gift) && newbie.mail.Count == 1 && Total(newbie.items) == 0, "starter animal arrives in mailbox");
            Check(newbie.GiveStarterAnimal(43) == "" && newbie.mail.Count == 1, "starter only once");
            Check(Mailbox.Claim(newbie, newbie.mail[0].id) && Inventory.Get(newbie.items, gift) == 1 && newbie.mail.Count == 0, "claim welcome mail -> bag");
            Check(CraftingDatabase.Find(SpecialItems.WhiteTiger) != null && CraftingDatabase.IsAnimal(SpecialItems.WhiteTiger), "white tiger is a special animal");
        }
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
        Check(RewardCalculator.StreakItems(30)[0].id == SpecialItems.MoonLantern && RewardCalculator.StreakItems(29).Count == 0, "streak 30: lantern");
        bool allAnimalsNeedSoul = true;
        foreach (var r in CraftingDatabase.All)
            if (r.ItemId == "deer" || r.ItemId == "tiger" || r.ItemId == "horse") allAnimalsNeedSoul &= CraftingDatabase.IsAnimal(r);
        Check(allAnimalsNeedSoul, "animals need soul");
        bool summonShape = true;
        foreach (var r in CraftingDatabase.All)
            if (CraftingDatabase.IsAnimal(r)) summonShape &= r.Cost.Length == 2 && CraftingDatabase.AnimalLikes(r.ItemId) != "";
        Check(summonShape, "animals = soul + one favorite (with likes text)");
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
        Check(sd.streak == 1 && sd.rewardBoxes[sd.rewardBoxes.Count - 1].streak == 1, "restart streak at 1");
        sc.ClaimReward();
        sc.Tick(T(7, 23, 30)); sc.Tick(T(8, 7, 30)); // 6일 밤은 건너뜀
        Check(sd.streak == 1, "missed night resets streak");
        var ad = PlayerData.CreateNew(T(1, 12));
        ad.visitorItemId = "deer";
        Check(!RewardCalculator.TryAdopt(ad), "adopt needs materials");
        Inventory.Add(ad.materials, MaterialIds.Wood, 4); Inventory.Add(ad.materials, MaterialIds.Leaf, 4); Inventory.Add(ad.materials, MaterialIds.Moonshard, 1);
        Check(RewardCalculator.TryAdopt(ad) && Inventory.Get(ad.items, "deer") == 1 && ad.visitorItemId == "", "adopt visitor");
        Check(CraftingDatabase.Find(SpecialItems.Totem) != null && CraftingDatabase.DisplayName(SpecialItems.MoonLantern) == "달빛 랜턴", "specials findable");

        // --- 상자 쌓임: 안 열면 따로따로 쌓이고, 하나씩 또는 한번에 ---
        {
            var bd = PlayerData.CreateNew(T(1, 12));
            var bc = new SleepController(bd);
            for (int day = 1; day <= 3; day++) { bc.Tick(T(day, 23, 30)); bc.Tick(T(day + 1, 7, 30)); }
            Check(bd.rewardBoxes.Count == 3 && bc.PendingBoxCount == 3, "unopened boxes stack (3)");
            Check(bd.rewardBoxes[0].day == "2026-12-02" && bd.rewardBoxes[2].day == "2026-12-04", "oldest box first");
            Check(bc.ClaimReward() && bd.rewardBoxes.Count == 2, "open one box");
            Check(bc.ClaimAll() == 2 && !bc.HasPendingReward, "open all remaining");
            Check(bd.lastRewardDay == "2026-12-04", "last reward day = newest");
            // 예전 저장 형식(pendingReward 하나) → 상자 목록으로 옮김
            var old = PlayerData.CreateNew(T(1, 12));
            old.pendingReward = new PendingReward { day = "2026-12-05" };
            old.Sanitize();
            Check(old.rewardBoxes.Count == 1 && !old.pendingReward.HasValue, "migrate old pending reward");
            // 예전 표로 뽑은 상자(보너스 아이템 + 재료)는 새 표로 다시 뽑힘
            var ob = PlayerData.CreateNew(T(1, 12));
            var oldBox = new PendingReward { day = "2026-12-09" };
            Inventory.Add(oldBox.materials, MaterialIds.Stone, 1); Inventory.Add(oldBox.items, "log_bench", 1);
            ob.rewardBoxes.Add(oldBox);
            ob.Sanitize();
            var nb = ob.rewardBoxes[0];
            Check(nb.tableVersion == RewardCalculator.TableVersion && !(Total(nb.materials) > 0 && nb.items.Count > 0), "old box rerolled with new table");
        }

        // --- 겹침 방지 ---
        {
            var od = PlayerData.CreateNew(T(1, 12));
            Inventory.Add(od.items, "tiger", 3);
            Check(WorldEditor.TryPlace(od, ThemeIds.Forest, "tiger", 0, 0, 0, out _), "place tiger 1");
            Check(!WorldEditor.TryPlace(od, ThemeIds.Forest, "tiger", 0.5f, 0, 0, out _) && Inventory.Get(od.items, "tiger") == 2, "tiger side by side too close: refused, stays in bag");
            Check(!WorldEditor.TryPlace(od, ThemeIds.Forest, "tiger", 0, 1.5f, 0, out _), "tiger nose to tail too close: refused");
            Check(WorldEditor.TryPlace(od, ThemeIds.Forest, "tiger", 1.0f, 0, 0, out _), "tiger side by side 1m apart: allowed (narrow)");
            Check(WorldEditor.Overlaps("tiger", 0, 0, 90, "tiger", 1.0f, 0, 0), "rotated 90: long side now sideways -> overlaps");
            Check(!WorldEditor.Overlaps("tiger", 0, 0, 0, "tiger", 0, 2.0f, 0), "nose to tail 2m: ok");
            // 예전에 겹쳐 놓인 저장 데이터 정리
            var w = od.GetWorld(ThemeIds.Forest);
            w.placements.Add(new Placement { itemId = "tiger", x = 0.5f, z = 0.5f });
            od.Sanitize();
            bool anyOverlap = false;
            for (int i = 0; i < w.placements.Count; i++)
                for (int j = i + 1; j < w.placements.Count; j++)
                {
                    var a = w.placements[i]; var b = w.placements[j];
                    if (WorldEditor.Overlaps(a.itemId, a.x, a.z, a.rotY, b.itemId, b.x, b.z, b.rotY)) anyOverlap = true;
                }
            Check(!anyOverlap && w.placements.Count + Inventory.Get(od.items, "tiger") == 4, "old overlaps moved apart (nothing lost)");
        }

        // --- 판다 정리 (꾸미기 아이템에서 빠짐) ---
        {
            var pd = PlayerData.CreateNew(T(1, 12));
            Inventory.Add(pd.items, "panda", 1);
            pd.worlds[0].placements.Add(new Placement { itemId = "panda", x = 1, z = 1 });
            pd.worlds[0].placements.Add(new Placement { itemId = "rock", x = 2, z = 2 });
            int soul0 = Inventory.Get(pd.materials, MaterialIds.Soul);
            pd.Sanitize();
            Check(Inventory.Get(pd.items, "panda") == 0 && pd.worlds[0].placements.Count == 1, "panda removed from bag and island");
            Check(Inventory.Get(pd.materials, MaterialIds.Soul) == soul0 + 2, "panda materials refunded (x2)");
            Check(CraftingDatabase.Find("panda") == null, "no panda recipe");
        }

        // --- 연속 보상은 우편함으로 ---
        {
            var md = PlayerData.CreateNew(T(1, 12));
            var mctl = new SleepController(md);
            for (int day = 1; day <= 7; day++) { mctl.Tick(T(day, 23, 30)); mctl.Tick(T(day + 1, 7, 30)); }
            Check(md.streak == 7, "7-day streak");
            Check(md.mail.Count == 2, $"mail: day 3 + day 7 ({md.mail.Count})");
            Check(md.mail[0].title == "7일 연속 보상" && Inventory.Get(md.mail[0].materials, MaterialIds.Soul) == 1, "day 7 mail has soul (newest first)");
            Check(Total(md.mail[1].materials) == 3, "day 3 mail has 3 materials");
            int soulBefore = Inventory.Get(md.materials, MaterialIds.Soul);
            Check(Mailbox.ClaimAll(md) == 2 && md.mail.Count == 0 && Inventory.Get(md.materials, MaterialIds.Soul) == soulBefore + 1, "claim all mail");
            bool boxHasStreakSoul = false;
            foreach (var b in md.rewardBoxes) if (b.day == "2026-12-08" && Inventory.Get(b.materials, MaterialIds.Soul) > 1) boxHasStreakSoul = true;
            Check(!boxHasStreakSoul, "streak soul not in box");
        }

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
