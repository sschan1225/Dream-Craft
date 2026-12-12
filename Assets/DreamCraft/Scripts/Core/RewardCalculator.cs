using System;
using System.Collections.Generic;

namespace DreamCraft.Core
{
    /// <summary>
    /// 잠금을 끝까지 지켰을 때 여는 재료 상자 (하루 한 번, 한 번만 뽑음).
    /// 상자 확률 (합 100%):
    ///   일반 재료 1개 75% / 2개 20% / 3개 3% / 영혼 1개 1% / 달빛 조각 1개 0.295% / 완성 아이템 0.7% / 전설 백호 0.005%
    /// "일반 재료 N개"의 한 개 한 개는 나무·돌·잎·꽃잎·솔방울 각 19.8%, 영혼 1%.
    /// 같은 날짜는 항상 같은 결과가 나오도록 날짜로 시드를 고정 (다시 뽑기 방지).
    /// </summary>
    public static class RewardCalculator
    {
        /// <summary>상자 확률표 버전. 표를 바꾸면 올려요 → 열지 않은 예전 상자는 새 표로 다시 뽑힘.</summary>
        public const int TableVersion = 2;

        /// <summary>열지 않은 상자를 지금 확률표로 다시 뽑기 (잠금 시간은 5시간 이상으로 봄)</summary>
        public static void Reroll(PendingReward b)
        {
            var locked = SleepRules.MinLockDuration;
            b.materials = Calculate(locked, b.day);
            b.items = BoxItems(locked, b.day);
            b.tableVersion = TableVersion;
        }

        public enum BoxOutcome { One, Two, Three, Soul, Moonshard, Item, Legendary }

        /// <summary>상자 결과표 (확률은 %)</summary>
        public static readonly (BoxOutcome outcome, double percent)[] BoxTable =
        {
            (BoxOutcome.One, 75.0),
            (BoxOutcome.Two, 20.0),
            (BoxOutcome.Three, 3.0),
            (BoxOutcome.Soul, 1.0),
            (BoxOutcome.Moonshard, 0.295),
            (BoxOutcome.Item, 0.7),     // 완성 아이템 (자연 75% / 동물 25%)
            (BoxOutcome.Legendary, 0.005),
        };

        /// <summary>일반 재료 한 개를 뽑을 때 (가중치, 합 1000 = 100%): 기본 재료 5종 각 19.8%, 영혼 1%</summary>
        public static readonly (string id, int weight)[] MaterialPool =
        {
            (MaterialIds.Wood, 198), (MaterialIds.Stone, 198), (MaterialIds.Leaf, 198),
            (MaterialIds.Petal, 198), (MaterialIds.Pinecone, 198), (MaterialIds.Soul, 10),
        };

        public static BoxOutcome RollBox(double roll01)
        {
            double r = roll01 * 100.0, acc = 0;
            foreach (var (outcome, percent) in BoxTable)
            {
                acc += percent;
                if (r < acc) return outcome;
            }
            return BoxOutcome.One;
        }

        public static string RollMaterial(Random rng)
        {
            int total = 0;
            foreach (var (_, w) in MaterialPool) total += w;
            int r = rng.Next(total);
            foreach (var (id, w) in MaterialPool) { if (r < w) return id; r -= w; }
            return MaterialIds.Wood;
        }

        /// <summary>상자에서 나온 재료. 전설(백호)은 재료가 아니라서 <see cref="BoxItems"/>에서 줘요.</summary>
        public static List<CountEntry> Calculate(TimeSpan lockedDuration, string dayKey)
        {
            var result = new List<CountEntry>();
            if (lockedDuration < SleepRules.MinLockDuration) return result;

            var rng = new Random(StableHash(dayKey));
            switch (RollBox(rng.NextDouble()))
            {
                case BoxOutcome.One: AddRandom(result, rng, 1); break;
                case BoxOutcome.Two: AddRandom(result, rng, 2); break;
                case BoxOutcome.Three: AddRandom(result, rng, 3); break;
                case BoxOutcome.Item: break; // 재료 대신 완성 아이템 (BoxItems)
                case BoxOutcome.Soul: Inventory.Add(result, MaterialIds.Soul, 1); break;
                case BoxOutcome.Moonshard: Inventory.Add(result, MaterialIds.Moonshard, 1); break;
                case BoxOutcome.Legendary: break;
            }
            return result;
        }

        /// <summary>상자에서 나온 완성 아이템 (0.7% 완성 아이템, 0.005% 전설 백호)</summary>
        public static List<CountEntry> BoxItems(TimeSpan lockedDuration, string dayKey)
        {
            var result = new List<CountEntry>();
            if (lockedDuration < SleepRules.MinLockDuration) return result;
            var rng = new Random(StableHash(dayKey));
            var outcome = RollBox(rng.NextDouble());
            if (outcome == BoxOutcome.Legendary) Inventory.Add(result, SpecialItems.WhiteTiger, 1);
            else if (outcome == BoxOutcome.Item)
            {
                var r2 = new Random(StableHash(dayKey + "#item"));
                Inventory.Add(result, Pick(r2, animals: r2.NextDouble() < BonusAnimalShare), 1);
            }
            return result;
        }

        private static void AddRandom(List<CountEntry> result, Random rng, int count)
        {
            for (int i = 0; i < count; i++) Inventory.Add(result, RollMaterial(rng), 1);
        }

        public const double BonusAnimalShare = 0.25;  // 상자 완성 아이템 중 동물 비율
        public const double VisitorChance = 0.35;     // 꿈 토템이 있을 때 동물이 놀러 올 확률
        public const int StreakMaterialDay = 3, StreakSoulDay = 7, StreakLanternDay = 30;
        public const int StreakMaterialBonus = 3;     // 3일째(7일마다 반복) 추가 재료 수

        /// <summary>
        /// 연속 성공 보상 (재료):
        /// - 7일 주기의 3일째(3, 10, 17…) → 일반 재료 +3
        /// - 7의 배수(7, 14, 21…) → 영혼 1개
        /// </summary>
        public static List<CountEntry> StreakMaterials(int streak, string dayKey)
        {
            var result = new List<CountEntry>();
            if (streak <= 0) return result;
            int inCycle = (streak - 1) % StreakSoulDay + 1;
            if (inCycle == StreakSoulDay) Inventory.Add(result, MaterialIds.Soul, 1);
            else if (inCycle == StreakMaterialDay)
            {
                var rng = new Random(StableHash(dayKey + "#streak"));
                for (int i = 0; i < StreakMaterialBonus; i++) Inventory.Add(result, MaterialIds.Common[rng.Next(MaterialIds.Common.Length)], 1);
            }
            return result;
        }

        /// <summary>연속 성공 보상 (완성 아이템): 30일 연속(30, 60…) → 달빛 랜턴. 우편함으로 가요.</summary>
        public static List<CountEntry> StreakItems(int streak)
        {
            var result = new List<CountEntry>();
            if (streak > 0 && streak % StreakLanternDay == 0) Inventory.Add(result, SpecialItems.MoonLantern, 1);
            return result;
        }

        /// <summary>꿈 토템이 섬에 있으면 일정 확률로 놀러 오는 동물 (없으면 빈 문자열)</summary>
        public static string Visitor(bool hasTotem, string dayKey)
        {
            if (!hasTotem) return "";
            var rng = new Random(StableHash(dayKey + "#visitor"));
            return rng.NextDouble() < VisitorChance ? Pick(rng, animals: true) : "";
        }

        /// <summary>놀러 온 동물을 내 것으로 데려올 때 드는 재료</summary>
        public static readonly CountEntry[] AdoptCost =
        {
            new CountEntry { id = MaterialIds.Wood, count = 4 },
            new CountEntry { id = MaterialIds.Leaf, count = 4 },
        };

        public static bool CanAdopt(PlayerData d)
        {
            if (string.IsNullOrEmpty(d.visitorItemId)) return false;
            foreach (var c in AdoptCost) if (Inventory.Get(d.materials, c.id) < c.count) return false;
            return true;
        }

        /// <summary>놀러 온 동물 데려오기: 재료를 내고 가방에 넣어요.</summary>
        public static bool TryAdopt(PlayerData d)
        {
            if (!CanAdopt(d)) return false;
            foreach (var c in AdoptCost) Inventory.Add(d.materials, c.id, -c.count);
            Inventory.Add(d.items, d.visitorItemId, 1);
            d.visitorItemId = "";
            d.visitorX = d.visitorZ = 0;
            return true;
        }

        private static string Pick(Random rng, bool animals)
        {
            var pool = new List<string>();
            foreach (var r in CraftingDatabase.All) if (CraftingDatabase.IsAnimal(r) == animals) pool.Add(r.ItemId);
            return pool[rng.Next(pool.Count)];
        }

        // string.GetHashCode()는 실행마다 달라질 수 있어서 직접 구현 (FNV-1a)
        public static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s ?? "") { h ^= c; h *= 16777619; }
                return (int)h;
            }
        }
    }
}
