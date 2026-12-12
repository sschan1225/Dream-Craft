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

    public static class SpecialItems
    {
        public const string MoonLantern = "moon_lantern"; // 30일 연속 성공 보상
        public const string Totem = "totem";              // 유료: 동물이 놀러 오게 함
        public const string WhiteTiger = "white_tiger";   // 전설: 재료 상자 0.005%
    }

    /// <summary>제작 레시피 목록. 베타는 숲 테마만.</summary>
    public static class CraftingDatabase
    {
        public static readonly Recipe[] All =
        {
            new Recipe("pine_tree", "소나무", ThemeIds.Forest, (MaterialIds.Wood, 2), (MaterialIds.Pinecone, 2)),
            new Recipe("bush", "덤불", ThemeIds.Forest, (MaterialIds.Leaf, 2), (MaterialIds.Petal, 1)),
            new Recipe("rock", "바위", ThemeIds.Forest, (MaterialIds.Stone, 3)),
            new Recipe("mushroom", "버섯", ThemeIds.Forest, (MaterialIds.Petal, 1), (MaterialIds.Stone, 1)),
            new Recipe("log_bench", "통나무 벤치", ThemeIds.Forest, (MaterialIds.Wood, 4)),
            new Recipe("torch", "횃불", ThemeIds.Forest, (MaterialIds.Wood, 2), (MaterialIds.Stone, 1)),
            // 동물은 "만들기"가 아니라 "부르기": 영혼 1 + 그 동물이 좋아하는 것을 두면 숲으로 와요
            new Recipe("deer", "사슴", ThemeIds.Forest, (MaterialIds.Soul, 1), (MaterialIds.Leaf, 3)),
            new Recipe("horse", "말", ThemeIds.Forest, (MaterialIds.Soul, 1), (MaterialIds.Leaf, 4)),
            new Recipe("tiger", "호랑이", ThemeIds.Forest, (MaterialIds.Soul, 1), (MaterialIds.Wood, 3)),
            new Recipe("dog", "강아지", ThemeIds.Forest, (MaterialIds.Soul, 1), (MaterialIds.Wood, 2)),
            new Recipe("kitty", "고양이", ThemeIds.Forest, (MaterialIds.Soul, 1), (MaterialIds.Petal, 2)),
            new Recipe("penguin", "펭귄", ThemeIds.Forest, (MaterialIds.Soul, 1), (MaterialIds.Stone, 3)),
            new Recipe("chicken", "닭", ThemeIds.Forest, (MaterialIds.Soul, 1), (MaterialIds.Pinecone, 2)),
        };

        /// <summary>제작할 수 없는 특별 아이템 (잠으로만 얻는 보상, 유료 아이템)</summary>
        public static readonly Recipe[] Specials =
        {
            new Recipe(SpecialItems.MoonLantern, "달빛 랜턴", ThemeIds.Forest),
            new Recipe(SpecialItems.Totem, "꿈 토템", ThemeIds.Forest),
            new Recipe(SpecialItems.WhiteTiger, "백호", ThemeIds.Forest),
        };

        /// <summary>가방/보너스에 나오는 모든 아이템 (제작 + 특별)</summary>
        public static IEnumerable<Recipe> Everything
        {
            get { foreach (var r in All) yield return r; foreach (var r in Specials) yield return r; }
        }

        public static Recipe Find(string itemId)
        {
            foreach (var r in All) if (r.ItemId == itemId) return r;
            foreach (var r in Specials) if (r.ItemId == itemId) return r;
            return null;
        }

        public static bool IsAnimal(Recipe r)
        {
            foreach (var e in r.Cost) if (e.id == MaterialIds.Soul) return true; // 동물은 모두 영혼이 필요
            return false;
        }

        /// <summary>동물이 좋아하는 것 (부르기 카드에 보여줌)</summary>
        public static string AnimalLikes(string itemId)
        {
            switch (itemId)
            {
                case "deer": return "연한 잎을 좋아해요";
                case "horse": return "풀(잎)을 듬뿍 좋아해요";
                case "tiger": return "발톱 긁을 나무를 좋아해요";
                case "dog": return "물어올 나뭇가지를 좋아해요";
                case "kitty": return "꽃잎 향기를 좋아해요";
                case "penguin": return "반짝이는 자갈을 좋아해요";
                case "chicken": return "솔방울 씨앗을 좋아해요";
                default: return "";
            }
        }

        public static bool IsAnimal(string itemId) { if (itemId == SpecialItems.WhiteTiger) return true; var r = Find(itemId); return r != null && IsAnimal(r); }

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
