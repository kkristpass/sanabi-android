package local.sanabiport.launcher;

/** Decoders for the PC texture formats. RGBA order. BC7: only the block types that occur in the game's one BC7 image. */
final class Bc {
    static void color(byte[] s, int p, int[] px, boolean bc1) {
        int a = (s[p] & 255) | (s[p + 1] & 255) << 8, b = (s[p + 2] & 255) | (s[p + 3] & 255) << 8; int[] c = {x565(a), x565(b), 0, 0};
        if (!bc1 || a > b) { c[2] = mix(c[0], c[1], 2, 1, 3); c[3] = mix(c[0], c[1], 1, 2, 3); } else { c[2] = mix(c[0], c[1], 1, 1, 2); c[3] = 0; }
        int v = (s[p + 4] & 255) | (s[p + 5] & 255) << 8 | (s[p + 6] & 255) << 16 | s[p + 7] << 24;
        for (int i = 0; i < 16; i++) px[i] = c[v >>> 2 * i & 3];
    }
    private static int x565(int v) { int r = v >> 11, g = v >> 5 & 63, b = v & 31; return (r << 3 | r >> 2) | (g << 2 | g >> 4) << 8 | (b << 3 | b >> 2) << 16 | 255 << 24; }
    private static int mix(int a, int b, int x, int y, int n) { int r = 255 << 24; for (int k = 0; k < 24; k += 8) r |= ((a >> k & 255) * x + (b >> k & 255) * y) / n << k; return r; }
    static void alpha(byte[] s, int p, int[] px) {
        int a = s[p] & 255, b = s[p + 1] & 255; int[] t = new int[8]; t[0] = a; t[1] = b; long v = 0; for (int i = 5; i >= 0; i--) v = v << 8 | s[p + 2 + i] & 255;
        if (a > b) for (int i = 1; i < 7; i++) t[i + 1] = ((7 - i) * a + i * b) / 7; else { for (int i = 1; i < 5; i++) t[i + 1] = ((5 - i) * a + i * b) / 5; t[7] = 255; }
        for (int i = 0; i < 16; i++) px[i] = px[i] & 0xFFFFFF | t[(int) (v >> 3 * i & 7)] << 24;
    }
    // shapes and short weights of BC7, measured with bc7tables.py
    private static final int[] P2 = {0xcccc, 0x8888, 0xeeee, 0xecc8, 0xc880, 0xfeec, 0xfec8, 0xec80, 0xc800, 0xffec, 0xfe80, 0xe800, 0xffe8, 0xff00, 0xfff0, 0xf000, 0xf710, 0x8e, 0x7100, 0x8ce, 0x8c, 0x7310, 0x3100, 0x8cce, 0x88c, 0x3110, 0x6666, 0x366c, 0x17e8, 0xff0, 0x718e, 0x399c, 0xaaaa, 0xf0f0, 0x5a5a, 0x33cc, 0x3c3c, 0x55aa, 0x9696, 0xa55a, 0x73ce, 0x13c8, 0x324c, 0x3bdc, 0x6996, 0xc33c, 0x9966, 0x660, 0x272, 0x4e4, 0x4e40, 0x2720, 0xc936, 0x936c, 0x39c6, 0x639c, 0x9336, 0x9cc6, 0x817e, 0xe718, 0xccf0, 0xfcc, 0x7744, 0xee22};
    private static final String[] P3 = {"0011001102212222", "0001001122112221", "0000200122112211", "0222002200110111", "0000000011221122", "0011001100220022", "0022002211111111", "0011001122112211", "0000000011112222", "0000111111112222", "0000111122222222", "0012001200120012", "0112011201120112", "0122012201220122", "0011011211221222", "0011200122002220", "0001001101121122", "0111001120012200", "0000112211221122", "0022002200221111", "0111011102220222", "0001000122212221", "0000001101220122", "0000110022102210", "0122012200110000", "0012001211222222", "0110122112210110", "0000011012211221", "0022110211020022", "0110011020022222", "0011012201220011", "0000200022112221", "0000000211221222", "0222002200120011", "0011001200220222", "0120012001200120", "0000111122220000", "0120120120120120", "0120201212010120", "0011220011220011", "0011112222000011", "0101010122222222", "0000000021212121", "0022112200221122", "0022001100220011", "0220122102201221", "0101222222220101", "0000212121212121", "0101010101012222", "0222011102220111", "0002111200021112", "0000211221122112", "0222011101110222", "0002111211120002", "0110011001102222", "0000000021122112", "0110011022222222", "0022001100110022", "0022112211220022", "0000000000002112", "0002000100020001", "0222122202221222", "0101222222222222", "0111201122012220"};
    private static final int[] A2 = {15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 2, 8, 2, 2, 8, 8, 15, 2, 8, 2, 2, 8, 8, 2, 2, 15, 15, 6, 8, 2, 8, 15, 15, 2, 8, 2, 2, 2, 15, 15, 6, 6, 2, 6, 8, 15, 15, 2, 2, 15, 15, 15, 15, 15, 2, 2, 15};
    private static final int[] A3 = {3, 3, 8, 3, 8, 3, 3, 8, 8, 8, 6, 6, 6, 5, 3, 3, 3, 3, 8, 3, 3, 3, 6, 8, 3, 8, 6, 6, 8, 5, 10, 8, 8, 3, 3, 5, 6, 8, 8, 10, 6, 3, 8, 5, 3, 6, 6, 8, 3, 3, 5, 5, 5, 8, 5, 10, 5, 10, 8, 13, 3, 12, 3, 3};
    private static final int[] A4 = {15, 8, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 8, 15, 8, 15, 15, 15, 8, 15, 10, 5, 15, 8, 10, 15, 15, 15, 15, 15, 15, 15, 10, 10, 10, 9, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 8};
    private static final int[][] W = {null, null, {0, 21, 43, 64}, {0, 9, 18, 27, 37, 46, 55, 64}, {0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64}};
    /** For each block type: parts, shape bits, rotation bits, choice bits, colour bits, alpha bits, own low bits, shared low bits, weight bits, second weight bits. */
    private static final int[][] M = {{3, 4, 0, 0, 4, 0, 1, 0, 3, 0}, {2, 6, 0, 0, 6, 0, 0, 1, 3, 0}, {3, 6, 0, 0, 5, 0, 0, 0, 2, 0}, {2, 6, 0, 0, 7, 0, 1, 0, 2, 0}, {1, 0, 2, 1, 5, 6, 0, 0, 2, 3}, {1, 0, 2, 0, 7, 8, 0, 0, 2, 2}, {1, 0, 0, 0, 7, 7, 1, 0, 4, 0}, {2, 6, 0, 0, 5, 5, 1, 0, 2, 0}};
    private static final class Bits { long lo, hi; int p; Bits(byte[] s, int o) { for (int i = 7; i >= 0; i--) { lo = lo << 8 | s[o + i] & 255; hi = hi << 8 | s[o + 8 + i] & 255; } }
        int get(int n) { int r = 0; for (int i = 0; i < n; i++, p++) r |= (int) ((p < 64 ? lo >>> p : hi >>> p - 64) & 1) << i; return r; } }
    static void bc7(byte[] s, int o, int[] px) {
        Bits b = new Bits(s, o); int m = 0; while (m < 8 && b.get(1) == 0) m++;
        if (m == 8) { java.util.Arrays.fill(px, 0); return; }
        int[] f = M[m]; int parts = f[0], shape = b.get(f[1]), rot = b.get(f[2]), sel = b.get(f[3]); int[][] c = new int[4][2 * parts];
        for (int k = 0; k < 3; k++) for (int e = 0; e < 2 * parts; e++) c[k][e] = b.get(f[4]);
        for (int e = 0; e < 2 * parts; e++) c[3][e] = b.get(f[5]);
        int low = f[6] + f[7], cb = f[4] + low, ab = f[5] == 0 ? 0 : f[5] + low;
        if (low > 0) { int q = 0; for (int e = 0; e < 2 * parts; e++) { if (f[6] == 1 || (e & 1) == 0) q = b.get(1); for (int k = 0; k < (ab > 0 ? 4 : 3); k++) c[k][e] = c[k][e] << 1 | q; } }
        for (int e = 0; e < 2 * parts; e++) { for (int k = 0; k < 3; k++) c[k][e] = c[k][e] << 8 - cb | c[k][e] >> 2 * cb - 8; c[3][e] = ab == 0 ? 255 : c[3][e] << 8 - ab | c[3][e] >> 2 * ab - 8; }
        int[] z = new int[16], w1 = new int[16], w2 = null;
        for (int i = 0; i < 16; i++) {
            z[i] = parts == 1 ? 0 : parts == 2 ? P2[shape] >> i & 1 : P3[shape].charAt(i) - '0';
            boolean an = i == 0 || parts == 2 && i == A2[shape] || parts == 3 && (i == A3[shape] || i == A4[shape]); w1[i] = W[f[8]][b.get(an ? f[8] - 1 : f[8])];
        }
        if (f[9] > 0) { w2 = new int[16]; for (int i = 0; i < 16; i++) w2[i] = W[f[9]][b.get(i == 0 ? f[9] - 1 : f[9])]; }
        for (int i = 0; i < 16; i++) {
            int cw = w1[i], aw = w2 == null ? cw : w2[i]; if (sel == 1) { int t = cw; cw = aw; aw = t; }
            int[] q = new int[4]; for (int k = 0; k < 4; k++) q[k] = lerp(c[k][2 * z[i]], c[k][2 * z[i] + 1], k < 3 ? cw : aw);
            if (rot > 0) { int t = q[3]; q[3] = q[rot - 1]; q[rot - 1] = t; }
            px[i] = q[0] | q[1] << 8 | q[2] << 16 | q[3] << 24;
        }
    }
    private static int lerp(int a, int b, int w) { return a * (64 - w) + b * w + 32 >> 6; }
}
