// Načtení GLB, rozměry, náhled a uložení STL.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Model {
  public float[] P, UV; public int[] I; public byte[] Jpg; public double[] Matice = { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };
  public int Troj { get { return I.Length / 3; } }

  public static Model Nacti(string cesta) {
    byte[] b = File.ReadAllBytes(cesta);
    int jl = BitConverter.ToInt32(b, 12), z = 28 + jl;
    var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    var j = (Dictionary<string, object>)js.DeserializeObject(Encoding.UTF8.GetString(b, 20, jl));
    var acc = (object[])j["accessors"]; var bv = (object[])j["bufferViews"];
    Func<object, string, int> C = (o, k) => { object v; return ((Dictionary<string, object>)o).TryGetValue(k, out v) ? Convert.ToInt32(v) : 0; };
    int nv = C(acc[0], "count"), ni = C(acc[2], "count");
    var m = new Model { P = new float[nv * 3], UV = new float[nv * 2], I = new int[ni] };
    Buffer.BlockCopy(b, z + C(bv[0], "byteOffset"), m.P, 0, nv * 12);
    Buffer.BlockCopy(b, z + C(bv[1], "byteOffset"), m.UV, 0, nv * 8);
    Buffer.BlockCopy(b, z + C(bv[2], "byteOffset"), m.I, 0, ni * 4);
    m.Jpg = new byte[C(bv[3], "byteLength")]; Buffer.BlockCopy(b, z + C(bv[3], "byteOffset"), m.Jpg, 0, m.Jpg.Length);
    object mo;
    if (((Dictionary<string, object>)((object[])j["nodes"])[0]).TryGetValue("matrix", out mo)) {
      var q = m.Matice = Array.ConvertAll((object[])mo, v => Convert.ToDouble(v));
      for (int i = 0; i < m.P.Length; i += 3) {
        double x = m.P[i], y = m.P[i + 1], w = m.P[i + 2];
        for (int k = 0; k < 3; k++) m.P[i + k] = (float)(q[k] * x + q[4 + k] * y + q[8 + k] * w + q[12 + k]);
      }
    }
    return m;
  }

  // GLB se stejným uspořádáním, jaké dělá skenuj.ps1. Body už jsou postavené na výšku.
  public void UlozGlb(string cil) {
    Func<double, string> F = x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture); float[] mn = { 1e30f, 1e30f, 1e30f }, mx = { -1e30f, -1e30f, -1e30f }; for (int i = 0; i < P.Length; i++) { mn[i % 3] = Math.Min(mn[i % 3], P[i]); mx[i % 3] = Math.Max(mx[i % 3], P[i]); }
    Func<float[], string> A = x => "[" + F(x[0]) + "," + F(x[1]) + "," + F(x[2]) + "]"; int lp = P.Length * 4, lu = UV.Length * 4, li = I.Length * 4, pad = (4 - Jpg.Length % 4) % 4, vse = lp + lu + li + Jpg.Length + pad;
    string js = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"3DSken\"},\"extensionsUsed\":[\"KHR_materials_unlit\"],\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"mesh\":0,\"matrix\":[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]}],\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0,\"TEXCOORD_0\":1},\"indices\":2,\"material\":0}]}],"
      + "\"materials\":[{\"doubleSided\":true,\"extensions\":{\"KHR_materials_unlit\":{}},\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0},\"metallicFactor\":0}}],\"textures\":[{\"source\":0,\"sampler\":0}],\"samplers\":[{\"magFilter\":9729,\"minFilter\":9987,\"wrapS\":33071,\"wrapT\":33071}],\"images\":[{\"mimeType\":\"image/jpeg\",\"bufferView\":3}],"
      + "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":" + P.Length / 3 + ",\"type\":\"VEC3\",\"min\":" + A(mn) + ",\"max\":" + A(mx) + "},{\"bufferView\":1,\"componentType\":5126,\"count\":" + UV.Length / 2 + ",\"type\":\"VEC2\"},{\"bufferView\":2,\"componentType\":5125,\"count\":" + I.Length + ",\"type\":\"SCALAR\"}],"
      + "\"bufferViews\":[{\"buffer\":0,\"byteOffset\":0,\"byteLength\":" + lp + "},{\"buffer\":0,\"byteOffset\":" + lp + ",\"byteLength\":" + lu + "},{\"buffer\":0,\"byteOffset\":" + (lp + lu) + ",\"byteLength\":" + li + "},{\"buffer\":0,\"byteOffset\":" + (lp + lu + li) + ",\"byteLength\":" + Jpg.Length + "}],\"buffers\":[{\"byteLength\":" + vse + "}]}";
    while (js.Length % 4 != 0) js += " "; var t = new byte[lp + lu + li]; Buffer.BlockCopy(P, 0, t, 0, lp); Buffer.BlockCopy(UV, 0, t, lp, lu); Buffer.BlockCopy(I, 0, t, lp + lu, li);
    using (var o = new BinaryWriter(File.Create(cil))) { o.Write(0x46546C67u); o.Write(2u); o.Write((uint)(28 + js.Length + vse)); o.Write((uint)js.Length); o.Write(0x4E4F534Au); o.Write(Encoding.ASCII.GetBytes(js)); o.Write((uint)vse); o.Write(0x004E4942u); o.Write(t); o.Write(Jpg); o.Write(new byte[pad]); }
  }

  // Délka, šířka (nejmenší obdélník při pohledu shora) a výška v jednotkách modelu.
  public double[] Rozmery() {
    double plocha = double.MaxValue, d = 0, s = 0, y0 = double.MaxValue, y1 = -double.MaxValue;
    int krok = Math.Max(1, P.Length / 3 / 200000) * 3;
    for (int i = 1; i < P.Length; i += 3) { y0 = Math.Min(y0, P[i]); y1 = Math.Max(y1, P[i]); }
    for (int a = 0; a < 90; a++) {
      double c = Math.Cos(a * Math.PI / 180), e = Math.Sin(a * Math.PI / 180), x0 = double.MaxValue, x1 = -double.MaxValue, z0 = double.MaxValue, z1 = -double.MaxValue;
      for (int i = 0; i < P.Length; i += krok) {
        double x = c * P[i] + e * P[i + 2], w = c * P[i + 2] - e * P[i];
        if (x < x0) x0 = x; if (x > x1) x1 = x; if (w < z0) z0 = w; if (w > z1) z1 = w;
      }
      double A = (x1 - x0) * (z1 - z0);
      if (A < plocha) { plocha = A; d = Math.Max(x1 - x0, z1 - z0); s = Math.Min(x1 - x0, z1 - z0); }
    }
    return new[] { d, s, y1 - y0 };
  }

  public BitmapSource Textura(int max) {
    using (var ms = new MemoryStream(Jpg)) {
      var hl = BitmapFrame.Create(ms, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None); int w = hl.PixelWidth, h = hl.PixelHeight;
      ms.Position = 0;
      var t = new BitmapImage(); t.BeginInit(); t.CacheOption = BitmapCacheOption.OnLoad; t.StreamSource = ms;
      if (Math.Max(w, h) > max) { if (w >= h) t.DecodePixelWidth = max; else t.DecodePixelHeight = max; }
      t.EndInit(); t.Freeze(); return t;
    }
  }

  // Obrázek modelu do přehledu.
  public BitmapSource Nahled(int N) {
    int S = N * 2; var tex = new FormatConvertedBitmap(Textura(2048), PixelFormats.Bgra32, null, 0);
    int tw = tex.PixelWidth, th = tex.PixelHeight; var tp = new int[tw * th]; tex.CopyPixels(tp, tw * 4, 0);
    double az = 0.6, el = 0.5, ca = Math.Cos(az), sa = Math.Sin(az), ce = Math.Cos(el), se = Math.Sin(el);
    int n = P.Length / 3; var q = new float[n * 3]; float x0 = float.MaxValue, x1 = -float.MaxValue, y0 = float.MaxValue, y1 = -float.MaxValue;
    for (int i = 0; i < n; i++) {
      double x = P[i * 3], y = P[i * 3 + 1], z = P[i * 3 + 2], r = ca * x - sa * z, f = sa * x + ca * z;
      float X = (float)r, Y = (float)(ce * y - se * f), Z = (float)(se * y + ce * f); q[i * 3] = X; q[i * 3 + 1] = Y; q[i * 3 + 2] = Z;
      if (X < x0) x0 = X; if (X > x1) x1 = X; if (Y < y0) y0 = Y; if (Y > y1) y1 = Y;
    }
    double k = S * .92 / Math.Max(x1 - x0, y1 - y0), ox = S / 2.0 - k * (x0 + x1) / 2, oy = S / 2.0 + k * (y0 + y1) / 2;
    var zb = new float[S * S]; for (int i = 0; i < zb.Length; i++) zb[i] = -float.MaxValue; var o = new int[S * S];
    for (int t = 0; t < I.Length; t += 3) {
      int a = I[t], b = I[t + 1], c = I[t + 2];
      double ax = q[a * 3] * k + ox, ay = oy - q[a * 3 + 1] * k, bx = q[b * 3] * k + ox - ax, by = oy - q[b * 3 + 1] * k - ay, cx = q[c * 3] * k + ox - ax, cy = oy - q[c * 3 + 1] * k - ay, ar = bx * cy - by * cx;
      if (Math.Abs(ar) < 1e-12) continue;
      int px0 = Math.Max(0, (int)Math.Ceiling(ax + Math.Min(0, Math.Min(bx, cx)) - .5)), px1 = Math.Min(S - 1, (int)Math.Floor(ax + Math.Max(0, Math.Max(bx, cx)) - .5));
      int py0 = Math.Max(0, (int)Math.Ceiling(ay + Math.Min(0, Math.Min(by, cy)) - .5)), py1 = Math.Min(S - 1, (int)Math.Floor(ay + Math.Max(0, Math.Max(by, cy)) - .5));
      for (int y = py0; y <= py1; y++) for (int x = px0; x <= px1; x++) {
        double dx = x + .5 - ax, dy = y + .5 - ay, w1 = (dx * cy - dy * cx) / ar, w2 = (bx * dy - by * dx) / ar, w0 = 1 - w1 - w2;
        if (w0 < -1e-9 || w1 < -1e-9 || w2 < -1e-9) continue;
        float z = (float)(w0 * q[a * 3 + 2] + w1 * q[b * 3 + 2] + w2 * q[c * 3 + 2]); int i = y * S + x; if (z <= zb[i]) continue; zb[i] = z;
        int u = (int)((w0 * UV[a * 2] + w1 * UV[b * 2] + w2 * UV[c * 2]) * tw), v = (int)((w0 * UV[a * 2 + 1] + w1 * UV[b * 2 + 1] + w2 * UV[c * 2 + 1]) * th);
        o[i] = tp[Math.Max(0, Math.Min(th - 1, v)) * tw + Math.Max(0, Math.Min(tw - 1, u))] | unchecked((int)0xFF000000);
      }
    }
    var ven = new int[N * N];
    for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
      int A = 0, R = 0, G = 0, B = 0;
      foreach (int i in new[] { 2 * y * S + 2 * x, 2 * y * S + 2 * x + 1, (2 * y + 1) * S + 2 * x, (2 * y + 1) * S + 2 * x + 1 }) { int c = o[i]; if (c == 0) continue; A++; R += c >> 16 & 255; G += c >> 8 & 255; B += c & 255; }
      if (A > 0) ven[y * N + x] = (A * 255 / 4) << 24 | (R / A) << 16 | (G / A) << 8 | (B / A);
    }
    var bs = BitmapSource.Create(N, N, 96, 96, PixelFormats.Bgra32, null, ven, N * 4); bs.Freeze(); return bs;
  }

  struct Bod : IEquatable<Bod> { public float X, Y, Z; public bool Equals(Bod b) { return X == b.X && Y == b.Y && Z == b.Z; } public override int GetHashCode() { return X.GetHashCode() * 397 ^ Y.GetHashCode() * 31 ^ Z.GetHashCode(); } }

  // Spojí vrcholy rozdělené kvůli textuře. Vrací číslo společného vrcholu pro každý původní.
  public int[] Spoj(out float[] body) {
    var d = new Dictionary<Bod, int>(P.Length / 3); var o = new int[P.Length / 3]; var l = new List<float>();
    for (int i = 0; i < o.Length; i++) {
      var b = new Bod { X = P[i * 3], Y = P[i * 3 + 1], Z = P[i * 3 + 2] }; int k;
      if (!d.TryGetValue(b, out k)) { k = d.Count; d[b] = k; l.Add(b.X); l.Add(b.Y); l.Add(b.Z); }
      o[i] = k;
    }
    body = l.ToArray(); return o;
  }

  // STL v milimetrech, osa Z nahoru (tak ho čeká Blender i tiskárny). pocet = 0 nechá všechny trojúhelníky.
  public static int UlozStl(Model m, string cil, double meritko, int pocet, string colmap) {
    float[] b; var s = m.Spoj(out b); var f = new int[m.I.Length]; for (int i = 0; i < f.Length; i++) f[i] = s[m.I[i]];
    if (pocet > 0 && pocet < f.Length / 3) {
      string t = Path.Combine(Path.GetTempPath(), "3DSken-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(t);
      try {
        string a = Path.Combine(t, "a.ply"), c = Path.Combine(t, "b.ply"); Ply(a, b, f);
        var si = new ProcessStartInfo(colmap, "mesh_simplifier --input_path \"" + a + "\" --output_path \"" + c + "\" --log_target stderr --MeshSimplification.target_face_ratio " + ((double)pocet / (f.Length / 3)).ToString("0.########", System.Globalization.CultureInfo.InvariantCulture)) { UseShellExecute = false, CreateNoWindow = true };
        using (var p = Process.Start(si)) { p.WaitForExit(); if (p.ExitCode != 0 || !File.Exists(c)) throw new Exception("Zjednodušení sítě se nepovedlo (kód " + p.ExitCode + ")."); }
        CtiPly(c, out b, out f);
      } finally { try { Directory.Delete(t, true); } catch (IOException) { } }
    }
    double x0 = double.MaxValue, x1 = -double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, z1 = -double.MaxValue;
    for (int i = 0; i < b.Length; i += 3) { x0 = Math.Min(x0, b[i]); x1 = Math.Max(x1, b[i]); y0 = Math.Min(y0, b[i + 1]); z0 = Math.Min(z0, b[i + 2]); z1 = Math.Max(z1, b[i + 2]); }
    double cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
    using (var w = new BinaryWriter(new BufferedStream(File.Create(cil), 1 << 20))) {
      w.Write(new byte[80]); w.Write(f.Length / 3); var v = new double[9];
      for (int i = 0; i < f.Length; i += 3) {
        for (int k = 0; k < 3; k++) { int q = f[i + k] * 3; v[k * 3] = (b[q] - cx) * meritko; v[k * 3 + 1] = -(b[q + 2] - cz) * meritko; v[k * 3 + 2] = (b[q + 1] - y0) * meritko; }
        double ax = v[3] - v[0], ay = v[4] - v[1], az = v[5] - v[2], bx = v[6] - v[0], by = v[7] - v[1], bz = v[8] - v[2], nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, l = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l == 0) l = 1;
        w.Write((float)(nx / l)); w.Write((float)(ny / l)); w.Write((float)(nz / l)); foreach (double c in v) w.Write((float)c); w.Write((ushort)0);
      }
    }
    return f.Length / 3;
  }

  static void Ply(string cil, float[] b, int[] f) {
    using (var w = new BinaryWriter(new BufferedStream(File.Create(cil), 1 << 20))) {
      w.Write(Encoding.ASCII.GetBytes("ply\nformat binary_little_endian 1.0\nelement vertex " + b.Length / 3 + "\nproperty float x\nproperty float y\nproperty float z\nelement face " + f.Length / 3 + "\nproperty list uchar int vertex_indices\nend_header\n"));
      foreach (float x in b) w.Write(x);
      for (int i = 0; i < f.Length; i += 3) { w.Write((byte)3); w.Write(f[i]); w.Write(f[i + 1]); w.Write(f[i + 2]); }
    }
  }

  static void CtiPly(string cesta, out float[] b, out int[] f) {
    using (var s = new BufferedStream(File.OpenRead(cesta), 1 << 20)) {
      int nv = 0, nf = 0, navic = 0; bool vrch = false; var sb = new StringBuilder();
      while (true) {
        sb.Clear(); int c; while ((c = s.ReadByte()) != 10) { if (c < 0) throw new Exception("Neúplný soubor PLY."); if (c != 13) sb.Append((char)c); }
        var p = sb.ToString().Split(' ');
        if (p[0] == "end_header") break;
        if (p[0] == "element") { vrch = p[1] == "vertex"; if (vrch) nv = int.Parse(p[2]); else if (p[1] == "face") nf = int.Parse(p[2]); }
        else if (p[0] == "property" && vrch) navic += p[1] == "double" ? 8 : p[1] == "uchar" || p[1] == "uint8" ? 1 : 4;
      }
      navic -= 12; var r = new BinaryReader(s); b = new float[nv * 3]; f = new int[nf * 3];
      for (int i = 0; i < nv; i++) { for (int k = 0; k < 3; k++) b[i * 3 + k] = r.ReadSingle(); if (navic > 0) r.ReadBytes(navic); }
      for (int i = 0; i < nf; i++) { if (r.ReadByte() != 3) throw new Exception("Neznámý tvar plochy v PLY."); for (int k = 0; k < 3; k++) f[i * 3 + k] = r.ReadInt32(); }
    }
  }
}
