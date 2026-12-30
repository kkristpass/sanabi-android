package local.sanabiport.launcher;

import android.content.ContentResolver;
import android.content.Context;
import android.database.Cursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;
import java.io.IOException;
import java.io.InputStream;
import java.nio.channels.FileChannel;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

/** The folder the player picked. Finds the folder "aa" with the packs of the PC version in it or up to five folders below. */
final class GameFolder implements Installer.Files {
    private static final class Entry { String id, name; boolean dir; long size; }
    private final Context context;
    private final ContentResolver resolver;
    private final Uri tree;
    private String catalog;
    private final Map<String, Entry> packs = new HashMap<>();
    private Map<String, Entry> data = new HashMap<>();

    GameFolder(Context c, Uri tree) { context = c.getApplicationContext(); resolver = context.getContentResolver(); this.tree = tree; }

    /** False when the folder holds no PC version of the game. */
    boolean find() throws IOException {
        List<String> level = new ArrayList<>();
        level.add(DocumentsContract.getTreeDocumentId(tree));
        for (int depth = 0, seen = 0; depth < 6 && !level.isEmpty(); depth++) {
            List<String> next = new ArrayList<>();
            for (String id : level) {
                if (++seen > 400) return false;
                String json = null, windows = null; Map<String, Entry> files = new HashMap<>();
                for (Entry e : list(id)) {
                    if (e.dir) { if (e.name.equalsIgnoreCase("StandaloneWindows64")) windows = e.id; next.add(e.id); }
                    else { files.put(e.name.toLowerCase(java.util.Locale.ROOT), e); if (e.name.equalsIgnoreCase("catalog.json")) json = e.id; }
                }
                if (files.containsKey("resources.assets")) data = files;
                if (json != null && windows != null) { catalog = json; walk(windows, ""); return true; }
            }
            level = next;
        }
        return false;
    }

    private void walk(String id, String path) throws IOException {
        for (Entry e : list(id)) if (e.dir) walk(e.id, path + e.name + "/"); else packs.put((path + e.name).toLowerCase(java.util.Locale.ROOT), e);
    }

    private List<Entry> list(String id) throws IOException {
        List<Entry> l = new ArrayList<>();
        Uri u = DocumentsContract.buildChildDocumentsUriUsingTree(tree, id);
        try (Cursor c = resolver.query(u, new String[]{Document.COLUMN_DOCUMENT_ID, Document.COLUMN_DISPLAY_NAME, Document.COLUMN_MIME_TYPE, Document.COLUMN_SIZE}, null, null, null)) {
            if (c == null) throw new IOException("the folder cannot be read");
            while (c.moveToNext()) { Entry e = new Entry(); e.id = c.getString(0); e.name = "" + c.getString(1); e.dir = Document.MIME_TYPE_DIR.equals(c.getString(2)); e.size = c.getLong(3); l.add(e); }
        } catch (RuntimeException e) { throw new IOException("the folder cannot be read: " + e.getMessage(), e); }
        return l;
    }

    @Override public InputStream catalog() throws IOException { InputStream i = resolver.openInputStream(DocumentsContract.buildDocumentUriUsingTree(tree, catalog)); if (i == null) throw new IOException("catalog.json cannot be read"); return i; }

    // Windows does not tell capital letters apart, a copy may have changed them
    private Entry entry(String pack) { return packs.get(pack.toLowerCase(java.util.Locale.ROOT)); }
    @Override public long size(String pack) { Entry e = entry(pack); return e == null ? -1 : e.size; }

    @Override public FileChannel pack(String pack) throws IOException {
        ParcelFileDescriptor fd = resolver.openFileDescriptor(DocumentsContract.buildDocumentUriUsingTree(tree, entry(pack).id), "r");
        if (fd == null || fd.getStatSize() <= 0) { if (fd != null) fd.close(); throw new IOException("the file is not stored on this phone"); }
        return new ParcelFileDescriptor.AutoCloseInputStream(fd).getChannel();
    }

    @Override public FileChannel data(String name) throws IOException {
        Entry e = data.get(name.toLowerCase(java.util.Locale.ROOT)); if (e == null) return null;
        ParcelFileDescriptor fd = resolver.openFileDescriptor(DocumentsContract.buildDocumentUriUsingTree(tree, e.id), "r");
        if (fd == null || fd.getStatSize() <= 0) { if (fd != null) fd.close(); throw new IOException("the file is not stored on this phone"); }
        return new ParcelFileDescriptor.AutoCloseInputStream(fd).getChannel();
    }

    @Override public InputStream recipe() throws IOException { return context.getAssets().open("launcher/recipe.bin"); }
    @Override public InputStream shaders() throws IOException { return context.getAssets().open("launcher/shaders.bin"); }
}
