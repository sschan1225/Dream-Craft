using System;
using UnityEngine;

namespace DreamCraft.Platform
{
    /// <summary>
    /// 폰 잠금 기능 인터페이스.
    /// - 베타 1단계: SimulatedLockService (앱 안의 잠금 화면만 보여줌, 어디서나 실행 가능)
    /// - 다음 단계: iOS Screen Time(FamilyControls) / Android 오버레이 네이티브 플러그인
    ///   (NativePlugins 폴더 참고, Player Settings에 DREAMCRAFT_NATIVE_LOCK 정의 시 사용)
    /// </summary>
    public interface ILockService
    {
        string Name { get; }
        /// <summary>시스템 수준 잠금인지 (false면 앱 안에서만 잠금)</summary>
        bool IsSystemLevel { get; }
        void BeginLock(DateTime endLocal);
        void EndLock();
    }

    public class SimulatedLockService : ILockService
    {
        public string Name => "앱 안 잠금 (시뮬레이션)";
        public bool IsSystemLevel => false;
        public void BeginLock(DateTime endLocal) { Debug.Log($"[DreamCraft] 잠금 시작 → {endLocal:HH:mm}까지"); }
        public void EndLock() { Debug.Log("[DreamCraft] 잠금 해제"); }
    }

    public static class LockServiceFactory
    {
        public static ILockService Create()
        {
#if DREAMCRAFT_NATIVE_LOCK && UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidOverlayLockService();
#elif DREAMCRAFT_NATIVE_LOCK && UNITY_IOS && !UNITY_EDITOR
            return new IOSScreenTimeLockService();
#else
            return new SimulatedLockService();
#endif
        }
    }

#if DREAMCRAFT_NATIVE_LOCK && UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>NativePlugins/Android 의 DreamCraftLock.java 와 연결</summary>
    public class AndroidOverlayLockService : ILockService
    {
        private const string PluginClass = "com.dreamcraft.lock.DreamCraftLock";
        public string Name => "Android 오버레이 잠금";
        public bool IsSystemLevel => true;

        private static AndroidJavaObject Activity =>
            new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");

        public void BeginLock(DateTime endLocal)
        {
            long endUtcMillis = new DateTimeOffset(endLocal).ToUnixTimeMilliseconds();
            using (var plugin = new AndroidJavaClass(PluginClass))
                plugin.CallStatic("startLock", Activity, endUtcMillis);
        }

        public void EndLock()
        {
            using (var plugin = new AndroidJavaClass(PluginClass))
                plugin.CallStatic("stopLock", Activity);
        }
    }
#endif

#if DREAMCRAFT_NATIVE_LOCK && UNITY_IOS && !UNITY_EDITOR
    /// <summary>NativePlugins/iOS 의 DreamCraftLock.swift 와 연결 (유료 Apple 개발자 계정 + Family Controls 권한 필요)</summary>
    public class IOSScreenTimeLockService : ILockService
    {
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void DreamCraftLock_Start(double endUnixSeconds);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void DreamCraftLock_Stop();

        public string Name => "iOS 스크린타임 잠금";
        public bool IsSystemLevel => true;
        public void BeginLock(DateTime endLocal) => DreamCraftLock_Start(new DateTimeOffset(endLocal).ToUnixTimeSeconds());
        public void EndLock() => DreamCraftLock_Stop();
    }
#endif
}
