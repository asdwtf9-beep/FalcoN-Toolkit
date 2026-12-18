# FalcoN Toolkit

FiveM kliens-segédprogram Windows 10/11-re — **Phase 1** (alapok, valós rendszerfelmérés, biztonsági mentés).

- .NET 10 (LTS), C#, WPF + XAML, MVVM (külső MVVM-keretrendszer nélkül)
- Függőségek: `Serilog`, `Serilog.Sinks.File`, `System.Management` (WMI)
- Nyelvek: magyar (alapértelmezett) és angol, futás közben váltható
- Per-Monitor V2 DPI, reszponzív elrendezés (keskeny ablakban kompakt oldalsáv)

## Biztonsági elvek

A program **nem** olvassa és nem módosítja a GTA V / FiveM memóriáját, **nem** injektál DLL-t, **nem** kerül meg anti-cheat rendszert, **nem** töröl és **nem** módosít automatikusan semmilyen fájlt. Nem kér rendszergazdai jogot (`asInvoker`).
A futó FiveM folyamatot csak név és exe-útvonal alapján ismeri fel (`PROCESS_QUERY_LIMITED_INFORMATION`).
Visszaállítás előtt mindig automatikus biztonsági mentés készül a jelenlegi állapotról, és a művelet megerősítést kér.

## Modulok

| Modul | Állapot |
|---|---|
| Dashboard | ✅ FiveM/GTA V telepítés, CPU, GPU + VRAM, RAM, Windows, profil; gyorsműveletek |
| Teljesítményfigyelő | ✅ Valós idejű CPU/RAM-használat grafikonnal, FiveM állapot |
| Gyorsítótár-kezelő | ✅ FiveM cache mappák méretének elemzése (csak olvasás, törlés még nincs) |
| Konfiguráció-kezelő | ✅ Konfigurációs fájlok listája, mentés, mentések listája, visszaállítás |
| Beállítások | ✅ Nyelv, kézi FiveM/GTA V útvonal (ellenőrzéssel), indításkori felmérés, napló/adatmappa |
| Grafikai hangoló | 🚧 Fejlesztés alatt |
| FPS optimalizáló | 🚧 Fejlesztés alatt |
| Vizuális hangoló | 🚧 Fejlesztés alatt |

A játékok felismerése: kézi útvonal → alapértelmezett helyek (`%LOCALAPPDATA%\FiveM`, Asztal, Dokumentumok) → futó FiveM folyamat → Uninstall registry; GTA V: `CitizenFX.ini` → Rockstar registry → Steam könyvtárak → Epic manifestek → Uninstall registry.

## Futtatás fejlesztői gépen

Követelmény: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project FalcoN.Toolkit\FalcoN.Toolkit.csproj
```

Tesztek (xUnit):

```powershell
dotnet test FalcoN.Toolkit.sln
```

> Tipp: a projektet rövid útvonalú mappában tartsd (pl. `C:\src\FalcoN-Toolkit`), mert nagyon mély mappában a build kimenete túllépheti a Windows 260 karakteres útvonal-korlátját.

## EXE készítése

```powershell
.\Installer\publish.ps1
```

Eredmény: `Installer\publish\win-x64\FalcoN.Toolkit.exe` — egyetlen, önálló EXE (~60 MB, nem kell hozzá telepített .NET).
Kisebb, .NET 10 Desktop Runtime-ot igénylő változat: `.\Installer\publish.ps1 -FrameworkDependent`.

Telepítő (opcionális): telepítsd az [Inno Setup 6](https://jrsoftware.org/isinfo.php)-ot, majd

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" Installer\FalcoN.Toolkit.iss
```

## Adatok helye

| Mi | Hol |
|---|---|
| Beállítások | `%APPDATA%\FalcoN Toolkit\settings.json` |
| Biztonsági mentések | `%APPDATA%\FalcoN Toolkit\Backups\<időbélyeg>\` (`manifest.json` + `files\`) |
| Naplók | `%LOCALAPPDATA%\FalcoN Toolkit\Logs\falcon-*.log` (14 napig megőrizve) |

## Projektszerkezet

```
FalcoN-Toolkit/
├─ FalcoN.Toolkit.sln
├─ FalcoN.Toolkit/
│  ├─ App.xaml(.cs)          – kompozíciós gyökér, naplózás, globális hibakezelés
│  ├─ MainWindow.xaml(.cs)   – egyedi ablakkeret, oldalsáv, felső sáv, állapotsor
│  ├─ Views/                 – modul nézetek, Controls/ (Sparkline), Dialogs/
│  ├─ ViewModels/            – nézetmodellek
│  ├─ Models/                – adatmodellek
│  ├─ Services/              – felismerés, hardver, mentés, beállítások, navigáció…
│  ├─ Helpers/               – MVVM alapok, konverterek, natív hívások
│  ├─ Resources/Theme/       – színek, tipográfia, vezérlőstílusok
│  ├─ Resources/Strings/     – magyar és angol szövegek
│  └─ Assets/                – ikon
├─ Tests/FalcoN.Toolkit.Tests/ – xUnit tesztek
└─ Installer/                – publish.ps1, Inno Setup sablon
```
