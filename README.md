<p align="center">
  <img src="ACE.assets/ACE.ascendancy-logo.png" alt="Logo Ascendancy Console Engine" width="460">
</p>

<h1 align="center">Ascendancy Console Engine</h1>

<p align="center">Bibliotecă de jocuri pentru Windows x64, cu motor NES integrat.</p>

<p align="center">
  <a href="https://github.com/95xrb/ascendancy/releases/latest/download/ACE-Windows-x64.zip"><strong>Descarcă pentru Windows</strong></a>
  · <a href="https://github.com/95xrb/ascendancy/releases">Versiuni</a>
  · <a href="#pornire-rapidă">Pornire rapidă</a>
  · <a href="#compilare">Compilare</a>
</p>

## Platforme

ACE scanează dosarele tale de jocuri și organizează colecția în grilă sau listă. Poți căuta după titlu, filtra după platformă ori regiune și personaliza coperțile.

| Platformă | Suport în această ediție |
| --- | --- |
| **NES** | Rulare integrată prin Ascendancy Core pentru cartușe iNES NTSC cu mapper 0. |
| **PSP** | Motorul și fișierele sale de sistem sunt incluse în pachetul Windows. |
| **PlayStation 2** | Motorul este inclus. Adaugă BIOS-ul de 4 MiB extras din consola ta. |
| **Xbox Series X / S** | Motorul experimental Standard este inclus. Poți selecta și un motor Enhanced pe care îl ai instalat. Alege dosarul extras care conține `MicrosoftGame.config` și executabilul. |
| **Alte platforme** | Identificarea formatelor acceptate de bibliotecă. |

## Cerințe

- Un PC cu **Windows x64**. Pachetul portabil include runtime-ul .NET.
- Fișierele tale de joc. Pentru PS2 ai nevoie și de BIOS-ul consolei tale.

## Pornire rapidă

Dintr-o clonă Git, rulează `git lfs pull` și deschide `ACE.exe` din rădăcina depozitului. Fișierele de distribuție sunt lângă launcher, iar layout-ul folosit de Windows și de instrumentele de build este pregătit automat.

1. Descarcă și extrage complet `ACE-Windows-x64.zip`.
2. Deschide `ACE.exe` din dosarul extras.
3. Alege **Deschide joc…** pentru un fișier sau **Adaugă dosar…** pentru colecția ta.
4. Selectează jocul și apasă **Pornește jocul**.

Folosește `F11` pentru ecran complet și `F7` pentru proporțiile imaginii. Maparea tastelor este în **Ajutor → Comenzi de joc…**, iar versiunea instalată se vede din **Ajutor → Despre ACE…**.

Pentru PS2, deschide **Setări → Dosar BIOS PlayStation 2** și copiază acolo BIOS-ul. Motorul Xbox Series este experimental și este destinat configurațiilor NVIDIA RTX cu HDD / SSD și 32 GB RAM. Motorul Standard include tabelele BCPack. Poți încărca alte tabele prin `ACE_BCPACK_TABLES` sau din `bcpack-tables.bin` de lângă `Ace.XboxSeries.exe`.

<details>
<summary>Configurare pentru builduri din sursă</summary>

- **PSP**. Pune `Ace.Psp.dll` și `system/ACE` în `components/psp`. Este acceptată și combinația `ppsspp_libretro.dll` cu `system/PPSSPP`. Dosarul de sistem trebuie să conțină `compat.ini`.
- **PlayStation 2**. Pune `Ace.Ps2.dll` sau `pcsx2_libretro.dll` în `components/ps2`.

</details>

## Depanare

| Simptom | Ce verifici |
| --- | --- |
| **ACE nu pornește** | Extrage tot ZIP-ul și pornește `ACE.exe` din dosarul extras. |
| **Jocul nu apare** | Verifică filtrele bibliotecii și apasă `F5` pentru o scanare nouă. |
| **Pornește jocul e dezactivat** | Confirmă platforma și verifică dacă ai instalat componenta de redare corespunzătoare. |
| **O sesiune Xbox Series se închide** | Verifică jurnalul din **Ajutor → Jurnale Xbox Series**. |

Pentru un [raport de eroare](https://github.com/95xrb/ascendancy/issues), include versiunea ACE, platforma, formatul fișierului și pașii de reproducere.

## Compilare

Sursa unificată se află în `ACE.sursa/`. După adăugarea dosarului `ACE.Documentatie/`, poți deschide sursa de lucru cu `ACE.Sursa.cmd`. Aceasta folosește numele de fișiere cerute de Cargo, CMake și .NET. Cu .NET SDK 10 și PowerShell 7, rulează din rădăcina depozitului:

```powershell
Set-Location (& .\ace-cli.exe --ace-source-path)
./build-windows.ps1
```

Executabilele sunt generate în `publish/ACE-Windows-x64`. Folosește `ace-cli.exe --help` pentru comenzile de inspecție și analiză.

### Motor Xbox Series

Instalează Rust prin rustup și Visual Studio Build Tools cu pachetul **Desktop development with C++**. Din sursa de lucru, rulează:

```powershell
./build-windows.ps1 -IncludeXboxSeries
```

Scriptul compilează componentele Xbox Series în `publish/ACE-Windows-x64/components/xbox-series`. Pentru o componentă PSP deja compilată poți folosi parametrul `-PspComponentDirectory`. Traseele de randare care folosesc mesh shaders cer o placă video cu suport mesh shaders și Shader Model 6.6.

Pentru o instalare Enhanced existentă, folosește **Setări → Randare Xbox Series → Alege dosarul Enhanced…** și selectează dosarul care conține `Ace.XboxSeries.Enhanced.exe` și fișierele lui de randare. Dacă motorul Enhanced respinge versiunea jocului, ACE reîncearcă cu Standard. Motorul folosit apare în bara de stare și în **Ajutor → Jurnale Xbox Series**.

În joc, apasă `=` pentru setări și `F9` pentru contorul FPS. Motorul Standard acceptă și `F10` pentru setări.

<details>
<summary>Teste</summary>

```powershell
dotnet run --project tests/Uce.Verify -c Release
dotnet run --project ports/Ace.Psp.Texture.Verify -c Release
dotnet run --project ports/Ace.Psp.Cpu.Verify -c Release
dotnet run --project ports/Ace.Ps5.Shader.Verify -c Release
```

</details>

Vezi [release-urile](https://github.com/95xrb/ascendancy/releases) pentru istoricul versiunilor.
