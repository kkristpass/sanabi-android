package local.sanabiport.launcher;

/** Pictures in PC formats to Android formats. DXT1, DXT5 and BC7 become ETC2 of the same size, BC6H becomes RGBAHalf. */
final class PictureFormats {
    static int target(int f) { return f == 10 ? 45 : f == 24 ? 17 : 47; }

    static byte[] convert(byte[] s, int f, int w0, int h0, int mips, int faces) throws WrongFile {
        int size = 0; for (int m = 0; m < mips; m++) size += Math.max(1, w0 >> m) * Math.max(1, h0 >> m) * 8;
        byte[] d = new byte[f == 24 ? size * faces : s.length]; int p = 0, o = 0; int[] px = new int[16], hf = new int[48]; Etc2 e = new Etc2(); Bc6 b6 = new Bc6(); int step = f == 10 ? 8 : 16;
        for (int fc = 0; fc < faces; fc++) for (int m = 0; m < mips; m++) {
            int w = Math.max(1, w0 >> m), h = Math.max(1, h0 >> m);
            if (p + (w + 3) / 4 * ((h + 3) / 4) * step > s.length) throw new WrongFile("picture too short");
            for (int y = 0; y < h; y += 4) for (int x = 0; x < w; x += 4, p += step) {
                if (f == 24) {
                    b6.block(s, p, hf);
                    for (int i = 0; i < 16; i++) { int X = x + (i & 3), Y = y + (i >> 2); if (X >= w || Y >= h) continue; int q = o + (Y * w + X) * 8; for (int k = 0; k < 3; k++) { d[q + 2 * k] = (byte) hf[i * 3 + k]; d[q + 2 * k + 1] = (byte) (hf[i * 3 + k] >> 8); } d[q + 7] = 0x3C; }
                    continue;
                }
                if (f == 10) Bc.color(s, p, px, true); else if (f == 12) { Bc.color(s, p + 8, px, false); Bc.alpha(s, p, px); } else Bc.bc7(s, p, px);
                if (f != 10) { put(d, o, e.alpha(px)); o += 8; } put(d, o, e.rgb(px)); o += 8;
            }
            if (f == 24) o += w * h * 8;
        }
        if (o != d.length || p != s.length) throw new WrongFile("picture size " + o + " " + d.length + " " + p + " " + s.length);
        return d;
    }
    private static void put(byte[] d, int o, long v) { for (int i = 0; i < 8; i++) d[o + i] = (byte) (v >>> 56 - 8 * i); }
}
