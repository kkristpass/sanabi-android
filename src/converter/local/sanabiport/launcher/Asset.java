package local.sanabiport.launcher;

import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.LinkedHashMap;
import java.util.Map;

/** A serialized file of Unity 2019.4 (format 21) inside a pack: table of objects, and the type descriptions, which say where a field lies. */
final class Asset {
    static final class Type { int id, nodes, count, names; }
    static final int SHADER = 48, COMPUTE = 72, TEXTURE = 28, CUBEMAP = 89;

    final byte[] head;              // header and tables, up to the first object
    final long start, size;         // place in the pack
    final int data, platformAt;
    final Type[] types;
    final int rows, rowsAt;         // rows of 20 bytes: id 8, start 4, size 4, type 4
    private final ByteBuffer b;

    Asset(Pack p, Pack.Node n) throws IOException {
        start = n.at; size = n.size;
        ByteBuffer h = ByteBuffer.wrap(p.read(start, 20));
        int version = h.getInt(8); data = h.getInt(12);
        if (version != 21 || h.getInt(4) != size || h.get(16) != 0) throw new WrongFile("unknown file format " + version);
        head = p.read(start, data); b = ByteBuffer.wrap(head).order(ByteOrder.LITTLE_ENDIAN); b.position(20);
        while (b.get() != 0) { }
        platformAt = b.position(); b.getInt();
        if (b.get() != 1) throw new WrongFile("no type descriptions");
        types = new Type[b.getInt()];
        for (int i = 0; i < types.length; i++) {
            Type t = types[i] = new Type(); t.id = b.getInt(); b.get(); b.getShort(); if (t.id == 114) skip(16); skip(16);
            t.count = b.getInt(); int s = b.getInt(); t.nodes = b.position(); t.names = t.nodes + 32 * t.count; b.position(t.names + s);
            skip(4 * b.getInt());
        }
        rows = b.getInt(); rowsAt = Pack.up(b.position(), 4);
    }

    private void skip(int n) { b.position(b.position() + n); }

    // rows are 4-aligned and 20 bytes long
    long id(int r) { return b.getLong(rowsAt + 20 * r); }
    int at(int r) { return b.getInt(rowsAt + 20 * r + 8); }
    int size(int r) { return b.getInt(rowsAt + 20 * r + 12); }
    Type type(int r) { return types[b.getInt(rowsAt + 20 * r + 16)]; }

    private String name(Type t, int node) {
        int o = b.getInt(t.nodes + 32 * node + 8); if (o < 0) return "#" + (o & 0x7fffffff);
        int a = t.names + o, e = a; while (head[e] != 0) e++;
        return new String(head, a, e - a, java.nio.charset.StandardCharsets.US_ASCII);
    }
    private int level(Type t, int node) { return head[t.nodes + 32 * node + 2]; }
    private int end(Type t, int node) { int l = level(t, node), k = node + 1; while (k < t.count && level(t, k) > l) k++; return k; }

    private Map<String, int[]> found; private int deep;

    /** Place of the fields of an object: name, or outer/name for the first two levels -> start and end. */
    Map<String, int[]> fields(Type t, byte[] o, int levels) throws WrongFile {
        found = new LinkedHashMap<>(); deep = levels; ByteBuffer d = ByteBuffer.wrap(o).order(ByteOrder.LITTLE_ENDIAN); int p = 0;
        try { for (int k = 1; k < t.count; k = end(t, k)) p = walk(t, k, d, p, ""); } catch (IndexOutOfBoundsException e) { throw new WrongFile("object does not fit its description"); }
        if (p != o.length) throw new WrongFile("object does not fit its description: " + p + " " + o.length);
        return found;
    }

    private int walk(Type t, int node, ByteBuffer d, int p, String outer) {
        int n = t.nodes + 32 * node, size = b.getInt(n + 12), a = p, e = end(t, node); boolean array = head[n + 3] != 0, align = (b.getInt(n + 20) & 0x4000) != 0;
        String path = null; if (level(t, node) <= deep && outer != null) path = outer + name(t, node);
        if (array) {
            int c = d.getInt(p); p += 4; int item = node + 2, w = flat(t, item);
            if (c < 0) throw new IndexOutOfBoundsException();
            if (w >= 0) { if ((long) w * c > d.limit() - p) throw new IndexOutOfBoundsException(); p += w * c; } else for (int i = 0; i < c; i++) p = walk(t, item, d, p, null);
        } else if (e == node + 1) p += size;
        else for (int k = node + 1; k < e; k = end(t, k)) p = walk(t, k, d, p, path == null ? null : path + "/");
        if (align) p = p + 3 & ~3;
        if (p > d.limit()) throw new IndexOutOfBoundsException();
        if (path != null) found.put(path, new int[] {a, p});
        return p;
    }

    /** Size of an element that always has the same length without gaps, else -1. */
    private int flat(Type t, int node) {
        int s = 0;
        for (int k = node, e = end(t, node); k < e; k++) {
            int n = t.nodes + 32 * k; if (head[n + 3] != 0 || (b.getInt(n + 20) & 0x4000) != 0) return -1;
            if (end(t, k) == k + 1) s += b.getInt(n + 12);
        }
        return s;
    }

    static String text(byte[] o, int at) { int n = ByteBuffer.wrap(o).order(ByteOrder.LITTLE_ENDIAN).getInt(at); return new String(o, at + 4, n, java.nio.charset.StandardCharsets.UTF_8); }
}
