package com.dreamcraft.lock;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;

/** Unity(C#)에서 부르는 진입점. AndroidOverlayLockService 참고. */
public final class DreamCraftLock {
    private DreamCraftLock() {}

    public static boolean hasOverlayPermission(Activity activity) {
        return Settings.canDrawOverlays(activity);
    }

    public static void openOverlayPermissionSettings(Activity activity) {
        Intent i = new Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                Uri.parse("package:" + activity.getPackageName()));
        activity.startActivity(i);
    }

    public static void openUsageAccessSettings(Activity activity) {
        activity.startActivity(new Intent(Settings.ACTION_USAGE_ACCESS_SETTINGS));
    }

    /** endUtcMillis 까지 잠금 */
    public static void startLock(Activity activity, long endUtcMillis) {
        if (!hasOverlayPermission(activity)) {
            openOverlayPermissionSettings(activity);
            return;
        }
        Intent i = new Intent(activity, LockOverlayService.class);
        i.putExtra(LockOverlayService.EXTRA_END, endUtcMillis);
        if (Build.VERSION.SDK_INT >= 26) activity.startForegroundService(i);
        else activity.startService(i);
    }

    public static void stopLock(Activity activity) {
        activity.stopService(new Intent(activity, LockOverlayService.class));
    }
}
