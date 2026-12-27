# 3D sken z iPhonu nebo iPadu bez LiDARu

Mobil fotí a hlídá kvalitu, počítač z fotek spočítá model.

## Jednou: stránka pro focení na GitHubu

Fotoaparát v Safari funguje jen přes https, proto stránka musí být na webu. Fotky na GitHub nejdou, zůstávají v zařízení.

1. Na github.com založ veřejný repozitář, například `sken`.
2. **Add file → Upload files** a nahraj `index.html` (stránka pro focení).
3. **Settings → Pages**, Branch: `main`, složka `/ (root)`, **Save**.
4. Za chvíli stránka běží na `https://<tvoje-jméno>.github.io/sken/`. V Safari ji přes Sdílet přidej na plochu.

## Aplikace v počítači

Je potřeba Windows a grafická karta NVIDIA. Stáhni repozitář (**Code → Download ZIP**), rozbal ho a v jeho složce spusť:

```powershell
powershell -ExecutionPolicy Bypass -File aplikace\sestavit.ps1 -Zastupce
```

Skript přeloží aplikaci, uloží ji do `%USERPROFILE%\3DSken\aplikace` a přidá zástupce na plochu. Nic dalšího se neinstaluje, překladač je součástí Windows. Programy pro výpočet, COLMAP a OpenMVS, si aplikace poprvé stáhne sama (až 400 MB).

## Pokaždé

1. V počítači spusť **3D sken**.
2. V mobilu nafoť předmět, dej **Hotovo**, doplň chybějící pohledy.
3. **Připravit soubor → Uložit na OneDrive** a vyber složku `3DSken/Nahrat`. Když vzniknou dva soubory, nahraj oba.
4. Aplikace sken sama přijme a spočítá. **Díry a kvalita** ukáže místa, která je potřeba dofotit.
5. **Uložit STL** se zeptá na nejdelší rozměr v milimetrech a na počet trojúhelníků.

Jak fotit lesklé, průhledné, malé, velké nebo tenké předměty, popisuje [NAVOD.md](NAVOD.md).

Fotky JPEG, složku nebo ZIP můžeš do okna i přetáhnout. Dokud výpočet běží, počítač neusne. Zavřením aplikace se výpočet přeruší.

Bez aplikace jde výpočet pustit i přes `pc/Spustit.cmd`. Obojí najednou ne.

## Spojení dvou skenů

Když potřebuješ i spodek předmětu, nafoť ho podruhé v jiné poloze jako nový sken. Oba spočítej jako **Přesný tvar**, u prvního dej **Spojit s jiným skenem** a na obou modelech klepni na tři stejná místa ve stejném pořadí. Přesně se trefit nemusíš. Trvá to asi půl minuty a původní skeny zůstanou.

## Jazyk

Čeština nebo angličtina. Na stránce pro focení tlačítka **CZ / EN** nahoře, v aplikaci **Nastavení → Jazyk / Language**. *English is available: tap **EN** on the capture page, or choose **English** in the app settings (Nastavení).*

Změny v jednotlivých verzích jsou v [CHANGELOG.md](CHANGELOG.md).

## Kvalita

Vybírá se u každého skenu, výchozí volba je v Nastavení. V závorce je název pro `Spustit.cmd -Kvalita`.

- **Přesný tvar** (`tvar`) je pro předmět na stole a trvá pár minut. Vyjde z obrysů předmětu na fotkách, takže na lesklých a hladkých místech nejsou propady. Výsledkem je jen předmět bez stolu. Prohlubeň bez kresby, kterou není vidět na obrysu, může zůstat zaplněná. Předmět musí mít jinou barvu než stůl a nesmí se při focení pohnout.
- **Rychlý náhled** (`rychla`) ukáže předmět i okolí hruběji.
- **Jemné detaily** (`vysoka`) a **Maximální detaily** (`maximalni`) zachytí i okolí a drobnosti, ale na lesklých plochách dělají propady a trvají desítky minut.

## Kde co je

- `%USERPROFILE%\3DSken\hotovo` – výsledné modely
- `%USERPROFILE%\3DSken\prace` – mezivýsledky a `prubeh.log`, dají se smazat
- `%USERPROFILE%\3DSken\nastroje` – COLMAP a OpenMVS
