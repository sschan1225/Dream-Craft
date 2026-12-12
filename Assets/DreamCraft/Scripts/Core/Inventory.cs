using System.Collections.Generic;

namespace DreamCraft.Core
{
    /// <summary>List&lt;CountEntry&gt;를 딕셔너리처럼 다루는 도우미.</summary>
    public static class Inventory
    {
        public static int Get(List<CountEntry> list, string id)
        {
            foreach (var e in list) if (e.id == id) return e.count;
            return 0;
        }

        public static void Add(List<CountEntry> list, string id, int amount)
        {
            if (amount == 0) return;
            foreach (var e in list)
            {
                if (e.id == id)
                {
                    e.count += amount;
                    if (e.count <= 0) list.Remove(e);
                    return;
                }
            }
            if (amount > 0) list.Add(new CountEntry { id = id, count = amount });
        }

        public static bool TryRemove(List<CountEntry> list, string id, int amount)
        {
            if (Get(list, id) < amount) return false;
            Add(list, id, -amount);
            return true;
        }
    }
}
