# Ascendancy Console Engine

ACE este o aplicație Windows pentru organizarea jocurilor locale și rularea lor cu componente compatibile. Ascendancy Core include un motor NES pentru cartușe iNES NTSC cu mapper 0.

## Compilare

Pe Windows x64, instalează .NET SDK 10 și rulează din PowerShell 7:

```powershell
./build-windows.ps1
```

Deschide `publish/ACE-Windows-x64/ace.exe`. Interfața pornește cu o bibliotecă goală. Adaugă un director sau alege un fișier local din **Deschide joc**. Datele aplicației sunt stocate în `%LOCALAPPDATA%\AscendancyConsoleEngine`.

## Componente

| Platformă | Disponibilitate |
| --- | --- |
| NES | Motor inclus în sursă |
| PSP | Bibliotecă libretro Windows x64 și fișiere de sistem furnizate separat |
| PlayStation 2 | Bibliotecă libretro Windows x64 și BIOS furnizate separat |
| Xbox Series | Detectare și organizare în bibliotecă din `MicrosoftGame.config` |
| Alte console | Identificare pentru formatele recunoscute de bibliotecă |

Pentru a include componentele PSP sau PS2 în buildul local, folosește `-PspComponentDirectory` sau `-Ps2Core`. Dosarul PSP conține `Ace.Psp.dll` și `system/ACE`, sau `ppsspp_libretro.dll` și `system/PPSSPP`. Pentru PS2, locul implicit pentru BIOS este `%LOCALAPPDATA%\AscendancyConsoleEngine\PS2\system\pcsx2\bios`. `-SdlGamepadLibrary` și `-WebpCodecDirectory` permit integrarea locală a bibliotecilor opționale de intrare și imagini.

## Teste

```powershell
dotnet run --project tests/Uce.Verify -c Release
dotnet run --project ports/Ace.Psp.Texture.Verify -c Release
dotnet run --project ports/Ace.Psp.Cpu.Verify -c Release
dotnet run --project ports/Ace.Ps5.Shader.Verify -c Release
```

Testele folosesc vectori de referință și date sintetice. Uneltele de linie de comandă sunt disponibile prin `ace-cli --help`.
