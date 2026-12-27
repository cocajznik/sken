// Výběr společných bodů na dvou modelech a uložení spojeného skenu.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Path = System.IO.Path;

// Model, kterým jde otáčet a klepnutím na něm označit body.
class Pohled {
  static readonly Color[] Barvy = { Color.FromRgb(0xEF, 0x6A, 0x5B), Color.FromRgb(0x4C, 0xC3, 0x8A), Color.FromRgb(0x5B, 0xA8, 0xF5) };
  public readonly List<double[]> Body = new List<double[]>(); public Action Zmena; public Model M;
  readonly Grid g; readonly Viewport3D v = new Viewport3D { ClipToBounds = true }; readonly Canvas znacky = new Canvas { IsHitTestVisible = false }; readonly TextBlock hlaska;
  readonly PerspectiveCamera kam = new PerspectiveCamera { FieldOfView = 35, NearPlaneDistance = .01, FarPlaneDistance = 100 }; readonly List<Point3D> mista = new List<Point3D>(); readonly List<Vector3D> smery = new List<Vector3D>(); readonly List<Border> stitky = new List<Border>();
  double az, el, dal, k; double[] stred; Vector3D posun; Point zac, mys; bool tahne; GeometryModel3D geo; Material tex, tvar; Model3DGroup svetla;
  public bool Zamek;
  public Pohled(Grid kam3d, Brush tlum) {
    g = kam3d; hlaska = new TextBlock { Foreground = tlum, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(v); g.Children.Add(znacky); g.Children.Add(hlaska); v.Camera = kam;
    g.SizeChanged += (o, e) => { if (g.ActualHeight > 1) kam.FieldOfView = 2 * 180 / Math.PI * Math.Atan(.32 * Math.Max(1, g.ActualWidth / g.ActualHeight)); Kamera(); };
    g.MouseDown += (o, e) => { if (geo == null) return; zac = mys = e.GetPosition(g); tahne = false; g.CaptureMouse(); };
    g.MouseMove += (o, e) => { if (!g.IsMouseCaptured) return; var p = e.GetPosition(g); if (!tahne && (p - zac).Length < 5) return; tahne = true; double dx = p.X - mys.X, dy = p.Y - mys.Y; mys = p; if (e.LeftButton == MouseButtonState.Pressed) { az -= dx * .008; el = Math.Max(-1.55, Math.Min(1.55, el + dy * .008)); } else { double q = dal * .0011; posun += (-dx * q) * Pravo() + dy * q * kam.UpDirection; } Kamera(); };
    g.MouseUp += (o, e) => { if (!g.IsMouseCaptured) return; g.ReleaseMouseCapture(); if (!tahne && e.ChangedButton == MouseButton.Left) Klik(e.GetPosition(g)); };
    g.MouseWheel += (o, e) => { dal = Math.Max(.7, Math.Min(9, dal * Math.Pow(.999, e.Delta))); Kamera(); };
  }
  Vector3D Pravo() { var p = Vector3D.CrossProduct(kam.LookDirection, kam.UpDirection); p.Normalize(); return p; }
  public void Prazdny(string text) { M = null; geo = null; v.Children.Clear(); Smaz(); hlaska.Text = text; }
  public void Nastav(Model m, MeshGeometry3D sit, BitmapSource t, double[] s, double meritko, bool jenTvar) {
    M = m; stred = s; k = meritko; tex = new DiffuseMaterial(new ImageBrush(t) { ViewportUnits = BrushMappingMode.Absolute, TileMode = TileMode.Tile }); tvar = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0xC9, 0xD0, 0xCE)));
    geo = new GeometryModel3D(sit, tex); svetla = new Model3DGroup(); var vse = new Model3DGroup(); vse.Children.Add(svetla); vse.Children.Add(geo); v.Children.Clear(); v.Children.Add(new ModelVisual3D { Content = vse }); hlaska.Text = ""; az = .6; el = .5; dal = 2.8; posun = new Vector3D(); Kamera(); Povrch(jenTvar);
  }
  public void Povrch(bool jenTvar) {
    if (geo == null) return; geo.Material = geo.BackMaterial = jenTvar ? tvar : tex; svetla.Children.Clear(); if (!jenTvar) { svetla.Children.Add(new AmbientLight(Colors.White)); return; }
    svetla.Children.Add(new AmbientLight(Color.FromRgb(38, 40, 42))); svetla.Children.Add(new DirectionalLight(Color.FromRgb(190, 190, 186), new Vector3D(-.6, -1, -.5))); svetla.Children.Add(new DirectionalLight(Color.FromRgb(62, 68, 76), new Vector3D(.8, -.1, .6))); svetla.Children.Add(new DirectionalLight(Color.FromRgb(90, 90, 90), new Vector3D(.1, 1, .2)));
  }
  void Kamera() { var d = new Vector3D(Math.Cos(el) * Math.Sin(az), Math.Sin(el), Math.Cos(el) * Math.Cos(az)); kam.Position = new Point3D() + posun + d * dal; kam.LookDirection = -d * dal; kam.UpDirection = new Vector3D(-Math.Sin(el) * Math.Sin(az), Math.Cos(el), -Math.Sin(el) * Math.Cos(az)); Znacky(); }
  void Klik(Point p) {
    if (Zamek || Body.Count >= 3) return; RayMeshGeometry3DHitTestResult r = null; VisualTreeHelper.HitTest(v, null, h => { r = h as RayMeshGeometry3DHitTestResult; return r == null ? HitTestResultBehavior.Continue : HitTestResultBehavior.Stop; }, new PointHitTestParameters(p)); if (r == null) return;
    var n = r.MeshHit.Normals; var s = n[r.VertexIndex1] * r.VertexWeight1 + n[r.VertexIndex2] * r.VertexWeight2 + n[r.VertexIndex3] * r.VertexWeight3; mista.Add(r.PointHit); smery.Add(s); Body.Add(new[] { r.PointHit.X / k + stred[0], r.PointHit.Y / k + stred[1], r.PointHit.Z / k + stred[2] });
    int i = stitky.Count; var b = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Barvy[i]), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Child = new TextBlock { Text = (i + 1).ToString(), Foreground = Brushes.Black, FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; stitky.Add(b);
    var c = new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Barvy[i]), Stroke = Brushes.White, StrokeThickness = 1 }; b.Tag = c; znacky.Children.Add(c); znacky.Children.Add(b); Znacky(); if (Zmena != null) Zmena();
  }
  // Štítek je kousek vedle, samotný bod označuje malá tečka. Bod na odvrácené straně je průsvitný.
  void Znacky() {
    if (mista.Count == 0 || g.ActualWidth < 1) return; var f = kam.LookDirection; f.Normalize(); var r = Pravo(); double z0 = g.ActualWidth / 2 / Math.Tan(kam.FieldOfView * Math.PI / 360);
    for (int i = 0; i < mista.Count; i++) { var d = mista[i] - kam.Position; double z = Vector3D.DotProduct(d, f), x = g.ActualWidth / 2 + z0 * Vector3D.DotProduct(d, r) / z, y = g.ActualHeight / 2 - z0 * Vector3D.DotProduct(d, kam.UpDirection) / z; var b = stitky[i]; var c = (Ellipse)b.Tag; b.Opacity = c.Opacity = Vector3D.DotProduct(smery[i], d) < 0 ? 1 : .25; Canvas.SetLeft(c, x - 3); Canvas.SetTop(c, y - 3); Canvas.SetLeft(b, x + 6); Canvas.SetTop(b, y - 28); }
  }
  public void Zpet() { if (Body.Count == 0) return; int i = Body.Count - 1; Body.RemoveAt(i); mista.RemoveAt(i); smery.RemoveAt(i); znacky.Children.Remove((UIElement)stitky[i].Tag); znacky.Children.Remove(stitky[i]); stitky.RemoveAt(i); if (Zmena != null) Zmena(); }
  void Smaz() { while (Body.Count > 0) { var z = Zmena; Zmena = null; Zpet(); Zmena = z; } }
}

static class SpojenySken {
  public static bool Jde(Sken s) { return s.Stav == Stav.Hotovo && (s.Kvalita == "tvar" || s.Kvalita == "spojeny"); }

  // Polohy fotoaparátu z data.js, převedené do souřadnic modelu postaveného na výšku.
  public static List<Cam> Kamery(string slozka, double[] m) {
    string r; using (var t = new StreamReader(Path.Combine(slozka, "data.js"), Encoding.UTF8)) r = t.ReadLine(); var j = (Dictionary<string, object>)Pipeline.Js().DeserializeObject(r.Substring(r.IndexOf('{')).TrimEnd(';')); var o = new List<Cam>(); object v; if (!j.TryGetValue("kamery", out v) || !(v is object[])) return o; double[] mt = { m[0], m[1], m[2], m[4], m[5], m[6], m[8], m[9], m[10] };   // po sloupcích = transponovaná
    foreach (Dictionary<string, object> c in (object[])v) { Func<string, double[]> P = k => Array.ConvertAll((object[])c[k], x => Convert.ToDouble(x)); double[] q = P("q"), t = P("t"), a = P("k"); var z = new Cam { W = (int)a[0], H = (int)a[1], fx = a[2], fy = a[3], cx = a[4], cy = a[5], t = t, R = Shoda.Nas(Shoda.ZKvat(q), mt), Name = c.ContainsKey("jmeno") ? Convert.ToString(c["jmeno"]) : "" }; Spojeni.Stred(z); o.Add(z); }
    return o;
  }
  public static Dil Nacti(Sken s, Model m) { return new Dil(m, Kamery(s.Hotovo, m.Matice), s.Kvalita == "tvar"); }

  public static string Uloz(Model m, List<Cam> kamery, Sken A, Sken B, Shoda s, double ra, double rb, double minut) {
    string nazev = A.Nazev + " + " + B.Nazev, id = Pipeline.VolneId(Pipeline.Bezpecne(nazev), Pipeline.HotovoDir, Pipeline.Prijate, Pipeline.Prace), cil = Path.Combine(Pipeline.HotovoDir, id), t = cil + ".tmp"; Directory.CreateDirectory(t);
    try {
      string glb = Path.Combine(t, "model.glb"); m.UlozGlb(glb); File.Copy(Path.Combine(Pipeline.Adresar, "prohlizec.html"), Path.Combine(t, "prohlizec.html"));
      var kam = kamery.Select(c => new Dictionary<string, object> { { "q", Shoda.NaKvat(c.R) }, { "t", c.t }, { "k", new[] { c.W, c.H, c.fx, c.fy, c.cx, c.cy } }, { "jmeno", c.Name } }).ToArray();
      var d = new Dictionary<string, object> { { "nazev", nazev }, { "fotek", kamery.Count }, { "kvalita", "spojeny" }, { "minut", Math.Round(minut, 1) }, { "nepouzite", new string[0] }, { "kamery", kam }, { "trojuhelniku", m.Troj }, { "odchylka", Math.Round(s.Odchylka * 100, 2) }, { "souhlas", Math.Round(s.Souhlas, 3) }, { "prekryv", Math.Round(s.Prekryv, 3) }, { "body", Math.Round(s.Body, 3) } };
      using (var w = new StreamWriter(Path.Combine(t, "data.js"), false, new UTF8Encoding(false))) { w.Write("window.SKEN=" + Pipeline.Js().Serialize(d) + ";\nwindow.GLB=[];\n"); using (var f = File.OpenRead(glb)) { var b = new byte[3 << 22]; int n; while ((n = f.Read(b, 0, b.Length)) > 0) w.Write("GLB.push(\"" + Convert.ToBase64String(b, 0, n) + "\");\n"); } }
      // Skutečná velikost se přenese, když ji měl aspoň jeden sken.
      double mm = A.Mm > 0 ? A.Mm / ra : B.Mm > 0 ? B.Mm / rb / s.S : 0; File.WriteAllText(Path.Combine(t, "aplikace.json"), Pipeline.Js().Serialize(new Dictionary<string, object> { { "nazev", nazev }, { "mm", mm * m.Rozmery().Max() } }), new UTF8Encoding(false));
      Directory.Move(t, cil); return cil;
    } catch (Exception) { if (Directory.Exists(t)) Directory.Delete(t, true); throw; }
  }
}
