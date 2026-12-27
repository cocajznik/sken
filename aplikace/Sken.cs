// Skeny na disku, příjem z OneDrivu a spuštění výpočtu.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Media;

enum Stav { Hotovo, Ceka, VeFronte, Bezi, Chyba }

class Sken : INotifyPropertyChanged {
  public string Id, Zdroj, Hotovo, Kvalita, Chyba, Log; public int Fotek, Pouzito, Troj; public double Minut, Mm, Odchylka; public DateTime Datum; public Stav Stav; public string Postup = "";
  string nazev = ""; ImageSource nahled;
  public string Nazev { get { return nazev; } set { nazev = value; Zmena("Nazev"); } }
  public ImageSource Nahled { get { return nahled; } set { nahled = value; Zmena("Nahled"); } }
  public string Radek { get {
      switch (Stav) {
        case Stav.Bezi: return J.T("Počítá se") + " " + Postup;
        case Stav.VeFronte: return J.T("Ve frontě");
        case Stav.Chyba: return J.T("Výpočet se nepovedl");
        case Stav.Ceka: return Pipeline.Fotek(Fotek) + ", " + J.T("čeká na výpočet");
        default: return Datum.ToString(J.En ? "d MMM H:mm" : "d. M. H:mm", J.C) + ", " + Pipeline.Jmeno(Kvalita).ToLower();
      } } }
  static readonly Brush tlum = B(0xA3AEAB), ok = B(0x4CC38A), zle = B(0xEF6A5B), var = B(0xF2B84B);
  static Brush B(int c) { var b = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); return b; }
  public Brush Barva { get { return Stav == Stav.Bezi ? ok : Stav == Stav.Chyba ? zle : Stav == Stav.Hotovo ? tlum : var; } }
  public event PropertyChangedEventHandler PropertyChanged;
  void Zmena(string p) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(p)); }
  public void Obnov() { Zmena("Radek"); Zmena("Barva"); }
}

class Faze { public string Nazev; public double Vaha; public string[] Klice; public double Trvalo; public int Stav; /* 0 čeká, 1 běží, 2 hotovo */ }

static class Pipeline {
  public static string Koren, Schranka, Adresar;
  public static string Prijate { get { return Path.Combine(Koren, "prijate"); } }
  public static string HotovoDir { get { return Path.Combine(Koren, "hotovo"); } }
  public static string Prace { get { return Path.Combine(Koren, "prace"); } }
  static string Zpracovano { get { return Path.Combine(Koren, "zpracovano.txt"); } }
  public static readonly string[] Kvality = { "tvar", "rychla", "vysoka", "maximalni" };
  public static string Jmeno(string k) { return J.T(k == "tvar" ? "Přesný tvar" : k == "spojeny" ? "Spojeno ze dvou skenů" : k == "rychla" ? "Rychlý náhled" : k == "maximalni" ? "Maximální detaily" : "Jemné detaily"); }
  public static string PopisKvality(string k) {
    return J.T(k == "tvar" ? "Jen předmět bez stolu, bez propadů na lesklých místech. Asi 2 minuty."
      : k == "rychla" ? "Předmět i okolí, hrubší povrch. Několik minut."
      : k == "vysoka" ? "Předmět i okolí s jemným povrchem. Na lesklých místech dělá propady. Kolem 30 minut."
      : "Jako jemné detaily, ale z větších fotek. Trvá nejdéle, klidně přes hodinu.");
  }
  public static JavaScriptSerializer Js() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

  public static Dictionary<string, object> CtiJson(string f) { try { return File.Exists(f) ? Js().DeserializeObject(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object> : null; } catch (Exception) { return null; } }
  static string S(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null; }
  static double D(Dictionary<string, object> d, string k) { double x; return double.TryParse(S(d, k), NumberStyles.Any, CultureInfo.InvariantCulture, out x) ? x : 0; }

  public static void UlozPoznamky(Sken s) {
    string slozka = s.Hotovo ?? s.Zdroj; if (slozka == null || !Directory.Exists(slozka)) return;
    var d = new Dictionary<string, object> { { "nazev", s.Nazev }, { "mm", s.Mm }, { "chyba", s.Hotovo == null ? s.Chyba : null }, { "log", s.Log } };
    File.WriteAllText(Path.Combine(slozka, "aplikace.json"), Js().Serialize(d), new UTF8Encoding(false));
  }

  public static Sken CtiHotovy(string dir) {
    try {
      string data = Path.Combine(dir, "data.js"); if (!File.Exists(data) || !File.Exists(Path.Combine(dir, "model.glb"))) return null;
      string r; using (var t = new StreamReader(data, Encoding.UTF8)) r = t.ReadLine();
      var j = (Dictionary<string, object>)Js().DeserializeObject(r.Substring(r.IndexOf('{')).TrimEnd(';')); var p = CtiJson(Path.Combine(dir, "aplikace.json"));
      object np; int nepouz = j.TryGetValue("nepouzite", out np) && np is object[] ? ((object[])np).Length : 0;
      var s = new Sken { Id = Path.GetFileName(dir), Hotovo = dir, Stav = Stav.Hotovo, Kvalita = S(j, "kvalita") ?? "vysoka", Fotek = (int)D(j, "fotek"), Troj = (int)D(j, "trojuhelniku"), Minut = D(j, "minut"), Zdroj = S(j, "zdroj"), Log = S(j, "log"), Mm = D(p, "mm"), Odchylka = D(j, "odchylka"), Datum = File.GetLastWriteTime(Path.Combine(dir, "model.glb")) };
      s.Pouzito = s.Fotek - nepouz; s.Nazev = S(p, "nazev") ?? S(j, "nazev") ?? s.Id;
      if (s.Zdroj == null) s.Zdroj = Path.Combine(Prijate, s.Id); if (!Directory.Exists(s.Zdroj)) s.Zdroj = null;
      return s;
    } catch (Exception) { return null; }
  }

  public static string Fotek(int n) { if (J.En) return n + (n == 1 ? " photo" : " photos"); return n + (n == 1 ? " fotka" : n > 1 && n < 5 ? " fotky" : " fotek"); }
  // Skript hlásí důvod zkratkou bez diakritiky.
  public static string Duvod(string s) { return s.StartsWith("kolem predmetu") ? "kolem předmětu není dost rovné podložky" : s.StartsWith("predmet nejde") ? "předmět nejde na dost fotkách odlišit od podložky" : s.StartsWith("predmet nenalezen") ? "předmět nebyl nalezen" : s.StartsWith("shoda obrysu") ? "obrysy nesouhlasí s modelem" : s; }
  public static bool JeFoto(string f) { return Regex.IsMatch(f, @"\.jpe?g$", RegexOptions.IgnoreCase); }
  public static Sken CtiPrijaty(string dir) {
    int n = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Count(JeFoto); if (n == 0) return null; var p = CtiJson(Path.Combine(dir, "aplikace.json"));
    var s = new Sken { Id = Path.GetFileName(dir), Zdroj = dir, Fotek = n, Datum = Directory.GetCreationTime(dir), Chyba = S(p, "chyba"), Log = S(p, "log") };
    s.Nazev = S(p, "nazev") ?? S(CtiJson(Path.Combine(dir, "sken.json")), "nazev") ?? s.Id; s.Stav = string.IsNullOrEmpty(s.Chyba) ? Stav.Ceka : Stav.Chyba; return s;
  }

  public static List<Sken> CtiVse() {
    var l = new List<Sken>(); Directory.CreateDirectory(HotovoDir); Directory.CreateDirectory(Prijate);
    foreach (var d in Directory.GetDirectories(HotovoDir)) { if (d.EndsWith(".tmp")) continue; var s = CtiHotovy(d); if (s != null) l.Add(s); }
    foreach (var d in Directory.GetDirectories(Prijate)) {
      if (d.EndsWith(".tmp") || l.Any(s => s.Hotovo != null && s.Zdroj != null && string.Equals(s.Zdroj, d, StringComparison.OrdinalIgnoreCase))) continue;
      var p = CtiPrijaty(d); if (p != null) l.Add(p);
    }
    return l.OrderByDescending(s => s.Datum).ToList();
  }

  public static string Bezpecne(string s) {
    var b = new StringBuilder(); foreach (char c in s.Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c);
    string o = Regex.Replace(b.ToString(), "[^A-Za-z0-9_-]+", "-").Trim('-'); if (o == "") o = "sken"; return o.Length > 40 ? o.Substring(0, 40) : o;
  }
  // Název složky, který ještě nemá žádný model ani mezivýsledky, aby se nic nepřepsalo.
  public static string VolneId(string zaklad, params string[] kde) { string id = zaklad; for (int n = 2; kde.Any(k => Directory.Exists(Path.Combine(k, id))); n++) id = zaklad + "_" + n; return id; }

  // ---- příjem ----
  static readonly Regex zipVzor = new Regex(@"^(?<n>.+)__(?<id>[a-z0-9]+)-r(?<r>\d+)__(?<c>\d+)z(?<z>\d+)(?: ?\(?\d+\)?)?\.zip$");
  static readonly Dictionary<string, DateTime> videno = new Dictionary<string, DateTime>(); static readonly Dictionary<string, string> vadne = new Dictionary<string, string>();   // co nešlo přečíst; zkusí se znovu, až se soubor změní
  static HashSet<string> Klice() { return new HashSet<string>(File.Exists(Zpracovano) ? File.ReadAllLines(Zpracovano, Encoding.UTF8) : new string[0]); }
  static bool Volny(string f) { try { using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.None)) return true; } catch (Exception) { return false; } }

  static void Rozbal(IEnumerable<string> zipy, string cil) {
    foreach (string z in zipy) using (var a = ZipFile.OpenRead(z)) foreach (var e in a.Entries) if (Regex.IsMatch(e.Name, @"^[\w.\- ()]+\.(jpg|jpeg|json)$", RegexOptions.IgnoreCase)) {
      string c = Path.Combine(cil, e.Name); if (e.Name.ToLower() != "sken.json") for (int n = 2; File.Exists(c); n++) c = Path.Combine(cil, Path.GetFileNameWithoutExtension(e.Name) + "_" + n + Path.GetExtension(e.Name)); e.ExtractToFile(c, true); }
  }
  static void Kopiruj(IEnumerable<string> fotky, string cil) { foreach (string f in fotky) { string c = Path.Combine(cil, Path.GetFileName(f)); for (int n = 2; File.Exists(c); n++) c = Path.Combine(cil, Path.GetFileNameWithoutExtension(f) + "_" + n + Path.GetExtension(f)); File.Copy(f, c); File.SetAttributes(c, FileAttributes.Normal); } }

  static Sken Prijmi(string nazev, string id, Action<string> napln) {
    id = VolneId(id, Prijate); string cil = Path.Combine(Prijate, id), t = cil + ".tmp"; if (Directory.Exists(t)) Directory.Delete(t, true); Directory.CreateDirectory(t);
    try { napln(t); if (!Directory.EnumerateFiles(t).Any(JeFoto)) throw new Exception("Nejsou v něm žádné fotky JPEG."); Directory.Move(t, cil); }
    catch (Exception) { if (Directory.Exists(t)) Directory.Delete(t, true); throw; }
    var s = CtiPrijaty(cil); s.Nazev = nazev; UlozPoznamky(s); return s;
  }

  // Projde složku Nahrat. Vrací nově přijaté skeny, zpráva popisuje, na co se čeká.
  public static List<Sken> Zkontroluj(out string zprava) {
    zprava = null; string chyba = null; var nove = new List<Sken>(); Directory.CreateDirectory(Schranka); var klice = Klice();
    var zipy = Directory.GetFiles(Schranka, "*.zip").Select(f => new { f, m = zipVzor.Match(Path.GetFileName(f)) }).Where(x => x.m.Success);
    foreach (var g in zipy.GroupBy(x => x.m.Groups["id"].Value + "-r" + x.m.Groups["r"].Value)) {
      if (klice.Contains(g.Key)) continue;
      var casti = g.GroupBy(x => int.Parse(x.m.Groups["c"].Value)).Select(x => x.First()).ToList(); int celkem = int.Parse(casti[0].m.Groups["z"].Value); string nazev = casti[0].m.Groups["n"].Value;
      if (casti.Count < celkem) { zprava = nazev + ": dorazily " + casti.Count + " z " + celkem + " částí"; continue; }
      string otisk = g.Key + string.Concat(casti.Select(c => new FileInfo(c.f)).Select(i => "|" + i.Length + "/" + i.LastWriteTimeUtc.Ticks)), stara; if (vadne.TryGetValue(otisk, out stara)) { chyba = stara; continue; }
      if (!casti.All(c => Volny(c.f))) { zprava = nazev + ": stahuje se z OneDrivu"; continue; }
      try { nove.Add(Prijmi(nazev, Bezpecne(nazev) + "_" + g.Key, t => Rozbal(casti.Select(c => c.f), t))); File.AppendAllText(Zpracovano, g.Key + "\r\n", new UTF8Encoding(false)); }
      catch (Exception e) { vadne[otisk] = chyba = nazev + ": soubor nejde přečíst, nahraj ho znovu. " + e.Message; }
    }
    foreach (string d in Directory.GetDirectories(Schranka)) {
      var f = Directory.GetFiles(d, "*", SearchOption.AllDirectories).Where(JeFoto).ToList(); string jm = Path.GetFileName(d), klic = "slozka:" + jm + ":" + f.Count; if (f.Count == 0 || klice.Contains(klic)) continue; if (vadne.ContainsKey(klic)) { chyba = vadne[klic]; continue; }
      if (!videno.ContainsKey(klic)) videno[klic] = DateTime.Now;
      if ((DateTime.Now - videno[klic]).TotalSeconds < 60) { zprava = jm + ": čekám, jestli nepřibudou další fotky"; continue; }
      try { nove.Add(Prijmi(jm, Bezpecne(jm), t => Kopiruj(f, t))); File.AppendAllText(Zpracovano, klic + "\r\n", new UTF8Encoding(false)); } catch (Exception e) { vadne[klic] = chyba = jm + ": " + e.Message; }
    }
    zprava = chyba ?? zprava; return nove;
  }

  // Ruční přidání: fotky, složky nebo ZIPy dohromady tvoří jeden sken.
  public static Sken Pridej(string[] cesty) {
    var fotky = new List<string>(); var zipy = new List<string>(); string nazev = null; bool heic = false;
    foreach (string c in cesty) {
      if (Directory.Exists(c)) { nazev = nazev ?? Path.GetFileName(c.TrimEnd('\\')); var v = Directory.GetFiles(c, "*", SearchOption.AllDirectories); fotky.AddRange(v.Where(JeFoto)); heic |= v.Any(x => x.ToLower().EndsWith(".heic")); }
      else if (JeFoto(c)) fotky.Add(c); else if (c.ToLower().EndsWith(".zip")) zipy.Add(c); else if (c.ToLower().EndsWith(".heic")) heic = true;
    }
    if (fotky.Count == 0 && zipy.Count == 0) throw new Exception(heic ? "Fotky HEIC neumím přečíst. Nahraj je přes stránku pro focení, ta je převede na JPEG." : "Nejsou tu žádné fotky JPEG ani ZIP.");
    string klic = null;
    foreach (var g in zipy.Select(z => zipVzor.Match(Path.GetFileName(z))).Where(m => m.Success).GroupBy(m => m.Groups["id"].Value + "-r" + m.Groups["r"].Value)) {
      int z = int.Parse(g.First().Groups["z"].Value), mam = g.Select(m => m.Groups["c"].Value).Distinct().Count(); if (mam < z) throw new Exception("Sken má " + z + " části, ale přidáváš jen " + mam + ". Přidej je najednou."); nazev = nazev ?? g.First().Groups["n"].Value; klic = g.Key;
    }
    if (nazev == null) nazev = zipy.Count > 0 ? Path.GetFileNameWithoutExtension(zipy[0]) : Path.GetFileName(Path.GetDirectoryName(fotky[0]));
    if (string.IsNullOrEmpty(nazev)) nazev = "Sken " + DateTime.Now.ToString("d. M. H.mm");
    var s = Prijmi(nazev, Bezpecne(nazev) + (klic != null ? "_" + klic : ""), t => { Rozbal(zipy, t); Kopiruj(fotky, t); });
    if (klic != null && !Klice().Contains(klic)) File.AppendAllText(Zpracovano, klic + "\r\n", new UTF8Encoding(false)); return s;
  }

  // ---- výpočet ----
  public static List<Faze> Faze(string k, int fotek) {
    double m = Math.Max(.3, fotek / 80.0), t = k == "rychla" ? .4 : k == "maximalni" ? 1.6 : 1; bool tvar = k == "tvar"; var l = new List<Faze> {
      new Faze { Nazev = "Hledání společných míst na fotkách", Vaha = 58 * m * t, Klice = new[] { "Hledání", "Porovnání" } },
      new Faze { Nazev = "Poloha fotoaparátu u každé fotky", Vaha = 12 * m, Klice = new[] { "Výpočet poloh", "Narovnání", "Export", "Příprava", "Výřez", "Uložení" } },
      new Faze { Nazev = "Měření hloubky", Vaha = (tvar ? 16 : 105 * t) * m, Klice = new[] { "Hloubky", "Hustý" } },
      new Faze { Nazev = "Sestavení povrchu", Vaha = (tvar ? 14 : 105 * t) * m, Klice = new[] { "Povrch", "Zmenšení" } } };
    if (tvar) l.Add(new Faze { Nazev = "Přesný tvar z obrysů", Vaha = 13 * m, Klice = new[] { "Přesný" } }); else l.Add(new Faze { Nazev = "Zpřesnění detailů", Vaha = (k == "rychla" ? 60 : 1400 * t) * m, Klice = new[] { "Zpřesnění" } });
    l.Add(new Faze { Nazev = "Barvy a uložení", Vaha = tvar ? 12 : 90, Klice = new[] { "Textura" } }); return l;
  }
  public static string Najdi(string slozka, string exe) { string d = Path.Combine(Koren, "nastroje", slozka); try { return Directory.Exists(d) ? Directory.EnumerateFiles(d, exe, SearchOption.AllDirectories).FirstOrDefault() : null; } catch (Exception) { return null; } }
  public static bool Nastroje() { return Najdi("colmap", "colmap.exe") != null && Najdi("openmvs", "DensifyPointCloud.exe") != null && Najdi("openmvs230", "DensifyPointCloud.exe") != null; }

  // Běží ještě staré příkazové okno? Počítalo by stejné skeny podruhé.
  public static bool StareOkno() {
    try { using (var h = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE Name='powershell.exe'")) foreach (ManagementObject p in h.Get()) { string c = p["CommandLine"] as string; if (c != null && c.Contains("skenuj.ps1") && !c.Contains("-Aplikace") && !c.Contains("-Vstup") && (c.Contains("-Koren") ? c.IndexOf(Koren, StringComparison.OrdinalIgnoreCase) >= 0 : string.Equals(Koren, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "3DSken"), StringComparison.OrdinalIgnoreCase))) return true; } } catch (Exception) { }
    return false;
  }

  static string U(string s) { return "\"" + s.Replace('"', '\'').TrimEnd('\\') + "\""; }
  public static Process Spust(string skript, string argumenty, Action<string> radek, Action<int, string> konec) {
    var si = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File " + U(Path.Combine(Adresar, skript)) + " " + argumenty) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Adresar };
    var p = new Process { StartInfo = si, EnableRaisingEvents = true }; var chyby = new StringBuilder();
    p.OutputDataReceived += (o, e) => { if (e.Data != null) radek(e.Data); }; p.ErrorDataReceived += (o, e) => { if (e.Data != null) lock (chyby) chyby.AppendLine(e.Data); };
    p.Start(); Uloha.Pridej(p); p.BeginOutputReadLine(); p.BeginErrorReadLine();
    System.Threading.Tasks.Task.Run(() => { p.WaitForExit(); string ch; lock (chyby) ch = chyby.ToString(); konec(p.ExitCode, ch); }); return p;
  }
  public static Process Spocitej(Sken s, string id, string kvalita, Action<string> radek, Action<int, string> konec) {
    return Spust("skenuj.ps1", "-Aplikace -Neotvirat -Vstup " + U(s.Zdroj) + " -Nazev " + U(s.Nazev) + " -Id " + U(id) + " -Kvalita " + kvalita + " -Koren " + U(Koren), radek, konec);
  }
  public static void Zabij(Process p) { try { using (var t = Process.Start(new ProcessStartInfo("taskkill.exe", "/T /F /PID " + p.Id) { UseShellExecute = false, CreateNoWindow = true })) t.WaitForExit(8000); } catch (Exception) { } }
  public static long Velikost(string d) { try { return new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); } catch (Exception) { return 0; } }
  public static string Vel(long b) { return b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0", J.C) + " GB" : (b == 0 ? 0 : Math.Max(1, b >> 20)) + " MB"; }
}

// Když se aplikace zavře nebo spadne, Windows ukončí i rozběhnutý výpočet.
static class Uloha {
  [StructLayout(LayoutKind.Sequential)] struct Zaklad { public long A, B; public uint Limit; public UIntPtr C, D; public uint E; public UIntPtr F; public uint G, H; }
  [StructLayout(LayoutKind.Sequential)] struct Rozsirene { public Zaklad Z; public ulong A, B, C, D, E, F; public UIntPtr G, H, I, J; }
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
  [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr h, int t, ref Rozsirene i, int d);
  [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr h, IntPtr p);
  static IntPtr job;
  public static void Pridej(Process p) {
    if (job == IntPtr.Zero) { job = CreateJobObject(IntPtr.Zero, null); var i = new Rozsirene(); i.Z.Limit = 0x2000; SetInformationJobObject(job, 9, ref i, Marshal.SizeOf(typeof(Rozsirene))); }
    try { AssignProcessToJobObject(job, p.Handle); } catch (InvalidOperationException) { }
  }
}
