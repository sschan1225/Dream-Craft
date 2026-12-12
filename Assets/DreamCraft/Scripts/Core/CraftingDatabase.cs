using System.Collections.Generic;

namespace DreamCraft.Core
{
    public class Recipe
    {
        public string ItemId;
        public string DisplayName;
        public string Theme;
        public CountEntry[] Cost;

        public Recipe(string itemId, string displayName, string theme, params (string id, int count)[] cost)
        {
            ItemId = itemId; DisplayName = displayName; Theme = theme;
            Cost = new CountEntry[cost.Length];
            for (int i = 0; i < cost.Length; i++) Cost[i] = new CountEntry { id = cost[i].id, count = cost[i].count };
        }

        public string CostText()
        {
            var parts = new List<string>();
            foreach (var c in Cost) parts.Add($"{MaterialIds.DisplayName(c.id)} {c.count}");
            return string.Join(" · ", parts);
        }
    }

    /// <summary>제작 레시피 목록. 베타는 숲 테마만.</summary>
    public static class CraftingDatabase
    {
        public static readonly Recipe[] All =
        {
            new Recipe("pine_tree", "소나무", ThemeIds.Forest, (MaterialIds.Wood, 2), (MaterialIds.Leaf, 2)),
            new Recipe("bush", "덤불", ThemeIds.Forest, (MaterialIds.Leaf, 3)),
            new Recipe("rock", "바위", ThemeIds.Forest, (MaterialIds.Stone, 3)),
            new Recipe("mushroom", "버섯", ThemeIds.Forest, (MaterialIds.Leaf, 1), (MaterialIds.Stone, 1)),
            new Recipe("log_bench", "통나무 벤치", ThemeIds.Forest, (MaterialIds.Wood, 4)),
            new Recipe("torch", "횃불", ThemeIds.Forest, (MaterialIds.Wood, 2), (MaterialIds.Stone, 1)),
            new Recipe("panda", "판다", ThemeIds.Forest, (MaterialIds.Leaf, 5), (MaterialIds.Wood, 2), (MaterialIds.Moonshard, 1)),
            new Recipe("tiger", "호랑이", ThemeIds.Forest, (MaterialIds.Stone, 3), (MaterialIds.Wood, 3), (MaterialIds.Moonshard, 1)),
            new Recipe("deer", "사슴", ThemeIds.Forest, (MaterialIds.Leaf, 4), (MaterialIds.Wood, 3), (MaterialIds.Moonshard, 1)),
            new Recipe("kitty", "고양이", ThemeIds.Forest, (MaterialIds.Leaf, 2), (MaterialIds.Stone, 2), (MaterialIds.Moonshard, 1)),
            new Recipe("dog", "강아지", ThemeIds.Forest, (MaterialIds.Wood, 2), (MaterialIds.Stone, 2), (MaterialIds.Moonshard, 1)),
            new Recipe("horse", "말", ThemeIds.Forest, (MaterialIds.Wood, 5), (MaterialIds.Leaf, 3), (MaterialIds.Moonshard, 1)),
            new Recipe("penguin", "펭귄", ThemeIds.Forest, (MaterialIds.Stone, 4), (MaterialIds.Moonshard, 1)),
            new Recipe("chicken", "닭", ThemeIds.Forest, (MaterialIds.Leaf, 2), (MaterialIds.Wood, 1), (MaterialIds.Moonshard, 1)),
        };

        public static Recipe Find(string itemId)
        {
            foreach (var r in All) if (r.ItemId == itemId) return r;
            return null;
        }

        public static string DisplayName(string itemId) => Find(itemId)?.DisplayName ?? itemId;

        public static bool CanCraft(PlayerData data, Recipe recipe)
        {
            foreach (var c in recipe.Cost)
                if (Inventory.Get(data.materials, c.id) < c.count) return false;
            return true;
        }

        public static bool TryCraft(PlayerData data, string itemId)
        {
            var recipe = Find(itemId);
            if (recipe == null || !CanCraft(data, recipe)) return false;
            foreach (var c in recipe.Cost) Inventory.Add(data.materials, c.id, -c.count);
            Inventory.Add(data.items, itemId, 1);
            return true;
        }
    }
}
