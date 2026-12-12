using System;
using System.Collections.Generic;

namespace DreamCraft.Core
{
    /// <summary>
    /// 잠금을 끝까지 지켰을 때 받는 재료 계산.
    /// - 5시간 기본: 나무 3, 돌 2, 잎 3
    /// - 5시간 초과 1시간마다 일반 재료 +2 (최대 9시간까지 인정)
    /// - 달빛 조각(희귀): 기본 20% + 초과 1시간마다 +10%
    /// 같은 날짜는 항상 같은 결과가 나오도록 날짜로 시드를 고정 (다시 뽑기 방지).
    /// </summary>
    public static class RewardCalculator
    {
        public static List<CountEntry> Calculate(TimeSpan lockedDuration, string dayKey)
        {
            var result = new List<CountEntry>();
            if (lockedDuration < SleepRules.MinLockDuration) return result;

            var rng = new Random(StableHash(dayKey));
            Inventory.Add(result, MaterialIds.Wood, 3);
            Inventory.Add(result, MaterialIds.Stone, 2);
            Inventory.Add(result, MaterialIds.Leaf, 3);

            int extraHours = Math.Min(4, (int)Math.Floor((lockedDuration - SleepRules.MinLockDuration).TotalHours));
            for (int i = 0; i < extraHours * 2; i++)
            {
                var id = MaterialIds.Common[rng.Next(MaterialIds.Common.Length)];
                Inventory.Add(result, id, 1);
            }

            double rareChance = 0.20 + 0.10 * extraHours;
            if (rng.NextDouble() < rareChance) Inventory.Add(result, MaterialIds.Moonshard, 1);

            return result;
        }

        public const double BonusItemChance = 0.10;   // 보너스 완성 아이템
        public const double BonusAnimalShare = 0.25;  // 보너스 중 동물 비율
        public const double VisitorChance = 0.35;     // 꿈 토템이 있을 때 동물이 놀러 올 확률
        public const int StreakMaterialDay = 3, StreakSoulDay = 7, StreakLanternDay = 30;
        public const int StreakMaterialBonus = 6;     // 3일째(7일마다 반복) 추가 재료 수

        /// <summary>
        /// 연속 성공 보상 (재료):
        /// - 7일 주기의 3일째(3, 10, 17…) → 일반 재료 +6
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

        /// <summary>
        /// 완성 아이템 보상: 30일 연속(30, 60…) → 달빛 랜턴 확정.
        /// 그 외에는 10% 확률로 완성 아이템 하나 (자연 75% / 동물 25%).
        /// </summary>
        public static List<CountEntry> BonusItems(int streak, string dayKey)
        {
            var result = new List<CountEntry>();
            var rng = new Random(StableHash(dayKey + "#bonus"));
            if (streak > 0 && streak % StreakLanternDay == 0) Inventory.Add(result, SpecialItems.MoonLantern, 1);
            else if (rng.NextDouble() < BonusItemChance)
                Inventory.Add(result, Pick(rng, animals: rng.NextDouble() < BonusAnimalShare), 1);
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
            new CountEntry { id = MaterialIds.Moonshard, count = 1 },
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
