package local.sanabiport.launcher;

import java.io.BufferedReader;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStreamReader;
import java.util.Locale;
import java.util.Map;
import java.util.TreeMap;

/** The player's own gamepad buttons and touch buttons. Written to controls.ini, which PortControls.cs reads when the game starts. Plain Java, so it can be tested on a PC. */
final class ControlSettings {
    /** Gameplay actions: id in the game, name, and the buttons of the game's three layouts (OptionsMenu "controller layout": normal, alternative, east). */
    static final class Action {
        final int id; final String name; final int[][] normal;
        Action(int id, String name, int[] a, int[] b, int[] c) { this.id = id; this.name = name; normal = new int[][] {a, b, c}; }
    }
    private static int[] n(int... i) { return i; }
    static final Action[] ACTIONS = {
        new Action(1, "Jump, reel in", n(4), n(4), n(4)),
        new Action(2, "Hook, gun (DLC)", n(13), n(13), n(13)),
        new Action(3, "Dash, burst (DLC)", n(11), n(11), n(11)),
        new Action(4, "Interact, sword (DLC)", n(7), n(7), n(7)),
        new Action(5, "Special action, heal (DLC)", n(8), n(8), n(8)),
        new Action(6, "Reports", n(14), n(14), n(14)),
        new Action(7, "Menu", n(15), n(15), n(15)),
    };
    static final int[] BUTTONS = {4, 5, 7, 8, 10, 11, 12, 13, 14, 15, 17, 18, 19, 20, 21, 22};
    private static final String[] NAMES = {"A", "B", "X", "Y", "L1", "L2", "R1", "R2", "Back / View", "Start / Menu", "L3 (left stick)", "R3 (right stick)", "Cross up", "Cross right", "Cross down", "Cross left"};
    static String button(int b) { for (int i = 0; i < BUTTONS.length; i++) if (BUTTONS[i] == b) return NAMES[i]; return "?"; }

    /** A touch button in gameplay, as PortTouch.Layout places it: distance from an edge, height and radius in heights of the screen. */
    static final class Place {
        boolean right, hidden; float x, y, r;
        /** Own strength in percent, 0 = as all buttons. */
        int alpha;
        Place(boolean right, float x, float y, float r, boolean hidden) { this.right = right; this.x = x; this.y = y; this.r = r; this.hidden = hidden; }
        Place copy() { Place p = new Place(right, x, y, r, hidden); p.alpha = alpha; return p; }
        boolean same(Place p) { return right == p.right && hidden == p.hidden && alpha == p.alpha && Math.abs(x - p.x) < 5e-4 && Math.abs(y - p.y) < 5e-4 && Math.abs(r - p.r) < 5e-4; }
    }
    /** The same table as Pads in PortInput.cs. */
    static final String[] LABELS = {"JUMP", "DASH", "E", "F", "SLOW", "JUMP2", "MENU", "TAB", "HOOK", "MOVE"};
    private static final Place[] PLACES = {new Place(true, .20f, .20f, .11f, false), new Place(true, .45f, .15f, .085f, false), new Place(true, .16f, .45f, .08f, false), new Place(true, .16f, .65f, .065f, false),
        new Place(true, .38f, .36f, .07f, false), new Place(false, .80f, .14f, .085f, false), new Place(true, .12f, .91f, .065f, false), new Place(false, .12f, .91f, .065f, false),
        new Place(true, .52f, .42f, .13f, false), new Place(false, .30f, .30f, .12f, false)};
    /** What stands on the button in the game. */
    static String title(String label) { return label.equals("JUMP2") ? "JUMP" : label.equals("SLOW") ? "GUN (DLC only)" : label.equals("E") ? "USE" : label.equals("F") ? "SPECIAL" : label.equals("TAB") ? "REPORTS" : label.equals("HOOK") ? "HOOK STICK" : label.equals("MOVE") ? "WALKING STICK" : label; }
    /** 0 aim and lift (normal), 1 flick, 2 tap the place itself. */
    int way() { String h = hook.get("hook"); return h == null ? 0 : h.equals("flick") ? 1 : 2; }
    void way(int i) { if (i == way()) return; for (String k : new String[] {"hook", "aim", "fire", "slow"}) hook.remove(k); if (i > 0) hook.put("hook", i == 1 ? "flick" : "tap"); }
    /** Whether the game has this button with the chosen way to hook. */
    boolean used(String label) { return label.equals("SLOW") ? way() == 2 : !label.equals("HOOK") || way() != 2; }
    /** The size of a stick has its own line (stick, move), which the game also reads. */
    private static String size(String label) { return label.equals("HOOK") ? "stick" : label.equals("MOVE") ? "move" : null; }
    private static float part(String label) { return label.equals("MOVE") ? 1.2f : 1; }
    static Place normal(String label) { for (int i = 0; i < LABELS.length; i++) if (LABELS[i].equals(label)) return PLACES[i].copy(); return null; }

    final Map<Integer, Integer> pad = new TreeMap<>();
    final Map<String, Place> touch = new TreeMap<>();
    int alpha = 100;
    /** Hook stick: hook (lift, flick or tap), stick, aim, fire, slow, move, as PortControls.cs reads them. Only what differs from normal. */
    final Map<String, String> hook = new TreeMap<>();
    private final File file;

    ControlSettings(File filesDir) {
        file = new File(filesDir, "controls.ini");
        try (BufferedReader r = new BufferedReader(new InputStreamReader(new FileInputStream(file), "UTF-8"))) {
            for (String s; (s = r.readLine()) != null; ) {
                int at = s.indexOf('=');
                if (at > 0) try { set(s.substring(0, at).trim(), s.substring(at + 1).trim()); } catch (RuntimeException e) { /* not a line of this app */ }
            }
        } catch (IOException e) { /* normal controls */ }
    }

    private void set(String key, String v) {
        if (key.equals("alpha")) { int a = Integer.parseInt(v); if (a >= 10 && a <= 100) alpha = a; }
        else if (key.equals("hook")) { if (v.equals("tap") || v.equals("flick")) hook.put(key, v); }
        else if (key.equals("stick") || key.equals("aim") || key.equals("fire")) { float f = Float.parseFloat(v); if (f >= .05f && f <= 1) hook.put(key, v); }
        else if (key.equals("slow") || key.equals("move")) { float f = Float.parseFloat(v); if (f >= 0 && f <= 1) hook.put(key, v); }
        else if (key.startsWith("pad.")) {
            int a = Integer.parseInt(key.substring(4)), b = Integer.parseInt(v);
            for (Action x : ACTIONS) if (x.id == a && !button(b).equals("?")) pad.put(a, b);
        } else if (key.startsWith("touch.") && normal(key.substring(6)) != null) {
            String[] p = v.split(",");
            if (p.length < 5 || p.length > 6 || !p[0].equals("L") && !p[0].equals("R")) return;
            float x = Float.parseFloat(p[1]), y = Float.parseFloat(p[2]), r = Float.parseFloat(p[3]);
            if (x >= 0 && x <= 3 && y >= 0 && y <= 1 && r >= .03f && r <= .2f) {
                Place n = new Place(p[0].equals("R"), x, y, r, p[4].equals("1"));
                int a = p.length == 6 ? Integer.parseInt(p[5]) : 0;
                if (a >= 10 && a <= 100) n.alpha = a;
                touch.put(key.substring(6), n);
            }
        }
    }

    Place place(String label) {
        Place p = touch.get(label); p = p == null ? normal(label) : p.copy();
        String s = size(label) == null ? null : hook.get(size(label));
        if (s != null) p.r = Float.parseFloat(s) * part(label);
        return p;
    }

    int strength(Place p) { return p.alpha > 0 ? p.alpha : alpha; }

    /** Kept only when it differs, so a button the player never moved follows later versions. */
    void put(String label, Place p) {
        String s = size(label);
        if (s != null) { if (Math.abs(p.r - normal(label).r) < 5e-4) hook.remove(s); else hook.put(s, String.format(Locale.ROOT, "%.4f", p.r / part(label))); }
        if (p.same(normal(label))) touch.remove(label); else touch.put(label, p.copy());
    }
    void reset() { touch.clear(); hook.remove("stick"); hook.remove("move"); alpha = 100; }

    /** What the player sees for an action: the own button, or those of the game's layout. */
    String shown(Action a, int layout) {
        Integer own = pad.get(a.id);
        if (own != null) return button(own);
        StringBuilder s = new StringBuilder();
        for (int b : a.normal[layout < 0 || layout > 2 ? 0 : layout]) s.append(s.length() > 0 ? " or " : "").append(button(b));
        return s.toString();
    }

    /** Other actions on the same button, for a hint. The game itself shares buttons too, for example use and shoot. */
    String alsoOn(Action a, int layout) {
        Integer own = pad.get(a.id);
        if (own == null) return "";
        StringBuilder s = new StringBuilder();
        for (Action x : ACTIONS) {
            if (x == a) continue;
            Integer o = pad.get(x.id);
            boolean hit = false;
            if (o != null) hit = o.equals(own); else for (int b : x.normal[layout < 0 || layout > 2 ? 0 : layout]) hit |= b == own;
            if (hit) s.append(s.length() > 0 ? ", " : "").append(x.name);
        }
        return s.toString();
    }


    void save() throws IOException {
        if (pad.isEmpty() && touch.isEmpty() && hook.isEmpty() && alpha == 100) { if (file.exists() && !file.delete()) throw new IOException("cannot remove the file"); return; }
        File t = new File(file.getPath() + ".tmp");
        try (FileOutputStream o = new FileOutputStream(t)) { o.write(text().getBytes("UTF-8")); o.getFD().sync(); }
        if (!t.renameTo(file)) { file.delete(); if (!t.renameTo(file)) throw new IOException("cannot save the controls"); }
    }

    String text() {
        StringBuilder s = new StringBuilder("alpha=" + alpha + "\n");
        for (Map.Entry<String, String> e : hook.entrySet()) s.append(e.getKey()).append('=').append(e.getValue()).append('\n');
        for (Map.Entry<Integer, Integer> e : pad.entrySet()) s.append("pad.").append(e.getKey()).append('=').append(e.getValue()).append('\n');
        for (Map.Entry<String, Place> e : touch.entrySet()) { Place p = e.getValue(); s.append(String.format(Locale.ROOT, "touch.%s=%s,%.4f,%.4f,%.4f,%d,%d\n", e.getKey(), p.right ? "R" : "L", p.x, p.y, p.r, p.hidden ? 1 : 0, p.alpha)); }
        return s.toString();
    }
}
