package com.dreamcraft.lock;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.Service;
import android.app.usage.UsageEvents;
import android.app.usage.UsageStatsManager;
import android.content.Context;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.PixelFormat;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.provider.AlarmClock;
import android.provider.Telephony;
import android.telecom.TelecomManager;
import android.view.Gravity;
import android.view.View;
import android.view.WindowManager;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;

import java.util.HashSet;
import java.util.Locale;
import java.util.Set;

/**
 * 잠금 중 화면 전체를 덮는 오버레이.
 * 전화/문자/알람 버튼으로 해당 앱을 열 수 있고, 그 외 앱이 앞에 오면 다시 덮어요.
 * (초안: 실제 기기에서 확인 필요)
 */
public class LockOverlayService extends Service {
    public static final String EXTRA_END = "end_utc_millis";
    private static final String CHANNEL = "dreamcraft_lock";

    private WindowManager wm;
    private View overlay;
    private TextView remainText;
    private long endMillis;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Set<String> allowedPackages = new HashSet<>();

    @Override public IBinder onBind(Intent intent) { return null; }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        endMillis = intent != null ? intent.getLongExtra(EXTRA_END, 0) : 0;
        startForeground(1, buildNotification());
        collectAllowedPackages();
        wm = (WindowManager) getSystemService(WINDOW_SERVICE);
        showOverlay();
        handler.post(tick);
        return START_STICKY;
    }

    private final Runnable tick = new Runnable() {
        @Override public void run() {
            long left = endMillis - System.currentTimeMillis();
            if (left <= 0) { stopSelf(); return; }
            if (remainText != null) {
                long s = left / 1000;
                remainText.setText(String.format(Locale.US, "%d:%02d:%02d", s / 3600, (s / 60) % 60, s % 60));
            }
            // 허용되지 않은 앱이 앞에 있으면 다시 덮기
            String fg = foregroundPackage();
            if (overlay != null && overlay.getVisibility() != View.VISIBLE && fg != null && !allowedPackages.contains(fg)) {
                overlay.setVisibility(View.VISIBLE);
            }
            handler.postDelayed(this, 1000);
        }
    };

    private void collectAllowedPackages() {
        allowedPackages.clear();
        allowedPackages.add(getPackageName());
        TelecomManager tm = (TelecomManager) getSystemService(Context.TELECOM_SERVICE);
        if (tm != null && tm.getDefaultDialerPackage() != null) allowedPackages.add(tm.getDefaultDialerPackage());
        String sms = Telephony.Sms.getDefaultSmsPackage(this);
        if (sms != null) allowedPackages.add(sms);
        // 시계 앱은 제조사마다 달라서 대표적인 것들을 넣어둠
        allowedPackages.add("com.google.android.deskclock");
        allowedPackages.add("com.sec.android.app.clockpackage");
        allowedPackages.add("com.android.deskclock");
    }

    private String foregroundPackage() {
        UsageStatsManager usm = (UsageStatsManager) getSystemService(Context.USAGE_STATS_SERVICE);
        if (usm == null) return null;
        long now = System.currentTimeMillis();
        UsageEvents events = usm.queryEvents(now - 10_000, now);
        UsageEvents.Event e = new UsageEvents.Event();
        String last = null;
        while (events.hasNextEvent()) {
            events.getNextEvent(e);
            if (e.getEventType() == UsageEvents.Event.ACTIVITY_RESUMED) last = e.getPackageName();
        }
        return last;
    }

    private void showOverlay() {
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setGravity(Gravity.CENTER);
        root.setBackgroundColor(Color.rgb(18, 23, 51));

        TextView title = new TextView(this);
        title.setText("잠금 중");
        title.setTextColor(Color.WHITE);
        title.setTextSize(28);
        root.addView(title);

        remainText = new TextView(this);
        remainText.setTextColor(Color.WHITE);
        remainText.setTextSize(48);
        root.addView(remainText);

        root.addView(button("전화", () -> launch(new Intent(Intent.ACTION_DIAL))));
        root.addView(button("문자", () -> launch(new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_APP_MESSAGING))));
        root.addView(button("알람", () -> launch(new Intent(AlarmClock.ACTION_SHOW_ALARMS))));
        root.addView(button("앱으로 돌아가기 (포기는 앱에서)", () -> {
            Intent i = getPackageManager().getLaunchIntentForPackage(getPackageName());
            if (i != null) launch(i);
        }));

        WindowManager.LayoutParams lp = new WindowManager.LayoutParams(
                WindowManager.LayoutParams.MATCH_PARENT,
                WindowManager.LayoutParams.MATCH_PARENT,
                WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
                WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN,
                PixelFormat.OPAQUE);
        overlay = root;
        wm.addView(overlay, lp);
    }

    private Button button(String label, Runnable action) {
        Button b = new Button(this);
        b.setText(label);
        b.setOnClickListener(v -> action.run());
        return b;
    }

    /** 허용 앱을 열 때는 오버레이를 잠깐 숨김. 다른 앱으로 가면 tick에서 다시 보여줌. */
    private void launch(Intent intent) {
        intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        try {
            startActivity(intent);
            overlay.setVisibility(View.GONE);
        } catch (Exception ignored) { }
    }

    private Notification buildNotification() {
        NotificationManager nm = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
        nm.createNotificationChannel(new NotificationChannel(CHANNEL, "수면 잠금", NotificationManager.IMPORTANCE_LOW));
        return new Notification.Builder(this, CHANNEL)
                .setContentTitle("Dream Craft 잠금 중")
                .setContentText("끝까지 지키면 재료를 받아요")
                .setSmallIcon(android.R.drawable.ic_lock_idle_lock)
                .setOngoing(true)
                .build();
    }

    @Override
    public void onDestroy() {
        handler.removeCallbacksAndMessages(null);
        if (overlay != null && wm != null) wm.removeView(overlay);
        overlay = null;
        super.onDestroy();
    }
}
