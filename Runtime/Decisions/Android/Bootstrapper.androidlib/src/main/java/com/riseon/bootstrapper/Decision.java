package com.riseon.bootstrapper;

import android.app.Activity;
import android.app.AlertDialog;

public final class Decision {
    public interface Callback { void picked(int index); void failed(); }
    private static AlertDialog dialog;
    private static Callback owner;
    public static void show(Activity activity, String title, String message, String[] choices, Callback callback) {
        if (activity == null) { callback.failed(); return; }
        activity.runOnUiThread(() -> {
            if (dialog != null || choices.length == 0 || choices.length > 3) { callback.failed(); return; }
            try {
                owner = callback;
                AlertDialog.Builder builder = new AlertDialog.Builder(activity).setTitle(title).setMessage(message).setCancelable(false);
                builder.setPositiveButton(choices[0], (view, which) -> finish(callback, 0));
                if (choices.length > 1) builder.setNegativeButton(choices[1], (view, which) -> finish(callback, 1));
                if (choices.length > 2) builder.setNeutralButton(choices[2], (view, which) -> finish(callback, 2));
                dialog = builder.create(); dialog.setCanceledOnTouchOutside(false); dialog.show();
            } catch (RuntimeException error) { dialog = null; owner = null; callback.failed(); }
        });
    }
    private static void finish(Callback callback, int index) {
        if (owner != callback) return;
        AlertDialog current = dialog;
        current.setOnDismissListener(view -> {
            if (owner != callback) return;
            dialog = null; owner = null; callback.picked(index);
        });
        current.dismiss();
    }
    public static void dismiss(Activity activity, Callback callback) {
        if (activity == null) return;
        activity.runOnUiThread(() -> {
            if (owner == callback) { if (dialog != null) dialog.dismiss(); dialog = null; owner = null; }
        });
    }
}
