// Spojení dvou skenů téhož předmětu: tři označené body dají hrubé srovnání, zbytek doladí společný povrch.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Síť s rychlým hledáním nejbližšího bodu povrchu.
class Sit {
  public double[] V, N; public int[] F; public float[] Duvera; public double L; public double[] Lo = { 1e30, 1e30, 1e30 }, Hi = { -1e30, -1e30, -1e30 };
  double c; int nx, ny, nz; int[] od, sez;
  public Sit(double[] v, int[] f) {
    V = v; F = f; for (int i = 0; i < v.Length; i++) { Lo[i % 3] = Math.Min(Lo[i % 3], v[i]); Hi[i % 3] = Math.Max(Hi[i % 3], v[i]); } L = Math.Max(Hi[0] - Lo[0], Math.Max(Hi[1] - Lo[1], Hi[2] - Lo[2]));
    N = new double[v.Length]; double plocha = 0;
    for (int i = 0; i < f.Length; i += 3) { int a = f[i] * 3, b = f[i + 1] * 3, d = f[i + 2] * 3; double ux = v[b] - v[a], uy = v[b + 1] - v[a + 1], uz = v[b + 2] - v[a + 2], wx = v[d] - v[a], wy = v[d + 1] - v[a + 1], wz = v[d + 2] - v[a + 2], x = uy * wz - uz * wy, y = uz * wx - ux * wz, z = ux * wy - uy * wx; plocha += Math.Sqrt(x * x + y * y + z * z) / 2; foreach (int q in new[] { a, b, d }) { N[q] += x; N[q + 1] += y; N[q + 2] += z; } }
    for (int i = 0; i < N.Length; i += 3) { double l = Math.Sqrt(N[i] * N[i] + N[i + 1] * N[i + 1] + N[i + 2] * N[i + 2]); if (l > 0) for (int k = 0; k < 3; k++) N[i + k] /= l; }
    c = Math.Max(L / 200, 2 * Math.Sqrt(plocha / Math.Max(1, f.Length / 3))); nx = (int)((Hi[0] - Lo[0]) / c) + 1; ny = (int)((Hi[1] - Lo[1]) / c) + 1; nz = (int)((Hi[2] - Lo[2]) / c) + 1;
    od = new int[nx * ny * nz + 1]; for (int faze = 0; faze < 2; faze++) {
      for (int t = 0; t < f.Length; t += 3) { int[] m = new int[3], M = new int[3]; for (int k = 0; k < 3; k++) { double a = v[f[t] * 3 + k], b = v[f[t + 1] * 3 + k], d = v[f[t + 2] * 3 + k]; m[k] = (int)((Math.Min(a, Math.Min(b, d)) - Lo[k]) / c); M[k] = (int)((Math.Max(a, Math.Max(b, d)) - Lo[k]) / c); }
        for (int z = m[2]; z <= M[2]; z++) for (int y = m[1]; y <= M[1]; y++) for (int x = m[0]; x <= M[0]; x++) { int q = (z * ny + y) * nx + x; if (faze == 0) od[q + 1]++; else sez[od[q]++] = t; } }
      if (faze == 0) { for (int i = 1; i < od.Length; i++) od[i] += od[i - 1]; sez = new int[od[od.Length - 1]]; } else { for (int i = od.Length - 1; i > 0; i--) od[i] = od[i - 1]; od[0] = 0; } }
  }
  // Vzdálenost k povrchu (nejvýš max, jinak -1), trojúhelník a váhy jeho vrcholů.
  public double Nejbliz(double x, double y, double z, double max, out int tri, out double wa, out double wb, out double wc, int zkus = -1) {
    tri = -1; wa = wb = wc = 0; double best = max * max; if (zkus >= 0) { double u, v, w, d = Troj(zkus, x, y, z, out u, out v, out w); if (d < best) { best = d; tri = zkus; wa = u; wb = v; wc = w; } } int cx = (int)Math.Floor((x - Lo[0]) / c), cy = (int)Math.Floor((y - Lo[1]) / c), cz = (int)Math.Floor((z - Lo[2]) / c);
    int r0 = Math.Max(0, Math.Max(Math.Max(-cx, cx - nx + 1), Math.Max(Math.Max(-cy, cy - ny + 1), Math.Max(-cz, cz - nz + 1))));
    for (int r = r0; ; r++) {
      if (r > 0 && (r - 1) * c * ((r - 1) * c) > best) break; if (r > nx + ny + nz + r0) break;
      for (int k = Math.Max(0, cz - r); k <= Math.Min(nz - 1, cz + r); k++) for (int j = Math.Max(0, cy - r); j <= Math.Min(ny - 1, cy + r); j++) {
          bool cela = Math.Abs(k - cz) == r || Math.Abs(j - cy) == r; for (int i = cx - r; i <= cx + r; i += cela || r == 0 ? 1 : 2 * r) { if (i < 0 || i >= nx) continue; int q = (k * ny + j) * nx + i; if (od[q] == od[q + 1]) continue; double kx = Mimo(x - Lo[0] - i * c), ky = Mimo(y - Lo[1] - j * c), kz = Mimo(z - Lo[2] - k * c); if (kx * kx + ky * ky + kz * kz > best) continue;
            for (int e = od[q]; e < od[q + 1]; e++) { double u, v, w, d = Troj(sez[e], x, y, z, out u, out v, out w); if (d < best) { best = d; tri = sez[e]; wa = u; wb = v; wc = w; } } } }
    }
    return tri < 0 ? -1 : Math.Sqrt(best);
  }
  double Mimo(double d) { return d < 0 ? -d : d > c ? d - c : 0; }   // jak daleko je bod od buĹky v jednom smÄ›ru
  double Troj(int t, double x, double y, double z, out double u, out double v, out double w) {
    int a = F[t] * 3, b = F[t + 1] * 3, d = F[t + 2] * 3; double ax = V[a], ay = V[a + 1], az = V[a + 2], bx = V[b] - ax, by = V[b + 1] - ay, bz = V[b + 2] - az, cx = V[d] - ax, cy = V[d + 1] - ay, cz = V[d + 2] - az, px = x - ax, py = y - ay, pz = z - az;
    double d1 = bx * px + by * py + bz * pz, d2 = cx * px + cy * py + cz * pz, bb = bx * bx + by * by + bz * bz, bc = bx * cx + by * cy + bz * cz, cc = cx * cx + cy * cy + cz * cz, d3 = d1 - bb, d4 = d2 - bc, d5 = d1 - bc, d6 = d2 - cc, vc = d1 * d4 - d3 * d2, vb = d5 * d2 - d1 * d6, va = d3 * d6 - d5 * d4;
    if (d1 <= 0 && d2 <= 0) { v = 0; w = 0; } else if (d3 >= 0 && d4 <= d3) { v = 1; w = 0; } else if (vc <= 0 && d1 >= 0 && d3 <= 0) { v = d1 / (d1 - d3); w = 0; } else if (d6 >= 0 && d5 <= d6) { v = 0; w = 1; } else if (vb <= 0 && d2 >= 0 && d6 <= 0) { v = 0; w = d2 / (d2 - d6); }
    else if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); v = 1 - w; } else { double q = va + vb + vc; if (Math.Abs(q) < 1e-300) { v = w = 0; } else { v = vb / q; w = vc / q; } }
    u = 1 - v - w; double ex = v * bx + w * cx - px, ey = v * by + w * cy - py, ez = v * bz + w * cz - pz; return ex * ex + ey * ey + ez * ez;
  }
  public double Dv(int t, double a, double b, double d) { return a * Duvera[F[t]] + b * Duvera[F[t + 1]] + d * Duvera[F[t + 2]]; }
  public void Norm(int t, double a, double b, double d, out double x, out double y, out double z) { int i = F[t] * 3, j = F[t + 1] * 3, k = F[t + 2] * 3; x = a * N[i] + b * N[j] + d * N[k]; y = a * N[i + 1] + b * N[j + 1] + d * N[k + 1]; z = a * N[i + 2] + b * N[j + 2] + d * N[k + 2]; double l = Math.Sqrt(x * x + y * y + z * z); if (l > 0) { x /= l; y /= l; z /= l; } }
}

// Podobnost: x' = S * R x + T
class Shoda {
  public double S = 1; public double[] R = { 1, 0, 0, 0, 1, 0, 0, 0, 1 }, T = new double[3]; public double Odchylka, Prekryv, Souhlas, Body, Skore;   // Souhlas: podíl společného povrchu do 1 % délky; Body: o kolik jsou od sebe označené body po srovnání
  public void Tam(double x, double y, double z, out double a, out double b, out double c) { a = S * (R[0] * x + R[1] * y + R[2] * z) + T[0]; b = S * (R[3] * x + R[4] * y + R[5] * z) + T[1]; c = S * (R[6] * x + R[7] * y + R[8] * z) + T[2]; }
  public void Zpet(double x, double y, double z, out double a, out double b, out double c) { x = (x - T[0]) / S; y = (y - T[1]) / S; z = (z - T[2]) / S; a = R[0] * x + R[3] * y + R[6] * z; b = R[1] * x + R[4] * y + R[7] * z; c = R[2] * x + R[5] * y + R[8] * z; }
  public static double[] Nas(double[] a, double[] b) { var o = new double[9]; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) o[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j]; return o; }
  public static double[] Rot(double x, double y, double z) { double u = Math.Sqrt(x * x + y * y + z * z); if (u < 1e-12) return new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 }; x /= u; y /= u; z /= u; double c = Math.Cos(u), s = Math.Sin(u), t = 1 - c; return new[] { t * x * x + c, t * x * y - s * z, t * x * z + s * y, t * x * y + s * z, t * y * y + c, t * y * z - s * x, t * x * z - s * y, t * y * z + s * x, t * z * z + c }; }
  // Změna kolem středu c: natočení w, posun t, měřítko e^s.
  public Shoda Uprav(double[] c, double[] w, double[] t, double s) { double k = Math.Exp(s); var q = Rot(w[0], w[1], w[2]); var o = new Shoda { S = S * k, R = Nas(q, R) }; double[] d = { T[0] - c[0], T[1] - c[1], T[2] - c[2] }; for (int i = 0; i < 3; i++) o.T[i] = c[i] + t[i] + k * (q[i * 3] * d[0] + q[i * 3 + 1] * d[1] + q[i * 3 + 2] * d[2]); return o; }

  // Nejlepší podobnost mezi dvojicemi bodů (Horn): z bodů b na body a.
  public static Shoda ZBodu(double[][] a, double[][] b) {
    int n = a.Length; double[] ca = new double[3], cb = new double[3]; for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { ca[k] += a[i][k] / n; cb[k] += b[i][k] / n; }
    var M = new double[3, 3]; double sa = 0, sb = 0; for (int i = 0; i < n; i++) for (int j = 0; j < 3; j++) { sa += (a[i][j] - ca[j]) * (a[i][j] - ca[j]); sb += (b[i][j] - cb[j]) * (b[i][j] - cb[j]); for (int k = 0; k < 3; k++) M[j, k] += (b[i][j] - cb[j]) * (a[i][k] - ca[k]); }
    var Q = new double[4, 4] { { M[0, 0] + M[1, 1] + M[2, 2], M[1, 2] - M[2, 1], M[2, 0] - M[0, 2], M[0, 1] - M[1, 0] }, { 0, M[0, 0] - M[1, 1] - M[2, 2], M[0, 1] + M[1, 0], M[2, 0] + M[0, 2] }, { 0, 0, -M[0, 0] + M[1, 1] - M[2, 2], M[1, 2] + M[2, 1] }, { 0, 0, 0, -M[0, 0] - M[1, 1] + M[2, 2] } };
    for (int i = 0; i < 4; i++) for (int j = 0; j < i; j++) Q[i, j] = Q[j, i]; double posun = 0; for (int i = 0; i < 4; i++) { double r = 0; for (int j = 0; j < 4; j++) r += Math.Abs(Q[i, j]); posun = Math.Max(posun, r); }
    // vlastní vektor největšího vlastního čísla Jacobiho rotacemi
    var E = new double[4, 4]; for (int i = 0; i < 4; i++) E[i, i] = 1; for (int it = 0; it < 60; it++) for (int p = 0; p < 3; p++) for (int q = p + 1; q < 4; q++) { if (Math.Abs(Q[p, q]) < 1e-15 * posun) continue; double th = (Q[q, q] - Q[p, p]) / (2 * Q[p, q]), t = (th >= 0 ? 1 : -1) / (Math.Abs(th) + Math.Sqrt(th * th + 1)), c = 1 / Math.Sqrt(t * t + 1), s = t * c; for (int k = 0; k < 4; k++) { double x = Q[k, p], y = Q[k, q]; Q[k, p] = c * x - s * y; Q[k, q] = s * x + c * y; } for (int k = 0; k < 4; k++) { double x = Q[p, k], y = Q[q, k]; Q[p, k] = c * x - s * y; Q[q, k] = s * x + c * y; } for (int k = 0; k < 4; k++) { double x = E[k, p], y = E[k, q]; E[k, p] = c * x - s * y; E[k, q] = s * x + c * y; } }
    int m = 0; for (int i = 1; i < 4; i++) if (Q[i, i] > Q[m, m]) m = i; var o = new Shoda { S = Math.Sqrt(sa / sb), R = ZKvat(new[] { E[0, m], E[1, m], E[2, m], E[3, m] }) };
    for (int i = 0; i < 3; i++) o.T[i] = ca[i] - o.S * (o.R[i * 3] * cb[0] + o.R[i * 3 + 1] * cb[1] + o.R[i * 3 + 2] * cb[2]); return o;
  }
  public static double[] ZKvat(double[] q) { double w = q[0], x = q[1], y = q[2], z = q[3]; return new[] { 1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y), 2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x), 2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y) }; }
  public static double[] NaKvat(double[] r) { double t = r[0] + r[4] + r[8]; double[] q; if (t > 0) q = new[] { 1 + t, r[7] - r[5], r[2] - r[6], r[3] - r[1] }; else if (r[0] > r[4] && r[0] > r[8]) q = new[] { r[7] - r[5], 1 + r[0] - r[4] - r[8], r[1] + r[3], r[2] + r[6] }; else if (r[4] > r[8]) q = new[] { r[2] - r[6], r[1] + r[3], 1 - r[0] + r[4] - r[8], r[5] + r[7] }; else q = new[] { r[3] - r[1], r[2] + r[6], r[5] + r[7], 1 - r[0] - r[4] + r[8] }; double l = Math.Sqrt(q.Sum(x => x * x)); return q.Select(x => x / l).ToArray(); }
}

// Jeden ze spojovaných skenů.
class Dil {
  public Model M; public Sit Sit; public List<Cam> Kamery; public byte[] Pix; public int TW, TH; public bool Stul;   // Stul: stál na podložce, y = dolní okraj
  public Dil(Model m, List<Cam> kamery, bool stul) {
    M = m; Kamery = kamery; Stul = stul; float[] b; var sp = m.Spoj(out b); Sit = new Sit(Array.ConvertAll(b, x => (double)x), Array.ConvertAll(m.I, i => sp[i])); Sit.Duvera = Duveruj();
  }
  public void NactiBarvy() { var t = new FormatConvertedBitmap(M.Textura(8192), PixelFormats.Bgr24, null, 0); TW = t.PixelWidth; TH = t.PixelHeight; Pix = new byte[TW * TH * 3]; t.CopyPixels(Pix, TW * 3, 0); }
  // Jak dobře každé místo viděly fotky (0 až 1). Spodek na podložce nevidí žádná.
  float[] Duveruj() {
    int n = Sit.V.Length / 3; var soucet = new double[n]; var me = new Mesh { V = Array.ConvertAll(Sit.V, x => (float)x), F = Sit.F }; double tol = .015 * Sit.L; var V = Sit.V; var N = Sit.N; object zamek = new object();
    Parallel.ForEach(Kamery, new ParallelOptions { MaxDegreeOfParallelism = 8 }, k0 => {
      double zm = Math.Min(1, 480.0 / Math.Max(k0.W, k0.H)); var c = new Cam { W = (int)(k0.W * zm), H = (int)(k0.H * zm), fx = k0.fx * zm, fy = k0.fy * zm, cx = k0.cx * zm, cy = k0.cy * zm, R = k0.R, t = k0.t, C = k0.C };
      var z = Mer.Depth(me, c, null); var l = new double[n];
      for (int i = 0; i < n; i++) { double x = V[i * 3], y = V[i * 3 + 1], w = V[i * 3 + 2], dx = c.C[0] - x, dy = c.C[1] - y, dz = c.C[2] - w, d = Math.Sqrt(dx * dx + dy * dy + dz * dz), cos = (dx * N[i * 3] + dy * N[i * 3 + 1] + dz * N[i * 3 + 2]) / d; if (cos < .15) continue;
        double h = c.R[6] * x + c.R[7] * y + c.R[8] * w + c.t[2]; if (h <= 0) continue; int px = (int)(c.fx * (c.R[0] * x + c.R[1] * y + c.R[2] * w + c.t[0]) / h + c.cx), py = (int)(c.fy * (c.R[3] * x + c.R[4] * y + c.R[5] * w + c.t[1]) / h + c.cy); if (px < 0 || py < 0 || px >= c.W || py >= c.H) continue; float b = z[py * c.W + px]; if (b > 0 && h > b + tol) continue; l[i] = cos; }
      lock (zamek) for (int i = 0; i < n; i++) soucet[i] += l[i]; });
    return soucet.Select((s, i) => (float)(Hladce(.8, 4, s) * (Stul ? Hladce(.01, .05, (V[i * 3 + 1] - Sit.Lo[1]) / Sit.L) : 1))).ToArray();
  }
  public static double Hladce(double a, double b, double x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
  public void Barva(int t, double a, double b, double c, double[] o) {
    int i = M.I[t] * 2, j = M.I[t + 1] * 2, k = M.I[t + 2] * 2; double u = (a * M.UV[i] + b * M.UV[j] + c * M.UV[k]) * TW - .5, v = (a * M.UV[i + 1] + b * M.UV[j + 1] + c * M.UV[k + 1]) * TH - .5; int x = Math.Max(0, Math.Min(TW - 2, (int)Math.Floor(u))), y = Math.Max(0, Math.Min(TH - 2, (int)Math.Floor(v))); double fx = Math.Max(0, Math.Min(1, u - x)), fy = Math.Max(0, Math.Min(1, v - y)); int q = (y * TW + x) * 3, r = q + TW * 3;
    for (int m = 0; m < 3; m++) o[m] = (Pix[q + m] * (1 - fx) + Pix[q + 3 + m] * fx) * (1 - fy) + (Pix[r + m] * (1 - fx) + Pix[r + 3 + m] * fx) * fy;
  }
}

static class Spojeni {
  // ---- srovnání ----
  public static Shoda Srovnej(Dil A, Dil B, double[][] a, double[][] b, Action<double> postup, CancellationToken stop) {
    double L = A.Sit.L; var zaklad = Shoda.ZBodu(a, b); double[] c = { a.Average(p => p[0]), a.Average(p => p[1]), a.Average(p => p[2]) };
    // Čím blíž jsou body u sebe, tím víc chyba kliknutí natočí model. Podle toho široko hledat.
    double rozpeti = Math.Sqrt(a.Sum(p => (p[0] - c[0]) * (p[0] - c[0]) + (p[1] - c[1]) * (p[1] - c[1]) + (p[2] - c[2]) * (p[2] - c[2])) / 3), uhel = Math.Max(.08, Math.Min(.45, .03 * L / rozpeti)), mer = Math.Max(.04, Math.Min(.3, .025 * L / rozpeti));
    var zac = new List<Shoda>(); double[] nic = new double[3]; foreach (var z0 in new[] { zaklad, ZOkoli(A, B, a, b) }) { zac.Add(z0); foreach (double s in new[] { 0, -mer, mer }) { if (s != 0) zac.Add(z0.Uprav(c, nic, nic, s)); for (int k = 0; k < 14; k++) { double[] w = k < 6 ? new double[] { k / 2 == 0 ? 1 : 0, k / 2 == 1 ? 1 : 0, k / 2 == 2 ? 1 : 0 } : new double[] { (k & 1) * 2 - 1, (k & 2) - 1, (k - 6 & 4) / 2 - 1 }; double q = uhel * (k < 6 ? (k % 2 * 2 - 1) : 1 / Math.Sqrt(3)); zac.Add(z0.Uprav(c, w.Select(x => x * q).ToArray(), nic, s)); } } }
    int[] ha = Vzorky(A, 700), hb = Vzorky(B, 700), ja = Vzorky(A, 9000), jb = Vzorky(B, 9000); int hotovo = 0; var v = new Shoda[zac.Count];
    Parallel.For(0, zac.Count, new ParallelOptions { CancellationToken = stop, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i => { v[i] = Lad(A, B, zac[i], ha, hb, 25, .12, .02, false, stop); postup(.6 * Interlocked.Increment(ref hotovo) / zac.Count); });
    var lepsi = v.OrderBy(x => x.Skore).Take(3).ToList(); if (!lepsi.Contains(v[0])) lepsi.Add(v[0]); var konec = new List<Shoda>(); foreach (var x in lepsi) { konec.Add(Lad(A, B, x, ja, jb, 30, .03, .008, true, stop)); postup(.6 + .4 * konec.Count / lepsi.Count); }
    // Jiné řešení než to z bodů jen tehdy, když je znatelně lepší (souměrné předměty sedí ve více polohách).
    var nej = konec.OrderBy(x => x.Skore).First(); var bod = konec[lepsi.IndexOf(v[0])]; if (bod.Skore <= nej.Skore * 1.05) nej = bod;
    for (int i = 0; i < 3; i++) { double x, y, z; nej.Tam(b[i][0], b[i][1], b[i][2], out x, out y, out z); x -= a[i][0]; y -= a[i][1]; z -= a[i][2]; nej.Body = Math.Max(nej.Body, Math.Sqrt(x * x + y * y + z * z) / L); } return nej;
  }
  // DruhĂ˝ odhad pro body blĂ­zko u sebe: sklon povrchu kolem nich a pomÄ›r velikostĂ­ modelĹŻ.
  static Shoda ZOkoli(Dil A, Dil B, double[][] a, double[][] b) {
    double ra = Polomer(A.Sit), rb = Polomer(B.Sit), k = ra / rb; double[] ca, cb, na = Sklon(A.Sit, a, out ca), nb = Sklon(B.Sit, b, out cb);
    double[][] p1 = a.Select(p => p.Select((x, i) => x - ca[i]).ToArray()).ToArray(), p2 = b.Select(p => p.Select((x, i) => (x - cb[i]) * k).ToArray()).ToArray(); double h = ra; var s = Shoda.ZBodu(p1.Concat(new[] { na.Select(x => x * h).ToArray(), na.Select(x => -x * h).ToArray() }).ToArray(), p2.Concat(new[] { nb.Select(x => x * h).ToArray(), nb.Select(x => -x * h).ToArray() }).ToArray());
    s.S = k; for (int i = 0; i < 3; i++) s.T[i] = ca[i] - k * (s.R[i * 3] * cb[0] + s.R[i * 3 + 1] * cb[1] + s.R[i * 3 + 2] * cb[2]); return s;
  }
  static double Polomer(Sit s) { double[] c = new double[3]; int n = s.V.Length / 3; for (int i = 0; i < s.V.Length; i++) c[i % 3] += s.V[i] / n; double r = 0; for (int i = 0; i < s.V.Length; i++) r += (s.V[i] - c[i % 3]) * (s.V[i] - c[i % 3]) / n; return Math.Sqrt(r); }
  static double[] Sklon(Sit s, double[][] p, out double[] c) { c = new[] { p.Average(q => q[0]), p.Average(q => q[1]), p.Average(q => q[2]) }; var n = new double[3]; double r2 = .05 * s.L; r2 *= r2; for (int i = 0; i < s.V.Length; i += 3) foreach (var q in p) { double x = s.V[i] - q[0], y = s.V[i + 1] - q[1], z = s.V[i + 2] - q[2]; if (x * x + y * y + z * z < r2) for (int k = 0; k < 3; k++) n[k] += s.N[i + k]; } double l = Math.Sqrt(n.Sum(x => x * x)); return l == 0 ? new double[] { 0, 1, 0 } : n.Select(x => x / l).ToArray(); }
  static int[] Vzorky(Dil d, int n) { var r = new Random(5); var l = Enumerable.Range(0, d.Sit.V.Length / 3).Where(i => d.Sit.Duvera[i] > .5).ToArray(); if (l.Length == 0) throw new Exception("Sken nemá dost míst viděných z fotek."); return Enumerable.Range(0, n).Select(i => l[r.Next(l.Length)]).ToArray(); }

  static Shoda Lad(Dil A, Dil B, Shoda s, int[] va, int[] vb, int kroku, double od, double po, bool par, CancellationToken stop) {
    var P = A.Sit; var Q = B.Sit; double L = P.L; double[] c = { (P.Lo[0] + P.Hi[0]) / 2, (P.Lo[1] + P.Hi[1]) / 2, (P.Lo[2] + P.Hi[2]) / 2 }; int n = va.Length + vb.Length; var J = new double[n][];
    for (int it = 0; it <= kroku; it++) {
      stop.ThrowIfCancellationRequested(); bool mereni = it == kroku; double dm = mereni ? .03 * L : L * od * Math.Pow(po / od, Math.Min(1, it / (kroku * .7)));
      Action<int> jeden = i => { J[i] = null; int t; double u, v, w, x, y, z, qx, qy, qz, nx, ny, nz, mx, my, mz, r;
        if (i < va.Length) { int p = va[i] * 3; double ax = P.V[p], ay = P.V[p + 1], az = P.V[p + 2]; s.Zpet(ax, ay, az, out qx, out qy, out qz); r = Q.Nejbliz(qx, qy, qz, dm / s.S, out t, out u, out v, out w); if (t < 0) { if (mereni) J[i] = new[] { 1.0 }; return; } if (Q.Dv(t, u, v, w) < .4) return; Q.Norm(t, u, v, w, out nx, out ny, out nz);
          Bod(Q, t, u, v, w, out qx, out qy, out qz); s.Tam(qx, qy, qz, out x, out y, out z); Otoc(s.R, ref nx, ref ny, ref nz); if (nx * P.N[p] + ny * P.N[p + 1] + nz * P.N[p + 2] < .5) { if (mereni) J[i] = new[] { 1.0 }; return; } qx = ax; qy = ay; qz = az; r *= s.S; }
        else { int p = vb[i - va.Length] * 3; s.Tam(Q.V[p], Q.V[p + 1], Q.V[p + 2], out x, out y, out z); r = P.Nejbliz(x, y, z, dm, out t, out u, out v, out w); if (t < 0) { if (mereni) J[i] = new[] { 1.0 }; return; } if (P.Dv(t, u, v, w) < .4) return; P.Norm(t, u, v, w, out nx, out ny, out nz); mx = Q.N[p]; my = Q.N[p + 1]; mz = Q.N[p + 2]; Otoc(s.R, ref mx, ref my, ref mz); if (nx * mx + ny * my + nz * mz < .5) { if (mereni) J[i] = new[] { 1.0 }; return; } Bod(P, t, u, v, w, out qx, out qy, out qz); }
        if (mereni) { J[i] = new[] { r / dm }; return; }
        double e = nx * (x - qx) + ny * (y - qy) + nz * (z - qz), g = 1 / (1 + (e / (.25 * dm)) * (e / (.25 * dm))); x -= c[0]; y -= c[1]; z -= c[2];
        J[i] = new[] { (y * nz - z * ny) / L, (z * nx - x * nz) / L, (x * ny - y * nx) / L, nx, ny, nz, (nx * x + ny * y + nz * z) / L, -e / L, g }; };
      if (par) Parallel.For(0, n, jeden); else for (int i = 0; i < n; i++) jeden(i);
      if (mereni) { var h = J.Where(q => q != null).Select(q => q[0]).ToList(); if (h.Count == 0) { s.Skore = 1; return s; } var dobre = h.Where(q => q < 1).ToList(); s.Skore = h.Average() + (h.Count < n * .3 ? .3 * (1 - h.Count / (n * .3)) : 0); s.Odchylka = dobre.Count == 0 ? 1 : .03 * dobre.Average(); s.Prekryv = (double)dobre.Count / n; s.Souhlas = h.Count(q => q < 1 / 3.0) / (double)h.Count; return s; }
      var H = new double[7, 8]; double vaha = 0; foreach (var q in J) if (q != null) { vaha += q[8]; for (int k = 0; k < 7; k++) for (int m = 0; m < 8; m++) H[k, m] += q[8] * q[k] * q[m]; } if (vaha < 20) { s.Skore = 1; s.Odchylka = 1; return s; }
      for (int k = 0; k < 7; k++) H[k, k] += 2e-4 * vaha;   // co povrch neurčuje (otočení válce), nechat podle bodů
      for (int k = 0; k < 7; k++) { int m = k; for (int j = k + 1; j < 7; j++) if (Math.Abs(H[j, k]) > Math.Abs(H[m, k])) m = j; for (int j = 0; j < 8; j++) { double q = H[k, j]; H[k, j] = H[m, j]; H[m, j] = q; } for (int j = 0; j < 7; j++) if (j != k) { double q = H[j, k] / H[k, k]; for (int e = k; e < 8; e++) H[j, e] -= q * H[k, e]; } }
      var d = new double[7]; for (int k = 0; k < 7; k++) d[k] = Math.Max(-.15, Math.Min(.15, H[k, 7] / H[k, k])); s = s.Uprav(c, new[] { d[0], d[1], d[2] }, new[] { d[3] * L, d[4] * L, d[5] * L }, d[6]);
    }
    return s;
  }
  static void Otoc(double[] R, ref double x, ref double y, ref double z) { double a = R[0] * x + R[1] * y + R[2] * z, b = R[3] * x + R[4] * y + R[5] * z, c = R[6] * x + R[7] * y + R[8] * z; x = a; y = b; z = c; }
  static void Bod(Sit s, int t, double u, double v, double w, out double x, out double y, out double z) { int a = s.F[t] * 3, b = s.F[t + 1] * 3, c = s.F[t + 2] * 3; x = u * s.V[a] + v * s.V[b] + w * s.V[c]; y = u * s.V[a + 1] + v * s.V[b + 1] + w * s.V[c + 1]; z = u * s.V[a + 2] + v * s.V[b + 2] + w * s.V[c + 2]; }

  // ---- společný povrch ----
  // Uvnitř / vně pro celou mřížku: parita průsečíků ve třech směrech, rozhoduje většina.
  static byte[] Uvnitr(Sit s, double[] o, double vs, int[] n) {
    var hlasy = new byte[n[0] * n[1] * n[2]]; int[] kr = { 1, n[0], n[0] * n[1] };
    for (int a = 0; a < 3; a++) { int b = (a + 1) % 3, c = (a + 2) % 3; var x = new byte[hlasy.Length];
      for (int t = 0; t < s.F.Length; t += 3) { int[] v = { s.F[t], s.F[t + 1], s.F[t + 2] }; Array.Sort(v); double[] p = new double[3], q = new double[3], h = new double[3]; for (int k = 0; k < 3; k++) { p[k] = (s.V[v[k] * 3 + b] - o[b]) / vs; q[k] = (s.V[v[k] * 3 + c] - o[c]) / vs; h[k] = (s.V[v[k] * 3 + a] - o[a]) / vs; }
        double pl = (p[1] - p[0]) * (q[2] - q[0]) - (q[1] - q[0]) * (p[2] - p[0]); if (pl == 0) continue; int i0 = Math.Max(0, (int)Math.Ceiling(p.Min())), i1 = Math.Min(n[b] - 1, (int)Math.Floor(p.Max())), j0 = Math.Max(0, (int)Math.Ceiling(q.Min())), j1 = Math.Min(n[c] - 1, (int)Math.Floor(q.Max()));
        for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { double e0 = (p[1] - p[0]) * (j - q[0]) - (q[1] - q[0]) * (i - p[0]), e1 = (p[2] - p[1]) * (j - q[1]) - (q[2] - q[1]) * (i - p[1]), e2 = (p[2] - p[0]) * (j - q[0]) - (q[2] - q[0]) * (i - p[0]); bool k0 = e0 > 0, k1 = e1 > 0, k2 = e2 <= 0; if (k0 != k1 || k1 != k2) continue;
            double w = h[0] + ((h[1] - h[0]) * -e2 + (h[2] - h[0]) * e0) / pl; int z = Math.Max(0, (int)Math.Ceiling(w)); if (z < n[a]) x[i * kr[b] + j * kr[c] + z * kr[a]] ^= 1; } }
      Parallel.For(0, n[c], j => { for (int i = 0; i < n[b]; i++) { int q = i * kr[b] + j * kr[c]; byte st = 0; for (int z = 0; z < n[a]; z++, q += kr[a]) { st ^= x[q]; hlasy[q] += st; } } }); }
    return hlasy;
  }
  // Znaménková vzdálenost (uvnitř záporná) a důvěra v pásu kolem povrchu.
  static void Pole(Sit s, double[] o, double vs, int[] n, double pas, float[] D, float[] W) {
    var u = Uvnitr(s, o, vs, n); const int K = 6; int bx = (n[0] + K - 1) / K, by = (n[1] + K - 1) / K, bz = (n[2] + K - 1) / K; double kraj = K * vs * .9;
    Parallel.For(0, bx * by * bz, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, b => { int x0 = b % bx * K, y0 = b / bx % by * K, z0 = b / bx / by * K, t, minule = -1; double wa, wb, wc; double str = K / 2.0; bool blizko = s.Nejbliz(o[0] + (x0 + str) * vs, o[1] + (y0 + str) * vs, o[2] + (z0 + str) * vs, pas + kraj, out t, out wa, out wb, out wc) >= 0;
      for (int z = z0; z < Math.Min(n[2], z0 + K); z++) for (int y = y0; y < Math.Min(n[1], y0 + K); y++) for (int x = x0; x < Math.Min(n[0], x0 + K); x++) { int i = (z * n[1] + y) * n[0] + x; bool uv = u[i] >= 2; double d = blizko ? s.Nejbliz(o[0] + x * vs, o[1] + y * vs, o[2] + z * vs, pas, out t, out wa, out wb, out wc, minule) : -1; if (blizko && t >= 0) minule = t; if (d < 0) { D[i] = (float)(uv ? -pas : pas); W[i] = uv ? .5f : 1; } else { D[i] = (float)(uv ? -d : d); W[i] = (float)s.Dv(t, wa, wb, wc); } } });
  }
  public static void Slouc(Sit A, Sit B, double nesouhlas, int R, out double[] V, out int[] F) {
    double[] lo = new double[3], hi = new double[3]; for (int k = 0; k < 3; k++) { lo[k] = Math.Min(A.Lo[k], B.Lo[k]); hi[k] = Math.Max(A.Hi[k], B.Hi[k]); } double L = Math.Max(hi[0] - lo[0], Math.Max(hi[1] - lo[1], hi[2] - lo[2])), vs = L / R, pas = .06 * L; int[] n = new int[3]; double[] o = new double[3]; for (int k = 0; k < 3; k++) { n[k] = (int)Math.Ceiling((hi[k] - lo[k]) / vs) + 9; o[k] = lo[k] - 4.0137 * vs; }
    int N = n[0] * n[1] * n[2]; float[] da = new float[N], db = new float[N], wa = new float[N], wb = new float[N]; Pole(A, o, vs, n, pas, da, wa); Pole(B, o, vs, n, pas, db, wb); double s = Math.Max(.004 * L, Math.Min(.012 * L, 2 * nesouhlas)); var f = new float[N];
    // Kde se skeny shodují, průměr podle důvěry. Kde ne, platí ten, který prostor viděl prázdný: obrysy nikdy neuberou skutečný materiál, jen nechají přebytek.
    Parallel.For(0, N, i => { double a = da[i], b = db[i], p = wa[i] + 1e-3, q = wb[i] + 1e-3, pr = (p * a + q * b) / (p + q), t = Dil.Hladce(s, 2.5 * s, Math.Abs(a - b)) * Dil.Hladce(.15, .5, a > b ? wa[i] : wb[i]); f[i] = (float)(pr + t * (Math.Max(a, b) - pr)); });
    da = db = wa = wb = null; f = Rozmaz(f, n, .8); Nejvetsi(f, n); Povrch(f, n, o, vs, out V, out F);
  }
  static float[] Rozmaz(float[] f, int[] n, double s) { int r = (int)Math.Ceiling(3 * s); var k = new float[2 * r + 1]; float t = 0; for (int i = -r; i <= r; i++) t += k[i + r] = (float)Math.Exp(-i * i / (2 * s * s)); for (int i = 0; i < k.Length; i++) k[i] /= t; int[] kr = { 1, n[0], n[0] * n[1] }; for (int a = 0; a < 3; a++) { var g = new float[f.Length]; var z0 = f; int A = a; Parallel.For(0, n[2], z => { for (int y = 0; y < n[1]; y++) for (int x = 0; x < n[0]; x++) { int p = A == 0 ? x : A == 1 ? y : z, i = (z * n[1] + y) * n[0] + x; float v = 0; for (int q = -r; q <= r; q++) { int e = Math.Max(0, Math.Min(n[A] - 1, p + q)); v += k[q + r] * z0[i + (e - p) * kr[A]]; } g[i] = v; } }); f = g; } return f; }
  static void Nejvetsi(float[] f, int[] n) { var l = new int[f.Length]; int c = 0, nej = 0, nl = 0; var st = new Stack<int>(); int[] o = { 1, -1, n[0], -n[0], n[0] * n[1], -n[0] * n[1] }; for (int s = 0; s < f.Length; s++) { if (f[s] >= 0 || l[s] != 0) continue; c++; int m = 0; st.Push(s); l[s] = c; while (st.Count > 0) { int i = st.Pop(); m++; foreach (int d in o) { int j = i + d; if (j < 0 || j >= f.Length || f[j] >= 0 || l[j] != 0) continue; l[j] = c; st.Push(j); } } if (m > nej) { nej = m; nl = c; } } if (nej == 0) throw new Exception("Skeny se nepřekrývají."); for (int i = 0; i < f.Length; i++) if (l[i] != 0 && l[i] != nl) f[i] = -f[i]; }
  public static void Povrch(float[] f, int[] n, double[] o0, double vs, out double[] V, out int[] F) {
    int X = n[0], Y = n[1], Z = n[2]; var id = new int[f.Length]; var P = new List<double>(); int[] o = { 0, 1, X, X + 1, X * Y, X * Y + 1, X * Y + X, X * Y + X + 1 }; int[] E = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };
    for (int z = 0; z < Z - 1; z++) for (int y = 0; y < Y - 1; y++) for (int x = 0; x < X - 1; x++) { int i = (z * Y + y) * X + x; id[i] = -1; double sx = 0, sy = 0, sz = 0; int m = 0; for (int e = 0; e < 24; e += 2) { int a = E[e], b = E[e + 1]; float va = f[i + o[a]], vb = f[i + o[b]]; if ((va < 0) == (vb < 0)) continue; double t = va / (va - vb); sx += (a & 1) + t * ((b & 1) - (a & 1)); sy += (a >> 1 & 1) + t * ((b >> 1 & 1) - (a >> 1 & 1)); sz += (a >> 2) + t * ((b >> 2) - (a >> 2)); m++; } if (m == 0) continue; id[i] = P.Count / 3; P.Add(o0[0] + (x + sx / m) * vs); P.Add(o0[1] + (y + sy / m) * vs); P.Add(o0[2] + (z + sz / m) * vs); }
    var G = new List<int>(); int[] sd = { 1, X, X * Y }; for (int z = 1; z < Z - 1; z++) for (int y = 1; y < Y - 1; y++) for (int x = 1; x < X - 1; x++) { int i = (z * Y + y) * X + x; for (int a = 0; a < 3; a++) { bool s = f[i] < 0, t = f[i + sd[a]] < 0; if (s == t) continue; int b = sd[(a + 1) % 3], c = sd[(a + 2) % 3], q0 = id[i - b - c], q1 = id[i - c], q2 = id[i], q3 = id[i - b]; if (s) G.AddRange(new[] { q0, q1, q2, q0, q2, q3 }); else G.AddRange(new[] { q0, q2, q1, q0, q3, q2 }); } }
    V = P.ToArray(); F = G.ToArray();
  }

  // ---- barvy ----
  // Rozloží povrch na kousky promítnuté do roviny a poskládá je do čtverce textury.
  public static void Rozloz(Sit s, int T, out float[] P, out float[] UV, out int[] I, out int[] puvodni) {
    int nt = s.F.Length / 3; var V = s.V; var no = new double[nt * 3]; double plocha = 0; var hrany = new Dictionary<long, int>(nt * 3); var sous = new int[nt * 3]; for (int i = 0; i < sous.Length; i++) sous[i] = -1;
    for (int t = 0; t < nt; t++) { int a = s.F[t * 3] * 3, b = s.F[t * 3 + 1] * 3, c = s.F[t * 3 + 2] * 3; double ux = V[b] - V[a], uy = V[b + 1] - V[a + 1], uz = V[b + 2] - V[a + 2], wx = V[c] - V[a], wy = V[c + 1] - V[a + 1], wz = V[c + 2] - V[a + 2], x = uy * wz - uz * wy, y = uz * wx - ux * wz, z = ux * wy - uy * wx, l = Math.Sqrt(x * x + y * y + z * z); plocha += l / 2; if (l == 0) l = 1; no[t * 3] = x / l; no[t * 3 + 1] = y / l; no[t * 3 + 2] = z / l;
      for (int k = 0; k < 3; k++) { long p = s.F[t * 3 + k], q = s.F[t * 3 + (k + 1) % 3], kl = p < q ? p << 32 | q : q << 32 | p; int j; if (hrany.TryGetValue(kl, out j)) { sous[t * 3 + k] = j / 3; sous[j] = t; hrany.Remove(kl); } else hrany[kl] = t * 3 + k; } }
    double r = Math.Sqrt(.62 * T * T / plocha);   // texelů na jednotku
    for (int pokus = 0; ; pokus++, r *= .93) {
      if (pokus > 40) throw new Exception("Texturu se nepodařilo poskládat."); var kus = new int[nt]; for (int i = 0; i < nt; i++) kus[i] = -1; var osa = new List<int>(); var mez = new List<int[]>(); int[][] raz = new int[3][]; int[] S = new int[3], VY = new int[3]; for (int a = 0; a < 3; a++) { int u = (a + 1) % 3, v = (a + 2) % 3; S[a] = (int)((s.Hi[u] - s.Lo[u]) * r) + 3; VY[a] = (int)((s.Hi[v] - s.Lo[v]) * r) + 3; raz[a] = new int[S[a] * VY[a]]; } var fr = new Queue<int>(); var tx = new List<int>();
      for (int t0 = 0; t0 < nt; t0++) { if (kus[t0] >= 0) continue; int a = Math.Abs(no[t0 * 3]) > Math.Abs(no[t0 * 3 + 1]) ? 0 : 1; if (Math.Abs(no[t0 * 3 + 2]) > Math.Abs(no[t0 * 3 + a])) a = 2; double zn = Math.Sign(no[t0 * 3 + a]); if (zn == 0) zn = 1; int id = osa.Count, u = (a + 1) % 3, v = (a + 2) % 3; osa.Add(a); int[] m = { int.MaxValue, int.MaxValue, int.MinValue, int.MinValue }; fr.Enqueue(t0); kus[t0] = -2 - id; bool prvni = true;
        while (fr.Count > 0) { int t = fr.Dequeue(); if (kus[t] >= 0) continue; double[] px = new double[3], py = new double[3]; for (int k = 0; k < 3; k++) { int q = s.F[t * 3 + k] * 3; px[k] = (V[q + u] - s.Lo[u]) * r + 1; py[k] = (V[q + v] - s.Lo[v]) * r + 1; }
          tx.Clear(); bool volno = true; foreach (int q in Texely(px, py, S[a], VY[a], 1e-7)) { if (raz[a][q] == id + 1) { volno = false; break; } tx.Add(q); } if (!volno && !prvni) { kus[t] = -1; continue; } prvni = false; foreach (int q in tx) raz[a][q] = id + 1; kus[t] = id;
          m[0] = Math.Min(m[0], (int)px.Min()); m[1] = Math.Min(m[1], (int)py.Min()); m[2] = Math.Max(m[2], (int)px.Max() + 1); m[3] = Math.Max(m[3], (int)py.Max() + 1);
          for (int k = 0; k < 3; k++) { int j = sous[t * 3 + k]; if (j < 0 || kus[j] >= 0 || kus[j] == -2 - id || no[j * 3 + a] * zn < .4) continue; kus[j] = -2 - id; fr.Enqueue(j); } }
        mez.Add(m); }
      const int OK = 3; var por = Enumerable.Range(0, osa.Count).OrderByDescending(k => mez[k][3] - mez[k][1]).ToArray(); var pos = new int[osa.Count][]; int cx = 0, cy = 0, vys = 0; bool vejde = true; foreach (int k in por) { int w = mez[k][2] - mez[k][0] + 2 * OK, h = mez[k][3] - mez[k][1] + 2 * OK; if (w > T) { vejde = false; break; } if (cx + w > T) { cx = 0; cy += vys; vys = 0; } if (cy + h > T) { vejde = false; break; } pos[k] = new[] { cx + OK - mez[k][0], cy + OK - mez[k][1] }; cx += w; vys = Math.Max(vys, h); }
      if (!vejde) continue;
      var nove = new Dictionary<long, int>(nt); var lp = new List<float>(); var lu = new List<float>(); var pu = new List<int>(); I = new int[nt * 3];
      for (int t = 0; t < nt; t++) for (int k = 0; k < 3; k++) { int id = kus[t], q = s.F[t * 3 + k], a = osa[id], u = (a + 1) % 3, v = (a + 2) % 3, j; long kl = (long)id << 32 | (uint)q; if (!nove.TryGetValue(kl, out j)) { j = pu.Count; nove[kl] = j; pu.Add(q); for (int e = 0; e < 3; e++) lp.Add((float)V[q * 3 + e]); lu.Add((float)(((V[q * 3 + u] - s.Lo[u]) * r + 1 + pos[id][0]) / T)); lu.Add((float)(((V[q * 3 + v] - s.Lo[v]) * r + 1 + pos[id][1]) / T)); } I[t * 3 + k] = j; }
      P = lp.ToArray(); UV = lu.ToArray(); puvodni = pu.ToArray(); return;
    }
  }
  static IEnumerable<int> Texely(double[] x, double[] y, int W, int H, double eps) {
    double ar = (x[1] - x[0]) * (y[2] - y[0]) - (y[1] - y[0]) * (x[2] - x[0]); if (Math.Abs(ar) < 1e-12) yield break; int x0 = Math.Max(0, (int)Math.Ceiling(Math.Min(x[0], Math.Min(x[1], x[2])) - .5)), x1 = Math.Min(W - 1, (int)Math.Floor(Math.Max(x[0], Math.Max(x[1], x[2])) - .5)), y0 = Math.Max(0, (int)Math.Ceiling(Math.Min(y[0], Math.Min(y[1], y[2])) - .5)), y1 = Math.Min(H - 1, (int)Math.Floor(Math.Max(y[0], Math.Max(y[1], y[2])) - .5));
    for (int j = y0; j <= y1; j++) for (int i = x0; i <= x1; i++) { double p = i + .5 - x[0], q = j + .5 - y[0], b = (p * (y[2] - y[0]) - q * (x[2] - x[0])) / ar, c = ((x[1] - x[0]) * q - (y[1] - y[0]) * p) / ar; if (b > eps && c > eps && 1 - b - c > eps) yield return j * W + i; }
  }
  // barva(bod, normála, výstup BGR)
  public static byte[] Vybarvi(Sit s, float[] P, float[] UV, int[] I, int[] puv, int T, Action<double[], double[], double[]> barva, CancellationToken stop) {
    var o = new byte[T * T * 3]; var je = new byte[T * T]; Parallel.For(0, I.Length / 3, new ParallelOptions { CancellationToken = stop, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, t => { int[] q = { I[t * 3], I[t * 3 + 1], I[t * 3 + 2] }; double[] x = new double[3], y = new double[3], p = new double[3], n = new double[3], c = new double[3]; for (int k = 0; k < 3; k++) { x[k] = UV[q[k] * 2] * (double)T; y[k] = UV[q[k] * 2 + 1] * (double)T; } double ar = (x[1] - x[0]) * (y[2] - y[0]) - (y[1] - y[0]) * (x[2] - x[0]);
      foreach (int i in Texely(x, y, T, T, -1e-4)) { double e = i % T + .5 - x[0], f = i / T + .5 - y[0], b = (e * (y[2] - y[0]) - f * (x[2] - x[0])) / ar, d = ((x[1] - x[0]) * f - (y[1] - y[0]) * e) / ar, a = 1 - b - d; for (int k = 0; k < 3; k++) { p[k] = a * P[q[0] * 3 + k] + b * P[q[1] * 3 + k] + d * P[q[2] * 3 + k]; n[k] = a * s.N[puv[q[0]] * 3 + k] + b * s.N[puv[q[1]] * 3 + k] + d * s.N[puv[q[2]] * 3 + k]; } barva(p, n, c); for (int k = 0; k < 3; k++) o[i * 3 + k] = (byte)Math.Max(0, Math.Min(255, c[k] + .5)); je[i] = 1; } });
    // rozšířit barvy za okraj kousků, zbytek průměrem, aby zmenšená textura neměla tmavé švy
    double[] pr = new double[3]; long poc = 0; for (int i = 0; i < je.Length; i += 7) if (je[i] == 1) { poc++; for (int k = 0; k < 3; k++) pr[k] += o[i * 3 + k]; }
    for (int kolo = 1; kolo <= 4; kolo++) { byte z = (byte)(kolo + 1); Parallel.For(0, T, y => { for (int x = 0; x < T; x++) { int i = y * T + x; if (je[i] != 0) continue; int m = 0, a = 0, b = 0, c = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= T || Y >= T) continue; int j = Y * T + X; if (je[j] == 0 || je[j] >= z) continue; m++; a += o[j * 3]; b += o[j * 3 + 1]; c += o[j * 3 + 2]; } if (m == 0) continue; o[i * 3] = (byte)(a / m); o[i * 3 + 1] = (byte)(b / m); o[i * 3 + 2] = (byte)(c / m); je[i] = z; } }); }
    for (int i = 0; i < je.Length; i++) if (je[i] == 0) for (int k = 0; k < 3; k++) o[i * 3 + k] = (byte)(pr[k] / Math.Max(1, poc)); return o;
  }
  // Barvy bere z toho skenu, který místo viděl líp. Rozdíl v osvětlení vyrovná podle míst, která viděly oba.
  static Action<double[], double[], double[]> Michej(Dil A, Dil B, Sit Bs, Sit S) {
    double L = A.Sit.L, dos = .05 * L; Func<Dil, Sit, double[], double[], double[], double> vezmi = (d, s, p, n, c) => { int t; double a, b, e, r = s.Nejbliz(p[0], p[1], p[2], dos, out t, out a, out b, out e); if (t < 0) return 0; double x, y, z; s.Norm(t, a, b, e, out x, out y, out z); double l = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]), k = l > 0 ? (x * n[0] + y * n[1] + z * n[2]) / l : 1; d.Barva(t, a, b, e, c); return 1e-6 + s.Dv(t, a, b, e) * Math.Exp(-(r / (.008 * L)) * (r / (.008 * L))) * Dil.Hladce(.2, .8, k); };
    var pom = new[] { new List<double>(), new List<double>(), new List<double>() }; for (int i = 0; i < S.V.Length; i += 3 * Math.Max(1, S.V.Length / 90000)) { double[] p = { S.V[i], S.V[i + 1], S.V[i + 2] }, n = { S.N[i], S.N[i + 1], S.N[i + 2] }, c = new double[3], e = new double[3]; if (vezmi(A, A.Sit, p, n, c) < .5 || vezmi(B, Bs, p, n, e) < .5) continue; for (int k = 0; k < 3; k++) if (c[k] > 12 && e[k] > 12 && c[k] < 245 && e[k] < 245) pom[k].Add(Math.Log(c[k] / e[k])); }
    var g = pom.Select(l => { if (l.Count < 100) return 1; l.Sort(); return Math.Max(.5, Math.Min(2, Math.Exp(l[l.Count / 2]))); }).ToArray();
    return (p, n, c) => { var e = new double[3]; double u = vezmi(A, A.Sit, p, n, c), v = vezmi(B, Bs, p, n, e); u = u * u * u; v = v * v * v; if (u + v <= 0) { c[0] = c[1] = c[2] = 128; return; } double w = u / (u + v); for (int k = 0; k < 3; k++) c[k] = w * c[k] + (1 - w) * e[k] * g[k]; };
  }

  // Celý postup po srovnání. Kamery druhého skenu převede do souřadnic prvního.
  public static Model Spoj(Dil A, Dil B, Shoda s, Action<double> postup, CancellationToken stop, out List<Cam> kamery) {
    var bv = new double[B.Sit.V.Length]; for (int i = 0; i < bv.Length; i += 3) s.Tam(B.Sit.V[i], B.Sit.V[i + 1], B.Sit.V[i + 2], out bv[i], out bv[i + 1], out bv[i + 2]); var Bs = new Sit(bv, B.Sit.F) { Duvera = B.Sit.Duvera }; postup(.05);
    double[] V; int[] F; Slouc(A.Sit, Bs, s.Odchylka * A.Sit.L, 200, out V, out F); stop.ThrowIfCancellationRequested(); postup(.45); var S = new Sit(V, F); const int T = 4096; float[] P, UV; int[] I, puv; Rozloz(S, T, out P, out UV, out I, out puv); stop.ThrowIfCancellationRequested(); postup(.55);
    A.NactiBarvy(); B.NactiBarvy(); var px = Vybarvi(S, P, UV, I, puv, T, Michej(A, B, Bs, S), stop); A.Pix = B.Pix = null; postup(.9); kamery = new List<Cam>(A.Kamery); kamery.AddRange(B.Kamery.Select(k => Presun(k, s)));
    return new Model { P = P, UV = UV, I = I, Jpg = Jpeg(px, T) };
  }
  public static Cam Presun(Cam k, Shoda s) { var rt = new double[] { s.R[0], s.R[3], s.R[6], s.R[1], s.R[4], s.R[7], s.R[2], s.R[5], s.R[8] }; var o = new Cam { W = k.W, H = k.H, fx = k.fx, fy = k.fy, cx = k.cx, cy = k.cy, Name = k.Name, R = Shoda.Nas(k.R, rt) }; o.t = new double[3]; for (int i = 0; i < 3; i++) o.t[i] = s.S * k.t[i] - (o.R[i * 3] * s.T[0] + o.R[i * 3 + 1] * s.T[1] + o.R[i * 3 + 2] * s.T[2]); Stred(o); return o; }
  public static void Stred(Cam c) { c.C = new double[3]; for (int i = 0; i < 3; i++) c.C[i] = -(c.R[i] * c.t[0] + c.R[3 + i] * c.t[1] + c.R[6 + i] * c.t[2]); }
  public static byte[] Jpeg(byte[] bgr, int T) { var b = BitmapSource.Create(T, T, 96, 96, PixelFormats.Bgr24, null, bgr, T * 3); var e = new JpegBitmapEncoder { QualityLevel = 94 }; e.Frames.Add(BitmapFrame.Create(b)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }
}
