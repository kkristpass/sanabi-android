package local.sanabiport.launcher;

import java.io.*;
import java.util.*;
import java.util.zip.*;

/** The app's own shaders in one file: number of entries, then kind (s shader, c compute shader, x list of pictures to crop, see PackConverter), name, plain length, packed length, and all packed data after the list. */
final class ShaderFile implements PackConverter.Shaders, Closeable {
    private final RandomAccessFile f; private final Map<String, long[]> at = new HashMap<>(); private final Map<String, byte[]> kept = new LinkedHashMap<String, byte[]>(16, 0.75f, true) {
        private static final long serialVersionUID = 1;
        @Override protected boolean removeEldestEntry(Map.Entry<String, byte[]> e) { return size() > 24; } };

    ShaderFile(File file) throws IOException {
        f = new RandomAccessFile(file, "r"); int n = f.readInt(); long p = 0; List<long[]> l = new ArrayList<>();
        for (int i = 0; i < n; i++) { String k = f.readUTF(); long[] x = {p, f.readInt(), f.readInt()}; p += x[2]; at.put(k, x); l.add(x); }
        long base = f.getFilePointer(); for (long[] x : l) x[0] += base;
    }
    private synchronized byte[] get(String k) throws IOException {
        byte[] b = kept.get(k); if (b != null) return b; long[] x = at.get(k); if (x == null) return null;
        byte[] c = new byte[(int) x[2]]; f.seek(x[0]); f.readFully(c); b = new byte[(int) x[1]]; Inflater i = new Inflater(); i.setInput(c);
        try { int o = 0; while (o < b.length) { int m = i.inflate(b, o, b.length - o); if (m <= 0) throw new IOException("damaged shader file"); o += m; } } catch (DataFormatException e) { throw new IOException(e); } finally { i.end(); }
        kept.put(k, b); return b;
    }
    @Override public void close() throws IOException { f.close(); }
    @Override public byte[] shader(String n) throws IOException { return get("s" + n); }
    @Override public byte[] compute(String n) throws IOException { return get("c" + n); }

    @Override public byte[] crops(String n) throws IOException { return get("x" + n); }

    static void write(File file, SortedMap<String, byte[]> all) throws IOException {
        List<byte[]> z = new ArrayList<>(); for (byte[] b : all.values()) { ByteArrayOutputStream o = new ByteArrayOutputStream(); try (DeflaterOutputStream d = new DeflaterOutputStream(o, new Deflater(9))) { d.write(b); } z.add(o.toByteArray()); }
        try (DataOutputStream o = new DataOutputStream(new BufferedOutputStream(new FileOutputStream(file)))) { o.writeInt(all.size()); int i = 0; for (Map.Entry<String, byte[]> e : all.entrySet()) { o.writeUTF(e.getKey()); o.writeInt(e.getValue().length); o.writeInt(z.get(i++).length); } for (byte[] b : z) o.write(b); }
    }
}
