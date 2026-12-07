<p align="center">
  <img src="assets/ascendancy-logo.png" alt="Logo Ascendancy Console Engine" width="640">
</p>

<h1 align="center">Ascendancy Console Engine</h1>

<p align="center">Bibliotecă de jocuri pentru Windows x64, cu motor NES integrat.</p>

<p align="center">
  <a href="https://github.com/95xrb/ascendancy/releases/latest/download/ACE-Windows-x64.zip"><strong>Descarcă pentru Windows</strong></a>
  · <a href="https://github.com/95xrb/ascendancy/releases">Versiuni</a>
  · <a href="#bibliotecă">Bibliotecă</a>
  · <a href="#compatibilitate">Compatibilitate</a>
  · <a href="#comenzi">Comenzi</a>
  · <a href="#salvări-și-capturi">Salvări</a>
  · <a href="#depanare">Depanare</a>
  · <a href="#compilare">Compilare</a>
</p>

ACE îți ține colecția locală într-o singură bibliotecă. Poți scana dosare, identifica formate de consolă, corecta detaliile jocurilor și porni titlurile pentru care ai o componentă compatibilă. Ascendancy Core include motorul NES folosit de aplicație și de linia de comandă.

## Cuprins

| Pentru jucători | Pentru dezvoltatori |
| --- | --- |
| [Alege pachetul și pornește aplicația](#pornire-rapidă) | [Compilează o ediție pentru Windows](#compilare) |
| [Organizează jocurile și coperțile](#bibliotecă) | [Vezi structura proiectului](#structura-proiectului) |
| [Verifică ce rulează pe fiecare platformă](#compatibilitate) | [Pornește un profil de test](#profil-separat-pentru-dezvoltare) |
| [Consultă tastele și modurile de imagine](#comenzi) | [Folosește comenzile CLI](#linie-de-comandă) |
| [Păstrează salvările și mută biblioteca](#salvări-și-capturi) | [Rulează suitele de verificare](#teste) |
| [Depanare și întrebări frecvente](#depanare) | [Trimite un raport de eroare](#raportarea-unei-probleme) |
| [Scenarii pas cu pas](#manual-extins) | [Verifică un build](#verificare-după-build) |

## Cerințe

- Un PC cu Windows x64. Arhiva portabilă include runtime-ul .NET și bibliotecile aplicației.
- Fișierele tale de joc. Pentru PSP și PS2, pregătește componentele din secțiunea [Compatibilitate](#compatibilitate).

## Pornire rapidă

1. Extrage complet `ACE-Windows-x64.zip`.
2. Pornește `ace.exe` din dosarul extras.
3. Alege **Deschide joc…** pentru un fișier sau **Adaugă dosar…** pentru a scana o colecție.
4. Selectează jocul și apasă **Pornește jocul**.

Pentru prima probă, deschide un cartuș NES iNES NTSC cu mapper 0. ACE pornește cu o bibliotecă goală, iar jocurile apar pe măsură ce le adaugi.

<details>
<summary>Verifică arhiva ediției v0.1.0</summary>

Rulează comanda în dosarul în care ai descărcat arhiva ediției [v0.1.0](https://github.com/95xrb/ascendancy/releases/tag/v0.1.0).

```powershell
Get-FileHash .\ACE-Windows-x64.zip -Algorithm SHA256
```

Valoarea SHA-256 a arhivei v0.1.0 este `7e66925fc5ac43df9df4fe486393e3c56877ac4ade6ca4ff3f4cdaa56a8f5c38`.

</details>

## Ce conține pachetul Windows

| Element | Rol |
| --- | --- |
| `ace.exe` | Deschide biblioteca și fereastra de joc. |
| `ace-cli.exe` | Inspectează fișiere și rulează probe din PowerShell. |
| `Ascendancy.Core.dll` | Conține nucleul NES și logica de identificare folosită de aplicație. |
| Bibliotecile .NET | Permit pornirea pachetului portabil cu runtime-ul inclus. |
| `SDL3.dll` | Oferă suport pentru controlere în ediția descărcabilă. |
| `components/ui/` | Conține bibliotecile pentru imagini WebP. |

**Alege ZIP-ul Windows din Assets** pe pagina versiunii. Arhivele **Source code** descărcate din aceeași pagină conțin proiectele necesare compilării.

### Actualizează aplicația

1. Închide sesiunea de joc și aplicația.
2. Descarcă pachetul dorit din [Versiuni](https://github.com/95xrb/ascendancy/releases) și extrage-l într-un dosar nou.
3. Dacă folosești PSP sau PS2, copiază componentele compatibile în dosarele lor din noua instalare.
4. Pornește noul `ace.exe`. Biblioteca existentă este citită din calea implicită de date.
5. Încearcă un joc și verifică comenzile înainte să scoți vechiul dosar al aplicației.

Poți păstra ambele ediții în dosare separate. Pentru o bibliotecă de probă distinctă, folosește un [profil separat](#profil-separat-pentru-dezvoltare).

## Bibliotecă

### Adaugă și găsește jocuri

Pentru o colecție, folosește **Adaugă dosar…** și alege dosarul principal. Scanarea parcurge și subdosarele. Pentru un singur fișier, folosește **Deschide joc…** sau `Ctrl+O`. Dacă ai un joc deja extras într-un dosar, alege **Joc → Deschide joc extras…**.

| Acțiune | Unde o găsești |
| --- | --- |
| Caută după titlu sau fișier | Bara de căutare ori `Ctrl+F` |
| Schimbă vizualizarea | **Vizualizare → Grilă de coperți** sau **Listă de jocuri** |
| Redu rezultatele | Filtrele de platformă și regiune |
| Scanează după ce ai adăugat sau mutat jocuri | **Bibliotecă → Scanează din nou** ori `F5` |
| Gestionează dosarele urmărite | **Bibliotecă → Gestionează dosarele…** |

### Titluri, favorite și coperți

- Din meniul contextual al jocului, **Editează jocul…** îți permite să corectezi numele din bibliotecă, regiunea și platforma selectată.
- **Adaugă la favorite** marchează jocul, iar **Vizualizare → Doar favoritele** afișează selecția ta.
- Folosește **Setează coperta…** pentru un fișier local, **Copertă din URL…** pentru adresa directă a unei imagini sau **Coperți → Importă din dosar…** pentru o colecție de imagini. Sunt acceptate JPEG, PNG și WebP.
- O imagine de lângă joc poate fi folosită automat dacă are același nume de bază. De exemplu, `cartus.png` lângă `cartus.nes`.
- **Ascunde din bibliotecă** scoate jocul din lista afișată. Îl poți readuce din **Bibliotecă → Restaurează jocurile ascunse**.

### Cum organizezi o colecție mai mare

Poți pune mai multe platforme sub același dosar și le poți adăuga împreună în bibliotecă. O structură simplă de dosare rămâne utilă când lucrezi și din Explorer.

```text
Jocuri/
├── NES/
│   ├── cartus.nes
│   └── cartus.png
├── PSP/
│   └── joc-psp.cso
└── PS2/
    └── joc-ps2.chd
```

Dacă ai colecții pe mai multe unități, adaugă fiecare dosar principal. În **Bibliotecă → Gestionează dosarele…**, poți scoate din listă un director pe care ACE nu mai trebuie să îl scaneze. Intrările adăugate individual sunt memorate separat.

În grilă, glisorul schimbă dimensiunea coperților. În listă, poți sorta după o coloană făcând clic pe antetul ei. Poți afișa sau ascunde titlurile de sub coperți din meniul **Vizualizare**.

### Cum sunt afișate numele și regiunile

ACE folosește numele fișierului sau al dosarului pentru titlul inițial. La un fișier numit `EBOOT.PBP`, titlul este luat din numele dosarului care îl conține. Etichetele din numele fișierelor, precum `(Europe)`, `(USA)` sau `(Japan)`, ajută la filtrarea după regiune. Alege **Editează jocul…** dacă vrei o etichetă proprie.

Când un format poate aparține mai multor console, intrarea afișează platforma de confirmat. Selectează platforma din panoul jocului sau din editorul de detalii. Alegerea persistă în bibliotecă fără redenumirea fișierului.

### Importă mai multe coperți odată

1. Adună imaginile într-un singur dosar.
2. Denumește-le după fișierul jocului, după titlul afișat sau, când este disponibil, după seria discului.
3. Alege **Coperți → Importă din dosar…** și selectează dosarul.
4. Verifică rezultatul în grilă. Coperțile adăugate anterior sunt păstrate.

Pentru un joc extras, poți pune `cover.png` sau `cover.jpg` în dosarul jocului. O copertă pe care ai ales-o manual pentru joc are prioritate.

Pentru imagini găzduite online, **Copertă din URL…** acceptă adresa directă a imaginii. **Descarcă coperțile lipsă…** acceptă câte un șablon de adresă pe linie pentru colecții.

| Variabilă | Valoare din bibliotecă |
| --- | --- |
| `${title}` | Titlul afișat |
| `${filetitle}` | Numele fișierului fără extensie sau numele dosarului jocului |
| `${serial}` | Seria discului, dacă poate fi identificată |
| `${crc}` | Identificatorul executabilului dintr-o imagine PS2 compatibilă |

O imagine poate avea cel mult 20 MB. Pentru a reveni la imaginea de lângă joc sau la coperta găsită automat, alege **Elimină coperta adăugată**.

## Compatibilitate

| Platformă | Disponibilitate în ediția Windows v0.1.0 |
| --- | --- |
| **NES** | Motorul Ascendancy Core rulează cartușe `.nes` în format iNES NTSC cu mapper 0. |
| **PSP** | Rulare cu o componentă compatibilă și fișierele ei de sistem. Recunoaște `.iso`, `.cso`, `.chd` și `EBOOT.PBP`. |
| **PlayStation 2** | Rulare cu o componentă compatibilă și BIOS propriu. Recunoaște `.iso`, `.chd` și `.elf`. |
| **Xbox Series X / S** | Detectare și organizare în bibliotecă pe baza fișierului `MicrosoftGame.config`. |
| **Alte platforme** | Biblioteca identifică formatele acceptate de scaner. Vezi lista cu `ace-cli.exe list`. |

### NES

Deschide un fișier `.nes` compatibil și selectează **NES**. Ascendancy Core folosește formatul iNES NTSC cu mapper 0. Pentru verificarea unui cartuș, comanda `ace-cli inspect` afișează informațiile detectate și validează imaginea înainte de rulare.

### PSP

1. Creează dosarul `components/psp` lângă `ace.exe`.
2. Adaugă `Ace.Psp.dll` și copiază fișierele de sistem în `components/psp/system/ACE`. Fișierul `compat.ini` trebuie să fie în acel dosar.
3. Pornește ACE, deschide imaginea jocului sau `EBOOT.PBP` și alege **PSP**.

Pentru biblioteca compatibilă `ppsspp_libretro.dll`, folosește `components/psp/system/PPSSPP`. Păstrează fișierele de sistem ale componentei împreună în dosarul indicat.

### PlayStation 2

1. Pune `Ace.Ps2.dll` sau `pcsx2_libretro.dll` în `components/ps2` din dosarul unde se află `ace.exe`.
2. Deschide **Setări → Dosar BIOS PlayStation 2** și copiază BIOS-ul propriu în dosarul deschis. Calea implicită este `%LOCALAPPDATA%\AscendancyConsoleEngine\PS2\system\pcsx2\bios`.
3. Deschide jocul și selectează **PlayStation 2**. Butonul **Pornește jocul** devine disponibil când ACE găsește componenta și BIOS-ul.

### Xbox Series

Pentru a adăuga un proiect în bibliotecă, folosește **Joc → Deschide joc extras…** și alege dosarul cu `MicrosoftGame.config` și executabilul declarat în manifest. Ediția v0.1.0 folosește aceste date pentru identificare și organizare în bibliotecă.

### Formate organizate în bibliotecă

Tabelul arată exemple de fișiere și structuri pe care le poate identifica biblioteca. Pentru rulare, verifică tabelul de compatibilitate al ediției de mai sus.

| Familie | Exemple de intrări recunoscute |
| --- | --- |
| PlayStation | `.cue`, `.ccd` sau executabil cu antet PS-X EXE |
| PlayStation 3 | Dosar cu `PS3_GAME/USRDIR/EBOOT.BIN` |
| PlayStation 4, PlayStation 5 și PS Vita | Dosar extras cu metadate în `sce_sys` sau fișier de pornire recunoscut |
| Xbox și Xbox 360 | Imagini optice recunoscute, `.xiso`, `.xbe` și containere Xbox 360 |
| Nintendo DS și Nintendo 64 | `.nds` și imagini de cartuș Nintendo 64 cu antet recunoscut |
| GameCube și Wii | `.gcm`, `.gcz`, `.rvz` și `.wbfs` |
| Wii U | `.wua`, `.wud`, `.wux` și `.rpx` |
| Nintendo 3DS | `.cci`, `.cxi`, `.app` și `.3dsx` |
| Nintendo Switch | `.xci`, `.nsp` și `.nro` |

Extensii ca `.iso` și `.chd` sunt comune mai multor console. Pentru unele imagini, ACE recunoaște structura internă. Dacă platforma rămâne ambiguă, alege-o din interfață în funcție de discul tău. Pentru lista platformelor și a formatelor, rulează `ace-cli.exe list`.

## Comenzi

| Tastă | Acțiune în fereastra de joc |
| --- | --- |
| `F11` | Comută ecranul complet |
| `F7` | Schimbă proporțiile imaginii |
| `F9` | Pune jocul pe pauză sau îl reia |
| `F8` | Salvează o captură PNG |
| `Esc` | Revine la fereastră din ecran complet |
| `F2` / `F4` | Salvează sau încarcă starea pentru componentele PSP și PS2 care oferă această funcție |

| Platformă | Taste de joc |
| --- | --- |
| **NES** | Săgeți pentru direcții, `Z` și `X` pentru butoane, `Enter` și `Shift` pentru Start și Select |
| **PSP și PS2** | `I`, `J`, `K`, `L` pentru stickul stâng, săgeți pentru D-pad, `Z`, `X`, `A`, `S` pentru butoane, `Q` și `W` pentru butoanele de umăr |

Vezi maparea și în **Ajutor → Comenzi de joc…**. În **Setări → Controler…** poți lăsa detectarea automată sau alege controlerul preferat. Fereastra arată în timp real dacă ACE primește apăsările și mișcarea stickurilor.

### Joc pe tastatură

În fereastra jocului, tastele direcționale merg către platforma pornită. Pentru a folosi din nou meniurile, ieși din ecran complet cu `Esc` sau `F11`.

| Control | NES, jucătorul 1 | NES, jucătorul 2 |
| --- | --- | --- |
| Sus, stânga, jos, dreapta | Săgeți | `W`, `A`, `S`, `D` |
| Butoanele A și B | `Z`, `X` | `G`, `H` |
| Select și Start | `Shift`, `Enter` | `T`, `Y` |

Pe PSP și PS2, folosește `I`, `J`, `K`, `L` pentru stickul stâng. Săgețile rămân separate pentru D-pad. `E` și `R` trimit comenzile suplimentare ale trăgaciurilor pe PS2. Pentru acțiunea dintr-un joc, verifică asocierea butonului în setările lui.

### Imagine și sunet

Fereastra de joc se deschide în ecran complet. Comută între aspecte din **Imagine** când ești în modul fereastră sau apasă `F7` în timpul jocului.

| Mod | Efect asupra imaginii |
| --- | --- |
| **Proporții originale** | Păstrează raportul de aspect al jocului și centrează cadrul. |
| **Format 16:9** | Adaptează cadrul la un raport de aspect 16:9. |
| **Umple monitorul** | Întinde cadrul până la marginile suprafeței de afișare. |

Pentru sesiunile PSP și PS2, **Setări → Preferințe… → Redă sunetul** controlează redarea audio. Pentru un test rapid de control, deschide dialogul **Controler…**, mișcă stickurile, apoi revino în fereastra jocului.

## Salvări și capturi

Datele aplicației sunt stocate implicit în `%LOCALAPPDATA%\AscendancyConsoleEngine`. Poți deschide calea din bara de adrese a Explorer.

| Fișier sau dosar | Ce stochează |
| --- | --- |
| `library.json` | Dosarele scanate, jocurile adăugate individual, preferințele, favoritele și detaliile editate |
| `covers/` | Coperțile adăugate în bibliotecă |
| `saves/` | Datele de salvare folosite de componentele de redare |
| `saves/stari/` | Stările salvate pe slot pentru PSP și PS2 |
| `saves/capturi/` | Imaginile PNG capturate în joc |

Pentru a salva o stare, revino la modul fereastră și alege un slot din meniul **Joc → Slot de stare**, apoi apasă `F2`. Pentru restaurare folosește același slot și apasă `F4`. Disponibilitatea funcției depinde de biblioteca emulatorului.

Poți extrage o versiune nouă a ACE într-un dosar separat. Ambele versiuni folosesc implicit aceleași date locale. Pentru o copie de rezervă, închide ACE și copiază dosarul de date. Păstrează și fișierele de joc în locurile la care trimit intrările din bibliotecă.

### Mutarea bibliotecii pe alt PC

1. Închide ACE și copiază dosarul de date împreună cu fișierele tale de joc.
2. Instalează ediția Windows pe noul PC și copiază dosarul de date în locația implicită a noului cont.
3. Dacă s-a schimbat litera unității sau calea unui dosar, actualizează directoarele din **Gestionează dosarele…** și rulează o scanare nouă.
4. Verifică un joc cu copertă personalizată și o salvare. Metadatele, coperțile administrate și stările se asociază cu calea jocului, așa că păstrarea structurii de directoare ajută la regăsirea lor.

Poți deschide folderul salvărilor și din **Setări → Dosar de salvări**. Pentru capturi, bara de stare afișează dosarul în care a fost scris fișierul PNG.

### Stare salvată și salvare din joc

O stare salvată reține momentul curent al emulării pe un slot. Salvările făcute din meniurile jocului sunt gestionate de componenta PSP sau PS2. Păstrează ambele tipuri de date când muți o instalare și verifică restaurarea cu aceeași componentă înainte să o schimbi.

## Depanare

| Ce vezi | Ce poți verifica |
| --- | --- |
| ACE nu pornește după descărcare | Extrage întregul ZIP și pornește `ace.exe` din dosarul cu DLL-urile incluse. |
| Jocul lipsește din bibliotecă | Verifică filtrele și apasă `F5` pentru a scana din nou dosarele. Pentru un fișier individual, încearcă **Deschide joc…**. |
| Cartușul NES este respins | Verifică dacă folosește formatul iNES NTSC cu mapper 0. `ace-cli inspect` poate valida imaginea. |
| **Pornește jocul** este dezactivat | Selectează platforma. În această ediție rulează NES, PSP și PS2. Pentru PSP și PS2 verifică fișierele din `components`. |
| PS2 cere BIOS-ul | Deschide **Setări → Dosar BIOS PlayStation 2** și verifică dacă BIOS-ul propriu se află acolo. |
| Controlerul nu răspunde | Verifică dacă dispozitivul apare în **Setări → Controler…**, apoi adu fereastra jocului în prim-plan. |
| Coperta WebP nu se încarcă | Într-un build local, verifică dacă `libwebp.dll` și `libsharpyuv.dll` se află în `components/ui`. Poți folosi și o imagine PNG sau JPEG. |
| Starea salvată nu se găsește | Verifică slotul, componenta folosită și calea jocului. Stările sunt grupate după platformă și calea jocului. |

### Raportarea unei probleme

Dacă problema persistă, deschide un [Issue](https://github.com/95xrb/ascendancy/issues) și include informațiile de mai jos.

- Versiunea ACE și versiunea Windows.
- Platforma, formatul fișierului și componenta de redare folosită, dacă este cazul.
- Pașii de la pornirea aplicației până la problemă.
- Mesajul afișat sau o captură relevantă, cu datele personale ascunse.

### Întrebări frecvente

**Trebuie să instalez .NET?**

Pentru ZIP-ul portabil, folosește runtime-ul inclus. Pentru compilare ai nevoie de .NET SDK 10.

**Am adăugat un joc individual, dar am scos dosarul din lista de scanare. De ce încă apare?**

Aplicația urmărește separat fișierele adăugate individual și directoarele scanate. Poți ascunde intrarea din meniul contextual, iar **Restaurează jocurile ascunse** o poate readuce ulterior.

**De ce lista CLI are mai multe console decât cele care pornesc din aplicație?**

Lista descrie formatele pe care ACE le poate identifica. Tabelul [Compatibilitate](#compatibilitate) arată posibilitățile de rulare ale ediției Windows.

**Cum folosesc ACE fără controler?**

Pornește un joc compatibil și folosește maparea din [Comenzi](#comenzi). Tastele de joc se citesc în fereastra activă.

**Unde sunt fișierele jocurilor?**

Biblioteca reține căile către fișierele pe care le adaugi. Copiază-ți jocurile separat dacă muți colecția sau refaci instalarea.

## Compilare

Pe Windows x64, cu .NET SDK 10 instalat, rulează din PowerShell 7 în rădăcina repository-ului.

```powershell
./build-windows.ps1
```

Scriptul compilează interfața și CLI-ul pentru Windows x64 și le publică împreună cu runtime-ul .NET. Rezultatul implicit se află în `publish/ACE-Windows-x64`. Deschide de acolo `ace.exe` sau rulează `ace-cli.exe --help` în PowerShell.

Pentru a lucra în paralel cu pachetul portabil, poți alege un director separat pentru build.

```powershell
./build-windows.ps1 -DistributionDirectory (Join-Path $PWD 'publish/ACE-local')
```

<details>
<summary>Parametrii scriptului de build</summary>

| Parametru | Efect asupra buildului local |
| --- | --- |
| `-DotNet` | Calea către executabilul SDK, dacă folosești o instalare separată |
| `-DistributionDirectory` | Directorul în care sunt publicate aplicația și CLI-ul |
| `-PspComponentDirectory` | Biblioteca PSP Windows x64 și dosarul ei de sistem |
| `-Ps2Core` | Biblioteca PS2 Windows x64 |
| `-SdlGamepadLibrary` | `SDL3.dll` pentru controlere |
| `-WebpCodecDirectory` | `libwebp.dll` și `libsharpyuv.dll` pentru coperți WebP |

</details>

### Exemple de build cu componente opționale

Pentru a include componenta PSP, pasează dosarul care conține DLL-ul și subdosarul de sistem. Pentru PS2, pasează calea completă către DLL. Setează căile în funcție de fișierele tale.

```powershell
./build-windows.ps1 -PspComponentDirectory 'C:/Componente/PSP'
./build-windows.ps1 -Ps2Core 'C:/Componente/PS2/Ace.Ps2.dll'
```

În același fel, poți furniza `SDL3.dll` și dosarul decodoarelor WebP.

```powershell
./build-windows.ps1 -SdlGamepadLibrary 'C:/Componente/SDL3.dll' -WebpCodecDirectory 'C:/Componente/WebP'
```

Alege un director de ieșire separat dacă vrei să compari două configurații. După build, verifică opțiunile din `publish/ACE-Windows-x64/components` și pornește executabilul din acel dosar.

### Structura proiectului

| Director | Responsabilitate |
| --- | --- |
| [`src/Uce.Desktop`](src/Uce.Desktop) | Interfața Windows, biblioteca locală, coperțile, intrarea și fereastra de joc |
| [`src/Uce.Core`](src/Uce.Core) | Motorul NES, identificarea fișierelor și sesiunile PSP și PS2 |
| [`src/Uce.Cli`](src/Uce.Cli) | Comenzi de inspecție, rulare NES și decodare de microcod brut |
| [`src/Uce.DataLog`](src/Uce.DataLog) | Colector separat pentru jurnale și telemetrie de sesiune |
| [`ports/`](ports) | Module independente pentru CPU, texturi și metadate de shadere |
| [`tests/`](tests) | Verificări ale nucleului, ale detectării platformelor și ale datelor de referință |
| [`tools/`](tools) | Utilitare, inclusiv analizorul de jurnale de cadre |

```mermaid
flowchart LR
    A["Fișier sau dosar"] --> B["Identificarea formatului"]
    B --> C["Biblioteca ACE"]
    C --> D["Motorul NES"]
    C --> E["Componentă PSP sau PS2"]
    C --> F["Intrare pentru organizare"]
    D --> G["Fereastra de joc"]
    E --> G
```

Biblioteca păstrează o intrare pentru fișierul sau dosarul detectat. Când pornești un joc compatibil, fereastra preia imaginea de la motor și îi trimite inputul de la tastatură ori controler.

### Profil separat pentru dezvoltare

Poți porni un build local cu o bibliotecă și salvări separate. Variabilele de mai jos se aplică aplicației lansate din acea sesiune PowerShell.

```powershell
$profil = Join-Path $env:TEMP 'ACE-profil-test'
$env:UCE_LIBRARY_PATH = Join-Path $profil 'library.json'
$env:UCE_SAVE_PATH = Join-Path $profil 'saves'
.\publish\ACE-Windows-x64\ace.exe
```

Poți selecta și directoarele de sistem pentru un test de integrare.

| Variabilă | Ce configurează |
| --- | --- |
| `UCE_LIBRARY_PATH` | Calea completă a fișierului `library.json` pentru profilul de probă |
| `UCE_SAVE_PATH` | Dosarul folosit pentru salvări, stări și capturi |
| `UCE_COMPONENTS_PATH` | Dosarul componentei PSP, cu DLL și subdosarul `system` |
| `UCE_PS2_SYSTEM_PATH` | Dosarul de sistem PS2, care trebuie să conțină `pcsx2/bios` |
| `UCE_MUTE_AUDIO` | Valoarea `1` dezactivează ieșirea audio PSP și PS2 pentru sesiunea de test |

Setează aceste variabile în sesiunea PowerShell din care lansezi aplicația. Dacă schimbi doar calea bibliotecii, coperțile gestionate sunt citite din subdosarul `covers` de lângă fișierul ales.

### Linie de comandă

Din dosarul cu executabilul poți lista platformele, inspecta un fișier sau rula un ROM NES compatibil pentru un număr de cadre.

```powershell
.\ace-cli.exe list
.\ace-cli.exe inspect .\cartus.nes
.\ace-cli.exe run .\cartus.nes 120 .\cadru.ppm
```

Comanda `inspect` afișează informații despre fișier și platformele detectate. Poți folosi și calea unui dosar extras, de exemplu `.\ace-cli.exe inspect '.\Proiect extras'`.

Comanda `run` rulează un cartuș NES pentru numărul ales de cadre și poate scrie ultimul cadru într-un fișier PPM. Rezultatul din consolă include numărul de cadre executate, ciclurile procesorului emulat și timpul mediu de execuție per cadru. Rularea se face în CLI și este utilă pentru probe scurte sau verificări repetabile.

<details>
<summary>Analiza microcodului grafic și a jurnalelor de cadre</summary>

- `ace-cli shader-scan` citește un fișier brut cu instrucțiuni RDNA2. Afișează adresa, dimensiunea instrucțiunii și informații despre fluxul de control.
- `ace-cli ace-shader-scan` citește un fișier brut de microcod Xbox 360. Folosește `big` sau `little` pentru ordinea octeților.
- [`tools/Analyze-FrameLog.fsx`](tools/Analyze-FrameLog.fsx) analizează un jurnal de cadre existent sau compară două sesiuni. Raportează percentili pentru FPS și durata cadrelor, pe baza liniilor de performanță din jurnal.

```powershell
dotnet fsi tools/Analyze-FrameLog.fsx --min-draws 1000 .\renderer.log
```

`ace-cli.exe --help` afișează sintaxa completă a comenzilor CLI.

</details>

### Teste

```powershell
dotnet run --project tests/Uce.Verify -c Release
dotnet run --project ports/Ace.Psp.Texture.Verify -c Release
dotnet run --project ports/Ace.Psp.Cpu.Verify -c Release
dotnet run --project ports/Ace.Ps5.Shader.Verify -c Release
```

| Suită | Ce verifică |
| --- | --- |
| `tests/Uce.Verify` | Instrucțiunile, magistrala și temporizarea NES, detectarea formatelor, adresele texturilor Xbox 360 și decodarea microcodului grafic |
| `ports/Ace.Psp.Texture.Verify` | Layoutul texturilor și decodarea blocurilor DXT |
| `ports/Ace.Psp.Cpu.Verify` | Instrucțiunile Allegrex și încărcarea programelor de test ELF sau PBP |
| `ports/Ace.Ps5.Shader.Verify` | Parametrii pixelilor, instrucțiunile de export și metadatele vertex |

Testele folosesc vectori de referință și date sintetice. Se pot rula cu SDK-ul .NET, fără fișiere de joc, BIOS sau componente native opționale.


### Verificare după build

1. Rulează `ace-cli.exe list` și verifică lista platformelor.
2. Rulează `ace-cli.exe inspect` pe un cartuș de test acceptat, apoi execută un număr fix de cadre cu `ace-cli.exe run`.
3. Deschide `ace.exe` cu un profil separat și adaugă un dosar de probă.
4. Pornește un joc, comută în modul fereastră și verifică inputul, schimbarea proporțiilor și o captură PNG.
5. Pentru PSP sau PS2, verifică individual încărcarea componentei, sunetul și restaurarea unei stări dacă biblioteca oferă serializare.

Când raportezi o regresie de redare, precizează ediția, platforma, componenta folosită și pașii exacți. Pentru măsurători comparative, păstrează același fișier de test, aceeași configurație și același număr de cadre.

## Manual extins

Ghidul de mai jos continuă de la [Pornire rapidă](#pornire-rapidă) și
urmărește ediția Windows v0.1.0. Exemplele de căi sunt fictive. Înlocuiește
denumirile cu dosarele și fișierele tale.

| Situație | Ghid |
| --- | --- |
| Pregătești o instalare sau o actualizare | [Instalare și versiuni](#instalare-și-versiuni) |
| Organizezi mai multe colecții | [Scenarii de bibliotecă](#scenarii-de-bibliotecă) |
| Vrei să controlezi imaginile afișate | [Ghidul coperților](#ghidul-coperților) |
| Configurezi sau identifici o platformă | [Ghidul de compatibilitate](#ghidul-de-compatibilitate) |
| Muți o instalare și salvările | [Date și migrare](#date-și-migrare) |
| Lucrezi din PowerShell | [Referință CLI](#referință-cli) |
| Compari rezultatele după o modificare | [Verificare după build](#verificare-după-build) |
| Pregătești un pachet propriu | [Compilare](#compilare) |

## Instalare și versiuni

### Alege ce descarci

| Element din pagina versiunii | Când îl folosești | Ce deschizi după descărcare |
| --- | --- | --- |
| `ACE-Windows-x64.zip` | Vrei să folosești aplicația portabilă | `ace.exe` din dosarul extras |
| `Source code (zip)` | Vrei proiectele pentru compilare ori studiu | `README.md` și `build-windows.ps1` |
| `Source code (tar.gz)` | Folosești un flux care preferă arhive TAR | Aceleași fișiere sursă, după extragere |

Arhiva binară are un dosar principal `ACE-Windows-x64`. Intră în el după
extragere. Menține structura subdosarelor în jurul executabilului, inclusiv
`components/ui`, folderele de limbi și DLL-urile .NET.

Poți muta dosarul portabil în alt loc de pe aceeași unitate. Calea
bibliotecii de jocuri rămâne cea din preferințe, iar componentele pe care le
pui lângă executabil sunt căutate față de dosarul din care rulează ACE.

### Primul control al arhivei

1. Deschide pagina versiunii și extinde **Assets** dacă lista este pliată.
2. Verifică numele arhivei. Versiunea etichetată `v0.1.0` are pachetul
   `ACE-Windows-x64.zip`.
3. Dacă vrei să confirmi transferul, folosește suma SHA-256 afișată în
   [Pornire rapidă](#pornire-rapidă) pentru exact acea versiune.
4. După extragere, verifică prezența fișierelor `ace.exe`, `ace.dll` și
   `Ascendancy.Core.dll` în același dosar.
5. Pornește aplicația și lasă scanarea inițială să se încheie înainte să
   alegi un dosar mai mare.

Dacă ai redenumit arhiva la descărcare, modifică numele din comanda
`Get-FileHash`. Dacă Explorer ascunde extensiile, poți afișa tipul fișierului
sau folosi `Get-ChildItem` pentru a vedea numele complet.

```powershell
Get-ChildItem -File .\ACE-Windows-x64*
```

Prima pornire pe un profil gol afișează mesajul pentru adăugarea unui joc
sau dosar. Este starea așteptată pentru o instalare nouă.

### Instalare într-un dosar dedicat

O organizare posibilă a spațiului tău de lucru arată astfel.

```text
Jocuri-locale/
├── aplicații/
│   ├── ACE-v0.1.0/
│   │   ├── ace.exe
│   │   ├── ace-cli.exe
│   │   └── components/
│   └── ACE-test/
│       ├── ace.exe
│       └── ace-cli.exe
├── colecție/
│   ├── NES/
│   ├── PSP/
│   └── PS2/
└── imagini/
    ├── NES/
    ├── PSP/
    └── PS2/
```

Arhivele descărcate pot sta alături de instalări, iar dosarul urmărit de
bibliotecă poate fi doar `colecție`. Este mai ușor să verifici ce s-a schimbat
când pachetul, fișierele de joc și imaginile au fiecare un loc clar.

Un shortcut către `ace.exe` poate sta pe Desktop. Dacă schimbi dosarul
instalării, actualizează ținta shortcutului. Din Explorer poți porni direct
aplicația nouă ca să confirmi că shortcutul folosește versiunea dorită.

### Păstrează o ediție pentru comparații

Dacă testezi o ediție nouă, păstrează întâi separat dosarul ediției care
funcționează acum. Poți deschide aceeași imagine NES prin ambele executabile
și verifica rapid dacă problema apare doar într-o versiune.

Pentru comparații cu PSP sau PS2, folosește aceeași componentă în ambele
ediții. Înregistrează numele DLL-ului și configurația folosită. O modificare
de componentă poate schimba comportamentul fără o modificare a bibliotecii
ACE.

Dacă ai nevoie de biblioteci și salvări independente, pornește ediția de
test cu [un profil separat](#profil-separat-pentru-dezvoltare). Acest lucru
este util și când vrei să verifici comportamentul unei instalări cu o
bibliotecă goală.

### Pornește cu un fișier din PowerShell

Interfața poate primi o cale ca prim argument. ACE o deschide în bibliotecă
după pornirea ferestrei, iar tu poți alege apoi platforma și butonul
**Pornește jocul**.

Rulează din dosarul unde se află executabilul și înlocuiește calea de mai
jos cu un fișier local pe care îl ai deja.

```powershell
.\ace.exe 'D:\Jocuri locale\NES\cartus.nes'
```

Când folosești o cale relativă, ea este rezolvată din directorul în care
rulezi comanda. În exemplul de mai jos cartușul ar trebui să fie chiar lângă
executabil.

```powershell
.\ace.exe .\cartus.nes
```

Poți verifica drumul către joc înainte de pornire cu `Test-Path`, mai ales
dacă este pe o unitate externă.

```powershell
$cartus = 'D:\Jocuri locale\NES\cartus.nes'
Test-Path -LiteralPath $cartus -PathType Leaf
.\ace.exe $cartus
```

### Ce se întâmplă cu instalarea după un restart

La deschidere, ACE citește preferințele și pornește o scanare a listelor
salvate. Rezultatele pot apărea după un scurt interval dacă ai multe
directoare sau o unitate lentă.

În cazul unei unități externe, conecteaz-o înainte de scanare. Dacă a primit
altă literă, corectează dosarul urmărit din preferințe și apasă `F5`.
Detaliile individuale ale unui joc pot necesita reintroducere după
schimbarea căii.

Dacă vrei să extragi doar o ediție alternativă, păstrează copia actuală
până când verifici biblioteca, controlerul și cel puțin un joc de probă.

## Scenarii de bibliotecă

### Prima colecție cu un singur dosar

1. Creează un dosar pentru jocurile NES și pune acolo fișierele tale.
2. Pornește ACE și apasă **Adaugă dosar…**.
3. Confirmă dosarul în selector și așteaptă actualizarea bibliotecii.
4. În listă, selectează un joc pentru a vedea detaliile din dreapta.
5. Verifică că platforma propusă este **NES** și pornește cartușul.
6. Dacă mai copiezi fișiere în același loc, folosește `F5` pentru a le adăuga
   în rezultatele scanării.

Fișierele rămân în dosarul ales. ACE scanează calea și salvează referința
în bibliotecă.

### Jocuri pe mai multe unități

Poți urmări, de exemplu, `D:\Jocuri\NES` și `E:\Discuri\PS2` din aceeași
instalare. Adaugă ambele dosare prin **Bibliotecă → Gestionează dosarele…**
și apasă **Salvează**.

După o scanare, filtrează întâi platforma. Dacă vrei să vezi numai titlurile
pe care le pornești des, marchează-le ca favorite și activează **Doar
favoritele**. Caută apoi o parte din titlu sau din calea fișierului.

Dacă una dintre unități este temporar deconectată, verifică întâi calea în
Explorer. După reconectare, o scanare nouă reface rezultatele pentru
dosarele din acea unitate. Poți vedea directoarele urmărite din dialogul
de gestionare.

### Fișierul individual și dosarul urmărit

| Alegere | Potrivită când | Cum salvezi schimbarea |
| --- | --- | --- |
| **Deschide joc…** | Ai un fișier pe care vrei să-l adaugi imediat | Intrarea individuală rămâne în bibliotecă |
| **Adaugă dosar…** | Jocurile sunt grupate și colecția se schimbă în timp | Dosarul este scanat la pornire și la `F5` |
| **Deschide joc extras…** | Jocul este într-un dosar cu structură recunoscută | Intrarea este asociată cu jocul extras |

Dacă același fișier este adăugat de două ori pe aceeași cale, biblioteca
îl tratează ca o intrare unică. Două copii aflate pe căi diferite pot
apărea separat, chiar dacă au același titlu.

### Corectează detaliile unei intrări

1. Selectează jocul și deschide meniul contextual.
2. Alege **Editează jocul…**.
3. Completează numai câmpurile pe care dorești să le suprascrii.
4. Alege o regiune sau păstrează **Automată** dacă vrei să se folosească
   detecția implicită.
5. Alege platforma potrivită din listă și apasă **Salvează**.
6. Revino în bibliotecă și verifică titlul, regiunea și starea butonului
   **Pornește jocul**.

Dacă vrei să revii la numele calculat din fișier, golește câmpul cu titlul
personalizat. Regiunea și platforma pot reveni la selecția automată din
același dialog.

### Titluri cu nume apropiate

Două versiuni ale aceluiași joc pot avea același titlu afișat dacă
diferența apare doar în etichetele de regiune ale fișierului. Poți folosi
filtrul de regiune, numele personalizat sau meniul contextual **Deschide
dosarul jocului** pentru a verifica intrarea dorită.

Dacă păstrezi două ediții din același joc în dosare diferite, alege un
nume clar pentru fiecare intrare. Un exemplu este să lași titlul original
pentru copia pe care o joci și să adaugi cuvântul **Test** celeilalte.

Modificarea numelui afișat este aplicată doar bibliotecii ACE. Căile
salvărilor și coperților rămân asociate cu fișierul original.

### O bibliotecă mică pentru jocurile favorite

- Marchează titlurile pe care le folosești frecvent din meniul contextual.
- Activează **Vizualizare → Doar favoritele** când vrei o selecție scurtă.
- Golește căutarea și verifică filtrele dacă un joc favorit nu apare.
- Schimbă între grilă și listă, în funcție de cât spațiu ai pe monitor.
- Pentru un joc pe care vrei să-l scoți doar din vizualizare, folosește
  **Ascunde din bibliotecă**.

Lista ascunsă și lista de favorite sunt preferințe distincte. Un joc
ascuns trebuie mai întâi restaurat ca să reapară în vizualizarea obișnuită.

### Selectarea unui format ambiguu

Un fișier `.iso`, `.chd` sau `.elf` poate aparține mai multor platforme.
În aceste cazuri, selectează platforma corespunzătoare sursei tale și
verifică dacă interfața afișează cerințele componentei de redare.

Pentru un diagnostic fără a porni sesiunea, folosește `ace-cli inspect`.
Comanda afișează indiciul folosit la identificare și lista platformelor
candidate. Selectează apoi una dintre platformele compatibile cu acel
fișier.

Dacă imaginea nu se validează, încearcă un fișier cunoscut de pe aceeași
platformă. Astfel poți vedea dacă problema este formatul imaginii sau
configurarea aplicației.

## Ghidul coperților

### Prioritatea imaginilor

ACE încearcă mai întâi coperta administrată pentru acea intrare. Dacă
aceasta lipsește, caută o imagine lângă joc. Într-un dosar extras, imaginea
implicită de lângă joc are baza `cover`. O potrivire disponibilă într-un
dosar de coperți compatibil poate fi folosită ca rezervă.

| Tipul intrării | Exemplu de copertă lângă joc |
| --- | --- |
| `cartus.nes` | `cartus.png` |
| `disc.chd` | `disc.jpg` |
| `colectie\joc-psp.cso` | `colectie\joc-psp.webp` |
| Joc extras într-un dosar | `cover.png` în dosarul acelui joc |

Dacă alegi o imagine din interfață, ACE salvează copia sa gestionată.
Aceasta rămâne disponibilă când imaginea folosită la import se află pe un
alt disc sau este mutată ulterior.

### Schimbă o copertă și verifică rezultatul

1. Selectează jocul din grilă.
2. Folosește **Setează coperta…** ori **Schimbă coperta…**.
3. Selectează un fișier PNG, JPEG sau WebP în selector.
4. Verifică imaginea în grilă. Dacă ai mai multe jocuri cu același titlu,
   confirmă întâi că ai selectat fișierul corect.
5. Dacă ai pus manual o imagine nouă lângă joc, apasă
   **Coperți → Reîncarcă imaginile** pentru a actualiza previzualizarea.
6. Alege **Elimină coperta adăugată** când vrei să revii la imaginea de
   lângă joc.

Imaginea aleasă prin acest dialog are prioritate pentru intrarea
selectată. Dacă ai două versiuni ale jocului în dosare diferite, poți
asocia o copertă diferită fiecăreia.

### Importă imagini fără să suprascrii alegerile existente

Pregătește un dosar cu imaginile tale. Denumirile bazate pe fișier sunt
utile când titlurile sunt lungi sau diferă după regiune. Denumirea după
serie ajută pentru discurile a căror serie a fost citită de aplicație.

Din meniul **Coperți**, alege **Importă din dosar…**. ACE încearcă să
găsească o imagine potrivită pentru fiecare joc care nu are o copertă
administrată. Coperțile deja adăugate explicit sunt păstrate.

Dacă după import unele titluri rămân fără imagini, verifică următoarele
potriviri.

- Numele imaginii corespunde numelui fișierului fără extensie.
- Numele imaginii corespunde titlului afișat în bibliotecă.
- Seria folosită în numele imaginii este cea detectată pentru acel disc.
- Formatul este JPEG, PNG sau WebP și imaginea este lizibilă.
- Extensia fișierului de imagine este cea reală.

### O imagine de pe web

Pentru un singur joc, alege **Copertă din URL…** și introdu adresa directă
a imaginii. O pagină care doar afișează o imagine poate returna HTML.
Adresa de copertă trebuie să returneze datele imaginii în sine.

Pentru o colecție, folosește **Descarcă coperțile lipsă…** când ai un
serviciu de imagini cu adrese care urmează același format. Pune câte un
șablon pe linie și include cel puțin o variabilă.

În funcție de serviciu, poți căuta după titlu, numele fișierului, seria
discului sau identificatorul executabilului PS2. Verifică întâi un singur
joc pentru a vedea ce format de nume folosește serverul.

- Dacă lipsește seria jocului, șabloanele care cer seria sunt sărite pentru
  acel joc.
- Dacă imaginea PS2 nu furnizează identificatorul intern, șablonul care
  cere CRC nu poate fi completat.
- Descărcarea în grup verifică intrările care au nevoie de copertă.
- Butonul **Oprește** întrerupe operația. Imaginile deja salvate rămân în
  bibliotecă.
- Pentru o imagine de peste 20 MB, folosește o variantă mai mică.

Poți deschide directorul imaginilor administrate din **Coperți → Deschide
dosarul de coperți**. Pentru a copia o bibliotecă pe alt calculator, păstrează
acest folder împreună cu `library.json` și salvările.

## Ghidul de compatibilitate

### Citește starea din interfață

Panoul din dreapta arată jocul selectat și platforma disponibilă. Mesajul
de sub selector se schimbă în funcție de fișier și de componentele găsite.

| Mesaj sau stare | Ce indică | Următorul pas |
| --- | --- | --- |
| **Alege platforma jocului.** | Fișierul poate fi interpretat în mai multe moduri | Alege consola din care provine fișierul |
| **Componenta de redare lipsește.** | ACE are o sesiune pentru PSP sau PS2, dar DLL-ul sau dosarul necesar lipsește | Verifică structura din `components` |
| **Adaugă BIOS-ul din Setări.** | Componenta PS2 a fost detectată | Deschide dosarul BIOS din meniul Setări |
| **Disponibil pentru organizare în bibliotecă.** | Intrarea Xbox Series a fost identificată | Folosește detaliile, coperțile și filtrele bibliotecii |
| **Redarea pe această platformă este în lucru.** | Ediția recunoaște intrarea și o poate indexa | Păstrează titlul în bibliotecă sau selectează un joc pentru o platformă rulabilă |

Formatele de pe alte console apar în lista de detectare. Acea listă poate
fi utilă când îți grupezi biblioteca. Disponibilitatea de a porni un joc
este indicată separat în panoul jocului.

### NES de la fișier la primul cadru

1. Alege un cartuș local cu antet iNES, mapper 0 și regiune NTSC.
2. Deschide fișierul din bibliotecă sau folosește `ace-cli inspect`.
3. Dacă interfața îl recunoaște drept NES, selectează **Pornește jocul**.
4. Folosește săgețile pentru direcții și `Z` sau `X` pentru butoane.
5. Apasă `F11` dacă vrei să revii la fereastră.
6. Dacă faci o probă de redare, salvează o captură cu `F8` și compară
   imaginea între cele două ediții pe care le testezi.

Pentru un cartuș acceptat, motorul integrat raportează o imagine de
256 × 240 de pixeli. Raportul afișat în fereastră depinde de modul ales
în meniul **Imagine**.

### Limitele cartușului NES

Nucleul verifică antetul și lungimea fișierului înainte de pornire. Tabelul
arată restricțiile relevante pentru alegerea unui ROM de probă.

| Proprietate | Valori acceptate |
| --- | --- |
| Antet | iNES 1.0, NTSC |
| Mapper | 0, denumit NROM |
| PRG ROM | 16 sau 32 KiB |
| CHR ROM | 0 sau 8 KiB |
| CHR RAM | Alocată de nucleu când antetul declară zero CHR ROM |
| Trainer, baterie, four-screen | Folosește un cartuș cu aceste caracteristici dezactivate |
| Lungime | Trebuie să corespundă exact dimensiunilor declarate în antet |

Dacă mesajul indică o lungime diferită de cea declarată, verifică
integritatea fișierului și că ai ales cartușul propriu, complet. Simpla
schimbare a extensiei nu modifică antetul sau conținutul imaginii.

Pentru un proiect de dezvoltare, poți testa separat intrarea și imaginea.
Începe cu un cartuș care pornește și schimbă un singur detaliu al sesiunii,
cum ar fi aspectul ferestrei sau dispozitivul de intrare.

### Pregătirea unui dosar PSP

Structura de mai jos reprezintă o instalare locală cu componenta ACE.

```text
ACE-Windows-x64/
├── ace.exe
├── Ascendancy.Core.dll
└── components/
    └── psp/
        ├── Ace.Psp.dll
        └── system/
            └── ACE/
                ├── compat.ini
                └── restul fișierelor de sistem ale componentei
```

Când folosești varianta compatibilă a bibliotecii, `ppsspp_libretro.dll`
stă în `components/psp`, iar fișierele care îi aparțin stau în
`components/psp/system/PPSSPP`.

Lasă jocurile în colecția separată. Pentru o intrare bazată pe
`EBOOT.PBP`, un dosar de joc cu nume clar ajută ACE să afișeze un titlu
mai ușor de găsit.

### Verificare PSP înainte de joc

| Verificare | Ce urmărești |
| --- | --- |
| Locația DLL-ului | Fișierul se află direct în `components/psp` |
| Locația fișierelor de sistem | Dosarul corect conține `compat.ini` |
| Tipul DLL-ului | Bibliotecă libretro Windows x64 |
| Fișierul de joc | Imagine compatibilă sau `EBOOT.PBP` selectat direct |
| Platforma aleasă | **PSP** în panoul jocului |
| Intrarea audio | **Redă sunetul** activat în preferințe, dacă vrei audio |

După ce configurezi componenta, pornește cu un fișier PSP cunoscut.
Confirmă că apare imaginea, apoi încearcă tastele și opțiunea de sunet.
Dacă ai instalat o altă versiune a DLL-ului, notează și această schimbare
când compari rezultatele.

### Pregătirea unui dosar PlayStation 2

Separă biblioteca de redare de BIOS. Biblioteca rămâne lângă instalarea
aplicației, iar dosarul de sistem este cel deschis de ACE din Setări.

```text
ACE-Windows-x64/
├── ace.exe
└── components/
    └── ps2/
        └── Ace.Ps2.dll

%LOCALAPPDATA%/AscendancyConsoleEngine/
└── PS2/
    └── system/
        └── pcsx2/
            └── bios/
                └── BIOS-ul propriu
```

Dacă folosești `pcsx2_libretro.dll`, păstrează-l în același dosar
`components/ps2`. Pentru locația BIOS-ului, butonul din aplicație
deschide calea folosită de instalarea curentă.

### Probează o imagine PS2

Pentru o imagine de disc, verifică întâi dacă ACE a ales **PlayStation 2**.
Unele imagini de disc au suficiente metadate pentru identificare automată.
Pentru un fișier cu format comun, confirmă consola din selector.

Dacă pornești un fișier ELF, extensia sa poate fi recunoscută pentru mai
multe platforme. Alege explicit **PlayStation 2** când știi că fișierul
aparține acelei console.

După pornire, verifică dacă apar imaginea și sunetul. Pentru testarea
inputului, încearcă mai întâi D-pad-ul și un buton. Poți separa astfel
problemele de pornire de problemele controlerului.

### Cum verifici o componentă PSP sau PS2

1. Închide ACE înainte să înlocuiești DLL-ul unei componente.
2. Păstrează separat copia DLL-ului care îți funcționa deja.
3. Pune biblioteca de test în dosarul platformei.
4. Pentru PSP, verifică și dosarul de sistem. Pentru PS2, confirmă calea
   BIOS-ului din Setări.
5. Pornește același fișier de test pe care l-ai folosit înainte.
6. Confirmă că apar cadre și că jocul răspunde la input.
7. Dacă testezi stări salvate, folosește un slot de probă și notează
   versiunea componentei care a creat starea.

Poți păstra două instalări ACE cu DLL-uri diferite și aceeași colecție de
jocuri. Pentru teste cu date complet separate, folosește două profiluri
cu căi diferite pentru bibliotecă și salvări.

### Xbox Series în bibliotecă

Pentru organizarea unui proiect extras, selectează dosarul care conține
`MicrosoftGame.config`. Manifestul trebuie să indice un executabil
compatibil aflat în interiorul pachetului. Poți inspecționa și
executabilul cu CLI dacă acesta este declarat în manifest.

În detalii, selectează profilul Series X sau Series S după cum vrei să
fie etichetată intrarea. Titlul poate primi o copertă, o regiune și un
nume personalizat la fel ca alte intrări.

Acest flux documentează funcția de bibliotecă din v0.1.0. Testele
modulelor grafice și comenzile pentru microcod măsoară decodarea unor
date de probă. Ele rămân operații distincte de redarea unui joc.

### Când un fișier este detectat, dar are nevoie de altceva

| Exemplu | Ce verifici întâi |
| --- | --- |
| `.chd` | Platforma originii și compatibilitatea componentei instalate |
| `.iso` | Dacă ACE a citit structura discului sau cere selectarea platformei |
| `EBOOT.PBP` | Dacă l-ai ales direct și componenta PSP vede dosarul de sistem |
| `.elf` | Consola țintă și componenta aleasă în aplicație |
| `MicrosoftGame.config` | Dacă manifestul și executabilul declarat se află în același pachet extras |
| `.nes` | Semnătura iNES, mapperul și dimensiunea cartușului |

## Sesiunea de joc

### Intră și ieși dintr-o sesiune

După **Pornește jocul**, fereastra de joc se deschide separat în ecran
complet. Apasă `F11` sau `Esc` pentru a vedea conturul ferestrei și
meniurile de joc.

Din meniul **Joc** poți pune sesiunea pe pauză, reporni titlul, captura
imaginea sau opri jocul. Meniul **Imagine** controlează proporțiile și
modul ecran complet.

Dacă ai adus biblioteca în prim-plan, folosește meniul **Vizualizare**
pentru a reveni la fereastra jocului în desfășurare. Fereastra de joc
trebuie să aibă focus când testezi tastele.

### Scenariu pentru tastatură compactă

Pentru NES, săgețile și tastele `Z`, `X`, `Enter` și `Shift` acoperă
comenzile primului jucător. Pentru PSP și PS2, stickul stâng este grupat
pe `IJKL`, iar D-pad-ul rămâne pe săgeți.

Dacă tastatura are funcțiile `F` pe un strat separat, folosește aceleași
comenzi din meniurile ferestrei după ce ieși din ecran complet. Pe o
tastatură compactă, `Esc` oferă acces rapid la modul fereastră.

Pentru verificare, încearcă pe rând o direcție, un buton frontal și
`Enter`. Dacă a treia tastă nu produce acțiunea așteptată, verifică
funcția butonului Start în meniul jocului.

### Scenariu pentru controler

1. Conectează controlerul la Windows.
2. Deschide **Setări → Controler…**.
3. Selectează **Detectare automată** sau dispozitivul preferat.
4. Mișcă un stick și apasă un buton pentru a verifica valorile din dialog.
5. Închide dialogul și pornește un joc compatibil.
6. Verifică din nou inputul cu fereastra de joc activă.

Pachetul portabil include SDL pentru controlere. ACE poate folosi și
XInput în Windows. Într-un build local, opțiunea `-SdlGamepadLibrary`
adaugă DLL-ul pentru detecția SDL.

### Aspectul ecranului în practică

| Dacă vrei să vezi | Mod de imagine |
| --- | --- |
| Cadrul cu raportul nativ și margini unde e nevoie | **Proporții originale** |
| O zonă de joc afișată în raport 16:9 | **Format 16:9** |
| Imagine care ocupă întreaga suprafață disponibilă | **Umple monitorul** |

În ecran complet, schimbă modul cu `F7`. Compară aceeași scenă și
urmărește marginile cadrului sau forma elementelor circulare. Preferința
se salvează pentru sesiunile următoare.

### Verifică un sunet care lipsește

Începe cu un joc PSP sau PS2 despre care știi că produce audio în
scena aleasă. Verifică opțiunea **Redă sunetul (PSP și PlayStation 2)**
și volumul de sistem pentru aplicație.

Dacă pornești ACE dintr-un terminal folosit pentru teste, verifică și
valoarea lui `UCE_MUTE_AUDIO`. Valoarea `1` dezactivează ieșirea audio
pentru sesiunea de probă.

Poți reporni jocul după schimbarea configurației. Dacă imaginea apare și
inputul răspunde, include aceste două observații în raport ca să poată fi
izolată problema de sunet.

## Date și migrare

### Ce să salvezi înainte să schimbi sistemul

Închide jocul și ACE, apoi copiază dosarul de date. Într-un profil
implicit, acesta se numește `AscendancyConsoleEngine` sub
`%LOCALAPPDATA%`.

| Date | Unde le cauți |
| --- | --- |
| Preferințe și lista de căi | `library.json` |
| Imagini asociate manual | `covers` |
| Salvări de joc și stări | `saves` |
| Setul de imagini PNG | `saves/capturi` |
| Datele de sistem PS2 | `PS2/system`, dacă folosești calea implicită |

Arhivează separat fișierele de joc. Intrările bibliotecii au căi locale
și se vor rezolva corect dacă noul sistem păstrează aceeași structură
ori după ce refaci lista de dosare urmărite.

### Migrare cu aceeași literă de unitate

Dacă al doilea calculator folosește aceleași căi pentru jocuri,
biblioteca poate relua intrările existente după copierea directorului de
date. Pornește ACE, așteaptă scanarea și verifică numărul de jocuri.

Verifică apoi un joc cu copertă administrată și unul cu o stare salvată.
Aceste probe îți arată dacă s-au păstrat atât lista de căi, cât și datele
asociate fiecărei intrări.

### Migrare când s-a schimbat o cale

Dacă un disc nou a primit altă literă, adaugă noul dosar în **Gestionează
dosarele…**, apoi refă scanarea. Pentru jocurile adăugate individual,
deschide fișierele din locația nouă.

Numele, favoritele și coperțile administrate sunt asociate căii
originale. Dacă un joc a revenit fără aceste detalii, editează intrarea
nouă și copiază din nou coperta din imaginea ta de rezervă.

Stările sunt grupate și după calea jocului. O intrare deschisă dintr-un
alt dosar poate folosi o locație de stare diferită. Pentru a confirma
că ai acces la o stare veche, încearcă mai întâi aceeași componentă,
același slot și aceeași cale.

### Separă datele de probă

Când verifici o componentă nouă, păstrează salvările de probă într-un
director separat folosind `UCE_SAVE_PATH`. Poți folosi și
`UCE_LIBRARY_PATH` pentru ca editorul de detalii și coperțile de probă
să nu se amestece cu biblioteca zilnică.

Alege nume de dosare care arată scopul profilului, precum
`ACE-profil-test-PSP` sau `ACE-profil-test-biblioteca`. Aceste etichete te
ajută să știi ce poți șterge manual când ai terminat verificarea.

### Identifică slotul pentru stările salvate

În fereastra de joc, alege un slot înainte de `F2`. Notează numărul
slotului dacă vrei să compari două stări. Mai târziu, selectează același
slot și folosește `F4`.

O stare PSP sau PS2 depinde de biblioteca emulatorului care a produs-o.
Copiile de rezervă ale acestor fișiere sunt utile înainte să schimbi
componenta. Încearcă restaurarea într-un profil de probă dacă vrei să
verifici compatibilitatea cu alt DLL.

Pentru o salvare realizată chiar din meniul jocului, folosește mecanismul
expus de componenta respectivă. Salvează în joc și închide sesiunea
normal înainte să faci copia directorului de date.

### Folosește capturile pentru comparații

Capturează același ecran în cele două sesiuni pe care vrei să le compari.
Tastează `F8` după ce imaginea a ajuns în același punct și reține ediția,
platforma și modul de imagine ales.

Într-un raport, o captură a cadrului și textul exact din bara de stare
pot fi mai utile decât o fotografie mare a întregului desktop. Deschide
dosarul de salvări și caută subdirectorul `capturi` dacă vrei să
găsești imaginile PNG.

## Referință CLI

Executabilul `ace-cli.exe` se află lângă aplicația grafică în pachetul
Windows. Exemplele din această secțiune se rulează în PowerShell, din
dosarul executabilului, cu fișiere de probă proprii.

```powershell
.\ace-cli.exe --help
```

| Comandă | Intrare | Rezultat |
| --- | --- | --- |
| `list` | Fără argumente | Catalogul de platforme și formatele indicate de aplicație |
| `inspect` | Un fișier sau un dosar | Calea, indiciul de identificare și platformele candidate |
| `run` | Un cartuș NES și un număr de cadre | Contori de execuție și, opțional, ultimul cadru PPM |
| `shader-scan` | Un flux brut de cuvinte RDNA2 | Adrese, dimensiuni de instrucțiune și indicii de control |
| `ace-shader-scan` | Microcod brut Xbox 360 | Instrucțiuni de control și detalii pentru clauzele decodate |

### Fă inventarul formatelor

```powershell
.\ace-cli.exe list
```

Prima coloană conține identificatorul intern al platformei. Următoarele
informații sunt destinate orientării când adaugi fișiere în bibliotecă.
Pentru starea de rulare în aplicație folosește
[Compatibilitate](#compatibilitate).

Poți compara inventarul dintre două builduri salvând ieșirile în fișiere
text și folosind `Compare-Object`. Pornește fiecare executabil din dosarul
versiunii lui.

```powershell
$editieA = 'C:\ACE\prima\ace-cli.exe'
$editieB = 'C:\ACE\a-doua\ace-cli.exe'
$listaA = & $editieA list
$listaB = & $editieB list
Compare-Object $listaA $listaB
```

Dacă listele sunt identice, `Compare-Object` nu afișează diferențe. O
listă identică verifică doar inventarul pozițiilor, nu comportamentul
motorului în timpul jocului.

### Inspectează un fișier

```powershell
.\ace-cli.exe inspect '.\jocuri\cartus.nes'
```

Citește rezultatul în această ordine.

1. Prima linie este calea inspectată.
2. A doua linie arată indiciul detectat, de exemplu **Semnătură iNES**.
3. Urmează identificatorii platformelor care pot corespunde.
4. Dacă a fost recunoscut un cartuș NES, comanda încearcă și validarea
   formatului suportat de nucleu.

Când candidatul are mai multe platforme, folosește informații despre
fișierul tău ca să decizi între ele. De exemplu, o extensie de disc
comună oferă mai puțină informație decât o structură de disc recunoscută.

### Inspectează un dosar extras

```powershell
.\ace-cli.exe inspect '.\colecție\Proiect extras'
```

Calea poate indica un dosar cu structură recunoscută. Dacă rezultatul
spune că lipsește fișierul de pornire, verifică nivelul selectat. Un
dosar principal care conține alte dosare de joc poate fi mai potrivit
pentru scanarea din bibliotecă.

Pentru un proiect Xbox Series, manifestul și executabilul declarat
trebuie să se afle în pachet. Alege dosarul exact în care se găsește
`MicrosoftGame.config` pentru a verifica intrarea.

### Inspectează imagini cu nume și căi diferite

Pune între ghilimele căile cu spații. Dacă vrei să confirmi ce fișier
corespunde unei intrări din grilă, copiază calea din Explorer și folosește
aceeași cale cu `inspect`.

```powershell
$joc = 'D:\Colecția mea\PS2\disc.chd'
Get-Item -LiteralPath $joc | Select-Object Name, Length
.\ace-cli.exe inspect $joc
```

Mărimea afișată de `Get-Item` te ajută să verifici că fișierul nu este o
copie incompletă evidentă. Acceptarea imaginii pentru redare depinde
în continuare de formatul fișierului și de biblioteca instalată.

### Rulează un număr fix de cadre NES

```powershell
.\ace-cli.exe run .\cartus.nes 120
```

Comanda acceptă între 1 și 100.000 de cadre. Este utilă pentru o probă
care se încheie automat și poate fi repetată în aceleași condiții.

| Câmp din rezultat | Ce înseamnă |
| --- | --- |
| `frames` | Numărul de cadre emulării raportat la sfârșitul probei |
| `cpu_cycles` | Contorul de cicluri al procesorului emulat |
| `mean_frame_ms` | Timpul mediu măsurat pe PC pentru execuția unui cadru în CLI |

Timpul mediu din CLI descrie proba respectivă, pe PC-ul respectiv.
Fereastra grafică are în plus afișarea, sincronizarea și inputul.
Pentru a compara două probe CLI, folosește același cartuș și același
număr de cadre.

### Exportă ultimul cadru

```powershell
.\ace-cli.exe run .\cartus.nes 120 .\cadru-final.ppm
```

Fișierul PPM conține ultimul cadru randat, cu date RGB și dimensiunea
nativă a motorului NES. El poate fi deschis într-un vizualizator
compatibil sau comparat ca fișier atunci când urmărești o regresie.

Dacă vrei să verifici două rezultate deterministe, creează nume
diferite pentru ieșire și compară sumele SHA-256.

```powershell
Get-FileHash .\cadru-referinta.ppm -Algorithm SHA256
Get-FileHash .\cadru-nou.ppm -Algorithm SHA256
```

Dacă rezultatele diferă, confirmă înainte de toate că ai folosit același
cartuș și același număr de cadre. Pentru un raport, adaugă primele
informații din ieșirea CLI și cele două valori hash.

### Citește un flux RDNA2

```powershell
.\ace-cli.exe shader-scan .\microcod-rdna2.bin
```

Intrarea este un flux brut de cuvinte little-endian de 32 de biți.
Fișierul trebuie să aibă o dimensiune multiplu de patru și să respecte
limita de 16 MiB aplicată de comandă.

Ieșirea prezintă offsetul în fișier, primul cuvânt al instrucțiunii și
dimensiunea ei în cuvinte. Pentru instrucțiuni recunoscute de control,
pot apărea detalii precum `endpgm`, `setpc` sau deplasamentul relativ.

Folosește această comandă pentru fluxul brut de instrucțiuni. Un
container cu antet propriu trebuie exportat mai întâi ca microcod brut
cu instrumentele sursei fișierului.

### Citește microcod brut Xbox 360

```powershell
.\ace-cli.exe ace-shader-scan .\microcod-xbox360.bin big
```

Dimensiunea fișierului este un multiplu de 12 octeți și poate cuprinde
între 1 și 4.096 de blocuri. Comanda folosește ordinea `big` dacă nu
specifici altceva.

Pentru un flux little-endian, folosește următoarea variantă.

```powershell
.\ace-cli.exe ace-shader-scan .\microcod-xbox360.bin little
```

Ieșirea conține instrucțiunile de control și clauzele corespunzătoare.
Poți urmări offseturile și operațiile de tip fetch sau ALU atunci când
compari decodorul între versiuni.

Dacă un flux este respins din cauza limitelor, verifică întâi dacă
fișierul este microcod brut și dacă ai ales ordinea octeților potrivită.
O ordine greșită poate schimba adresele clauzelor citite din aceleași date.

### Codurile de ieșire ale CLI

| Cod | Interpretare |
| --- | --- |
| `0` | Comanda a terminat operația cerută |
| `1` | Argument invalid, intrare absentă sau o eroare raportată de operație |

În PowerShell, verifică `$LASTEXITCODE` imediat după invocarea
executabilului. Pentru o verificare automată, arată mesajul din consolă
împreună cu codul numeric, ca să poți vedea ce intrare a fost respinsă.

```powershell
.\ace-cli.exe inspect '.\jocuri\cartus.nes'
if ($LASTEXITCODE -ne 0) {
    Write-Error 'Inspecția fișierului a eșuat.'
}
```

### Analiza jurnalelor locale

Utilitarul F# citește un `renderer.log` existent ori un dosar de sesiune
care conține un jurnal cu acest nume. Rularea din rădăcina
repository-ului folosește SDK-ul .NET.

```powershell
dotnet fsi tools/Analyze-FrameLog.fsx .\sesiune\renderer.log
```

Dacă ai două jurnale pentru condiții comparabile, pasează ambele căi.
Primul este baza de comparație, al doilea este sesiunea evaluată.

```powershell
dotnet fsi tools/Analyze-FrameLog.fsx .\referinta\renderer.log .\test\renderer.log
```

Pragul implicit este de 1.000 de operații de desenare pe cadru. Îl poți
specifica cu `--min-draws`. Păstrează același prag când compari
rezultatele și verifică numărul de eșantioane incluse.

| Valoare din sumar | Cum o citești |
| --- | --- |
| N eșantioane din total | Numărul de ferestre care trec de pragul ales |
| FPS median | Valoarea mediană a FPS-urilor din acele ferestre |
| P10 și P90 | Percentile ale FPS-urilor raportate |
| Timp mediu pe cadru | Durata raportată pentru fereastra de măsurare |
| P95 al timpilor | Percentila 95 a acelor durate |

Utilitarul analizează câmpurile prezente în jurnal. Dacă fișierul are
alt format sau nu conține suficiente ferestre peste prag, rezultatul
afișează acest lucru. Compară aceeași scenă și aceleași opțiuni grafice
ca să poți interpreta schimbarea.

### Colectorul de sesiune din proiect

`src/Uce.DataLog` este un proiect separat. El poate urmări un proces de
redare compatibil deja pornit. Colectorul scrie rapoarte locale, alături
de executabilul său, în subdosarul `Data Logs`.

| Ieșire | Conținut |
| --- | --- |
| `sesiune.log` | Identificarea sesiunii, condițiile colectării și starea finală |
| `hardware.csv` | Eșantioane CPU și memorie ale procesului, plus coloane GPU când sunt disponibile |
| `renderer.log` | Copia jurnalului de randare găsit pentru sesiunea urmărită |

Acesta este un instrument de diagnostic pentru medii cu un renderer
compatibil. Funcția de organizare Xbox Series din pachetul v0.1.0 poate
fi folosită fără să pornești colectorul.

Când incluzi un extras într-un raport de eroare, caută intervalul din
jurul problemei. Verifică dacă sunt vizibile directoare personale sau
alte date pe care vrei să le păstrezi private.

## Diagnostic practic

### Aplicația nu ajunge în bibliotecă

1. Confirmă că ai extras fișierele în Explorer și pornești copia din
   dosarul extras.
2. Verifică în același loc `ace.exe`, `ace.dll` și `Ascendancy.Core.dll`.
3. Deschide PowerShell în dosarul aplicației.
4. Rulează `.\ace-cli.exe --help` pentru a verifica partea de runtime
   și executabilul CLI.
5. Dacă versiunea grafică tot nu se deschide, notează textul exact din
   dialogul Windows și ediția din care ai extras pachetul.

Un CLI care pornește confirmă că executabilul de comandă își poate
încărca dependențele. Pentru problema grafică, continuă cu un profil
de probă dacă ai nevoie să izolezi preferințele bibliotecii.

### Aplicația pornește, dar jocul lipsește

1. Verifică întâi căutarea, filtrul de platformă, filtrul de regiune și
   opțiunea **Doar favoritele**.
2. Apasă `F5` și așteaptă mesajul de actualizare a bibliotecii.
3. Confirmă că dosarul este încă în lista de directoare urmărite și că
   este accesibil în Explorer.
4. Încearcă **Deschide joc…** cu fișierul individual.
5. Dacă fișierul este refuzat sau neclasificat, rulează `ace-cli inspect`.
6. Pentru o intrare ascunsă anterior, folosește **Bibliotecă →
   Restaurează jocurile ascunse**.

Dacă rezultatele sunt diferite între scanarea dosarului și deschiderea
directă, notează extensia și nivelul de directoare. Aceasta ajută la
reproducerea problemei fără o copie a colecției întregi.

### Fereastra de joc se deschide, dar redarea se oprește

Pentru NES, pornește de la un cartuș validat de CLI. Dacă o probă de
120 de cadre trece, testează același fișier și din interfață, într-un
profil curat.

Pentru PSP sau PS2, verifică exact biblioteca și fișierele de sistem.
Încearcă apoi aceeași componentă cu un fișier cunoscut de pe platformă.
Erorile de DLL, BIOS sau format de intrare sunt mai ușor de izolat când
păstrezi restul configurației.

Notează dacă fereastra a arătat un cadru, dacă ai auzit sunet și dacă a
apărut un mesaj de eroare. Aceste informații arată în ce etapă a
pornirii s-a întrerupt sesiunea.

### Inputul merge în meniu, dar lipsește în joc

1. Adu fereastra de joc în prim-plan.
2. Cu tastatura, încearcă o tastă din grupa platformei selectate.
3. Cu controlerul, deschide dialogul **Controler…** și verifică dacă apar
   valorile pentru stick și butoane.
4. Revino la joc și testează direcțiile și un buton frontal.
5. Dacă ai mai multe dispozitive, selectează explicit controlerul
   preferat și probează din nou.

Dacă problema apare doar după revenirea din altă fereastră,
menționează acest pas în raport. Verificările de focus sunt diferite de
maparea efectivă a butoanelor.

### Sunetul lipsește într-o singură configurație

Pentru o sesiune PSP sau PS2, verifică întâi opțiunea de sunet și
valoarea lui `UCE_MUTE_AUDIO` în terminalul din care ai pornit ACE.
Compară apoi același joc și aceeași componentă într-un profil normal.

Dacă problema persistă, înregistrează dacă s-a auzit ceva înainte de
pauză sau după reluare. Încearcă o singură modificare între probe și
păstrează aceeași scenă din joc.

### O copertă este înlocuită sau dispare

Verifică dacă ai editat intrarea exactă când există două versiuni ale
jocului. În cazul unei imagini alăturate, confirmă numele de bază și
directorul. Apasă **Reîncarcă imaginile** după ce ai înlocuit manual
fișierul.

Dacă ai mutat jocul, coperta administrată poate fi asociată în
continuare intrării de la calea veche. Alege imaginea din nou pentru
intrarea curentă și salvează biblioteca.

Dacă WebP funcționează în pachetul portabil și eșuează doar în buildul
local, compară conținutul dosarului `components/ui`. Pentru o verificare
rapidă în aceeași intrare, încearcă o copie PNG a imaginii.
