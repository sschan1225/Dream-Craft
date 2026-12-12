using System;
using System.Collections.Generic;

namespace DreamCraft.Platform
{
    /// <summary>유료 아이템 결제. 나중에 Unity IAP(App Store/Google Play)로 바꿔 끼우면 돼요.</summary>
    public interface IPurchaseService
    {
        /// <summary>가격 표시용 문자열 (스토어 연결 전엔 임시 값)</summary>
        string PriceText(string itemId);
        /// <summary>결제 시도. done(성공 여부, 안내 문구)</summary>
        void Buy(string itemId, Action<bool, string> done);
    }

    public static class PurchaseServices
    {
        public static IPurchaseService Create()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return new TestPurchaseService();
#else
            return new NotReadyPurchaseService();
#endif
        }

        internal static readonly Dictionary<string, string> Prices = new Dictionary<string, string>
        {
            { "totem", "₩2,500" },
        };
    }

    /// <summary>테스트용: 결제 없이 바로 지급</summary>
    public class TestPurchaseService : IPurchaseService
    {
        public string PriceText(string itemId) => PurchaseServices.Prices.TryGetValue(itemId, out var p) ? p : "";
        public void Buy(string itemId, Action<bool, string> done) => done(true, "(테스트) 결제 없이 받았어요. 가방에서 섬에 놓아보세요");
    }

    /// <summary>출시 빌드에서 스토어 연결 전: 구매 불가 안내</summary>
    public class NotReadyPurchaseService : IPurchaseService
    {
        public string PriceText(string itemId) => PurchaseServices.Prices.TryGetValue(itemId, out var p) ? p : "";
        public void Buy(string itemId, Action<bool, string> done) => done(false, "결제는 곧 열려요");
    }
}
