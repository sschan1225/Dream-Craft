using UnityEngine;

namespace DreamCraft.Platform
{
    /// <summary>잠금 중 허용 앱 열기: 전화, 문자, 알람</summary>
    public static class AllowedApps
    {
        public static void OpenPhone() => Application.OpenURL("tel:");

        public static void OpenMessages() => Application.OpenURL("sms:");

        public static void OpenAlarm()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SHOW_ALARMS"))
                {
                    intent.Call<AndroidJavaObject>("addFlags", 0x10000000); // FLAG_ACTIVITY_NEW_TASK
                    activity.Call("startActivity", intent);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[DreamCraft] 알람 앱 열기 실패: " + e.Message); }
#elif UNITY_IOS && !UNITY_EDITOR
            // iOS는 시계 앱을 여는 공식 방법이 없어요. 비공식 URL을 시도합니다.
            Application.OpenURL("clock-alarm://");
#else
            Debug.Log("[DreamCraft] (에디터) 알람 앱 열기");
#endif
        }
    }
}
