package local.sanabiport.launcher;

import java.io.BufferedInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.EOFException;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.io.InterruptedIOException;
import java.io.RandomAccessFile;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.channels.FileChannel;
import java.security.MessageDigest;
import java.util.Arrays;
import java.util.zip.CRC32;

/**
 * Makes the program's data files from the player's own PC files, following the recipe of the app (app/recipe.py), and writes them
 * into the outside file that Unity loads at the start: a zip without compression, with an empty file named after the app's build id.
 */
final class DataFile {
    interface Source { FileChannel open(String name) throws IOException; }
    private static final int PART = 1 << 20, TIME = 0, DATE = 1 << 5 | 1;
    private static final String DIR = "assets/bin/Data/";

    private final FileChannel[] src; private final byte[][] small; private final long[] size; private final String[] names;
    private final DataInputStream in;

    private DataFile(DataInputStream in, int n) { this.in = in; src = new FileChannel[n]; small = new byte[n][]; size = new long[n]; names = new String[n]; }

    static void write(InputStream recipe, Source files, RandomAccessFile out, String buildId, Installer.Progress p) throws Exception {
        DataInputStream in = new DataInputStream(new BufferedInputStream(recipe, 1 << 16));
        byte[] m = new byte[5]; in.readFully(m); if (!"SNBR1".equals(new String(m, "US-ASCII"))) throw new IOException("recipe");
        DataFile d = new DataFile(in, le(in));
        try { d.sources(files, p); d.run(out, buildId, p); }
        finally { for (FileChannel c : d.src) if (c != null) c.close(); in.close(); }
    }

    private void sources(Source files, Installer.Progress p) throws Exception {
        for (int k = 0; k < src.length; k++) {
            names[k] = text(in); size[k] = Integer.reverseBytes(in.readInt()) & 0xFFFFFFFFL | (long) Integer.reverseBytes(in.readInt()) << 32; byte[] want = new byte[32]; in.readFully(want);
            src[k] = files.open(names[k]);
            if (src[k] == null) throw new WrongFile(names[k] + " is missing");
            if (src[k].size() != size[k]) throw new WrongFile(names[k] + " is from another version of the game");
            boolean keep = !names[k].endsWith(".resS"); if (keep) small[k] = new byte[(int) size[k]];
            MessageDigest h = MessageDigest.getInstance("SHA-256"); ByteBuffer b = ByteBuffer.allocate(PART);
            for (long at = 0; at < size[k]; ) {
                b.clear(); int n = src[k].read(b, at); if (n <= 0) throw new WrongFile(names[k] + " is too short");
                h.update(b.array(), 0, n); if (keep) System.arraycopy(b.array(), 0, small[k], (int) at, n); at += n;
                if (p.cancelled()) throw new InterruptedIOException();
            }
            if (!Arrays.equals(h.digest(), want)) throw new WrongFile(names[k] + " is from another version of the game, or damaged");
        }
    }

    private byte[] read(int k, int at, int n) throws IOException {
        if (at < 0 || n < 0 || (long) at + n > size[k]) throw new IOException("recipe");
        if (small[k] != null) return Arrays.copyOfRange(small[k], at, at + n);
        ByteBuffer b = ByteBuffer.allocate(n); while (b.hasRemaining()) if (src[k].read(b, at + b.position()) <= 0) throw new EOFException(); return b.array();
    }

    private void run(RandomAccessFile f, String id, Installer.Progress p) throws Exception {
        int n = le(in); String[] name = new String[n]; int[] len = new int[n], ops = new int[n]; boolean[] parts = new boolean[n];
        for (int k = 0; k < n; k++) { name[k] = text(in); len[k] = le(in); ops[k] = le(in); parts[k] = le(in) != 0; }
        Out o = new Out(f); o.add("assets/" + id, new byte[0], 0, 0);
        for (int k = 0; k < n; k++) {
            byte[] d = new byte[len[k]]; int at = 0;
            for (int q = 0; q < ops[k]; q++) { int kind = le(in); if (kind == 0) { int l = le(in); in.readFully(d, at, l); at += l; } else at = op(kind, d, at); }
            if (at != d.length) throw new IOException("recipe: " + name[k]);
            if (!parts[k]) o.add(DIR + name[k], d, 0, d.length);
            else for (int q = 0; q * PART < d.length; q++) o.add(DIR + name[k] + ".split" + q, d, q * PART, Math.min(PART, d.length - q * PART));
            if (p.cancelled()) throw new InterruptedIOException();
        }
        if (in.read() >= 0) throw new IOException("recipe too long");
        o.end();
    }

    private static int le(DataInputStream s) throws IOException { return Integer.reverseBytes(s.readInt()); }
    private static String text(DataInputStream s) throws IOException { byte[] b = new byte[Short.reverseBytes(s.readShort()) & 0xFFFF]; s.readFully(b); return new String(b, "UTF-8"); }

    private int op(int kind, byte[] d, int o) throws IOException {
        int k = le(in), at = le(in), n = le(in);
        if (kind == 1) { byte[] s = read(k, at, n); System.arraycopy(s, 0, d, o, n); return o + n; }
        if (kind == 2) { byte[] s = read(k, at, n * 4); for (int i = 0; i < n; i++) { d[o++] = s[4 * i]; d[o++] = s[4 * i + 1]; d[o++] = s[4 * i + 2]; } return o; }
        if (kind == 3) { byte[] s = read(k, at, n); for (int i = 0; i < n; i++) d[o + 4 * i + 3] = s[i]; return o + 4 * n; }
        if (kind == 4) { int f = le(in), w = le(in), h = le(in), m = le(in); byte[] s = PictureFormats.convert(read(k, at, n), f, w, h, m, 1); System.arraycopy(s, 0, d, o, s.length); return o + s.length; }
        if (kind == 5) {
            int w = le(in), h = le(in), p = 0; byte[] s = read(k, at, n); int[] px = new int[16];
            for (int y = 0; y < h; y += 4) for (int x = 0; x < w; x += 4, p += 8) {
                Bc.color(s, p, px, true);
                for (int i = 0; i < 16; i++) { int X = x + (i & 3), Y = y + (i >> 2); if (X >= w || Y >= h) continue; int q = o + (Y * w + X) * 3; d[q] = (byte) px[i]; d[q + 1] = (byte) (px[i] >> 8); d[q + 2] = (byte) (px[i] >> 16); }
            }
            return o + w * h * 3;
        }
        if (kind == 6) {
            byte[] s = read(k, at, n * 4);
            for (int i = 0; i < n; i++) {
                int a = s[4 * i + 3] & 255, b = s[4 * i + 1] & 255; double x = a / 255.0 * 2 - 1, y = b / 255.0 * 2 - 1;
                d[o++] = (byte) a; d[o++] = (byte) b; d[o++] = (byte) (int) Math.floor((Math.sqrt(Math.max(0, 1 - x * x - y * y)) * .5 + .5) * 255);
            }
            return o;
        }
        throw new IOException("recipe step " + kind);
    }

    /** Zip without compression. Every file starts at a multiple of 4, as in an app. */
    private static final class Out {
        final RandomAccessFile f; final ByteArrayOutputStream dir = new ByteArrayOutputStream(), buf = new ByteArrayOutputStream(1 << 22); long at; int n;
        Out(RandomAccessFile f) throws IOException { this.f = f; f.setLength(0); f.seek(0); }
        void flush() throws IOException { f.write(buf.toByteArray()); buf.reset(); }
        void add(String name, byte[] d, int o, int len) throws IOException {
            byte[] b = name.getBytes("UTF-8"); CRC32 c = new CRC32(); c.update(d, o, len); int pad = (int) (-(at + 30 + b.length) & 3);
            ByteBuffer h = ByteBuffer.allocate(30 + b.length + pad).order(ByteOrder.LITTLE_ENDIAN);
            h.putInt(0x04034b50).putShort((short) 10).putShort((short) 0).putShort((short) 0).putShort((short) TIME).putShort((short) DATE).putInt((int) c.getValue()).putInt(len).putInt(len).putShort((short) b.length).putShort((short) pad).put(b);
            ByteBuffer e = ByteBuffer.allocate(46 + b.length).order(ByteOrder.LITTLE_ENDIAN);
            e.putInt(0x02014b50).putShort((short) 10).putShort((short) 10).putShort((short) 0).putShort((short) 0).putShort((short) TIME).putShort((short) DATE).putInt((int) c.getValue()).putInt(len).putInt(len).putShort((short) b.length)
                    .putShort((short) 0).putShort((short) 0).putShort((short) 0).putShort((short) 0).putInt(0).putInt((int) at).put(b);
            buf.write(h.array()); buf.write(d, o, len); dir.write(e.array()); at += h.capacity() + len; n++; if (buf.size() > 1 << 22) flush();
        }
        void end() throws IOException {
            if (n > 65535) throw new IOException("too many files");
            flush(); f.write(dir.toByteArray()); ByteBuffer e = ByteBuffer.allocate(22).order(ByteOrder.LITTLE_ENDIAN);
            e.putInt(0x06054b50).putShort((short) 0).putShort((short) 0).putShort((short) n).putShort((short) n).putInt(dir.size()).putInt((int) at).putShort((short) 0); f.write(e.array()); f.getFD().sync();
        }
    }
}
