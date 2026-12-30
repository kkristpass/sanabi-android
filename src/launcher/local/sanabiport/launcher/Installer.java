package local.sanabiport.launcher;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InterruptedIOException;
import java.io.RandomAccessFile;
import java.nio.channels.FileChannel;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Comparator;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Properties;
import java.util.concurrent.Callable;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicLong;

/**
 * Makes the game data from the player's own PC files: every pack is converted on its own. A stopped conversion goes on where it was.
 * Plain Java (no Android classes), so it can be tested on a PC.
 */
final class Installer {
    interface Progress { void at(int step, int percent); boolean cancelled(); }
    /** The player's files, or parts of the app. */
    interface Files {
        InputStream catalog() throws IOException;           // SNB_Data/StreamingAssets/aa/catalog.json
        long size(String pack) throws IOException;          // -1 when it is not there
        FileChannel pack(String pack) throws IOException;   // SNB_Data/StreamingAssets/aa/StandaloneWindows64/<pack>
        InputStream shaders() throws IOException;           // of the app
        InputStream recipe() throws IOException;            // of the app
        FileChannel data(String name) throws IOException;   // SNB_Data/<name>, null when it is not there
    }
    static final class NoSpace extends IOException { private static final long serialVersionUID = 1; NoSpace(long mb) { super("needs " + mb + " MB more"); } }

    /** Goes up when the way of writing changes: packs made before then have to be made again. */
    private static final String FORMAT = "2-";

    final String id;
    final File filesDir, packs;
    private final File shaders, obb;
    private final String recipeId, buildId;

    /** id, recipeId: fingerprints of the app's shaders and recipe. obb: the outside data file that Unity loads. */
    Installer(String id, File filesDir, File shaders, File obb, String recipeId, String buildId) { this.obb = obb; this.recipeId = recipeId; this.buildId = buildId; this.id = FORMAT + id; this.filesDir = filesDir; this.shaders = shaders; packs = new File(filesDir, "packs"); }

    private File state() { return new File(filesDir, "launcher.properties"); }
    /** Says which converter made the packs in the folder. */
    private File mark() { return new File(packs, "converter.txt"); }

    private static Properties load(File f) { Properties p = new Properties(); try (InputStream i = new FileInputStream(f)) { p.load(i); } catch (IOException e) { /* nothing there yet */ } return p; }
    private static void save(File f, Properties p) throws IOException {
        File t = new File(f.getPath() + ".tmp");
        try (FileOutputStream o = new FileOutputStream(t)) { p.store(o, null); o.getFD().sync(); }
        if (!t.renameTo(f)) { f.delete(); if (!t.renameTo(f)) throw new IOException("cannot save the state"); }
    }

    /** True when the game can start. */
    boolean ready() throws IOException {
        Properties p = load(state());
        if (!recipeId.equals(p.getProperty("recipe")) || !buildId.equals(p.getProperty("build")) || !obb.getName().equals(p.getProperty("data")) || obb.length() != Long.parseLong(p.getProperty("length", "-1"))) return false;
        if (!id.equals(p.getProperty("id")) || !new File(filesDir, "catalog.json").isFile()) return false;
        int n = Integer.parseInt(p.getProperty("packs", "0"));
        for (int i = 0; i < n; i++) if (new File(packs, p.getProperty("n" + i)).length() != Long.parseLong(p.getProperty("s" + i))) return false;
        return n > 0;
    }

    /** Steps for the progress: 0 checking, 1 converting. */
    void install(final Files src, final Progress p, int threads) throws Exception {
        String text; try (InputStream i = src.catalog()) { text = new String(all(i), "UTF-8"); }
        final Catalog c = new Catalog(text); final List<String> l = new ArrayList<>(c.packs); final Map<String, Long> size = new HashMap<>(); long sum = 0; int at = 0;
        for (String s : l) { long z = src.size(s); if (z < 0) throw new WrongFile("StreamingAssets/aa/StandaloneWindows64/" + s + " is missing"); size.put(s, z); sum += z; if (p.cancelled()) throw new InterruptedIOException(); p.at(0, ++at * 100 / l.size()); }
        // from here on the old installation does not count any more
        if (state().exists() && !state().delete()) throw new IOException("cannot remove the old state");
        if (!id.equals(load(mark()).getProperty("id"))) { remove(packs); make(packs); Properties m = new Properties(); m.setProperty("id", id); save(mark(), m); }
        long need = sum / 7 + (300L << 20); /* cropped pictures pack a little worse */ for (String s : l) if (!new File(packs, s).isFile()) need += size.get(s);
        long free = filesDir.getUsableSpace(); if (free < need) throw new NoSpace((need - free >> 20) + 1);
        make(shaders.getParentFile()); try (InputStream i = src.shaders(); FileOutputStream o = new FileOutputStream(shaders)) { byte[] b = new byte[1 << 16]; for (int n; (n = i.read(b)) > 0; ) o.write(b, 0, n); }
        data(src, p);
        final ShaderFile lib = new ShaderFile(shaders); final AtomicLong done = new AtomicLong(); final long total = Math.max(1, sum);
        // the big ones first, so all threads have work until the end
        Collections.sort(l, new Comparator<String>() { @Override public int compare(String a, String b) { return Long.compare(size.get(b), size.get(a)); } });
        ExecutorService ex = Executors.newFixedThreadPool(threads); List<Future<Void>> f = new ArrayList<>();
        try {
            for (final String s : l) f.add(ex.submit(new Callable<Void>() { @Override public Void call() throws Exception {
                if (p.cancelled()) throw new InterruptedIOException();
                File to = new File(packs, s);
                if (!to.isFile()) {
                    make(to.getParentFile()); File part = new File(to.getPath() + ".part");
                    try (FileChannel ch = src.pack(s); RandomAccessFile o = new RandomAccessFile(part, "rw")) { PackConverter.convert(ch, o, lib); o.getFD().sync(); }
                    catch (WrongFile e) { part.delete(); throw new WrongFile(s + ": " + e.getMessage()); }
                    catch (IOException e) { part.delete(); throw e; }
                    if (!part.renameTo(to)) throw new IOException("cannot rename a pack");
                }
                p.at(1, (int) (done.addAndGet(size.get(s)) * 100 / total)); return null;
            } }));
            for (Future<Void> x : f) x.get();
        } catch (ExecutionException e) { throw e.getCause() instanceof Exception ? (Exception) e.getCause() : e; }
        finally { ex.shutdownNow(); ex.awaitTermination(60, TimeUnit.SECONDS); lib.close(); }
        try (FileOutputStream o = new FileOutputStream(new File(filesDir, "catalog.json"))) { o.write(c.text.getBytes("UTF-8")); o.getFD().sync(); }
        Properties s = new Properties(); s.setProperty("id", id); s.setProperty("recipe", recipeId); s.setProperty("build", buildId); s.setProperty("data", obb.getName()); s.setProperty("length", "" + obb.length()); s.setProperty("packs", "" + l.size());
        for (int i = 0; i < l.size(); i++) { s.setProperty("n" + i, l.get(i)); s.setProperty("s" + i, "" + new File(packs, l.get(i)).length()); }
        save(state(), s);
    }

    /** The program's own pictures and first scene, about 210 MB. */
    private void data(final Files src, Progress p) throws Exception {
        make(obb.getParentFile()); File[] old = obb.getParentFile().listFiles();
        if (old != null) for (File x : old) if (x.getName().endsWith(".obb") || x.getName().endsWith(".part")) if (!x.delete()) throw new IOException("cannot remove the old data file");
        File part = new File(obb.getPath() + ".part"); boolean ok = false;
        try (RandomAccessFile f = new RandomAccessFile(part, "rw")) {
            DataFile.write(src.recipe(), new DataFile.Source() { @Override public FileChannel open(String n) throws IOException { return src.data(n); } }, f, buildId, p); ok = true;
        } finally { if (!ok) part.delete(); }
        if (!part.renameTo(obb)) throw new IOException("cannot rename the data file");
    }

    /** Before converting anew from the start. */
    void forget() throws IOException { if (state().exists() && !state().delete()) throw new IOException("cannot remove the old state"); mark().delete(); }

    private static byte[] all(InputStream i) throws IOException { java.io.ByteArrayOutputStream o = new java.io.ByteArrayOutputStream(); byte[] b = new byte[1 << 16]; for (int n; (n = i.read(b)) > 0; ) o.write(b, 0, n); return o.toByteArray(); }
    private static synchronized void make(File d) throws IOException { if (!d.isDirectory() && !d.mkdirs()) throw new IOException("cannot make the folder " + d.getName()); }
    private static void remove(File f) throws IOException { File[] a = f.listFiles(); if (a != null) for (File x : a) remove(x); if (f.exists() && !f.delete()) throw new IOException("cannot clear a folder"); }
}
