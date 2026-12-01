// Brings Sigilbound back after an in-app update (owner report, build 299: the game stayed closed after
// the update installed). Android always closes an app while it updates itself, and nothing reopened it.
// Android sends MY_PACKAGE_REPLACED to the new version once it is installed; this receiver then:
//   1. posts a "Sigilbound updated: tap to open" notice (Android 10+ may block an app from opening itself
//      from the background, so the notice is the route that always works; needs POST_NOTIFICATIONS on 13+);
//   2. tries to open the game straight away (where Android allows it, the notice is cleared on start).
// Tester builds only: the manifest entry comes from Editor/AndroidUpdatePermission.cs, and the store build
// leaves this plugin out (BuildScript.UpdaterPlugins), like the rest of the in-app updater.
package com.sigilbound.updater;

import android.app.Activity;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.os.Build;

public final class SigilboundRelaunchReceiver extends BroadcastReceiver {
    static final String CHANNEL = "sb_update";
    static final int NOTICE_ID = 4711;

    @Override
    public void onReceive(Context ctx, Intent intent) {
        if (intent == null || !Intent.ACTION_MY_PACKAGE_REPLACED.equals(intent.getAction())) return;
        Intent launch = ctx.getPackageManager().getLaunchIntentForPackage(ctx.getPackageName());
        if (launch == null) return;
        launch.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        try { postNotice(ctx, launch); } catch (Throwable t) { }
        try { ctx.startActivity(launch); } catch (Throwable t) { }
    }

    static void postNotice(Context ctx, Intent launch) {
        NotificationManager nm = (NotificationManager) ctx.getSystemService(Context.NOTIFICATION_SERVICE);
        if (nm == null) return;
        int flags = PendingIntent.FLAG_UPDATE_CURRENT | (Build.VERSION.SDK_INT >= 23 ? PendingIntent.FLAG_IMMUTABLE : 0);
        PendingIntent open = PendingIntent.getActivity(ctx, 0, launch, flags);
        Notification.Builder b;
        if (Build.VERSION.SDK_INT >= 26) {
            NotificationChannel ch = new NotificationChannel(CHANNEL, "Updates", NotificationManager.IMPORTANCE_HIGH);
            ch.setDescription("Tells you when an update has installed");
            nm.createNotificationChannel(ch);
            b = new Notification.Builder(ctx, CHANNEL);
        } else {
            b = new Notification.Builder(ctx);
        }
        b.setSmallIcon(ctx.getApplicationInfo().icon)
         .setContentTitle("Sigilbound updated")
         .setContentText("Tap to open the new version")
         .setContentIntent(open)
         .setAutoCancel(true);
        nm.notify(NOTICE_ID, b.build());
    }

    // Called by the game when it starts (Client/Updater.cs): the notice is no longer needed.
    public static void clearNotice(Activity activity) {
        try {
            NotificationManager nm = (NotificationManager) activity.getSystemService(Context.NOTIFICATION_SERVICE);
            if (nm != null) nm.cancel(NOTICE_ID);
        } catch (Throwable t) { }
    }
}
