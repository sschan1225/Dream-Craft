// 재료(Material)와 아이템(Item)의 고유 ID 모음.
// 순수 C# 파일이라 Unity 없이도 테스트할 수 있어요.
namespace DreamCraft.Core
{
    public static class MaterialIds
    {
        public const string Wood = "wood";           // 나무
        public const string Stone = "stone";         // 돌
        public const string Leaf = "leaf";           // 잎
        public const string Petal = "petal";         // 꽃잎
        public const string Pinecone = "pinecone";   // 솔방울
        public const string Moonshard = "moonshard"; // 달빛 조각 (수면으로만 얻는 희귀 재료)
        public const string Soul = "soul";           // 영혼 (상자 1%, 7일 연속 보상. 동물을 부를 때 꼭 필요)

        public static readonly string[] Common = { Wood, Stone, Leaf, Petal, Pinecone };
        public static readonly string[] All = { Wood, Stone, Leaf, Petal, Pinecone, Moonshard, Soul };

        public static string DisplayName(string id)
        {
            switch (id)
            {
                case Wood: return "나무";
                case Stone: return "돌";
                case Leaf: return "잎";
                case Petal: return "꽃잎";
                case Pinecone: return "솔방울";
                case Moonshard: return "달빛 조각";
                case Soul: return "영혼";
                default: return id;
            }
        }
    }

    public static class ThemeIds
    {
        public const string Forest = "forest";
    }
}
