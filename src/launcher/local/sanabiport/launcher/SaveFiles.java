package local.sanabiport.launcher;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;
import java.util.zip.ZipOutputStream;

/**
 * Save games out of and into the app, as one zip file. The PC game writes the same files, so a zip of them works too.
 * The game keeps them side by side in its folder: kind + level or part + ".data" (StandaloneFileWrapper). Plain Java, so it can be tested on a PC.
 */
final class SaveFiles {
    static final class NotASave extends IOException { private static final long serialVersionUID = 1; NotASave() { super("no SANABI saves in it"); } }

    /** The only names the game itself writes. */
    private static final Pattern NAME = Pattern.compile("(?:^|/)((?:BranchData|ChapterOpenData|DifficultyInfo|PlayerInfo|Profile|SceneInfo|StatCacheData)[A-Za-z0-9_]{0,60}\\.data)$");
    private static final int MAX_FILE = 20 << 20, MAX_ALL = 200 << 20, MAX_FILES = 3000;

    private final File dir, before;

    SaveFiles(File filesDir) { dir = filesDir; before = new File(filesDir, "save.before-import"); }

    private static List<File> list(File d) {
        TreeMap<String, File> m = new TreeMap<>(); File[] all = d.listFiles();
        if (all != null) for (File f : all) if (f.isFile() && NAME.matcher(f.getName()).matches()) m.put(f.getName(), f);
        return new ArrayList<>(m.values());
    }
    private static boolean game(Iterable<String> names) { for (String s : names) if (s.startsWith("Profile")) return true; return false; }

    boolean any() { for (File f : list(dir)) if (f.getName().startsWith("Profile")) return true; return false; }
    boolean canUndo() { return before.isDirectory(); }

    void export(OutputStream out) throws IOException {
        try (ZipOutputStream z = new ZipOutputStream(out)) {
            for (File f : list(dir)) { ZipEntry e = new ZipEntry(f.getName()); e.setTime(f.lastModified()); z.putNextEntry(e); try (InputStream i = new FileInputStream(f)) { copy(i, z); } z.closeEntry(); }
        }
    }

    private static void copy(InputStream i, OutputStream o) throws IOException {
        byte[] b = new byte[1 << 16]; int all = 0;
        for (int n; (n = i.read(b)) > 0; ) { if ((all += n) > MAX_FILE) throw new IOException("file too large"); o.write(b, 0, n); }
    }

    /** Reads everything first, then changes the folder. The saves from before stay in save.before-import. Returns the number of files. */
    int read(InputStream in) throws IOException {
        Map<String, byte[]> got = new LinkedHashMap<>(); long all = 0;
        try (ZipInputStream z = new ZipInputStream(in)) {
            int seen = 0;
            for (ZipEntry e; (e = z.getNextEntry()) != null; ) {
                if (++seen > MAX_FILES) throw new NotASave();
                Matcher m = NAME.matcher(e.getName().replace('\\', '/')); if (e.isDirectory() || !m.find()) continue;
                ByteArrayOutputStream o = new ByteArrayOutputStream(); copy(z, o); // reading to the end also checks the sum of the entry
                if ((all += o.size()) > MAX_ALL) throw new IOException("file too large");
                if (got.put(m.group(1), o.toByteArray()) != null) throw new NotASave(); // two save folders in one zip
            }
        } catch (IllegalArgumentException e) { throw new NotASave(); }
        if (!game(got.keySet())) throw new NotASave();
        File fresh = new File(dir, "save.new"); remove(fresh); if (!fresh.mkdirs()) throw new IOException("cannot make a folder");
        for (Map.Entry<String, byte[]> e : got.entrySet()) {
            File f = new File(fresh, e.getKey());
            try (FileOutputStream o = new FileOutputStream(f)) { o.write(e.getValue()); o.getFD().sync(); }
            if (f.length() != e.getValue().length) throw new IOException("not written");
        }
        remove(before); swap(fresh); return got.size();
    }

    /** Puts the files of the folder in place; those from before go to save.before-import. */
    private void swap(File fresh) throws IOException {
        File old = new File(dir, "save.old"); remove(old); if (!old.mkdirs()) throw new IOException("cannot make a folder");
        List<File> was = list(dir), now = list(fresh); boolean ok = false;
        try {
            for (File f : was) if (!f.renameTo(new File(old, f.getName()))) throw new IOException("the old saves are in use");
            for (File f : now) if (!f.renameTo(new File(dir, f.getName()))) throw new IOException("the saves could not be put in place");
            ok = true;
        } finally {
            if (!ok) { for (File f : now) { File x = new File(dir, f.getName()); if (!f.exists() && x.exists()) x.renameTo(f); } for (File f : was) if (!f.exists()) new File(old, f.getName()).renameTo(f); }
        }
        remove(fresh); if (!old.renameTo(before)) throw new IOException("the old saves could not be kept");
    }

    /** Swaps the saves with those from before the last import, so undoing twice brings the import back. */
    void undo() throws IOException {
        if (!canUndo()) throw new IOException("nothing to undo");
        File fresh = new File(dir, "save.new"); remove(fresh); if (!before.renameTo(fresh)) throw new IOException("the saves are in use"); swap(fresh);
    }

    private static void remove(File f) throws IOException { File[] all = f.listFiles(); if (all != null) for (File x : all) remove(x); if (f.exists() && !f.delete()) throw new IOException("cannot clear a folder"); }
}
