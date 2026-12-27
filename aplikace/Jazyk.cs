// Překlad do angličtiny. Texty v programu jsou česky a slouží zároveň jako klíče.
// {0} zachytí proměnnou část, {0t} ji navíc přeloží.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

static class J {
  public static bool En;
  static readonly CultureInfo en = CultureInfo.GetCultureInfo("en-GB"), cs = CultureInfo.GetCultureInfo("cs-CZ");
  public static CultureInfo C { get { return En ? en : cs; } }
  public static string Cislo(int n) { return n.ToString("N0", C); }

  class Vzor { public Regex R; public string En; }
  static readonly Dictionary<string, string> presne = new Dictionary<string, string>(); static readonly List<Vzor> vzory = new List<Vzor>();
  static J() {
    for (int i = 0; i < Texty.Length; i += 2) {
      if (!Texty[i].Contains("{0")) { presne[Texty[i]] = Texty[i + 1]; continue; }
      vzory.Add(new Vzor { R = new Regex("^" + Regex.Replace(Regex.Escape(Texty[i]), @"\\\{(\d)t?}", "(?<g$1>.*?)") + "$", RegexOptions.Singleline), En = Texty[i + 1] });
    }
  }
  public static string T(string s) {
    if (!En || string.IsNullOrEmpty(s)) return s; string o; if (presne.TryGetValue(s, out o)) return o;
    foreach (var v in vzory) { var m = v.R.Match(s); if (m.Success) return Regex.Replace(v.En, @"\{(\d)(t?)}", x => { string h = m.Groups["g" + x.Groups[1].Value].Value; return x.Groups[2].Value == "t" ? T(h) : h; }); }
    return s;
  }

  static readonly string[] Texty = {
    // okno
    "Přidat fotky", "Add photos", "Skeny", "Scans", "Nastavení", "Settings",
    "Naskenuj první předmět", "Scan your first object",
    "Otevři v telefonu nebo tabletu stránku pro focení, obejdi předmět a výsledný soubor ulož na OneDrive do složky 3DSken/Nahrat. Tady se objeví sám.", "Open the capture page on your phone or tablet, walk around the object and save the resulting file to the 3DSken/Nahrat folder on OneDrive. It will show up here by itself.",
    "Kopírovat adresu", "Copy address", "Otevřít složku Nahrat", "Open the Nahrat folder", "Přejmenovat", "Rename", "Otevřít složku", "Open folder", "Smazat", "Delete",
    "Uložit STL", "Save STL", "Uložit s texturou (GLB)", "Save with texture (GLB)", "Díry a kvalita", "Holes and quality", "Spočítat znovu", "Compute again",
    "Jen tvar", "Shape only", "S barvami", "With colours", "Zrušit výpočet", "Cancel computing", "Spočítat model", "Compute model", "Zpět k modelu", "Back to model", "Zobrazit záznam", "Show log",
    "Nové skeny z mobilu", "New scans from your phone", "Po přijetí rovnou spočítat", "Compute as soon as they arrive", "Výchozí způsob výpočtu", "Default method", "Stránka pro focení", "Capture page",
    "Kopírovat", "Copy", "Složka pro skeny z mobilu", "Folder for scans from your phone", "Otevřít", "Open", "Místo na disku", "Disk space", "Smazat mezivýsledky", "Delete working files", "Hotovo", "Done",
    "Pusť sem fotky, složku nebo ZIP z mobilu", "Drop photos, a folder or a ZIP from your phone here",
    // způsoby výpočtu a postup
    "Přesný tvar", "Exact shape", "Rychlý náhled", "Quick preview", "Maximální detaily", "Maximum detail", "Jemné detaily", "Fine detail",
    "Jen předmět bez stolu, bez propadů na lesklých místech. Asi 2 minuty.", "Only the object without the table, no dents in shiny areas. About 2 minutes.",
    "Předmět i okolí, hrubší povrch. Několik minut.", "The object and its surroundings, coarser surface. A few minutes.",
    "Předmět i okolí s jemným povrchem. Na lesklých místech dělá propady. Kolem 30 minut.", "The object and its surroundings with a fine surface. Leaves dents in shiny areas. Around 30 minutes.",
    "Jako jemné detaily, ale z větších fotek. Trvá nejdéle, klidně přes hodinu.", "Like fine detail, but from larger photos. Takes the longest, possibly over an hour.",
    "Hledání společných míst na fotkách", "Finding matching spots in the photos", "Poloha fotoaparátu u každé fotky", "Camera position for each photo", "Měření hloubky", "Measuring depth", "Sestavení povrchu", "Building the surface",
    "Přesný tvar z obrysů", "Exact shape from outlines", "Zpřesnění detailů", "Refining detail", "Barvy a uložení", "Colours and saving",
    // stav skenu
    "Počítá se", "Computing", "Ve frontě", "In the queue", "Výpočet se nepovedl", "Computing failed", "čeká na výpočet", "waiting to be computed",
    "použito {0} z {1} fotek", "{0} of {1} photos used", "{0} trojúhelníků", "{0} triangles", "výpočet {0}", "computed in {0}", "Původní fotky už nejsou v počítači", "The original photos are no longer on this computer",
    "Fotky jsou připravené", "The photos are ready", "Vznikne nový model, tenhle zůstane.", "A new model will be made and this one stays.", "Vyber, jaký model z nich chceš.", "Choose the kind of model you want.",
    "Počítá se model ({0})", "Computing the model ({0})", "Čeká ve frontě", "Waiting in the queue", "Odebrat z fronty", "Remove from queue",
    "Začne, až zavřeš staré příkazové okno.", "Starts once you close the old command window.", "Začne, až se stáhnou programy pro výpočet.", "Starts once the computing tools are downloaded.", "Začne, až doběhne předchozí výpočet.", "Starts when the previous one finishes.",
    "Zbývá necelá minuta", "Less than a minute left", "Zbývá asi {0} min", "About {0} min left", "běží {0}", "running for {0}", "Tenhle krok trvá déle než obvykle.", "This step is taking longer than usual.",
    "Jen {0} z {1} fotek na sebe navazuje. Model může být neúplný.", "Only {0} of {1} photos connect to each other. The model may be incomplete.",
    "Přesný tvar tu nejde použít: {0t}. Počítám jemné detaily, potrvá to déle.", "Exact shape can't be used here: {0t}. Computing fine detail instead, which takes longer.",
    "kolem předmětu není dost rovné podložky", "there isn't enough flat surface around the object", "předmět nejde na dost fotkách odlišit od podložky", "the object can't be told apart from the surface in enough photos", "předmět nebyl nalezen", "no object was found", "obrysy nesouhlasí s modelem", "the outlines don't match the model", "hloubky se nepodařilo spočítat", "depth could not be computed",
    // chyby výpočtu
    "Málo fotek JPEG: {0}. Potřeba je aspoň 8 (doporučeno 60 a víc). Fotky HEIC nahraj přes mobilní stránku, ta je převede.", "Too few JPEG photos: {0}. At least 8 are needed (60 or more recommended). Send HEIC photos through the capture page, it converts them.",
    "Fotky se nepodařilo poskládat dohromady. Obvykle chybí překryv nebo má předmět málo detailů. Podrobnosti: {0}", "The photos could not be put together. Usually they don't overlap enough or the object has too little detail. Details: {0}",
    "Krok '{0}' selhal (kód {1}). Podrobnosti: {2}", "Step '{0}' failed (code {1}). Details: {2}", "Výpočet hustého mraku bodů selhal. Podrobnosti: {0}", "Computing the dense point cloud failed. Details: {0}",
    "Chybí {0}. Nejdřív spusť instalaci (Spustit.cmd ji udělá sám).", "{0} is missing. Download the computing tools first.", "Výpočet neočekávaně skončil (kód {0}). {1}", "Computing ended unexpectedly (code {0}). {1}",
    // příjem
    "Příjem je pozastavený", "Receiving is paused", "Čekám na skeny z mobilu", "Waiting for scans from your phone", "Složku Nahrat nejde číst: {0}", "The Nahrat folder can't be read: {0}", "Kopíruji fotky…", "Copying photos…",
    "{0}: dorazily {1} z {2} částí", "{0}: {1} of {2} parts arrived", "{0}: stahuje se z OneDrivu", "{0}: downloading from OneDrive", "{0}: čekám, jestli nepřibudou další fotky", "{0}: waiting for more photos", "{0}: soubor nejde přečíst, nahraj ho znovu. {1t}", "{0}: the file can't be read, send it again. {1t}",
    "Vyber všechny fotky jednoho předmětu, nebo ZIP z mobilu", "Choose all photos of one object, or a ZIP from your phone", "Fotky JPEG a ZIP", "JPEG photos and ZIP", "Fotky se nepodařilo přidat", "The photos could not be added",
    "Nejsou v něm žádné fotky JPEG.", "There are no JPEG photos in it.", "Fotky HEIC neumím přečíst. Nahraj je přes stránku pro focení, ta je převede na JPEG.", "HEIC photos can't be read here. Send them through the capture page, it converts them to JPEG.", "Nejsou tu žádné fotky JPEG ani ZIP.", "There are no JPEG photos or ZIP files here.",
    "Sken má {0} části, ale přidáváš jen {1}. Přidej je najednou.", "The scan has {0} parts, but you are adding only {1}. Add them all at once.",
    "Ještě běží staré příkazové okno 3D sken. Zavři ho, aby se skeny nepočítaly dvakrát.", "The old 3D sken command window is still running. Close it so scans aren't computed twice.", "Stahuji programy pro výpočet, chvíli to trvá…", "Downloading the computing tools, this takes a while…",
    "Chybí programy pro výpočet, COLMAP a OpenMVS (až 400 MB).", "The computing tools COLMAP and OpenMVS are missing (up to 400 MB).", "Stáhnout", "Download", "Stažení se nepovedlo", "Download failed", "Zkontroluj připojení k internetu a zkus to znovu.", "Check your internet connection and try again.",
    // model a ukládání
    "Načítám model…", "Loading model…", "Model nejde načíst. {0}", "The model can't be loaded. {0}", "Velikost {0t}", "Size {0t}",
    "Model zatím nemá skutečnou velikost, zadáš ji při ukládání.", "The model has no real size yet, you enter it when saving.", "Model je velký, otáčet jím můžeš přes Díry a kvalita.", "The model is large. To rotate it, use Holes and quality.",
    "Nejdelší rozměr předmětu v milimetrech", "Longest side of the object in millimetres", "Počet trojúhelníků", "Number of triangles", "Všechny ({0})", "All ({0})", "Model bude mít {0t}", "The model will be {0t}",
    "Změř předmět pravítkem. Podle ostatních rozměrů poznáš, jak přesný model je.", "Measure the object with a ruler. The other two sizes show you how accurate the model is.", "Uložit…", "Save…", "Ukládám…", "Saving…", "STL se nepodařilo uložit", "The STL could not be saved", "Uloženo: {0}, {1} trojúhelníků, {2t}", "Saved: {0}, {1} triangles, {2t}",
    "Zjednodušení sítě se nepovedlo (kód {0}).", "Simplifying the mesh failed (code {0}).",
    // spojení
    "Spojeno ze dvou skenů", "Merged from two scans", "skeny na sebe sedí s odchylkou {0} %", "the scans fit within {0}%", "Spojit s jiným skenem", "Merge with another scan", "Spojit jde jen skeny spočítané jako Přesný tvar", "Only scans computed as Exact shape can be merged",
    "Spojit dva skeny", "Merge two scans", "Spojit", "Merge", "Vrátit bod", "Undo point", "Jedno spojení ještě běží", "Another merge is still running", "Počkej, až doběhne. Trvá to asi minutu.", "Wait for it to finish. It takes about a minute.",
    "Chybí druhý sken", "A second scan is needed", "Otoč předmět na jinou stranu, nafoť ho celý znovu jako nový sken a spočítej ho jako Přesný tvar. Pak půjdou oba spojit.", "Turn the object onto another side, photograph all of it again as a new scan and compute it as Exact shape. Then you can merge the two.",
    "Vyber sken téhož předmětu v jiné poloze.", "Choose a scan of the same object in a different position.", "S kterým skenem spojit?", "Merge with which scan?", "Vybrat", "Choose", "Body jsou označené. Srovnání už program doladí sám.", "The points are set. The app fine-tunes the fit by itself.",
    "Klepni na tři stejná místa na obou modelech, ve stejném pořadí. Tažením model otočíš, kolečkem přiblížíš. Malá nepřesnost nevadí, pořadí musí souhlasit.", "Click the same three spots on both models, in the same order. Drag to rotate, use the wheel to zoom. Small misses are fine, the order matters.",
    "Srovnávám skeny", "Aligning the scans", "Skládám společný povrch", "Building the shared surface", "Zrušit spojování", "Cancel merging", "Ruším…", "Cancelling…", "Skeny na sebe dobře nesedí", "The scans don't fit well", "Buď body neoznačují stejná místa, nebo se předmět mezi skeny změnil. Zkus body označit znovu.", "Either the points don't mark the same spots, or the object changed between the scans. Try marking the points again.", "Spojit i tak", "Merge anyway",
    "Skeny se nepodařilo spojit", "The scans could not be merged", "Sken nemá dost míst viděných z fotek.", "The scan has too little surface seen by the photos.", "Skeny se nepřekrývají.", "The scans don't overlap.", "Texturu se nepodařilo poskládat.", "The texture could not be put together.",
    // dialogy
    "Něco se nepovedlo", "Something went wrong", "Zavřít aplikaci?", "Close the app?", "Výpočet skenu {0} se přeruší. Fotky zůstanou a model půjde spočítat znovu.", "Computing of {0} will stop. The photos stay and you can compute the model again.", "Zavřít", "Close",
    "Zrušit výpočet?", "Cancel computing?", "Rozpočítaný model se zahodí, fotky zůstanou.", "The unfinished model is discarded, the photos stay.", "Zpět", "Back", "Rozumím", "OK", "Název", "Name", "Přejmenovat sken", "Rename scan",
    "Smazat {0}?", "Delete {0}?", "Fotky se přesunou do koše. Soubory z mobilu na OneDrivu zůstanou.", "The photos go to the Recycle Bin. The files from your phone stay on OneDrive.", "Model se přesune do koše.", "The model goes to the Recycle Bin.", "Smazat i fotky ({0}), jinak půjde model spočítat znovu", "Delete the photos too ({0}); otherwise the model can be computed again",
    "Zkopírováno", "Copied", "Počítám…", "Calculating…", "Modely {0}, fotky {1}, mezivýsledky {2}. Mezivýsledky už nejsou potřeba.", "Models {0}, photos {1}, working files {2}. The working files are no longer needed.", "Půjde to, až doběhne výpočet", "Available once computing finishes",
    "Smazat mezivýsledky?", "Delete working files?", "Smaže se obsah složky {0}, včetně záznamů z výpočtů. Nejde to vrátit. Modely a fotky zůstanou.", "This deletes everything in {0}, including the computing logs. It can't be undone. Models and photos stay.", "Něco se nepodařilo smazat", "Some files could not be deleted", "Verze {0}", "Version {0}",
    "{0} mm (délka × šířka × výška)", "{0} mm (length × width × height)"
  };
}
