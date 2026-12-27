// Okno aplikace.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shell;
using System.Windows.Threading;

[assembly: AssemblyTitle("3D sken")]
[assembly: AssemblyProduct("3D sken")]
[assembly: AssemblyVersion("1.2.0.0")]

class Okno {
  const string Web = "https://cocajznik.github.io/sken/";
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
  [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
  [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h, bool i);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);

  [STAThread] static void Main(string[] a) {
    string profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), od = Environment.GetEnvironmentVariable("OneDrive");
    Pipeline.Koren = Path.Combine(profil, "3DSken"); Pipeline.Schranka = Path.Combine(string.IsNullOrEmpty(od) ? profil : od, "3DSken", "Nahrat"); Pipeline.Adresar = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
    for (int i = 0; i + 1 < a.Length; i += 2) { if (a[i] == "--koren") Pipeline.Koren = Path.GetFullPath(a[i + 1]); if (a[i] == "--schranka") Pipeline.Schranka = Path.GetFullPath(a[i + 1]); }
    bool prvni; using (new Mutex(true, "3DSken-" + Pipeline.Koren.ToLower().Replace('\\', '/'), out prvni)) {
      if (!prvni) { foreach (var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName)) if (p.MainWindowHandle != IntPtr.Zero) { ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); } return; }
      var app = new Application(); SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher)); var o = new Okno();
      app.DispatcherUnhandledException += (s, e) => { e.Handled = true; o.Zprava("Něco se nepovedlo", e.Exception.Message); };
      app.Run(o.w);
    }
  }

  readonly Window w; readonly ObservableCollection<Sken> skeny = new ObservableCollection<Sken>(); readonly List<KeyValuePair<Sken, string>> fronta = new List<KeyValuePair<Sken, string>>();
  Sken bezi; Process proces; List<Faze> faze; DateTime fazeOd, startOd; string vysledek, chyba, kvalitaBehu, poznamka; bool zruseno, stareOkno, instaluje, vyber, konci; int generace;
  bool auto = true; string vychozi = "tvar"; Sken vybrany; bool volbaVypoctu; Model model;
  T N<T>(string n) where T : class { return (T)w.FindName(n); }
  Brush Br(string k) { return (Brush)w.FindResource(k); }

  Okno() {
    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Okno.xaml")) w = (Window)XamlReader.Load(s);
    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ikona.png")) w.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    w.SourceInitialized += (o, e) => { int t = 1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref t, 4); };
    CtiNastaveni(); Zapamatuj(w); PrelozOkno(); N<TextBlock>("Verze").Text = J.T("Verze " + Verze);
    foreach (RadioButton r in N<StackPanel>("VolbyJazyk").Children) { r.IsChecked = (string)r.Tag == (J.En ? "en" : "cs"); r.Checked += (o, e) => ZmenJazyk((string)((RadioButton)o).Tag == "en"); }
    var sez = N<ListBox>("Seznam"); sez.ItemsSource = skeny; sez.SelectionChanged += (o, e) => { if (vyber) return; volbaVypoctu = false; Ukaz(sez.SelectedItem as Sken); };
    N<TextBox>("Adresa").Text = N<TextBox>("Adresa2").Text = Web; N<TextBox>("CestaNahrat").Text = Pipeline.Schranka;
    K("Pridat", Pridat); K("KopirovatAdresu", () => Kopiruj("KopirovatAdresu")); K("KopirovatAdresu2", () => Kopiruj("KopirovatAdresu2")); K("OtevritNahrat", OtevriNahrat); K("OtevritNahrat2", OtevriNahrat);
    K("Nastaveni", () => { Nastaveni(true); }); K("ZavritNastaveni", () => Nastaveni(false)); K("Uklidit", Uklidit);
    K("Prejmenovat", Prejmenovat); K("Slozka", () => Otevri(vybrany.Hotovo ?? vybrany.Zdroj)); K("Smazat", Smazat); K("Zrusit", Zrusit);
    K("UlozitStl", UlozitStl); K("UlozitGlb", UlozitGlb); K("Prohlizec", OtevriProhlizec); K("Znovu", () => { volbaVypoctu = true; Ukaz(vybrany); }); K("Zpet", () => { volbaVypoctu = false; Ukaz(vybrany); });
    K("Spocitat", () => Zarad(vybrany, Zvolena("Volby"))); K("Zaznam", () => { if (vybrany.Log != null && File.Exists(vybrany.Log)) Process.Start("notepad.exe", "\"" + vybrany.Log + "\""); });
    K("Povrch", () => { jenTvar = !jenTvar; Materialy(); });
    VsechnyVolby(); PripravSpojeni();
    var ca = N<CheckBox>("Auto"); ca.IsChecked = auto; RoutedEventHandler zmenaAuto = (o, e) => { auto = ca.IsChecked == true; UlozNastaveni(); }; ca.Checked += zmenaAuto; ca.Unchecked += zmenaAuto;
    w.DragOver += (o, e) => { bool ok = e.Data.GetDataPresent(DataFormats.FileDrop); e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; if (ok) N<Border>("Pustit").Visibility = Visibility.Visible; };
    w.DragLeave += (o, e) => { N<Border>("Pustit").Visibility = Visibility.Collapsed; };
    w.Drop += (o, e) => { N<Border>("Pustit").Visibility = Visibility.Collapsed; var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) w.Dispatcher.BeginInvoke((Action)(() => Prijmi(f))); };
    w.Closing += (o, e) => { if (bezi != null && !Potvrd("Zavřít aplikaci?", "Výpočet skenu " + bezi.Nazev + " se přeruší. Fotky zůstanou a model půjde spočítat znovu.", "Zavřít", false)) { e.Cancel = true; return; } konci = true; if (proces != null) Pipeline.Zabij(proces); };
    Ovladani3D(); Nacti(null); Upozorneni();
    var cas = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; cas.Tick += (o, e) => Postup(); cas.Start();
    Task.Run((Action)Hlidej);
  }
  void K(string n, Action a) { N<Button>(n).Click += (o, e) => a(); }
  void V(string n, bool v) { ((UIElement)w.FindName(n)).Visibility = v ? Visibility.Visible : Visibility.Collapsed; }
  void UI(Action a) { if (!konci) w.Dispatcher.BeginInvoke(a); }

  // ---- jazyk ----
  static string Verze { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }
  readonly Dictionary<DependencyObject, string> puvodni = new Dictionary<DependencyObject, string>();
  void Zapamatuj(DependencyObject o) {
    var t = o as TextBlock; var c = o as ContentControl; string s = t != null ? t.Text : c != null && !(c is Window) ? c.Content as string : null; if (!string.IsNullOrEmpty(s)) puvodni[o] = s;
    foreach (var d in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) Zapamatuj(d);
  }
  void PrelozOkno() { foreach (var p in puvodni) { var t = p.Key as TextBlock; if (t != null) t.Text = J.T(p.Value); else ((ContentControl)p.Key).Content = J.T(p.Value); } }
  void ZmenJazyk(bool en) {
    J.En = en; UlozNastaveni(); PrelozOkno(); VsechnyVolby(); Materialy(); Upozorneni(); if (model != null) VypisRozmery(vybrany, rozmery); foreach (var s in skeny) s.Obnov();
    N<TextBlock>("Prijem").Text = ""; N<TextBlock>("Verze").Text = J.T("Verze " + Verze); Nastaveni(true);
  }
  void VsechnyVolby() { Volby("Volby"); Volby("VolbyVychozi"); foreach (RadioButton r in N<StackPanel>("VolbyVychozi").Children) { r.IsChecked = (string)r.Tag == vychozi; r.Checked += (o, e) => { vychozi = (string)((RadioButton)o).Tag; UlozNastaveni(); }; } }
  void Volby(string panel) {
    N<StackPanel>(panel).Children.Clear();
    foreach (string k in Pipeline.Kvality) {
      var s = new StackPanel(); s.Children.Add(new TextBlock { Text = Pipeline.Jmeno(k), FontWeight = FontWeights.SemiBold }); s.Children.Add(new TextBlock { Text = Pipeline.PopisKvality(k), Foreground = Br("Tlum"), Margin = new Thickness(0, 2, 0, 0) });
      var r = new RadioButton { Content = s, Tag = k, GroupName = panel }; System.Windows.Automation.AutomationProperties.SetName(r, Pipeline.Jmeno(k)); N<StackPanel>(panel).Children.Add(r);
    }
  }
  string Zvolena(string panel) { foreach (RadioButton r in N<StackPanel>(panel).Children) if (r.IsChecked == true) return (string)r.Tag; return vychozi; }

  string SouborNastaveni { get { return Path.Combine(Pipeline.Koren, "aplikace.json"); } }
  void CtiNastaveni() { var d = Pipeline.CtiJson(SouborNastaveni); object v; if (d == null) return; if (d.TryGetValue("auto", out v) && v is bool) auto = (bool)v; if (d.TryGetValue("kvalita", out v) && Pipeline.Kvality.Contains(v as string)) vychozi = (string)v; if (d.TryGetValue("jazyk", out v)) J.En = (v as string) == "en"; }
  void UlozNastaveni() { Directory.CreateDirectory(Pipeline.Koren); File.WriteAllText(SouborNastaveni, Pipeline.Js().Serialize(new Dictionary<string, object> { { "auto", auto }, { "kvalita", vychozi }, { "jazyk", J.En ? "en" : "cs" } }), new UTF8Encoding(false)); }

  // ---- přehled ----
  void Nacti(string vyberId) {
    vyber = true; skeny.Clear(); foreach (var s in Pipeline.CtiVse()) skeny.Add(s); vyber = false;
    foreach (var s in skeny.ToArray()) NactiNahled(s);
    Vyber(skeny.FirstOrDefault(s => s.Id == vyberId) ?? skeny.FirstOrDefault());
  }
  void Vyber(Sken s) { vyber = true; N<ListBox>("Seznam").SelectedItem = s; vyber = false; Ukaz(s); }

  static readonly object zamekNahledu = new object();
  void NactiNahled(Sken s) {
    string hot = s.Hotovo, zdroj = s.Zdroj;
    Task.Run(() => {
      try {
        BitmapSource b;
        if (hot != null) {
          string f = Path.Combine(hot, "nahled.png");
          if (!File.Exists(f)) lock (zamekNahledu) { var n = Model.Nacti(Path.Combine(hot, "model.glb")).Nahled(640); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(n)); using (var st = File.Create(f)) enc.Save(st); }
          b = Obraz(f, 640);
        } else { b = Obraz(Directory.EnumerateFiles(zdroj, "*", SearchOption.AllDirectories).First(Pipeline.JeFoto), 160); }
        UI(() => { s.Nahled = b; if (vybrany == s && model == null) N<Image>("Obrazek").Source = s.Hotovo != null ? b : null; });
      } catch (Exception) { }
    });
  }
  static BitmapSource Obraz(string f, int sirka) { using (var s = File.OpenRead(f)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = sirka; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; } }

  void Ukaz(Sken s) {
    bool jiny = s != vybrany || (s != null && s.Hotovo != null && model == null); vybrany = s; V("PanelNastaveni", false); V("PanelSpojeni", false); V("Prazdno", s == null); V("Detail", s != null); if (s == null) return;
    bool vyp = s.Stav == Stav.Bezi || s.Stav == Stav.VeFronte, hot = s.Stav == Stav.Hotovo && !volbaVypoctu;
    V("Bezi", vyp); V("Hotovy", hot); V("Ceka", !vyp && !hot); N<TextBlock>("Nazev").Text = s.Nazev;
    N<TextBlock>("Info").Text = s.Hotovo == null ? Pipeline.Fotek(s.Fotek) : Pipeline.Jmeno(s.Kvalita) + ", " + J.T("použito " + s.Pouzito + " z " + s.Fotek + " fotek") + (s.Troj > 0 ? ", " + J.T(J.Cislo(s.Troj) + " trojúhelníků") : "") + ", " + J.T("výpočet " + Doba(s.Minut * 60));
    if (s.Kvalita == "spojeny") N<TextBlock>("Info").Text = Pipeline.Jmeno(s.Kvalita) + ", " + Pipeline.Fotek(s.Fotek) + ", " + J.T(J.Cislo(s.Troj) + " trojúhelníků") + ", " + J.T("skeny na sebe sedí s odchylkou " + s.Odchylka.ToString("0.0#", J.C) + " %");
    V("Znovu", s.Kvalita != "spojeny"); N<Button>("Spojit").IsEnabled = SpojenySken.Jde(s); ToolTipService.SetShowOnDisabled(N<Button>("Spojit"), true); N<Button>("Spojit").ToolTip = SpojenySken.Jde(s) ? null : J.T("Spojit jde jen skeny spočítané jako Přesný tvar");
    N<Button>("Prejmenovat").IsEnabled = N<Button>("Smazat").IsEnabled = !vyp; N<Button>("Znovu").IsEnabled = s.Zdroj != null; N<Button>("Znovu").ToolTip = s.Zdroj == null ? J.T("Původní fotky už nejsou v počítači") : null;
    if (vyp) { Postup(); return; }
    if (hot) { if (jiny) NactiModel(s); return; }
    N<TextBlock>("CekaText").Text = J.T(s.Stav == Stav.Chyba ? "Výpočet se nepovedl" : s.Stav == Stav.Hotovo ? "Spočítat znovu" : "Fotky jsou připravené"); N<TextBlock>("CekaText").Foreground = Br(s.Stav == Stav.Chyba ? "Zle" : "Text");
    N<TextBlock>("CekaPopis").Text = J.T(s.Stav == Stav.Chyba ? s.Chyba : s.Stav == Stav.Hotovo ? "Vznikne nový model, tenhle zůstane." : "Vyber, jaký model z nich chceš.");
    foreach (RadioButton r in N<StackPanel>("Volby").Children) r.IsChecked = (string)r.Tag == vychozi; V("Zaznam", s.Stav == Stav.Chyba && s.Log != null); V("Zpet", s.Stav == Stav.Hotovo);
  }
  static string Doba(double s) { return s < 90 ? Math.Max(1, Math.Round(s)) + " s" : s < 5400 ? Math.Round(s / 60) + " min" : (s / 3600).ToString("0.0", J.C) + " h"; }

  // ---- fronta a výpočet ----
  void Zarad(Sken s, string kvalita) {
    if (s.Zdroj == null) return; volbaVypoctu = false;
    if (s.Hotovo != null) { var n = new Sken { Id = s.Id, Zdroj = s.Zdroj, Nazev = s.Nazev, Fotek = s.Fotek, Nahled = s.Nahled, Datum = DateTime.Now }; vyber = true; skeny.Insert(0, n); vyber = false; s = n; }
    s.Stav = Stav.VeFronte; s.Chyba = null; s.Obnov(); fronta.Add(new KeyValuePair<Sken, string>(s, kvalita)); Vyber(s); Dalsi();
  }
  void Dalsi() {
    if (bezi != null || fronta.Count == 0 || stareOkno || instaluje || konci) return; if (!Pipeline.Nastroje()) { Upozorneni(); return; }
    var f = fronta[0]; fronta.RemoveAt(0); var s = f.Key; bezi = s; kvalitaBehu = f.Value; vysledek = chyba = poznamka = null; zruseno = false; faze = Pipeline.Faze(f.Value, s.Fotek); startOd = fazeOd = DateTime.Now; faze[0].Stav = 1;
    s.Stav = Stav.Bezi; s.Log = null; s.Postup = ""; s.Obnov(); SetThreadExecutionState(0x80000001);   // nenechat počítač během výpočtu usnout
    string id = Pipeline.VolneId(Path.GetFileName(s.Zdroj) , Pipeline.HotovoDir, Pipeline.Prace);
    proces = Pipeline.Spocitej(s, id, f.Value, r => UI(() => Radek(r)), (k, e) => UI(() => Konec(k, e))); if (vybrany == s) Ukaz(s);
  }
  void Radek(string r) {
    if (bezi == null || !r.StartsWith("@")) return; var p = r.Substring(1).Split(new[] { '|' }, 4);
    if (p[0] == "zacatek") { bezi.Fotek = int.Parse(p[1]); bezi.Log = p[3]; if (p[2] != kvalitaBehu) Prepni(p[2]); else { var n = Pipeline.Faze(kvalitaBehu, bezi.Fotek); for (int i = 0; i < n.Count; i++) faze[i].Vaha = n[i].Vaha; } }
    else if (p[0] == "krok") { int i = faze.FindIndex(f => f.Klice.Any(k => p[1].StartsWith(k))); if (i >= 0 && faze[i].Stav != 1) { for (int j = 0; j < i; j++) if (faze[j].Stav != 2) { faze[j].Stav = 2; if (faze[j].Trvalo == 0) faze[j].Trvalo = (DateTime.Now - fazeOd).TotalSeconds; } faze[i].Stav = 1; fazeOd = DateTime.Now; } }
    else if (p[0] == "fotky") { bezi.Pouzito = int.Parse(p[1]); int c = int.Parse(p[2]); if (bezi.Pouzito < c * .7) poznamka = "Jen " + p[1] + " z " + p[2] + " fotek na sebe navazuje. Model může být neúplný."; }
    else if (p[0] == "zmena") { Prepni(p[1]); poznamka = "Přesný tvar tu nejde použít: " + Pipeline.Duvod(p.Length > 2 ? p[2] : "") + ". Počítám jemné detaily, potrvá to déle."; }
    else if (p[0] == "vysledek") vysledek = p[1]; else if (p[0] == "chyba") chyba = string.Join("|", p.Skip(1));
    Postup();
  }
  void Prepni(string k) { kvalitaBehu = k; var n = Pipeline.Faze(k, bezi.Fotek); for (int i = 0; i < 2; i++) n[i] = faze[i]; faze = n; }
  void Konec(int kod, string err) {
    var s = bezi; if (s == null) return; bezi = null; proces = null; SetThreadExecutionState(0x80000000); w.TaskbarItemInfo.ProgressState = TaskbarItemProgressState.None; bool byl = vybrany == s;
    if (zruseno) { bool ma = skeny.Any(x => x != s && x.Zdroj == s.Zdroj); if (ma) { skeny.Remove(s); if (byl) Vyber(skeny.FirstOrDefault(x => x.Zdroj == s.Zdroj)); } else { s.Stav = Stav.Ceka; s.Obnov(); if (byl) Ukaz(s); } }
    else {
      var h = vysledek != null ? Pipeline.CtiHotovy(vysledek) : null;
      if (h != null) { h.Nazev = s.Nazev; Pipeline.UlozPoznamky(h); int i = skeny.IndexOf(s); vyber = true; skeny[i] = h; vyber = false; NactiNahled(h); if (byl) Vyber(h); }
      else { s.Stav = Stav.Chyba; s.Chyba = chyba ?? ("Výpočet neočekávaně skončil (kód " + kod + "). " + err.Trim()); if (!skeny.Any(x => x != s && x.Zdroj == s.Zdroj)) Pipeline.UlozPoznamky(s); s.Obnov(); if (byl) Ukaz(s); }
      System.Media.SystemSounds.Asterisk.Play(); if (!w.IsActive) FlashWindow(new WindowInteropHelper(w).Handle, true);
    }
    Dalsi();
  }
  void Zrusit() {
    var s = vybrany; int i = fronta.FindIndex(f => f.Key == s); if (i >= 0) { fronta.RemoveAt(i); if (skeny.Any(x => x != s && x.Zdroj == s.Zdroj)) { skeny.Remove(s); Vyber(skeny.FirstOrDefault(x => x.Zdroj == s.Zdroj)); } else { s.Stav = Stav.Ceka; s.Obnov(); Ukaz(s); } return; }
    if (bezi == s && Potvrd("Zrušit výpočet?", "Rozpočítaný model se zahodí, fotky zůstanou.", "Zrušit výpočet", true) && proces != null && bezi == s) { zruseno = true; var p = proces; Task.Run(() => Pipeline.Zabij(p)); }
  }
  void Postup() {
    double podil = 0;
    if (bezi != null) {
      double celkem = faze.Sum(f => f.Vaha), hot = 0, zbyva = 0, ted = (DateTime.Now - fazeOd).TotalSeconds; bool pres = false;
      foreach (var f in faze) if (f.Stav == 2) hot += f.Vaha; else if (f.Stav == 1) { hot += f.Vaha * Math.Min(.95, ted / f.Vaha); zbyva += Math.Max(0, f.Vaha - ted); pres = ted > f.Vaha * 1.3; } else zbyva += f.Vaha;
      podil = hot / celkem; bezi.Postup = Math.Floor(podil * 100) + " %"; bezi.Obnov(); w.TaskbarItemInfo.ProgressState = TaskbarItemProgressState.Normal; w.TaskbarItemInfo.ProgressValue = podil;
      if (vybrany == bezi) { N<ProgressBar>("Pruh").Value = podil; N<TextBlock>("Zbyva").Text = J.T(zbyva < 45 ? "Zbývá necelá minuta" : "Zbývá asi " + Math.Ceiling(zbyva / 60) + " min") + ", " + J.T("běží " + Doba((DateTime.Now - startOd).TotalSeconds)) + (pres ? ". " + J.T("Tenhle krok trvá déle než obvykle.") : ""); }
    }
    if (vybrany == null || (vybrany.Stav != Stav.Bezi && vybrany.Stav != Stav.VeFronte)) return;
    bool b = vybrany == bezi; V("Pruh", b); V("Zbyva", true); N<TextBlock>("BeziText").Text = J.T(b ? "Počítá se model (" + Pipeline.Jmeno(kvalitaBehu).ToLower() + ")" : "Čeká ve frontě"); N<Button>("Zrusit").Content = J.T(b ? "Zrušit výpočet" : "Odebrat z fronty");
    var k = N<StackPanel>("Kroky"); k.Children.Clear(); if (!b) { N<TextBlock>("Zbyva").Text = J.T(stareOkno ? "Začne, až zavřeš staré příkazové okno." : instaluje || !Pipeline.Nastroje() ? "Začne, až se stáhnou programy pro výpočet." : "Začne, až doběhne předchozí výpočet."); return; }
    foreach (var f in faze) {
      var g = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; g.Children.Add(new TextBlock { Text = f.Stav == 2 ? "✓" : f.Stav == 1 ? "●" : "○", Width = 24, Foreground = Br(f.Stav == 0 ? "Tlum" : "Ok") });
      if (f.Stav > 0) { var t = new TextBlock { Text = Doba(f.Stav == 2 ? f.Trvalo : (DateTime.Now - fazeOd).TotalSeconds), Foreground = Br("Tlum") }; DockPanel.SetDock(t, Dock.Right); g.Children.Add(t); }
      g.Children.Add(new TextBlock { Text = J.T(f.Nazev), Foreground = Br(f.Stav == 0 ? "Tlum" : "Text"), FontWeight = f.Stav == 1 ? FontWeights.SemiBold : FontWeights.Normal }); k.Children.Add(g);
    }
    if (poznamka != null) k.Children.Add(new TextBlock { Text = J.T(poznamka), Foreground = Br("Var"), Margin = new Thickness(0, 8, 0, 0) });
  }

  // ---- příjem skenů ----
  void Hlidej() {
    bool minule = false; while (!konci) {
      try {
        bool st = Pipeline.StareOkno(); if (st != minule) { minule = st; UI(() => { stareOkno = st; Upozorneni(); if (!st) { Nacti2(); Dalsi(); } }); }
        string z = null; if (!st) { var n = Pipeline.Zkontroluj(out z); foreach (var s in n) { var q = s; UI(() => Novy(q, auto)); } }
        UI(() => N<TextBlock>("Prijem").Text = J.T(st ? "Příjem je pozastavený" : z ?? "Čekám na skeny z mobilu"));
      } catch (Exception e) { string m = e.Message; UI(() => N<TextBlock>("Prijem").Text = J.T("Složku Nahrat nejde číst: " + m)); }
      Thread.Sleep(4000);
    }
  }
  // Staré okno mohlo mezitím něco spočítat: doplnit jen to, co v přehledu chybí.
  void Nacti2() { foreach (var s in Pipeline.CtiVse()) if (!skeny.Any(x => x.Id == s.Id && x.Hotovo == s.Hotovo)) { vyber = true; skeny.Insert(0, s); vyber = false; NactiNahled(s); } }
  void Novy(Sken s, bool pocitat) { vyber = true; skeny.Insert(0, s); vyber = false; NactiNahled(s); if (pocitat) { var v = vybrany; bool ukazat = v == null || bezi == null; Zarad(s, vychozi); if (!ukazat) Vyber(v); } else if (vybrany == null) Vyber(s); }
  void Pridat() { var d = new Microsoft.Win32.OpenFileDialog { Title = J.T("Vyber všechny fotky jednoho předmětu, nebo ZIP z mobilu"), Multiselect = true, Filter = J.T("Fotky JPEG a ZIP") + "|*.jpg;*.jpeg;*.zip;*.heic" }; if (d.ShowDialog(w) == true) Prijmi(d.FileNames); }
  async void Prijmi(string[] f) {
    N<Button>("Pridat").IsEnabled = false; N<TextBlock>("Prijem").Text = J.T("Kopíruji fotky…"); Sken s = null; string ch = null; try { s = await Task.Run(() => Pipeline.Pridej(f)); } catch (Exception e) { ch = e.Message; }
    N<Button>("Pridat").IsEnabled = true; if (ch != null) { Zprava("Fotky se nepodařilo přidat", ch); return; } Novy(s, false); Vyber(s);
  }

  void Upozorneni() {
    var t = N<TextBlock>("UpozorneniText"); var b = N<Button>("UpozorneniTlacitko"); bool chybi = !Pipeline.Nastroje(); V("Upozorneni", stareOkno || instaluje || chybi); b.Click -= Instaluj; V("UpozorneniTlacitko", false);
    if (stareOkno) t.Text = J.T("Ještě běží staré příkazové okno 3D sken. Zavři ho, aby se skeny nepočítaly dvakrát."); else if (instaluje) t.Text = J.T("Stahuji programy pro výpočet, chvíli to trvá…");
    else if (chybi) { t.Text = J.T("Chybí programy pro výpočet, COLMAP a OpenMVS (až 400 MB)."); b.Content = J.T("Stáhnout"); V("UpozorneniTlacitko", true); b.Click += Instaluj; }
  }
  void Instaluj(object o, RoutedEventArgs e) {
    instaluje = true; Upozorneni(); var vse = new StringBuilder();
    Pipeline.Spust("instalace.ps1", "-Koren \"" + Pipeline.Koren + "\"", r => vse.AppendLine(r), (k, ch) => UI(() => { instaluje = false; Upozorneni(); if (k != 0) Zprava("Stažení se nepovedlo", J.T("Zkontroluj připojení k internetu a zkus to znovu.") + "\n\n" + ch.Trim()); Dalsi(); }));
  }

  // ---- 3D náhled ----
  readonly PerspectiveCamera kam = new PerspectiveCamera { FieldOfView = 35, NearPlaneDistance = .01, FarPlaneDistance = 100 }; double az = .6, el = .5, dal = 2.8; Vector3D posun; Point mys; bool jenTvar; GeometryModel3D geo; Material matTex, matTvar; Model3DGroup svetla;
  void Ovladani3D() {
    var g = N<Grid>("Platno"); N<Viewport3D>("Scena").Camera = kam; Kamera(); g.SizeChanged += (o, e) => { if (g.ActualHeight > 1) kam.FieldOfView = 2 * 180 / Math.PI * Math.Atan(.32 * Math.Max(1, g.ActualWidth / g.ActualHeight)); };
    g.MouseDown += (o, e) => { if (model == null || geo == null) return; mys = e.GetPosition(g); g.CaptureMouse(); }; g.MouseUp += (o, e) => g.ReleaseMouseCapture();
    g.MouseMove += (o, e) => { if (!g.IsMouseCaptured) return; var p = e.GetPosition(g); double dx = p.X - mys.X, dy = p.Y - mys.Y; mys = p; if (e.LeftButton == MouseButtonState.Pressed) { az -= dx * .008; el = Math.Max(-1.5, Math.Min(1.5, el + dy * .008)); } else { double k = dal * .0011; posun += (-dx * k) * Vector3D.CrossProduct(kam.LookDirection, kam.UpDirection) / Math.Max(1e-6, kam.LookDirection.Length) + dy * k * kam.UpDirection; } Kamera(); };
    g.MouseWheel += (o, e) => { dal = Math.Max(1.2, Math.Min(9, dal * Math.Pow(.999, e.Delta))); Kamera(); };
  }
  void Kamera() { var d = new Vector3D(Math.Cos(el) * Math.Sin(az), Math.Sin(el), Math.Cos(el) * Math.Cos(az)); kam.Position = new Point3D() + posun + d * dal; kam.LookDirection = -d * dal; kam.UpDirection = new Vector3D(-Math.Sin(el) * Math.Sin(az), Math.Cos(el), -Math.Sin(el) * Math.Cos(az)); }
  // Síť pro náhled, posunutá do počátku a zmenšená na jednotnou velikost.
  static MeshGeometry3D Trojrozmer(Model m, out double[] stred, out double k) {
    float[] b; var sp = m.Spoj(out b); var no = new Vector3D[b.Length / 3];
    for (int i = 0; i < m.I.Length; i += 3) { int x = sp[m.I[i]], y = sp[m.I[i + 1]], z = sp[m.I[i + 2]]; var u = new Vector3D(b[y * 3] - b[x * 3], b[y * 3 + 1] - b[x * 3 + 1], b[y * 3 + 2] - b[x * 3 + 2]); var v = new Vector3D(b[z * 3] - b[x * 3], b[z * 3 + 1] - b[x * 3 + 1], b[z * 3 + 2] - b[x * 3 + 2]); var n = Vector3D.CrossProduct(u, v); no[x] += n; no[y] += n; no[z] += n; }
    double[] lo = { 1e30, 1e30, 1e30 }, hi = { -1e30, -1e30, -1e30 }; for (int i = 0; i < b.Length; i++) { lo[i % 3] = Math.Min(lo[i % 3], b[i]); hi[i % 3] = Math.Max(hi[i % 3], b[i]); } stred = new[] { (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2 }; k = 1.7 / Math.Max(hi[0] - lo[0], Math.Max(hi[1] - lo[1], hi[2] - lo[2]));
    int nv = m.P.Length / 3; var P = new Point3DCollection(nv); var N3 = new Vector3DCollection(nv); var T = new PointCollection(nv);
    for (int i = 0; i < nv; i++) { P.Add(new Point3D((m.P[i * 3] - (lo[0] + hi[0]) / 2) * k, (m.P[i * 3 + 1] - (lo[1] + hi[1]) / 2) * k, (m.P[i * 3 + 2] - (lo[2] + hi[2]) / 2) * k)); var n = no[sp[i]]; if (n.LengthSquared > 0) n.Normalize(); N3.Add(n); T.Add(new Point(m.UV[i * 2], m.UV[i * 2 + 1])); }
    var me = new MeshGeometry3D { Positions = P, Normals = N3, TextureCoordinates = T, TriangleIndices = new Int32Collection(m.I) }; me.Freeze(); return me;
  }
  async void NactiModel(Sken s) {
    int g = ++generace; model = null; geo = null; var sc = N<Viewport3D>("Scena"); sc.Children.Clear(); N<Image>("Obrazek").Source = s.Nahled; N<TextBlock>("Hlaska").Text = s.Nahled == null ? J.T("Načítám model…") : ""; N<TextBlock>("Rozmery").Text = ""; V("Povrch", false); N<Button>("UlozitStl").IsEnabled = false;
    try {
      Model m = null; double[] r = null; MeshGeometry3D me = null; BitmapSource tex = null; bool maly = false;
      await Task.Run(() => {
        m = Model.Nacti(Path.Combine(s.Hotovo, "model.glb")); r = m.Rozmery(); maly = m.Troj <= 400000; if (!maly) return;
        tex = m.Textura(4096); double[] st; double me0; me = Trojrozmer(m, out st, out me0);
      });
      if (g != generace) return; model = m; s.Troj = m.Troj; VypisRozmery(s, r); N<Button>("UlozitStl").IsEnabled = true;
      if (!maly) { N<TextBlock>("Hlaska").Text = ""; N<Image>("Obrazek").Source = s.Nahled; return; }
      matTex = new DiffuseMaterial(new ImageBrush(tex) { ViewportUnits = BrushMappingMode.Absolute, TileMode = TileMode.Tile }); matTvar = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0xC9, 0xD0, 0xCE)));
      geo = new GeometryModel3D(me, matTex); svetla = new Model3DGroup(); var vse = new Model3DGroup(); vse.Children.Add(svetla); vse.Children.Add(geo); sc.Children.Add(new ModelVisual3D { Content = vse });
      az = .6; el = .5; dal = 2.8; posun = new Vector3D(); Kamera(); Materialy(); N<Image>("Obrazek").Source = null; N<TextBlock>("Hlaska").Text = ""; V("Povrch", true);
    } catch (Exception e) { if (g == generace) { N<Image>("Obrazek").Source = null; N<TextBlock>("Hlaska").Text = J.T("Model nejde načíst. " + e.Message); } }
  }
  void Materialy() {
    if (geo == null) return; geo.Material = geo.BackMaterial = jenTvar ? matTvar : matTex; svetla.Children.Clear(); N<Button>("Povrch").Content = J.T(jenTvar ? "S barvami" : "Jen tvar");
    if (!jenTvar) { svetla.Children.Add(new AmbientLight(Colors.White)); return; }
    svetla.Children.Add(new AmbientLight(Color.FromRgb(38, 40, 42))); svetla.Children.Add(new DirectionalLight(Color.FromRgb(190, 190, 186), new Vector3D(-.6, -1, -.5))); svetla.Children.Add(new DirectionalLight(Color.FromRgb(62, 68, 76), new Vector3D(.8, -.1, .6)));
  }
  double[] rozmery;
  void VypisRozmery(Sken s, double[] r) { rozmery = r; N<TextBlock>("Rozmery").Text = J.T(s.Mm > 0 ? "Velikost " + Rozm(s.Mm) : "Model zatím nemá skutečnou velikost, zadáš ji při ukládání.") + (s.Troj > 400000 ? " " + J.T("Model je velký, otáčet jím můžeš přes Díry a kvalita.") : ""); }
  string Rozm(double mm) { double k = mm / rozmery.Max(); return string.Join(" × ", rozmery.Select(x => (x * k).ToString("0.#", J.C))) + " mm (délka × šířka × výška)"; }

  // ---- ukládání ----
  async void UlozitStl() {
    var s = vybrany; var m = model; if (m == null) return; var p = new StackPanel(); p.Children.Add(new TextBlock { Text = J.T("Nejdelší rozměr předmětu v milimetrech"), Margin = new Thickness(0, 0, 0, 6) });
    var mm = new TextBox { Text = s.Mm > 0 ? s.Mm.ToString("0.##", J.C) : "" }; System.Windows.Automation.AutomationProperties.SetName(mm, J.T("Nejdelší rozměr předmětu v milimetrech")); p.Children.Add(mm); var ro = new TextBlock { Foreground = Br("Tlum"), Margin = new Thickness(0, 6, 0, 0) }; p.Children.Add(ro);
    p.Children.Add(new TextBlock { Text = J.T("Počet trojúhelníků"), Margin = new Thickness(0, 18, 0, 6) }); int pocet = 0; Button ok = null;
    foreach (int n in new[] { 0, 50000, 20000, 5000 }) { if (n >= m.Troj) continue; int q = n; var r = new RadioButton { Content = n == 0 ? J.T("Všechny (" + J.Cislo(m.Troj) + ")") : J.Cislo(n), IsChecked = n == 0 }; r.Checked += (o, e) => pocet = q; p.Children.Add(r); }
    double hod = 0; Action zm = () => { bool dobre = double.TryParse(mm.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out hod) && hod > 0 && hod < 1e6; ro.Text = J.T(dobre ? "Model bude mít " + Rozm(hod) : "Změř předmět pravítkem. Podle ostatních rozměrů poznáš, jak přesný model je."); if (ok != null) ok.IsEnabled = dobre; }; mm.TextChanged += (o, e) => zm();
    if (!Dialog("Uložit STL", p, "Uložit…", false, b => { ok = b; zm(); }, mm)) return;
    s.Mm = hod; Pipeline.UlozPoznamky(s); if (vybrany == s) VypisRozmery(s, rozmery);
    var d = new Microsoft.Win32.SaveFileDialog { Filter = "STL|*.stl", FileName = JmenoSouboru(s) + ".stl" }; if (d.ShowDialog(w) != true) return; double mer = hod / rozmery.Max(); string cil = d.FileName, ch = null; var tl = N<Button>("UlozitStl"); tl.IsEnabled = false; tl.Content = J.T("Ukládám…"); int skut = 0;
    try { skut = await Task.Run(() => Model.UlozStl(m, cil, mer, pocet, Pipeline.Najdi("colmap", "colmap.exe"))); } catch (Exception e) { ch = e.Message; }
    tl.Content = J.T("Uložit STL"); tl.IsEnabled = model != null; if (ch != null) Zprava("STL se nepodařilo uložit", ch); else N<TextBlock>("Rozmery").Text = J.T("Uloženo: " + Path.GetFileName(cil) + ", " + J.Cislo(skut) + " trojúhelníků, " + Rozm(hod));
  }
  static string JmenoSouboru(Sken s) { return string.Join("-", s.Nazev.Split(Path.GetInvalidFileNameChars())); }
  void UlozitGlb() {
    var s = vybrany; var d = new Microsoft.Win32.SaveFileDialog { Filter = "GLB|*.glb", FileName = JmenoSouboru(s) + ".glb" }; if (d.ShowDialog(w) != true) return; string z = Path.Combine(s.Hotovo, "model.glb"); if (s.Mm <= 0 || rozmery == null) { File.Copy(z, d.FileName, true); return; }
    byte[] b = File.ReadAllBytes(z); int l = BitConverter.ToInt32(b, 12); var j = (Dictionary<string, object>)Pipeline.Js().DeserializeObject(Encoding.UTF8.GetString(b, 20, l)); var uz = (Dictionary<string, object>)((object[])j["nodes"])[0]; object mo; double k = s.Mm / 1000 / rozmery.Max();   // GLB je v metrech
    var q = uz.TryGetValue("matrix", out mo) ? Array.ConvertAll((object[])mo, v => Convert.ToDouble(v)) : new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }; for (int i = 0; i < 15; i++) if (i % 4 != 3) q[i] *= k; uz["matrix"] = q;
    string t = Pipeline.Js().Serialize(j); while (Encoding.UTF8.GetByteCount(t) % 4 != 0) t += " "; byte[] n = Encoding.UTF8.GetBytes(t); int zb = b.Length - 20 - l;
    using (var o = new BinaryWriter(File.Create(d.FileName))) { o.Write(0x46546C67u); o.Write(2u); o.Write((uint)(20 + n.Length + zb)); o.Write((uint)n.Length); o.Write(0x4E4F534Au); o.Write(n); o.Write(b, 20 + l, zb); }
  }
  // Prohlížeč se obnoví z aplikace, aby i starší modely měly aktuální verzi a zvolený jazyk.
  void OtevriProhlizec() {
    string z = Path.Combine(Pipeline.Adresar, "prohlizec.html"); if (File.Exists(z)) File.WriteAllText(Path.Combine(vybrany.Hotovo, "prohlizec.html"), File.ReadAllText(z, Encoding.UTF8).Replace("<html lang=\"cs\">", "<html lang=\"" + (J.En ? "en" : "cs") + "\">"), new UTF8Encoding(false));
    Process.Start(Path.Combine(vybrany.Hotovo, "prohlizec.html"));
  }

  // ---- spojení dvou skenů ----
  Pohled pa, pb; Sken sa, sb; bool spojTvar; CancellationTokenSource spojuje; int generaceSpoj;
  void PripravSpojeni() {
    pa = new Pohled(N<Grid>("PlatnoA"), Br("Tlum")) { Zmena = StavBodu }; pb = new Pohled(N<Grid>("PlatnoB"), Br("Tlum")) { Zmena = StavBodu }; K("Spojit", VyberDruhy); K("SpojitStart", Spoj); K("ZpetBodA", pa.Zpet); K("ZpetBodB", pb.Zpet);
    K("SpojitZavrit", () => { if (spojuje != null) { spojuje.Cancel(); N<TextBlock>("SpojitStav").Text = J.T("Ruším…"); return; } Ukaz(sa); }); K("SpojitPovrch", () => { spojTvar = !spojTvar; pa.Povrch(spojTvar); pb.Povrch(spojTvar); N<Button>("SpojitPovrch").Content = J.T(spojTvar ? "S barvami" : "Jen tvar"); });
  }
  void VyberDruhy() {
    if (spojuje != null) { Zprava("Jedno spojení ještě běží", "Počkej, až doběhne. Trvá to asi minutu."); return; }
    var s = vybrany; var kdo = skeny.Where(x => x != s && SpojenySken.Jde(x)).ToList(); if (kdo.Count == 0) { Zprava("Chybí druhý sken", "Otoč předmět na jinou stranu, nafoť ho celý znovu jako nový sken a spočítej ho jako Přesný tvar. Pak půjdou oba spojit."); return; }
    var p = new StackPanel(); p.Children.Add(new TextBlock { Text = J.T("Vyber sken téhož předmětu v jiné poloze."), Foreground = Br("Tlum"), Margin = new Thickness(0, 0, 0, 12) }); var l = new StackPanel(); Sken druhy = kdo[0];
    foreach (var x in kdo) { var y = x; var t = new StackPanel { Orientation = Orientation.Horizontal }; t.Children.Add(new Image { Source = x.Nahled, Width = 40, Height = 40, Margin = new Thickness(0, 0, 10, 0) }); var u = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; u.Children.Add(new TextBlock { Text = x.Nazev, FontWeight = FontWeights.SemiBold }); u.Children.Add(new TextBlock { Text = x.Radek, Foreground = Br("Tlum"), FontSize = 12.5 }); t.Children.Add(u); var r = new RadioButton { Content = t, GroupName = "Druhy", IsChecked = x == druhy }; System.Windows.Automation.AutomationProperties.SetName(r, x.Nazev); r.Checked += (o, e) => druhy = y; l.Children.Add(r); }
    p.Children.Add(new ScrollViewer { Content = l, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); if (!Dialog("S kterým skenem spojit?", p, "Vybrat", false, null, null)) return; OtevriSpojeni(s, druhy);
  }
  async void OtevriSpojeni(Sken a, Sken b) {
    sa = a; sb = b; int g = ++generaceSpoj; V("Detail", false); V("PanelSpojeni", true); V("SpojitPrubeh", false); N<TextBlock>("NazevA").Text = a.Nazev; N<TextBlock>("NazevB").Text = b.Nazev; pa.Prazdny(J.T("Načítám model…")); pb.Prazdny(J.T("Načítám model…")); pa.Zamek = pb.Zamek = false; N<Button>("SpojitZavrit").Content = J.T("Zpět k modelu"); StavBodu();
    foreach (var x in new[] { new { s = a, p = pa }, new { s = b, p = pb } }) try { Model m = null; MeshGeometry3D me = null; BitmapSource t = null; double[] st = null; double k = 0; await Task.Run(() => { m = Model.Nacti(Path.Combine(x.s.Hotovo, "model.glb")); t = m.Textura(4096); me = Trojrozmer(m, out st, out k); }); if (g != generaceSpoj) return; x.p.Nastav(m, me, t, st, k, spojTvar); } catch (Exception e) { if (g == generaceSpoj) x.p.Prazdny(J.T("Model nejde načíst. " + e.Message)); }
  }
  void StavBodu() {
    int a = pa.Body.Count, b = pb.Body.Count; bool jde = a == 3 && b == 3; N<Button>("SpojitStart").IsEnabled = jde && spojuje == null; N<Button>("ZpetBodA").IsEnabled = a > 0 && spojuje == null; N<Button>("ZpetBodB").IsEnabled = b > 0 && spojuje == null;
    N<TextBlock>("SpojitNavod").Text = J.T(jde ? "Body jsou označené. Srovnání už program doladí sám." : "Klepni na tři stejná místa na obou modelech, ve stejném pořadí. Tažením model otočíš, kolečkem přiblížíš. Malá nepřesnost nevadí, pořadí musí souhlasit.");
  }
  async void Spoj() {
    if (spojuje != null || pa.Body.Count != 3 || pb.Body.Count != 3) return; Sken a = sa, b = sb; int g = generaceSpoj; var od = DateTime.Now; var c = spojuje = new CancellationTokenSource(); pa.Zamek = pb.Zamek = true; StavBodu(); V("SpojitPrubeh", true); var pr = N<ProgressBar>("SpojitPruh"); pr.Value = 0; N<TextBlock>("SpojitStav").Text = J.T("Srovnávám skeny"); N<Button>("SpojitZavrit").Content = J.T("Zrušit spojování");
    double[][] ba = pa.Body.ToArray(), bb = pb.Body.ToArray(); Model ma = pa.M, mb = pb.M; string cil = null, ch = null; Shoda s = null; Dil A = null, B = null; Action<double> po = x => UI(() => pr.Value = x);
    try {
      await Task.Run(() => { A = SpojenySken.Nacti(a, ma); B = SpojenySken.Nacti(b, mb); s = Spojeni.Srovnej(A, B, ba, bb, x => po(.05 + .3 * x), c.Token); });
      if ((s.Odchylka < .012 && s.Souhlas > .35 && s.Body < .12) || Potvrd("Skeny na sebe dobře nesedí", "Buď body neoznačují stejná místa, nebo se předmět mezi skeny změnil. Zkus body označit znovu.", "Spojit i tak", true)) {
        N<TextBlock>("SpojitStav").Text = J.T("Skládám společný povrch"); await Task.Run(() => { List<Cam> km; var m = Spojeni.Spoj(A, B, s, x => po(.35 + .6 * x), c.Token, out km); cil = SpojenySken.Uloz(m, km, a, b, s, ma.Rozmery().Max(), mb.Rozmery().Max(), (DateTime.Now - od).TotalMinutes); });
      }
    } catch (OperationCanceledException) { } catch (AggregateException e) { ch = e.Flatten().InnerExceptions[0].Message; } catch (Exception e) { ch = e.Message; }
    spojuje = null; pa.Zamek = pb.Zamek = false; V("SpojitPrubeh", false); N<Button>("SpojitZavrit").Content = J.T("Zpět k modelu"); StavBodu(); if (ch != null) { Zprava("Skeny se nepodařilo spojit", ch); return; } if (cil == null) return;
    bool tady = g == generaceSpoj && ((UIElement)w.FindName("PanelSpojeni")).IsVisible; var h = Pipeline.CtiHotovy(cil); vyber = true; skeny.Insert(0, h); vyber = false; NactiNahled(h); if (tady) { volbaVypoctu = false; Vyber(h); }
  }

  // ---- úpravy ----
  void Prejmenovat() { var s = vybrany; var t = new TextBox { Text = s.Nazev }; t.SelectAll(); System.Windows.Automation.AutomationProperties.SetName(t, J.T("Název")); if (!Dialog("Přejmenovat sken", t, "Přejmenovat", false, null, t) || t.Text.Trim() == "") return; s.Nazev = t.Text.Trim(); Pipeline.UlozPoznamky(s); Ukaz(s); }
  void Smazat() {
    var s = vybrany; bool spolecne = skeny.Any(x => x != s && x.Zdroj == s.Zdroj); var p = new StackPanel(); CheckBox i = null;
    p.Children.Add(new TextBlock { Text = J.T(s.Hotovo == null ? "Fotky se přesunou do koše. Soubory z mobilu na OneDrivu zůstanou." : "Model se přesune do koše.") });
    if (s.Hotovo != null && s.Zdroj != null && !spolecne) { i = new CheckBox { Content = J.T("Smazat i fotky (" + Pipeline.Vel(Pipeline.Velikost(s.Zdroj)) + "), jinak půjde model spočítat znovu"), Margin = new Thickness(0, 14, 0, 0) }; p.Children.Add(i); }
    if (!Dialog("Smazat " + s.Nazev + "?", p, "Smazat", true, null, null)) return; string zdroj = s.Zdroj;
    generace++; model = null; geo = null; N<Viewport3D>("Scena").Children.Clear(); if (s.Hotovo != null) DoKose(s.Hotovo); if (zdroj != null && !spolecne && (s.Hotovo == null || (i != null && i.IsChecked == true))) DoKose(zdroj);
    int k = skeny.IndexOf(s); vyber = true; skeny.Remove(s); vyber = false; if (s.Hotovo != null && zdroj != null && !spolecne && Directory.Exists(zdroj)) { var n = Pipeline.CtiPrijaty(zdroj); if (n != null) { n.Nazev = s.Nazev; vyber = true; skeny.Insert(k, n); vyber = false; NactiNahled(n); } }
    Vyber(skeny.Count == 0 ? null : skeny[Math.Min(k, skeny.Count - 1)]);
  }
  static void DoKose(string d) { Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(d, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
  void Otevri(string d) { if (d != null && Directory.Exists(d)) Process.Start("explorer.exe", "\"" + d + "\""); }
  void OtevriNahrat() { Directory.CreateDirectory(Pipeline.Schranka); Otevri(Pipeline.Schranka); }
  async void Kopiruj(string n) { try { Clipboard.SetText(Web); } catch (COMException) { return; } var b = N<Button>(n); object p = b.Content; b.Content = J.T("Zkopírováno"); b.IsEnabled = false; await Task.Delay(1500); b.Content = p; b.IsEnabled = true; }
  async void Nastaveni(bool v) {
    if (!v) { Ukaz(vybrany); return; } V("Prazdno", false); V("Detail", false); V("PanelSpojeni", false); V("PanelNastaveni", true); N<TextBlock>("Misto").Text = J.T("Počítám…"); long[] q = await Task.Run(() => new[] { Pipeline.Velikost(Pipeline.Prace), Pipeline.Velikost(Pipeline.HotovoDir), Pipeline.Velikost(Pipeline.Prijate) });
    N<TextBlock>("Misto").Text = J.T("Modely " + Pipeline.Vel(q[1]) + ", fotky " + Pipeline.Vel(q[2]) + ", mezivýsledky " + Pipeline.Vel(q[0]) + ". Mezivýsledky už nejsou potřeba."); N<Button>("Uklidit").IsEnabled = q[0] > 0 && bezi == null; N<Button>("Uklidit").ToolTip = bezi != null ? J.T("Půjde to, až doběhne výpočet") : null;
  }
  async void Uklidit() {
    if (bezi != null || !Potvrd("Smazat mezivýsledky?", "Smaže se obsah složky " + Pipeline.Prace + ", včetně záznamů z výpočtů. Nejde to vrátit. Modely a fotky zůstanou.", "Smazat", true)) return; N<Button>("Uklidit").IsEnabled = false; string ch = null;
    await Task.Run(() => { if (Directory.Exists(Pipeline.Prace)) foreach (string d in Directory.GetDirectories(Pipeline.Prace)) try { Directory.Delete(d, true); } catch (Exception e) { ch = e.Message; } }); if (ch != null) Zprava("Něco se nepodařilo smazat", ch); Nastaveni(true);
  }

  // ---- dialogy ----
  bool Dialog(string nadpis, UIElement obsah, string potvrzeni, bool zle, Action<Button> hotovo, UIElement prvni) {
    nadpis = J.T(nadpis);
    var d = new Window { Title = nadpis, Owner = w.IsLoaded ? w : null, Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = w.IsLoaded ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen, ShowInTaskbar = false, Background = Br("Panel"), Foreground = Br("Text"), FontFamily = w.FontFamily, FontSize = 14, UseLayoutRounding = true }; d.Resources.MergedDictionaries.Add(w.Resources);
    var p = new StackPanel { Margin = new Thickness(24, 20, 24, 22) }; p.Children.Add(new TextBlock { Text = nadpis, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) }); p.Children.Add(obsah);
    var t = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) }; var ok = new Button { Content = J.T(potvrzeni), IsDefault = true, Style = (Style)w.FindResource("Hlavni") }; if (zle) { ok.Background = Br("Zle"); ok.BorderBrush = Br("Zle"); }
    ok.Click += (o, e) => d.DialogResult = true; if (hotovo != null || prvni != null || zle || potvrzeni != "Rozumím") t.Children.Add(new Button { Content = J.T("Zpět"), IsCancel = true, Margin = new Thickness(0, 0, 8, 0) }); t.Children.Add(ok); p.Children.Add(t); d.Content = p; if (hotovo != null) hotovo(ok);
    d.SourceInitialized += (o, e) => { int x = 1; DwmSetWindowAttribute(new WindowInteropHelper(d).Handle, 20, ref x, 4); }; d.Loaded += (o, e) => { if (prvni != null) prvni.Focus(); else if (!zle) ok.Focus(); }; return d.ShowDialog() == true;
  }
  bool Potvrd(string n, string t, string ano, bool zle) { return Dialog(n, new TextBlock { Text = J.T(t) }, ano, zle, null, null); }
  void Zprava(string n, string t) { Dialog(n, new TextBlock { Text = J.T(t) }, "Rozumím", false, null, null); }
}
