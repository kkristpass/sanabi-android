package local.sanabiport.launcher;

import java.io.EOFException;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;
import java.util.ArrayList;
import java.util.List;

/** One pack of the PC game (UnityFS, version 7): its list of files, and reading any part of the unpacked content. */
final class Pack {
    static final int BS = 131072;
    static final class Node { long at, size; int flags; String name; }

    final FileChannel ch;
    final String engine;
    final long total;
    final int blocks;
    final long[] at, un;
    final int[] flag;
    final List<Node> nodes = new ArrayList<>();
    final int guidless;
    private final int[] id = {-1, -1, -1, -1};
    private final byte[][] buf = new byte[4][];
    private int next;

    Pack(FileChannel c0) throws IOException {
        ch = c0;
        byte[] h = raw(0, (int) Math.min(128, ch.size()));
        if (h.length < 60 || !new String(h, 0, 8, "US-ASCII").equals("UnityFS\0")) throw new WrongFile("not a Unity pack");
        ByteBuffer b = ByteBuffer.wrap(h);
        if (b.getInt(8) != 7) throw new WrongFile("unknown pack version " + b.getInt(8));
        int q = 12; while (h[q++] != 0) { } int s = q; while (h[q++] != 0) { }
        engine = new String(h, s, q - s - 1, "US-ASCII");
        b.position(q); long size = b.getLong(); int c = b.getInt(), u = b.getInt(), fl = b.getInt(); q = up(b.position(), 16);
        if (size != ch.size() || (fl & 0x80) != 0) throw new WrongFile("damaged pack");
        byte[] i = new byte[u], p = raw(q, c);
        if ((fl & 63) == 0) System.arraycopy(p, 0, i, 0, u); else if ((fl & 63) == 2 || (fl & 63) == 3) Lz4.decode(p, 0, c, i, u); else throw new WrongFile("unknown packing " + (fl & 63));
        b = ByteBuffer.wrap(i); b.position(16); blocks = b.getInt();
        at = new long[blocks + 1]; un = new long[blocks + 1]; flag = new int[blocks]; at[0] = q + c;
        for (int k = 0; k < blocks; k++) {
            int ul = b.getInt(), cl = b.getInt(); flag[k] = b.getShort();
            if (ul > BS || (ul != BS && k != blocks - 1)) throw new WrongFile("unknown block size");
            un[k + 1] = un[k] + ul; at[k + 1] = at[k] + cl;
        }
        total = un[blocks]; guidless = 0;
        if (at[blocks] != size) throw new WrongFile("damaged pack");
        int n = b.getInt();
        for (int k = 0; k < n; k++) {
            Node d = new Node(); d.at = b.getLong(); d.size = b.getLong(); d.flags = b.getInt();
            int a = b.position(); while (b.get() != 0) { } d.name = new String(i, a, b.position() - a - 1, "UTF-8"); nodes.add(d);
        }
    }

    static int up(int v, int n) { return (v + n - 1) / n * n; }
    static long up(long v, int n) { return (v + n - 1) / n * n; }

    byte[] raw(long p, int n) throws IOException {
        ByteBuffer b = ByteBuffer.allocate(n);
        while (b.hasRemaining()) if (ch.read(b, p + b.position()) < 0) throw new EOFException("pack too short");
        return b.array();
    }

    private byte[] block(int k) throws IOException {
        for (int i = 0; i < 4; i++) if (id[i] == k) return buf[i];
        int i = next++ & 3; id[i] = -1; if (buf[i] == null) buf[i] = new byte[BS];
        int cl = (int) (at[k + 1] - at[k]), ul = (int) (un[k + 1] - un[k]); byte[] c = raw(at[k], cl);
        if ((flag[k] & 63) == 0) System.arraycopy(c, 0, buf[i], 0, ul); else Lz4.decode(c, 0, cl, buf[i], ul);
        id[i] = k; return buf[i];
    }

    void read(long p, byte[] d, int o, int n) throws IOException {
        if (p < 0 || p + n > total) throw new EOFException("outside the pack");
        while (n > 0) { int k = (int) (p / BS), a = (int) (p - un[k]), m = Math.min(n, BS - a); System.arraycopy(block(k), a, d, o, m); p += m; o += m; n -= m; }
    }

    byte[] read(long p, int n) throws IOException { byte[] b = new byte[n]; read(p, b, 0, n); return b; }
}
