using System;

namespace DreamCraft.Core
{
    /// <summary>월드에 아이템을 배치/회수하는 규칙 (인벤토리와 연동).</summary>
    public static class WorldEditor
    {
        public const float IslandRadius = 12f;

        /// <summary>
        /// 아이템이 차지하는 둥근 자리의 반지름 (미터). 동물은 잠들어 옆으로 눕거나 엎드린 모습까지 생각해서 넉넉하게.
        /// 두 물건 중심 사이 거리가 두 반지름의 합보다 가까우면 겹친다고 봐요.
        /// </summary>
        public static float FootprintRadius(string itemId)
        {
            switch (itemId)
            {
                case "tiger": case SpecialItems.WhiteTiger: return 1.05f;
                case "horse": return 1.15f;
                case "deer": return 0.95f;
                case "dog": return 0.6f;
                case "kitty": return 0.45f;
                case "penguin": return 0.45f;
                case "chicken": return 0.4f;
                case "pine_tree": return 0.8f;
                case "bush": return 0.6f;
                case "rock": return 0.6f;
                case "log_bench": return 0.8f;
                case "mushroom": return 0.35f;
                case "torch": return 0.3f;
                case SpecialItems.Totem: return 0.5f;
                case SpecialItems.MoonLantern: return 0.4f;
                default: return 0.5f;
            }
        }

        /// <summary>(x, z)에 itemId를 놓아도 다른 물건과 겹치지 않는지. ignore는 지금 옮기는 물건.</summary>
        public static bool IsSpotFree(WorldSave world, string itemId, float x, float z, Placement ignore = null)
        {
            if (world == null) return false;
            float r = FootprintRadius(itemId);
            foreach (var p in world.placements)
            {
                if (p == ignore) continue;
                float min = r + FootprintRadius(p.itemId);
                float dx = p.x - x, dz = p.z - z;
                if (dx * dx + dz * dz < min * min - 1e-4f) return false;
            }
            return true;
        }

        public static bool InsideIsland(float x, float z, float margin = 0.5f) => x * x + z * z <= (IslandRadius - margin) * (IslandRadius - margin);

        public static bool TryPlace(PlayerData data, string worldId, string itemId, float x, float z, float rotY, out Placement placement)
        {
            placement = null;
            var world = data.GetWorld(worldId);
            if (world == null) return false;
            if (!IsSpotFree(world, itemId, x, z)) return false;
            if (!Inventory.TryRemove(data.items, itemId, 1)) return false;
            placement = new Placement { itemId = itemId, x = x, z = z, rotY = rotY };
            world.placements.Add(placement);
            return true;
        }

        public static bool TryRemove(PlayerData data, string worldId, Placement placement)
        {
            var world = data.GetWorld(worldId);
            if (world == null || !world.placements.Remove(placement)) return false;
            Inventory.Add(data.items, placement.itemId, 1);
            return true;
        }

        /// <summary>
        /// 이미 겹쳐 놓인 물건 정리 (예전 저장 데이터): 겹친 물건은 가까운 빈자리로 옮기고, 자리가 없으면 가방으로 돌려줘요.
        /// 옮기거나 돌려준 개수를 돌려줘요.
        /// </summary>
        public static int ResolveOverlaps(PlayerData data, WorldSave world)
        {
            if (world?.placements == null) return 0;
            int fixedCount = 0;
            var kept = new System.Collections.Generic.List<Placement>();
            var all = new System.Collections.Generic.List<Placement>(world.placements);
            world.placements.Clear();
            foreach (var p in all)
            {
                if (IsSpotFree(world, p.itemId, p.x, p.z)) { world.placements.Add(p); continue; }
                fixedCount++;
                if (FindFreeSpotNear(world, p.itemId, p.x, p.z, out float nx, out float nz)) { p.x = nx; p.z = nz; world.placements.Add(p); }
                else Inventory.Add(data.items, p.itemId, 1);
            }
            return fixedCount;
        }

        /// <summary>(x, z) 둘레를 점점 넓게 돌며 0.5칸 단위 빈자리 찾기</summary>
        public static bool FindFreeSpotNear(WorldSave world, string itemId, float x, float z, out float fx, out float fz)
        {
            for (float r = 0.5f; r <= 8f; r += 0.5f)
            {
                int steps = Math.Max(8, (int)(r * 8));
                for (int i = 0; i < steps; i++)
                {
                    double a = i * Math.PI * 2 / steps;
                    float cx = (float)Math.Round((x + Math.Cos(a) * r) * 2) / 2f, cz = (float)Math.Round((z + Math.Sin(a) * r) * 2) / 2f;
                    if (!InsideIsland(cx, cz)) continue;
                    if (IsSpotFree(world, itemId, cx, cz)) { fx = cx; fz = cz; return true; }
                }
            }
            fx = fz = 0;
            return false;
        }
    }
}
