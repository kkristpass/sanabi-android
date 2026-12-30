package local.sanabiport.launcher;

import java.io.IOException;
import java.io.RandomAccessFile;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.channels.FileChannel;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;

/**
 * Turns one pack of the PC game into a pack Android can read. Only this changes: the platform number, pictures in PC formats, shaders and compute shaders.
 * A picture in a PC format gets an Android format of the same size, so it stays in its place. Objects that grow go to the end of their file. Everything else keeps its place,
 * and blocks without a change are copied as they are, still packed. Pictures with wide empty borders lose those (see Crop); no pixel that is drawn changes. Plain Java, so it can be tested on a PC.
 */
final class PackConverter {
    /** Only for tests on a PC, whose graphics cards do not know Android's picture formats. */
    static final boolean KEEP_PICTURES = Boolean.getBoolean("keepPictures");
    /** The app's own shaders. */
    interface Shaders { byte[] shader(String name) throws IOException; byte[] compute(String name) throws IOException; /** Which pictures of a file may lose their empty border, null for none. */ byte[] crops(String file) throws IOException; }

    static final class Result { int textures, cubemaps, shaders, computes, copied, blocks, cropped, sprites; long before, after; final List<String> missing = new ArrayList<>(); }

    private static final int BS = Pack.BS, WINDOWS = 19, ANDROID = 13;
    private static final class Part { long src; int len; byte[] own; Part(long s, int l, byte[] o) { src = s; len = l; own = o; } }

    private final Pack in; private final Shaders lib; final Result r = new Result();
    /** New bytes for places of the old content, in order of place. */
    private final java.util.TreeMap<Long, byte[]> patch = new java.util.TreeMap<>();

    /** A picture that keeps only a part of itself: the rows of the part one after the other at the old place, then zeros. Nothing is held in memory. */
    private static final class Crop { long at; int len, w, b, x, y, cw, ch; }
    private final java.util.TreeMap<Long, Crop> crops = new java.util.TreeMap<>();

    /** Fills d with n bytes of the new content for the old place s. */
    private void fill(long s, byte[] d, int o, int n) throws IOException {
        while (n > 0) {
            Map.Entry<Long, Crop> e = crops.floorEntry(s); int m;
            if (e == null || s >= e.getKey() + e.getValue().len) { Long next = crops.higherKey(s); m = next == null ? n : (int) Math.min(n, next - s); in.read(s, d, o, m); }
            else {
                Crop c = e.getValue(); int q = (int) (s - e.getKey()), row = c.cw * c.b, all = row * c.ch;
                if (q >= all) { m = Math.min(n, c.len - q); java.util.Arrays.fill(d, o, o + m, (byte) 0); }
                else { int k = q % row; m = Math.min(n, row - k); in.read(c.at + ((long) (c.y + q / row) * c.w + c.x) * c.b + k, d, o, m); }
            }
            s += m; o += m; n -= m;
        }
    }

    private boolean cropped(long s, int n) { Map.Entry<Long, Crop> e = crops.lowerEntry(s + n); return e != null && e.getKey() + e.getValue().len > s; }

    private PackConverter(Pack p, Shaders l) { in = p; lib = l; }

    static Result convert(FileChannel pc, RandomAccessFile out, Shaders lib) throws IOException {
        PackConverter c = new PackConverter(new Pack(pc), lib); c.run(out); return c.r;
    }

    private void run(RandomAccessFile out) throws IOException {
        List<List<byte[]>> added = new ArrayList<>(); long[] at = new long[in.nodes.size()], size = new long[at.length]; long pos = 0, old = 0; List<Object[]> plan = new ArrayList<>();
        for (int i = 0; i < at.length; i++) {
            Pack.Node n = in.nodes.get(i); if (n.at != old) throw new WrongFile("gap between the files of a pack"); old += n.size;
            at[i] = pos; size[i] = n.size; plan.add(new Object[] {n.at, n.size});
            if ((n.flags & 4) != 0) {
                List<byte[]> end = new ArrayList<>(); asset(n, end); long s = n.size;
                for (byte[] b : end) { plan.add(new Object[] {b}); s += b.length; }
                if (!end.isEmpty()) {
                    // what follows keeps its place inside the blocks
                    int gap = (int) ((n.size - s) % BS); if (gap < 0) gap += BS; if (gap > 0) plan.add(new Object[] {new byte[gap]});
                    s += gap; if (s > Integer.MAX_VALUE) throw new WrongFile("file too big");
                    byte[] h = new byte[4]; ByteBuffer.wrap(h).putInt((int) s); patch.put(n.at + 4, h);
                }
                size[i] = s;
            }
            pos += size[i];
        }
        if (old != in.total) throw new WrongFile("rest at the end of a pack");
        write(out, plan, at, size, pos);
    }

    private void asset(Pack.Node n, List<byte[]> end) throws IOException {
        Asset a = new Asset(in, n); ByteBuffer h = ByteBuffer.wrap(a.head).order(ByteOrder.LITTLE_ENDIAN);
        if (h.getInt(a.platformAt) != WINDOWS) throw new WrongFile("not a file of the Windows version");
        patch.put(n.at + a.platformAt, new byte[] {ANDROID, 0, 0, 0});
        long tail = n.size; Map<Long, short[]> boxes = boxes(n.name);
        for (int i = 0; i < a.rows; i++) {
            Asset.Type t = a.type(i); int k = t.id; byte[] now = null, was = null; long p = n.at + a.data + a.at(i);
            if (k == Asset.TEXTURE || k == Asset.CUBEMAP) { was = in.read(p, a.size(i)); short[] q = k == Asset.TEXTURE ? boxes.get(a.id(i)) : null; now = q != null ? crop(a, i, was, q) : null; if (now == null) now = texture(a, i, was, p); }
            else if (k == SPRITE && !boxes.isEmpty()) now = sprite(a, i, was = in.read(p, a.size(i)), boxes);
            else if (k == Asset.SHADER) {
                was = in.read(p, a.size(i)); Map<String, int[]> f = a.fields(t, was, 2); int deps = need(f, "m_Dependencies")[0]; String name = Asset.text(was, need(f, "m_ParsedForm/#" + NAME)[0]);
                byte[] own = lib.shader(name); if (own == null) { r.missing.add(name); continue; }
                now = new byte[own.length + was.length - deps]; System.arraycopy(own, 0, now, 0, own.length); System.arraycopy(was, deps, now, own.length, was.length - deps); r.shaders++;
            } else if (k == Asset.COMPUTE) {
                was = in.read(p, a.size(i)); String name = Asset.text(was, 0); java.util.zip.CRC32 sum = new java.util.zip.CRC32(); sum.update(was);
                // effects use the same names again and again: those are told apart by their content
                now = lib.compute(name + "#" + String.format("%08x", sum.getValue())); if (now == null) now = lib.compute(name); if (now == null) { r.missing.add("compute " + name); continue; } r.computes++;
            }
            if (now == null) continue;
            if (now.length <= was.length) { patch.put(p, now.length == was.length ? now : java.util.Arrays.copyOf(now, was.length)); row(n, a, i, a.at(i), now.length); continue; }
            // the old place becomes zeros, the new object goes to the end
            patch.put(p, new byte[was.length]); int gap = (int) (Pack.up(tail, 16) - tail); if (gap > 0) { end.add(new byte[gap]); tail += gap; }
            row(n, a, i, (int) (tail - a.data), now.length); end.add(now); tail += now.length;
        }
    }

    private static final int SPRITE = 213;

    /** id of the picture -> left, bottom, right, top, full width, full height. */
    private Map<Long, short[]> boxes(String file) throws IOException {
        Map<Long, short[]> m = new java.util.HashMap<>(); byte[] b = lib.crops(file); if (b == null) return m; ByteBuffer d = ByteBuffer.wrap(b);
        while (d.hasRemaining()) { long id = d.getLong(); short[] q = new short[6]; for (int i = 0; i < 6; i++) q[i] = d.getShort(); m.put(id, q); }
        return m;
    }

    private static final int[] BYTES = {0, 1, 0, 3, 4};

    /** The name gets the place in the full picture as an ending: the game's rim light needs it (PortCrop.cs). */
    private byte[] crop(Asset a, int row, byte[] o, short[] q) throws IOException {
        Map<String, int[]> f = a.fields(a.type(row), o, 2); ByteBuffer b = ByteBuffer.wrap(o).order(ByteOrder.LITTLE_ENDIAN);
        int w = b.getInt(need(f, "m_Width")[0]), h = b.getInt(need(f, "m_Height")[0]), format = b.getInt(need(f, "m_TextureFormat")[0]); int[] sd = need(f, "m_StreamData"), nm = need(f, "#" + NAME); int len = b.getInt(sd[0] + 4);
        int bytes = format > 0 && format < BYTES.length ? BYTES[format] : 0;
        if (w != q[4] || h != q[5] || bytes == 0 || len != w * h * bytes || b.getInt(need(f, "m_MipCount")[0]) != 1 || q[0] < 0 || q[1] < 0 || q[2] <= q[0] || q[3] <= q[1] || q[2] > w || q[3] > h) throw new WrongFile("this is another version of the game: picture " + Asset.text(o, nm[0]));
        String path = Asset.text(o, sd[0] + 8), s = path.substring(path.lastIndexOf('/') + 1); Pack.Node res = null; for (Pack.Node n : in.nodes) if (n.name.equals(s)) res = n; if (res == null) throw new WrongFile("picture data " + s + " not in the pack");
        Crop c = new Crop(); c.at = res.at + (b.getInt(sd[0]) & 0xffffffffL); c.len = len; c.w = w; c.b = bytes; c.x = q[0]; c.y = q[1]; c.cw = q[2] - q[0]; c.ch = q[3] - q[1];
        int now = c.cw * c.ch * bytes; if (crops.put(c.at, c) != null) throw new WrongFile("two pictures in one place"); r.cropped++; r.before += len; r.after += now;
        b = ByteBuffer.wrap(o.clone()).order(ByteOrder.LITTLE_ENDIAN); b.putInt(need(f, "m_Width")[0], c.cw).putInt(need(f, "m_Height")[0], c.ch).putInt(need(f, "m_CompleteImageSize")[0], now).putInt(sd[0] + 4, now);
        byte[] name = (Asset.text(o, nm[0]) + "~" + q[0] + "," + q[1] + "," + w + "," + h).getBytes("UTF-8"), g = new byte[nm[0] + 4 + Pack.up(name.length, 4) + o.length - nm[1]]; ByteBuffer x = ByteBuffer.wrap(g).order(ByteOrder.LITTLE_ENDIAN);
        x.put(b.array(), 0, nm[0]); x.putInt(name.length).put(name); x.position(nm[0] + 4 + Pack.up(name.length, 4)); x.put(b.array(), nm[1], o.length - nm[1]); return g;
    }

    /** A sprite on a cropped picture: its place in the picture moves, its size and pivot do not. */
    private byte[] sprite(Asset a, int row, byte[] o, Map<Long, short[]> boxes) throws IOException {
        Map<String, int[]> f = a.fields(a.type(row), o, 2); ByteBuffer b = ByteBuffer.wrap(o.clone()).order(ByteOrder.LITTLE_ENDIAN); int t = need(f, "m_RD/texture")[0]; if (b.getInt(t) != 0) return null; short[] q = boxes.get(b.getLong(t + 4)); if (q == null) return null;
        int rect = need(f, "m_RD/textureRect")[0], uv = need(f, "m_RD/uvTransform")[0], v = need(f, "m_RD/m_VertexData")[0];
        b.putFloat(rect, b.getFloat(rect) - q[0]).putFloat(rect + 4, b.getFloat(rect + 4) - q[1]).putFloat(uv + 4, b.getFloat(uv + 4) - q[0]).putFloat(uv + 12, b.getFloat(uv + 12) - q[1]);
        // corners with their own place in the picture (most have none: Unity makes it from uvTransform when it loads the sprite)
        int n = b.getInt(v), ch = b.getInt(v + 4), at = v + 8 + 4 * ch + 4, s1 = Pack.up(12 * n, 16), stride = 0; boolean any = false;
        for (int i = 0; i < ch; i++) if (o[v + 8 + 4 * i] == 1 && (o[v + 11 + 4 * i] & 15) != 0) stride += 4 * (o[v + 11 + 4 * i] & 15);
        if (stride < 8 || s1 + stride * n != b.getInt(at - 4)) throw new WrongFile("unknown sprite layout");
        for (int i = 0; i < n; i++) any |= b.getFloat(at + s1 + stride * i) != 0 || b.getFloat(at + s1 + stride * i + 4) != 0;
        if (any) for (int i = 0; i < n; i++) { int p = at + s1 + stride * i; b.putFloat(p, (b.getFloat(p) * q[4] - q[0]) / (q[2] - q[0])).putFloat(p + 4, (b.getFloat(p + 4) * q[5] - q[1]) / (q[3] - q[1])); }
        r.sprites++; return b.array();
    }

    /** Offset of the word m_Name in Unity's own list of words. */
    static final int NAME = 427;

    private void row(Pack.Node n, Asset a, int i, int at, int size) { byte[] b = new byte[8]; ByteBuffer.wrap(b).order(ByteOrder.LITTLE_ENDIAN).putInt(at).putInt(size); patch.put(n.at + a.rowsAt + 20L * i + 8, b); }

    private static int[] need(Map<String, int[]> f, String n) throws WrongFile { int[] x = f.get(n); if (x == null) throw new WrongFile("field " + n + " not found"); return x; }

    private byte[] texture(Asset a, int row, byte[] o, long place) throws IOException {
        Map<String, int[]> f = a.fields(a.type(row), o, 2); ByteBuffer b = ByteBuffer.wrap(o).order(ByteOrder.LITTLE_ENDIAN);
        int fa = need(f, "m_TextureFormat")[0], format = b.getInt(fa); if (format != 10 && format != 12 && format != 24 && format != 25) return null; if (KEEP_PICTURES) return null;
        int w = b.getInt(need(f, "m_Width")[0]), h = b.getInt(need(f, "m_Height")[0]), mips = b.getInt(need(f, "m_MipCount")[0]), faces = Math.max(1, b.getInt(need(f, "m_ImageCount")[0]));
        int[] sd = need(f, "m_StreamData"), img = need(f, "image data"); int so = b.getInt(sd[0]), sl = b.getInt(sd[0] + 4); String path = Asset.text(o, sd[0] + 8); byte[] src; long at;
        if (!path.isEmpty()) {
            Pack.Node res = null; String s = path.substring(path.lastIndexOf('/') + 1); for (Pack.Node n : in.nodes) if (n.name.equals(s)) res = n;
            if (res == null) throw new WrongFile("picture data " + s + " not in the pack"); at = res.at + (so & 0xffffffffL); src = in.read(at, sl);
        } else { int n = b.getInt(img[0]); if (n == 0) return null; at = place + img[0] + 4; src = java.util.Arrays.copyOfRange(o, img[0] + 4, img[0] + 4 + n); }
        byte[] d = PictureFormats.convert(src, format, w, h, mips, faces); byte[] now = o.clone(); ByteBuffer nb = ByteBuffer.wrap(now).order(ByteOrder.LITTLE_ENDIAN); nb.putInt(fa, PictureFormats.target(format));
        if (format != 24) {
            r.textures++;
            if (path.isEmpty()) System.arraycopy(d, 0, now, img[0] + 4, d.length); else patch.put(at, d);
            return now;
        }
        // brighter pictures grow: the data goes into the object itself
        r.cubemaps++; nb.putInt(need(f, "m_CompleteImageSize")[0], d.length / faces); int rest = o.length - sd[1]; byte[] g = new byte[img[0] + 4 + Pack.up(d.length, 4) + 12 + rest]; ByteBuffer q = ByteBuffer.wrap(g).order(ByteOrder.LITTLE_ENDIAN);
        q.put(now, 0, img[0]); q.putInt(d.length); q.put(d); q.position(Pack.up(q.position(), 4)); q.putInt(0).putInt(0).putInt(0); q.put(o, sd[1], rest); return g;
    }

    private void write(RandomAccessFile f, List<Object[]> plan, long[] at, long[] size, long total) throws IOException {
        int blocks = (int) ((total + BS - 1) / BS), dir = 4; byte[][] names = new byte[at.length][]; for (int i = 0; i < at.length; i++) { names[i] = in.nodes.get(i).name.getBytes("UTF-8"); dir += 21 + names[i].length; }
        byte[] eng = in.engine.getBytes("US-ASCII"); int infoLen = 20 + 10 * blocks + dir, hl = Pack.up(12 + 6 + eng.length + 1 + 20, 16); f.setLength(0); f.seek(hl + infoLen);
        ByteBuffer info = ByteBuffer.allocate(infoLen); info.position(16); info.putInt(blocks); int[] hash = new int[65536]; byte[] cur = new byte[BS], packed = new byte[Lz4.bound(BS)]; r.blocks = blocks;
        // walks over the plan, block by block
        int pi = 0; long inside = 0;
        for (int k = 0; k < blocks; k++) {
            int len = (int) Math.min(BS, total - (long) k * BS); Object[] p = plan.get(pi); 
            while (inside == length(p)) { p = plan.get(++pi); inside = 0; }
            if (p.length == 2) {
                long s = (Long) p[0] + inside; int b = (int) (s / BS);
                // crosses into the next file of the pack without anything new in between
                boolean whole = s % BS == 0 && in.un[b + 1] - in.un[b] == len && room(plan, pi, inside, len) && !patched(s, len) && !cropped(s, len);
                if (whole) { int cl = (int) (in.at[b + 1] - in.at[b]); f.write(in.raw(in.at[b], cl)); info.putInt(len).putInt(cl).putShort((short) in.flag[b]); r.copied++; int left = len; while (left > 0) { p = plan.get(pi); long m = Math.min(left, length(p) - inside); left -= m; inside += m; if (inside == length(p) && left > 0) { pi++; inside = 0; } } continue; }
            }
            int o = 0;
            while (o < len) {
                p = plan.get(pi); if (inside == length(p)) { pi++; inside = 0; continue; }
                int m = (int) Math.min(len - o, length(p) - inside);
                if (p.length == 2) { long s = (Long) p[0] + inside; fill(s, cur, o, m); apply(s, cur, o, m); } else System.arraycopy((byte[]) p[0], (int) inside, cur, o, m);
                o += m; inside += m;
            }
            int z = Lz4.encode(cur, len, packed, hash); if (z >= len) { f.write(cur, 0, len); info.putInt(len).putInt(len).putShort((short) 0); } else { f.write(packed, 0, z); info.putInt(len).putInt(z).putShort((short) 2); }
        }
        info.putInt(at.length); for (int i = 0; i < at.length; i++) { info.putLong(at[i]).putLong(size[i]).putInt(in.nodes.get(i).flags).put(names[i]).put((byte) 0); }
        ByteBuffer h = ByteBuffer.allocate(hl); h.put("UnityFS\0".getBytes("US-ASCII")).putInt(7).put("5.x.x\0".getBytes("US-ASCII")).put(eng).put((byte) 0).putLong(f.getFilePointer()).putInt(infoLen).putInt(infoLen).putInt(0x40);
        f.seek(0); f.write(h.array()); f.write(info.array());
    }

    private static long length(Object[] p) { return p.length == 2 ? (Long) p[1] : ((byte[]) p[0]).length; }

    /** True when the next len bytes come from one unbroken stretch of the old content. */
    private static boolean room(List<Object[]> plan, int pi, long inside, int len) {
        Object[] p = plan.get(pi); long have = length(p) - inside, e = (Long) p[0] + length(p);
        while (have < len) { if (++pi >= plan.size()) return false; p = plan.get(pi); if (length(p) == 0) continue; if (p.length != 2 || (Long) p[0] != e) return false; have += length(p); e += length(p); }
        return true;
    }

    private boolean patched(long s, int n) { Map.Entry<Long, byte[]> e = patch.lowerEntry(s + n); return e != null && e.getKey() + e.getValue().length > s; }

    private void apply(long s, byte[] d, int o, int n) {
        for (Map.Entry<Long, byte[]> e = patch.lowerEntry(s + n); e != null && e.getKey() + e.getValue().length > s; e = patch.lowerEntry(e.getKey())) {
            long a = Math.max(s, e.getKey()), z = Math.min(s + n, e.getKey() + e.getValue().length); System.arraycopy(e.getValue(), (int) (a - e.getKey()), d, (int) (o + a - s), (int) (z - a));
        }
    }
}
