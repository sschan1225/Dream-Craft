using System;

namespace DreamCraft.Core
{
    /// <summary>월드에 아이템을 배치/회수하는 규칙 (인벤토리와 연동).</summary>
    public static class WorldEditor
    {
        public const float IslandRadius = 12f;

        /// <summary>
        /// 아이템이 차지하는 네모난 자리의 절반 크기 (미터). x = 옆(폭), z = 앞뒤(길이). 아이템을 돌리면 자리도 같이 돌아요.
        /// 동물은 머리가 +Z(앞) 방향이고, 잠들어 옆으로 눕는 것까지 생각해서 폭을 조금 넉넉히.
        /// </summary>
        public static (float hx, float hz) Footprint(string itemId)
        {
            switch (itemId)
            {
                case "tiger": case SpecialItems.WhiteTiger: return (0.5f, 0.95f);
                case "horse": return (0.45f, 1.05f);
                case "deer": return (0.4f, 0.8f);
                case "dog": return (0.3f, 0.5f);
                case "kitty": return (0.2f, 0.35f);
                case "penguin": return (0.25f, 0.25f);
                case "chicken": return (0.2f, 0.25f);
                case "pine_tree": return (0.6f, 0.6f);
                case "bush": return (0.5f, 0.5f);
                case "rock": return (0.55f, 0.45f);
                case "log_bench": return (0.75f, 0.35f);
                case "mushroom": return (0.3f, 0.3f);
                case "torch": return (0.25f, 0.25f);
                case SpecialItems.Totem: return (0.45f, 0.45f);
                case SpecialItems.MoonLantern: return (0.35f, 0.35f);
                default: return (0.45f, 0.45f);
            }
        }

        /// <summary>두 아이템의 네모난 자리가 겹치는지 (돌린 각도까지 고려, 분리축 검사)</summary>
        public static bool Overlaps(string a, float ax, float az, float arot, string b, float bx, float bz, float brot)
        {
            var (ahx, ahz) = Footprint(a);
            var (bhx, bhz) = Footprint(b);
            // Unity의 Y축 회전(도) → 2D (x, z) 축
            double ra = arot * Math.PI / 180.0, rb = brot * Math.PI / 180.0;
            // 로컬 x축 = (cos, -sin), 로컬 z축 = (sin, cos)
            float[] axes =
            {
                (float)Math.Cos(ra), (float)-Math.Sin(ra), (float)Math.Sin(ra), (float)Math.Cos(ra),
                (float)Math.Cos(rb), (float)-Math.Sin(rb), (float)Math.Sin(rb), (float)Math.Cos(rb),
            };
            float dx = bx - ax, dz = bz - az;
            for (int i = 0; i < 4; i++)
            {
                float nx = axes[i * 2], nz = axes[i * 2 + 1];
                float projA = ahx * Math.Abs(axes[0] * nx + axes[1] * nz) + ahz * Math.Abs(axes[2] * nx + axes[3] * nz);
                float projB = bhx * Math.Abs(axes[4] * nx + axes[5] * nz) + bhz * Math.Abs(axes[6] * nx + axes[7] * nz);
                float dist = Math.Abs(dx * nx + dz * nz);
                if (dist >= projA + projB - 1e-3f) return false; // 이 축에서 떨어져 있으면 안 겹침
            }
            return true;
        }

        /// <summary>(x, z)에 rotY로 itemId를 놓아도 다른 물건과 겹치지 않는지. ignore는 지금 옮기는/돌리는 물건.</summary>
        public static bool IsSpotFree(WorldSave world, string itemId, float x, float z, float rotY, Placement ignore = null)
        {
            if (world == null) return false;
            foreach (var p in world.placements)
            {
                if (p == ignore) continue;
                if (Overlaps(itemId, x, z, rotY, p.itemId, p.x, p.z, p.rotY)) return false;
            }
            return true;
        }

        public static bool InsideIsland(float x, float z, float margin = 0.5f) => x * x + z * z <= (IslandRadius - margin) * (IslandRadius - margin);

        public static bool TryPlace(PlayerData data, string worldId, string itemId, float x, float z, float rotY, out Placement placement)
        {
            placement = null;
            var world = data.GetWorld(worldId);
            if (world == null) return false;
            if (!IsSpotFree(world, itemId, x, z, rotY)) return false;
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
                if (IsSpotFree(world, p.itemId, p.x, p.z, p.rotY)) { world.placements.Add(p); continue; }
                fixedCount++;
                if (FindFreeSpotNear(world, p.itemId, p.x, p.z, p.rotY, out float nx, out float nz)) { p.x = nx; p.z = nz; world.placements.Add(p); }
                else Inventory.Add(data.items, p.itemId, 1);
            }
            return fixedCount;
        }

        /// <summary>(x, z) 둘레를 점점 넓게 돌며 0.5칸 단위 빈자리 찾기</summary>
        public static bool FindFreeSpotNear(WorldSave world, string itemId, float x, float z, float rotY, out float fx, out float fz)
        {
            for (float r = 0.5f; r <= 8f; r += 0.5f)
            {
                int steps = Math.Max(8, (int)(r * 8));
                for (int i = 0; i < steps; i++)
                {
                    double a = i * Math.PI * 2 / steps;
                    float cx = (float)Math.Round((x + Math.Cos(a) * r) * 2) / 2f, cz = (float)Math.Round((z + Math.Sin(a) * r) * 2) / 2f;
                    if (!InsideIsland(cx, cz)) continue;
                    if (IsSpotFree(world, itemId, cx, cz, rotY)) { fx = cx; fz = cz; return true; }
                }
            }
            fx = fz = 0;
            return false;
        }
    }
}
