using System;

namespace DreamCraft.Platform
{
    /// <summary>
    /// 게임에서 쓰는 "현재 시각". 테스트용으로 시간을 앞으로 감을 수 있어요(디버그 패널).
    /// 실제 출시 빌드에서는 DebugOffset이 항상 0입니다.
    /// </summary>
    public static class GameClock
    {
        public static TimeSpan DebugOffset = TimeSpan.Zero;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => DebugOffset = TimeSpan.Zero;
        public static DateTime Now => DateTime.Now + DebugOffset;
    }
}
