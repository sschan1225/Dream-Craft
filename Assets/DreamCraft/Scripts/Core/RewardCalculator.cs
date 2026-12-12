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
