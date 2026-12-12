namespace DreamCraft.Core
{
    /// <summary>월드에 아이템을 배치/회수하는 규칙 (인벤토리와 연동).</summary>
    public static class WorldEditor
    {
        public static bool TryPlace(PlayerData data, string worldId, string itemId, float x, float z, float rotY, out Placement placement)
        {
            placement = null;
            var world = data.GetWorld(worldId);
            if (world == null) return false;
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
    }
}
