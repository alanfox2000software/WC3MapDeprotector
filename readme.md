# WC3 Map Deprotector

`WC3MapDeprotector` este o aplicație Windows WPF care încearcă să reconstruiască hărți Warcraft III protejate, astfel încât acestea să poată fi deschise și întreținute în World Editor.

Proiectul nu este un editor de hărți. Este un pipeline de recuperare care combină analiza arhivelor MPQ, detectarea formatelor de fișiere, parsarea JASS/Lua și reconstrucția formatelor interne Warcraft III.

> **Important:** deprotejarea nu este perfectă și rezultatul trebuie verificat manual în World Editor și în joc. Unele hărți pot necesita corecții manuale.

## Cuprins

- [Scopul proiectului](#scopul-proiectului)
- [Funcționalități](#funcționalități)
- [Cum funcționează pe scurt](#cum-funcționează-pe-scurt)
- [Cerințe](#cerințe)
- [Rulare](#rulare)
- [Dezvoltare și build](#dezvoltare-și-build)
- [Arhitectura proiectului](#arhitectura-proiectului)
- [Pipeline-ul tehnic](#pipeline-ul-tehnic)
- [Formatele Warcraft III](#formatele-warcraft-iii)
- [Recuperarea fișierelor necunoscute](#recuperarea-fișierelor-necunoscute)
- [Reconstrucția Object Editor-ului](#reconstrucția-object-editor-ului)
- [Decompilarea scripturilor](#decompilarea-scripturilor)
- [Conversia JASS în Lua](#conversia-jass-în-lua)
- [Structura directoarelor temporare](#structura-directoarelor-temporare)
- [Limitări cunoscute](#limitări-cunoscute)
- [Depanare](#depanare)
- [Contribuții și îmbunătățiri](#contribuții-și-îmbunătățiri)
- [Utilizare responsabilă](#utilizare-responsabilă)
- [Licență](#licență)

## Scopul proiectului

O hartă Warcraft III este o arhivă MPQ care conține scripturi, date de editor și resurse. Un protector poate elimina numele fișierelor, poate șterge fișiere necesare World Editor-ului și poate obfusca scriptul JASS.

Jocul poate rula încă o astfel de hartă folosind hash-uri interne, dar World Editor-ul are nevoie de numele reale și de fișierele în formatele așteptate. Acest proiect încearcă să refacă acea structură.

Utilizări intenționate:

- recuperarea codului sursă pierdut;
- întreținerea unei hărți abandonate;
- învățare și analiză tehnică;
- corectarea unor probleme pentru uz personal sau single-player.

## Funcționalități

- deschidere și extragere din arhive MPQ/W3X/W3M;
- identificarea fișierelor cunoscute și necunoscute;
- recuperarea numelor prin listfile și hash-uri MPQ;
- scanare a scripturilor, modelelor, texturilor și fișierelor de configurare;
- predicția extensiei reale a fișierelor fără nume;
- scanare live a accesului la fișiere în timpul rulării Warcraft III;
- reconstruirea datelor Object Editor din SLK/TXT și script;
- recuperarea unităților, item-urilor, doodad-urilor, camerelor și regiunilor;
- reconstruirea trigger-elor și a codului custom;
- conversie JASS în Lua;
- upgrade la formatele folosite de Warcraft III Reforged;
- generarea unei arhive MPQ/W3X noi;
- export opțional Excel cu definițiile unităților și unitățile plasate;
- loguri și avertismente pentru operațiile nereușite sau incomplete.

## Cum funcționează pe scurt

```mermaid
flowchart TD
	A[Hartă protejată W3X/W3M] --> B[Deschidere arhivă MPQ]
	B --> C[Enumerare fișiere și hash-uri]
	C --> D[Extragere în known/discovered și unknowns]
	D --> E[Recuperare nume prin listfile]
	E --> F[Scanare scripturi și resurse]
	F --> G[Recuperare iterativă a fișierelor]
	G --> H[Reconstrucție Object Editor]
	H --> I[Decompilare JASS/Lua]
	I --> J[Refacere trigger-e și obiecte]
	J --> K[Patch-uri și upgrade Reforged]
	K --> L[Construire hartă MPQ rezultată]
```

Fluxul principal este implementat în `Deprotector.Deprotect()`.

## Cerințe

### Pentru rularea aplicației

- Windows;
- [.NET Desktop Runtime 10.0 – Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-desktop-10.0.0-windows-x64-installer);
- Warcraft III instalat, dacă se dorește scanarea live;
- World Editor instalat, pentru verificarea și salvarea hărții rezultate.

### Pentru dezvoltare

- Visual Studio 2022 sau VS Code cu suport C# și WPF;
- .NET 10 SDK;
- acces la DLL-urile și binarele locale din directoarele `External\War3Net`, `External\Jass2Lua` și `External\NAudio`;
- Windows, deoarece proiectul folosește WPF, StormLib și API-uri Windows.

## Rulare

Distribuția conține folderul `v1.3.0.4`; pornește `WC3MapDeprotector.exe` direct din acest folder. Workflow-ul de release verifică existența .NET 10 Desktop Runtime și testează pornirea aplicației înainte de împachetare.

Arhiva programului poate fi descărcată de pe [ultima versiune GitHub](https://github.com/speige/WC3MapDeprotector/releases/latest/download/WC3MapDeprotector.zip). Nu selectați **Source code**; descărcați `WC3MapDeprotector.zip`.

La prima rulare, aplicația cere căile către:

- `Warcraft III.exe`;
- `World Editor.exe`.

În interfață se selectează harta sursă și fișierul de ieșire, apoi se apasă **Rebuild Map**. Numele implicit al hărții rezultate este de forma:

```text
<directorul hărții>\deprotected\<nume>_deprotected.w3x
```

Butonul **Explore** de lângă output deschide în Windows Explorer folderul în care va fi creată harta.

Dacă este bifată opțiunea **Export units to Excel**, aplicația creează lângă hartă și fișierul `<nume>_deprotected.xlsx`. Workbook-ul conține foile `UnitDefinitions` (date tehnice complete), `PlacedUnits` (unitățile plasate și valorile lor de instanță), `Simplified Units` (listă simplificată, doar unități cu cost gold pozitiv, damage în format min-max și range numeric) și `Abilities` (ID, nume, tooltip, descriere și area of effect pe niveluri). Unitățile cu gold cost zero sau fără gold cost sunt excluse din foaia simplificată, iar informațiile de splash apar în coloana `Abilities` doar când există valori reale. Abilitățile `A774` și `A008` sunt ignorate intenționat.

Bifează **Only map units** pentru ca `Simplified Units` să excludă catalogul implicit Warcraft III și să păstreze unitățile plasate efectiv pe hartă, împreună cu unitățile custom/override ale hărții. Astfel sunt incluse și unități standard precum `Seraphim` dacă apar efectiv în `war3mapUnits.doo`. Pentru unitățile plasate efectiv și valorile lor de instanță, consultă foaia `PlacedUnits`.

Hărțile de campanie `.w3n` nu sunt procesate direct. Misiunile trebuie mai întâi extrase ca hărți `.w3x`.

## Dezvoltare și build

Soluția `WC3MapDeprotector.sln` conține proiectul aplicației și proiectul de teste:

```text
WC3MapDeprotector\WC3MapDeprotector.csproj
WC3MapDeprotector.Tests\WC3MapDeprotector.Tests.csproj
```

Proprietăți importante ale proiectului:

- tip: `WinExe`;
- framework: `net10.0-windows10.0.26100.0`;
- WPF activat prin `UseWPF=true`;
- `AllowUnsafeBlocks=true`, necesar pentru interop cu StormLib;
- assembly version curentă: `1.3.0.4`;
- manifest Windows inclus.

Resursele necesare build-ului și rulării sunt copiate în output, printre care:

- DLL-urile locale de runtime (`FastMDX.dll`, `MdxLib.dll`, `StormLib_x64.dll` și `StormLib_x86.dll`);
- arhivele runtime din `RuntimeDependencies\`;
- fișierele JASS auxiliare `Blizzard.j` și `common.j`;
- documentul runtime `GameVersionCompatability.rtf`;
- arhivele cu date de bază Warcraft III;
- `listfile.zip`;
- șabloane Lua și fișiere RTF pentru interfață.

Build-ul și testele se pot rula din Visual Studio sau cu .NET CLI folosind soluția existentă. Proiectul `WC3MapDeprotector.Tests` conține teste unitare headless și un test de integrare pentru `TestData\HELLHALT--v5.0.80fix.w3x`. Testul de integrare setează `BulkDeprotect=true` și `SkipExternalEditorAutomation=true`, deci verifică deprotejarea fără să pornească Warcraft III sau World Editor, confirmă crearea Excel-ului și verifică detectarea unității `Seraphim`.
Testul de integrare verifică și abilitățile `Soul Transfer` și `Sell` în foaia `Abilities`; pentru `Soul Transfer` verifică descrierea `Transfer Soul to Seraphim`, iar pentru `Sell` validează textul real recuperat de hartă, inclusiv valoarea `50%`.

## Arhitectura proiectului

Aplicația este un monolit desktop cu separare logică pe componente:

| Fișier / componentă | Responsabilitate |
|---|---|
| `Program.cs` | Inițializează aplicația și lansează `frmMain`. |
| `frmMain.cs` | UI, selectarea fișierelor, loguri, cancel, update și conversie JASS/Lua. |
| `Deprotector.cs` | Orchestratorul întregului proces de deprotejare. |
| `StormMPQArchive.cs` | Enumeră, extrage și corelează fișierele din MPQ. |
| `StormLibrary.cs` | Declarațiile P/Invoke către StormLib. |
| `MapUtils.cs` | Operații MPQ și conversia unei hărți JASS în Lua. |
| `ObjectEditor.cs` | Parsează, combină și repară date SLK/TXT/Object Editor. |
| `ObjectManagerDecompiler_Lua.cs` | Procesează AST-ul și reconstruiește datele din script. |
| `MapUnitsDecompiler_Lua.cs` | Unități, item-uri, inventare, atribute și item drops. |
| `MapCamerasDecompiler_Lua.cs` | Camere și proprietățile lor. |
| `MapRegionsDecompiler_Lua.cs` | Regiuni, efecte meteo și sunete ambientale. |
| `FileFormatPredictor.cs` | Recunoaște formate prin semnături binare și parsere. |
| `WorldEditor.cs` | Automatizează încărcarea și salvarea în World Editor. |
| `ProcessFileAccessScanner.cs` | Monitorizează accesul jocului la fișiere prin ETW. |
| `DeprotectionResult.cs` | Numără avertismentele, protecțiile și fișierele necunoscute. |
| `DeprotectionSettings.cs` | Opțiuni pentru proces și brute-force recovery. |

## Pipeline-ul tehnic

### 1. Pregătirea mediului

`Deprotector.Deprotect()`:

- normalizează numele fișierelor;
- verifică dacă World Editor este deschis și cere închiderea lui;
- șterge directoarele temporare vechi;
- extrage arhivele cu date de bază;
- creează un `ObjectEditor` pe baza datelor Warcraft III.

### 2. Extragerea arhivei

`StormMPQArchive` deschide harta în mod read-only și enumeră fișierele cu StormLib.

Pentru fiecare intrare sunt urmărite:

- file index;
- hash index;
- cele două hash-uri parțiale;
- hash-ul complet;
- cheia de criptare;
- MD5-ul conținutului;
- fuzzy hash-ul conținutului.

Fișierele sunt separate în `discovered` și `unknowns`. Pentru cele fără nume verificabil se generează nume de forma `File00001234.ext`.

### 3. Hash-uri, duplicate și fake names

În unele MPQ-uri există intrări hash multiple sau nume artificiale. De aceea, proiectul nu folosește doar hash-ul MPQ ca identificator unic.

Conținutul extras este corelat și prin:

- MD5, pentru identificarea conținutului identic;
- fuzzy hash, pentru gruparea fișierelor aproape identice;
- extensia prezisă, pentru diferențierea numelor reale de nume false;
- file index și encryption key, pentru verificarea extragerii.

Această logică se află în `StormMPQArchive.DiscoverFile()` și metodele asociate.

### 4. Recuperarea numelor

`ProcessListFile()` calculează hash-uri parțiale pentru o listă de nume candidate și păstrează numai numele care corespund arhivei.

Sursele de nume candidate sunt:

- `(listfile)` din hartă;
- listfile-ul global din `%APPDATA%\WC3MapDeprotector`;
- listfile-ul inclus în distribuție;
- referințe din Object Editor;
- string-uri din fișiere binare și text;
- referințe interne din modele MDX/MDL;
- nume accesate de Warcraft III în timpul rulării.

### 5. Scanarea iterativă

După fiecare grup de fișiere descoperite, conținutul este rescannat. Procesul continuă până când nu mai apar:

- nume noi;
- MD5-uri noi;
- directoare noi;
- fișiere descoperite noi.

Acest mecanism este necesar deoarece o textură poate fi referită de un model, iar modelul poate fi referit de Object Editor sau de script.

### 6. Patch-uri și reconstrucție

În etapa finală aplicația:

- repară anumite valori din `war3map.w3i`;
- elimină fișierele de semnătură și atribute ale protecției;
- reconstruiește `war3map.imp`;
- reface fișierele native lipsă din harta blank;
- activează JassHelper în `war3mapExtra.txt`;
- face upgrade la formatele Reforged;
- păstrează conținutul hărții fără watermark-uri sau marcaje adăugate de aplicație;
- construiește arhiva MPQ finală.

## Formatele Warcraft III

Fișiere întâlnite frecvent în hartă:

| Fișier | Conținut |
|---|---|
| `war3map.w3i` | Numele, descrierea, versiunea și setările hărții. |
| `war3map.j` | Script JASS compilabil. |
| `war3map.lua` | Script Lua pentru hărțile Reforged. |
| `war3map.wtg` | Trigger-e grafice. |
| `war3map.wct` | Trigger-e text și custom script. |
| `war3mapUnits.doo` | Unități și obiecte plasate pe hartă. |
| `war3map.w3u` | Modificări de unități. |
| `war3map.w3a` | Modificări de abilități. |
| `war3map.w3d` | Modificări de destructible-uri. |
| `war3map.w3t` | Modificări de item-uri. |
| `war3map.w3b` | Modificări de destructible/doodad, în funcție de versiune. |
| `war3map.w3c` | Camere. |
| `war3map.w3r` | Regiuni. |
| `war3map.imp` | Lista resurselor importate. |
| `war3mapSkin.txt` | Setări de afișare folosite de editor. |
| `war3mapExtra.txt` | Opțiuni suplimentare, inclusiv JassHelper. |

## Recuperarea fișierelor necunoscute

Un fișier „unknown” nu înseamnă neapărat că este corupt sau lipsă. Înseamnă că numele original nu a putut fi determinat.

`FileFormatPredictor` încearcă să identifice tipul fișierului folosind:

- magic bytes și semnături binare;
- parsare de imagini cu ImageSharp;
- parsare audio cu NAudio;
- identificare fonturi;
- regex pentru JASS, Lua, FDF, INI și SLK;
- parsare MDX/MDL cu FastMDX și MdxLib;
- semnături Warcraft III precum `W3E!`, `W3do`, `WTG!` și `MP3W`.

Dacă numele nu este recuperat, fișierul rămâne în `unknowns` sub forma `File########.ext`. Aceste fișiere pot necesita recuperare manuală în MPQ Editor sau în World Editor.

## Reconstrucția Object Editor-ului

`ObjectEditor.cs` combină datele de bază Blizzard cu modificările extrase din hartă.

Procesarea include:

1. citirea metadatelor Object Editor;
2. citirea fișierelor SLK și TXT;
3. asocierea proprietăților cu identificatori FourCC;
4. combinarea valorilor de bază și override;
5. rezolvarea obiectelor părinte;
6. completarea valorilor implicite;
7. umplerea golurilor la proprietățile pe niveluri;
8. eliminarea proprietăților incompatibile cu părintele;
9. conversia în structurile binare War3Net.

Sunt tratate obiecte precum unități, item-uri, abilități, buff-uri, doodad-uri, destructible-uri și upgrade-uri.

## Decompilarea scripturilor

### JASS

JASS este procesat ca arbore sintactic prin War3Net. Aplicația încearcă să:

- deobfuscheze FourCC-uri ascunse în expresii sau valori hexazecimale;
- separe variabilele generate (`gg_`) de variabilele utilizatorului (`udg_`);
- urmărească apelurile pornind din `main` și funcțiile de inițializare;
- identifice funcții native ale World Editor-ului redenumite de protector;
- reconstruiască trigger-e, regiuni, camere și obiecte;
- păstreze codul nerecunoscut ca custom script text.

Instrucțiunile recuperate sunt apoi transformate în fișiere War3Net, precum `war3map.wtg`, `war3map.wct` și `war3mapUnits.doo`.

Pentru a permite repararea manuală, codul decompilat poate conține funcții redenumite cu sufixul `_old` și comentarii explicative.

### Lua

Proiectul poate detecta și parsa scripturi Lua, dar suportul de deprotejare Lua este incomplet. Metode precum `DeObfuscateLuaScript()`, `DecompileLuaScriptMetaData()` și `RenameLuaFunctions()` conțin încă implementări parțiale sau `todo`.

De aceea, hărțile Lua generează avertismente și pot necesita intervenție manuală.

## Conversia JASS în Lua

`MapUtils.ConvertJassToLua()` este o funcționalitate separată de deprotejarea generală.

Procesul:

1. extrage `war3map.w3i` și `war3map.j`;
2. verifică dacă harta nu este deja Lua;
3. convertește scriptul principal;
4. convertește custom text triggers;
5. convertește codul `CustomScriptCode` din trigger-ele grafice;
6. modifică `war3map.w3i` pentru formatul Lua/Reforged;
7. elimină scriptul JASS;
8. adaugă `war3map.lua`;
9. reconstruiește arhiva MPQ.

Interfața creează automat un fișier cu sufixul `_lua`.

## Scanarea live a jocului

`ProcessFileAccessScanner` folosește ETW și `KernelTraceEventParser` pentru a urmări operațiile de creare/deschidere a fișierelor.

Aplicația pornește o hartă temporară cu opțiunea Warcraft III de folosire a fișierelor locale și capturează căile accesate de proces. Numele găsite sunt trimise înapoi către `StormMPQArchive` pentru validare prin hash.

Această etapă este dependentă de versiunea instalată a jocului și poate necesita privilegii Windows sau configurare manuală.

## Structura directoarelor temporare

În timpul procesării sunt folosite directoare de forma:

```text
%TEMP%\WC3MapDeprotector\<harta>.work\
├── files\
│   ├── discovered\   # Fișiere cu nume recuperat/verificat
│   ├── unknowns\      # Fișiere cu nume necunoscut
│   └── Deleted\      # Fișiere înlocuite sau eliminate din output
└── ObjectEditorDataFiles\
```

Listfile-ul global este stocat în:

```text
%APPDATA%\WC3MapDeprotector\listfile.txt
```

Resursele externe de runtime sunt păstrate în `WC3MapDeprotector\RuntimeDependencies\` și sunt copiate în `RuntimeDependencies\` lângă executabil la build. Programul caută acolo arhivele `BlankMapFiles_2.0.0.22389.zip`, `GameDataFiles_2.0.0.22389.zip`, `listfile.zip`, DLL-urile native/managed și documentele RTF.

`fdf.g` nu este o resursă runtime folosită de aplicația actuală. Este o gramatică păstrată pentru dezvoltare și cercetare, menționată doar în comentarii ca posibil punct de pornire pentru un parser FDF viitor. Fișierul este păstrat în `RuntimeDependencies\fdf.g` pentru a rămâne împreună cu celelalte resurse auxiliare.

În mod normal, fișierele temporare sunt șterse la începutul unei procesări noi. În caz de avertismente sau erori, calea către folderul de lucru poate fi afișată în log.

## Limitări cunoscute

- Rezultatul nu este garantat pentru orice hartă.
- Hărțile Lua nu sunt suportate complet pentru deprotejare.
- Campaniile `.w3n` trebuie împărțite mai întâi în hărți `.w3x`.
- Unele fișiere criptate pot fi extrase cu date incorecte dacă cheia nu poate fi determinată.
- Pot rămâne fișiere cu nume `File########`.
- Pot apărea unități, item-uri, camere sau regiuni duplicate.
- Unele atribute ale unităților pot fi greșite sau lipsă.
- Trigger-ele GUI pot necesita corecții manuale.
- World Editor poate produce crash-uri, în special în modul HD; modul SD este mai stabil pentru editare.
- Codul JASS recuperat poate avea erori de compilare sau poate necesita JassHelper/VJASS.
- Unele metode Lua și unele detecții de formate sunt încă marcate `todo`.
- Proiectul conține cod unsafe și DLL-uri native, deci este practic dependent de Windows.

## Depanare

Deprotejarea nu este perfectă. Testează întotdeauna harta rezultată manual în World Editor și apoi în joc. Cele mai frecvente probleme sunt erorile de compilare JASS, obiectele duplicate sau lipsă, valorile incorecte ale obiectelor pre-plasate și resursele cu nume nerecuperate.

### Crash-uri în World Editor

World Editor poate produce crash-uri mai ales în modul HD. Pentru editare, deschide `File > Preferences` și selectează `SD` la `Asset Mode`. Această setare afectează doar editorul; harta poate fi jucată în continuare în modul HD.

### JASS și JassHelper

Codul JASS deprotejat este disponibil ca text simplu din editorul de triggere. Înainte de modificări, activează JassHelper; acesta ajută la identificarea erorilor și la depanare. Pentru erori, copiază mesajul și codul generat de JassHelper într-un instrument de analiză a codului, apoi înlocuiește codul afectat în secțiunea `Custom Script Code`. Procesul poate necesita mai multe iterații.

### Fișiere necunoscute

Formatul MPQ folosește hash-uri în locul numelor de fișiere. Protectorii pot șterge numele, iar rezultatul apare ca `File########.blp`, `.mdx`, `.wav` sau `.mp3`. Un fișier „unknown” nu este neapărat lipsă sau corupt; poate fi deschis cu un editor de imagini sau un vizualizator de modele. Modelele necunoscute apar de obicei ca pătrate verzi, iar texturile ca unități complet albe; pătratele mov sunt blocatoare de pathing și pot fi ignorate.

Pentru recuperare manuală:

1. exportă `(listfile)` din harta deprotejat cu MPQEditor și importă-l în harta originală;
2. extrage fișierele rămase `File########` și inspectează-le cu un vizualizator, cum este [Hive Model Checker](https://www.hiveworkshop.com/pages/model-checker);
3. alege nume noi în `Module > Asset Manager` și actualizează referințele din Object Editor sau JASS;
4. pentru modele MDX, actualizează și referințele către texturi;
5. dacă numele original poate fi găsit, [Hive Asset Scanner](https://www.hiveworkshop.com/asset-scanner) poate identifica hărți cu date identice.

Pentru mai multe nume recuperate, folosește listfile merging în MPQEditor: `Tools > W3X Name Scanner > Scan > Merge Listfiles`, indicând listfile-ul din `%APPDATA%\WC3MapDeprotector`. Repornește apoi deprotejarea. Listfile-ul inclus este cuprinzător, dar nu poate acoperi toate resursele hărților noi.

În timpul scanării live, copia temporară a hărții este creată în `%TEMP%\WC3MapDeprotector\LiveGameScan\` și calea exactă apare în `Debug Log`. Scannerul pornește executabilul `Warcraft III.exe` ales în dialog cu argumentul `-loadfile "<calea hărții temporare>"`; nu folosește `World Editor.exe`. Această copie este ștearsă automat după închiderea scannerului; copiaz-o în alt folder dacă vrei să o deschizi manual.

### Unități duplicate

World Editor generează obiectele pre-plasate din `war3mapUnits.doo` și funcția `CreateAllUnits` din `war3map.j`. Dacă protectorul a alterat scriptul, ambele surse pot rămâne active. Caută în triggere funcția `main_old` și apelurile către ea, apoi comentează manual crearea duplicată. Aceeași problemă poate apărea la item-uri, camere, sunete și regiuni.

### Object Manager

Protectorii pot goli Object Manager-ul și pot redenumi funcții precum `CreateUnitsForPlayer1`. Deprotectorul încearcă să le descifreze și să reconstruiască obiectele, dar unele unități sau atribute pot lipsi ori pot reveni la valori implicite. Compară codul JASS recuperat cu obiectele din editor și re-adaugă manual obiectele necesare.

Pentru verificare, extrage `war3map.j` din harta deprotejat și compară-l cu triggerele salvate de World Editor folosind WinMerge. Zonele comentate parțial indică adesea o descifrare nereușită. Reține că atributele din Object Manager aparțin unei instanțe plasate, nu valorilor implicite din Object Editor.

### Campanii `.w3n`

Campaniile folosesc același format MPQ, dar conțin mai multe hărți `.w3x`. Aplicația procesează direct doar hărți `.w3x`; folosește [Xetanth87's Campaign Splitter](https://www.hiveworkshop.com/threads/xetanth87s-campaign-splitter-turn-custom-campaigns-into-separate-maps-now-with-archon-mode.340521) pentru a separa misiunile, apoi deprotejează fiecare fișier rezultat.

După generarea hărții:

1. deschide harta în World Editor;
2. dacă apar crash-uri, încearcă modul SD în `File > Preferences > Asset Mode`;
3. activează JassHelper și VJASS;
4. verifică tab-urile de log și avertismente;
5. caută fișierele rămase în `unknowns`;
6. verifică trigger-ele și Object Manager-ul;
7. testează harta în joc înainte de orice distribuire.

Probleme tipice:

- **unități duplicate** – codul original din `CreateAllUnits` poate coexista cu `war3mapUnits.doo` recuperat;
- **unități lipsă** – protectorul poate fi obfuscat apelurile pe care decompilatorul nu le recunoaște;
- **texturi albe sau modele verzi** – numele resurselor nu au fost recuperate corect;
- **trigger-e invalide** – scriptul are erori JASS sau depinde de extensii neacceptate;
- **harta nu se încarcă** – una dintre operațiile de upgrade sau reconstrucție a eșuat.

Pentru defecte reproductibile, folosește butonul **Bug Report** din aplicație și atașează logurile relevante, fără date personale sau hărți pe care nu ai dreptul să le distribui.

## Contribuții și îmbunătățiri

Zone bune pentru dezvoltare ulterioară:

- finalizarea suportului de deprotejare Lua;
- adăugarea de teste unitare pentru parsere și `FileFormatPredictor`;
- teste de integrare pe hărți de referință;
- separarea pipeline-ului din `Deprotector.cs` în servicii mai mici;
- înlocuirea excepțiilor înghițite cu logare structurată;
- îmbunătățirea anulării și a procesării asincrone;
- actualizarea pachetelor, în special a `SixLabors.ImageSharp`;
- documentarea și automatizarea distribuției DLL-urilor native;
- suport pentru mai multe locale decât `enus.w3mod`.

## Utilizare responsabilă

Hărțile Warcraft III reprezintă muncă intelectuală protejată. Folosește proiectul numai pentru hărți pe care ai dreptul să le analizezi sau să le întreții.

Nu distribui pe Battle.net versiuni modificate sau hack-uite care pot afecta comunitatea. Pentru o hartă abandonată:

- schimbă numele hărții pentru a evita confuzia cu originalul;
- menționează autorul original;
- testează extensiv modificările;
- explică faptul că este o versiune reconstruită/deprotejată.

Proiectul adaugă intenționat marcaje vizibile și subtile în harta rezultată pentru a indica faptul că aceasta a fost deprotejată.

## Licență

Proiectul este distribuit sub [MIT License](LICENSE).

## Resurse

- [Tutorial video](https://www.youtube.com/watch?v=MiIXexjbcQ0)
- [Ultima versiune pentru descărcare](https://github.com/speige/WC3MapDeprotector/releases/latest/download/WC3MapDeprotector.zip)
- [Issue tracker](https://github.com/speige/WC3MapDeprotector/issues)
- [War3Net](https://github.com/Drake53/War3Net)
