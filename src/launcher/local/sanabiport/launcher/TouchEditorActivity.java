package local.sanabiport.launcher;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.content.DialogInterface;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.os.Bundle;
import android.util.Log;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.WindowInsets;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.io.File;
import java.io.IOException;

/** Move, resize and hide the touch buttons of the game, on the whole screen as in the game. */
public final class TouchEditorActivity extends Activity {
    private ControlSettings set;
    private Board board;
    private TextView info;
    private Button hide;
    private String chosen;
    private boolean changed;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        File d = getExternalFilesDir(null);
        if (d == null) { finish(); return; }
        set = new ControlSettings(d);
        FrameLayout all = new FrameLayout(this);
        board = new Board(this);
        all.addView(board, new FrameLayout.LayoutParams(-1, -1));
        LinearLayout tools = new LinearLayout(this);
        tools.setOrientation(LinearLayout.VERTICAL);
        tools.setGravity(Gravity.CENTER_HORIZONTAL);
        info = new TextView(this);
        info.setTextColor(Color.WHITE); info.setTextSize(14); info.setGravity(Gravity.CENTER); info.setPadding(0, 0, 0, dp(6));
        tools.addView(info);
        LinearLayout one = new LinearLayout(this), two = new LinearLayout(this);
        add(one, "Smaller", new Runnable() { @Override public void run() { size(1 / 1.1f); } });
        add(one, "Bigger", new Runnable() { @Override public void run() { size(1.1f); } });
        hide = add(one, "Hide", new Runnable() { @Override public void run() { hide(); } });
        add(two, "Fainter", new Runnable() { @Override public void run() { alpha(-10); } });
        add(two, "Stronger", new Runnable() { @Override public void run() { alpha(10); } });
        add(two, "Reset all", new Runnable() { @Override public void run() { reset(); } });
        add(two, "Done", new Runnable() { @Override public void run() { if (store()) finish(); } });
        tools.addView(one); tools.addView(two);
        all.addView(tools, new FrameLayout.LayoutParams(-2, -2, Gravity.CENTER));
        setContentView(all);
        tell();
    }

    @Override public void onWindowFocusChanged(boolean on) {
        super.onWindowFocusChanged(on);
        // the same area as the game: without the bars of Android
        if (on) getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
    }

    @Override protected void onPause() { store(); super.onPause(); }

    private boolean store() {
        if (!changed || set == null) return true;
        try { set.save(); changed = false; return true; }
        catch (IOException e) { Log.e(LauncherActivity.TAG, "controls", e); if (!isFinishing()) new AlertDialog.Builder(this).setMessage("The buttons could not be saved. Check that your phone has free space.").setPositiveButton("OK", null).show(); return false; }
    }

    private void tell() {
        ControlSettings.Place p = chosen == null ? null : set.place(chosen);
        info.setText(p == null ? "Drag a button or a stick to move it. Tap one to change only that one.\nNo button chosen: Fainter and Stronger change all.   All: " + set.alpha + "%" : ControlSettings.title(chosen) + (p.hidden ? (chosen.equals("HOOK") || chosen.equals("MOVE") ? " is not drawn, but works" : " is hidden in the game") : "") + "   Strength " + set.strength(p) + "%");
        hide.setText(p != null && p.hidden ? "Show" : "Hide");
        board.invalidate();
    }

    private void size(float f) {
        if (chosen == null) return;
        ControlSettings.Place p = set.place(chosen);
        p.r = Math.max(.035f, Math.min(.19f, p.r * f));
        board.keepInside(p); set.put(chosen, p); changed = true; tell();
    }

    private void hide() {
        if (chosen == null) return;
        // without MENU there is no way to the menu by touch
        if (chosen.equals("MENU")) { info.setText("MENU cannot be hidden: you need it to reach the menu."); return; }
        ControlSettings.Place p = set.place(chosen);
        p.hidden = !p.hidden; set.put(chosen, p); changed = true; tell();
    }

    /** The chosen button alone, or all when none is chosen. */
    private void alpha(int by) {
        if (chosen != null) { ControlSettings.Place p = set.place(chosen); p.alpha = Math.max(20, Math.min(100, set.strength(p) + by)); set.put(chosen, p); }
        else { set.alpha = Math.max(20, Math.min(100, set.alpha + by)); for (String l : ControlSettings.LABELS) { ControlSettings.Place p = set.place(l); p.alpha = 0; set.put(l, p); } }
        changed = true; tell();
    }

    private void reset() {
        new AlertDialog.Builder(this).setMessage("Put all touch buttons back to normal?").setPositiveButton("Reset", new DialogInterface.OnClickListener() { @Override public void onClick(DialogInterface d, int w) { set.reset(); chosen = null; changed = true; tell(); } }).setNegativeButton("Cancel", null).show();
    }

    private Button add(LinearLayout row, String s, final Runnable r) {
        Button b = new Button(this);
        b.setText(s); b.setAllCaps(false); b.setTextSize(14); b.setTextColor(Color.WHITE); b.setBackgroundTintList(android.content.res.ColorStateList.valueOf(s.equals("Done") ? 0xFFB3261E : 0xFF2A2E33));
        b.setOnClickListener(new View.OnClickListener() { @Override public void onClick(View v) { r.run(); } });
        row.addView(b, new LinearLayout.LayoutParams(dp(92), dp(48)));
        return b;
    }

    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }

    /** Draws the buttons like PortHud does in the game. */
    private final class Board extends View {
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private int left, right;
        private String held;
        private float dx, dy;

        Board(Context c) { super(c); }

        @Override public WindowInsets onApplyWindowInsets(WindowInsets i) {
            // Unity's safe area: the screen without the camera hole
            android.view.DisplayCutout c = i.getDisplayCutout();
            left = c == null ? 0 : c.getSafeInsetLeft(); right = c == null ? 0 : c.getSafeInsetRight();
            invalidate();
            return super.onApplyWindowInsets(i);
        }

        private float h() { return Math.max(1, getHeight()); }
        private float cx(ControlSettings.Place p) { return p.right ? getWidth() - right - p.x * h() : left + p.x * h(); }
        private float cy(ControlSettings.Place p) { return h() - p.y * h(); }

        private void move(ControlSettings.Place p, float x, float y) {
            float r = p.r * h();
            x = Math.max(left + r, Math.min(getWidth() - right - r, x)); y = Math.max(r, Math.min(h() - r, y));
            p.right = x > (left + getWidth() - right) / 2f; // from the nearer edge, so it fits other screens too
            p.x = (p.right ? getWidth() - right - x : x - left) / h(); p.y = 1 - y / h();
        }
        void keepInside(ControlSettings.Place p) { move(p, cx(p), cy(p)); }

        @Override protected void onDraw(Canvas g) {
            g.drawColor(0xFF101114);
            float w = h() * 16 / 9;
            paint.setStyle(Paint.Style.FILL); paint.setColor(0xFF1C1F24); g.drawRect((getWidth() - w) / 2, 0, (getWidth() + w) / 2, h(), paint);
            paint.setTextAlign(Paint.Align.CENTER); paint.setTypeface(Typeface.DEFAULT_BOLD);
            for (String l : ControlSettings.LABELS) {
                if (!set.used(l)) continue;
                ControlSettings.Place p = set.place(l);
                float x = cx(p), y = cy(p), r = p.r * h(), a = p.hidden ? .25f : set.strength(p) / 100f;
                boolean on = l.equals(chosen), stick = l.equals("HOOK") || l.equals("MOVE"); int ring = on || l.equals("HOOK") ? 0x5CC9A6 : 0xFFFFFF;
                paint.setStrokeCap(Paint.Cap.ROUND); paint.setStrokeJoin(Paint.Join.ROUND);
                disc(g, x, y, r, on ? 0x5CC9A6 : 0x0A0D12, on ? .4f * a : (stick ? .22f : .42f) * a, ring, on ? a : .55f * a);
                float in = l.equals("HOOK") ? r * .6f : l.equals("MOVE") ? r * .42f : r;
                if (stick) disc(g, x, y, in, l.equals("MOVE") ? 0xFFFFFF : 0x0A0D12, l.equals("MOVE") ? .28f * a : .42f * a, ring, .8f * a);
                paint.setStyle(Paint.Style.STROKE); paint.setColor(Color.WHITE); paint.setAlpha(Math.round(242 * a));
                float[] lines = TouchIcons.of(l); float k = in * .56f / 16; paint.setStrokeWidth(Math.max(2, in * .032f));
                for (int i = 0; i < lines.length; i += 4) g.drawLine(x + lines[i] * k, y + lines[i + 1] * k, x + lines[i + 2] * k, y + lines[i + 3] * k, paint);
                if (p.hidden) { paint.setStrokeWidth(r * .08f); paint.setAlpha(150); g.drawLine(x - r * .7f, y + r * .7f, x + r * .7f, y - r * .7f, paint); }
            }
        }

        private void disc(Canvas g, float x, float y, float r, int fill, float a, int ring, float b) {
            paint.setStyle(Paint.Style.FILL); paint.setColor(fill); paint.setAlpha(Math.round(255 * a)); g.drawCircle(x, y, r, paint);
            float w = Math.max(1.5f, r * .02f); paint.setStyle(Paint.Style.STROKE); paint.setStrokeWidth(w); paint.setColor(ring); paint.setAlpha(Math.round(255 * b)); g.drawCircle(x, y, r - w, paint);
        }

        @Override public boolean onTouchEvent(MotionEvent e) {
            switch (e.getActionMasked()) {
                case MotionEvent.ACTION_DOWN: {
                    held = null; float best = 1.2f;
                    for (String l : ControlSettings.LABELS) { if (!set.used(l)) continue; ControlSettings.Place p = set.place(l); float d = (float) Math.hypot(e.getX() - cx(p), e.getY() - cy(p)) / (p.r * h()); if (d < best) { best = d; held = l; dx = cx(p) - e.getX(); dy = cy(p) - e.getY(); } }
                    chosen = held; tell();
                    return true;
                }
                case MotionEvent.ACTION_MOVE:
                    if (held != null) { ControlSettings.Place p = set.place(held); move(p, e.getX() + dx, e.getY() + dy); set.put(held, p); changed = true; invalidate(); }
                    return true;
                default: held = null; return true;
            }
        }
    }
}
