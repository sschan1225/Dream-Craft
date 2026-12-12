using System;
using System.Collections.Generic;

namespace DreamCraft.Core
{
    /// <summary>우편 한 통: 제목 + 내용 + 첨부(재료/아이템). 받으면 우편함에서 사라져요.</summary>
    [Serializable]
    public class MailItem
    {
        public string id = "";
        public string kind = "";       // "streak", "welcome" ...
        public string title = "";
        public string body = "";
        public string day = "";        // 도착한 날 (yyyy-MM-dd)
        public List<CountEntry> materials = new List<CountEntry>();
        public List<CountEntry> items = new List<CountEntry>();
    }

    public static class MailKinds
    {
        public const string Streak = "streak";
        public const string Welcome = "welcome";
    }

    /// <summary>우편함: 연속 보상, 환영 선물 등이 여기로 와요.</summary>
    public static class Mailbox
    {
        public static MailItem Send(PlayerData d, string kind, string title, string body, string day,
            List<CountEntry> materials = null, List<CountEntry> items = null)
        {
            var m = new MailItem
            {
                id = kind + ":" + day + ":" + d.mail.Count + ":" + d.mailSerial++,
                kind = kind, title = title, body = body, day = day,
                materials = materials ?? new List<CountEntry>(),
                items = items ?? new List<CountEntry>(),
            };
            d.mail.Insert(0, m); // 최신이 위로
            return m;
        }

        public static int Count(PlayerData d) => d.mail.Count;

        /// <summary>우편 하나 받기 (첨부를 보관함/가방에 넣고 지움)</summary>
        public static bool Claim(PlayerData d, string mailId)
        {
            int i = d.mail.FindIndex(m => m.id == mailId);
            if (i < 0) return false;
            var m = d.mail[i];
            foreach (var e in m.materials) Inventory.Add(d.materials, e.id, e.count);
            foreach (var e in m.items) Inventory.Add(d.items, e.id, e.count);
            d.mail.RemoveAt(i);
            return true;
        }

        public static int ClaimAll(PlayerData d)
        {
            int n = 0;
            while (d.mail.Count > 0 && Claim(d, d.mail[0].id)) n++;
            return n;
        }

        /// <summary>연속 보상이 있으면 우편으로 보내요 (3일째 재료, 7일째 영혼, 30일째 랜턴)</summary>
        public static void SendStreakReward(PlayerData d, int streak, string day)
        {
            var mats = RewardCalculator.StreakMaterials(streak, day);
            var items = RewardCalculator.StreakItems(streak);
            if (mats.Count == 0 && items.Count == 0) return;
            string what = items.Count > 0 ? "달빛 랜턴을" : Inventory.Get(mats, MaterialIds.Soul) > 0 ? "영혼을" : "재료를";
            Send(d, MailKinds.Streak, $"{streak}일 연속 보상",
                $"{streak}일 동안 잠금을 끝까지 지켰어요. {what} 보내드려요.", day, mats, items);
        }
    }
}
