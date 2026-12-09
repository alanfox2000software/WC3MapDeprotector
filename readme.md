# WC3 Map Deprotector

`WC3MapDeprotector` is a Windows WPF application that attempts to reconstruct protected Warcraft III maps so they can be opened and maintained in World Editor.

This project is not a map editor. It is a recovery pipeline that combines MPQ archive analysis, file-format detection, JASS/Lua parsing, and reconstruction of Warcraft III's internal formats.

> **Important:** deprotection is not perfect, and the result should be checked manually in World Editor and in-game. Some maps may require manual fixes.

## Table of Contents

- [Project Purpose](#project-purpose)
- [Features](#features)
- [How It Works at a Glance](#how-it-works-at-a-glance)
- [Requirements](#requirements)
- [Running the Application](#running-the-application)
- [Development and Build](#development-and-build)
- [Project Architecture](#project-architecture)
- [Technical Pipeline](#technical-pipeline)
- [Warcraft III File Formats](#warcraft-iii-file-formats)
- [Recovering Unknown Files](#recovering-unknown-files)
- [Reconstructing the Object Editor](#reconstructing-the-object-editor)
- [Script Decompilation](#script-decompilation)
- [JASS-to-Lua Conversion](#jass-to-lua-conversion)
- [Live Game Scanning](#live-game-scanning)
- [Temporary Directory Structure](#temporary-directory-structure)
- [Known Limitations](#known-limitations)
- [Troubleshooting](#troubleshooting)
- [Contributing and Future Improvements](#contributing-and-future-improvements)
- [Responsible Use](#responsible-use)
- [License](#license)
- [Resources](#resources)

## Project Purpose

A Warcraft III map is an MPQ archive containing scripts, editor data, and resources. A protector may remove file names, delete files required by World Editor, and obfuscate the JASS script.

The game may still be able to run such a map using internal hashes, but World Editor needs the actual names and files in the expected formats. This project attempts to restore that structure.

Intended uses:

- recovering lost source code;
- maintaining an abandoned map;
- learning and technical analysis;
- fixing issues for personal or single-player use.

## Features

- opening and extracting MPQ/W3X/W3M archives;
- identifying known and unknown files;
- recovering names using listfiles and MPQ hashes;
- scanning scripts, models, textures, and configuration files;
- predicting the actual extension of files without names;
- live scanning of file access while Warcraft III is running;
- reconstructing Object Editor data from SLK/TXT and scripts;
- recovering units, items, doodads, cameras, and regions;
- reconstructing triggers and custom code;
- JASS-to-Lua conversion;
- upgrading to formats used by Warcraft III Reforged;
- generating a new MPQ/W3X archive;
- optional Excel export of unit definitions and placed units;
- logs and warnings for failed or incomplete operations.

## How It Works at a Glance

```mermaid
flowchart TD
A[Protected W3X/W3M map] --> B[Open MPQ archive]
B --> C[Enumerate files and hashes]
C --> D[Extract to known/discovered and unknowns]
D --> E[Recover names using listfile]
E --> F[Scan scripts and resources]
F --> G[Iteratively recover files]
G --> H[Reconstruct Object Editor]
H --> I[Decompile JASS/Lua]
I --> J[Restore triggers and objects]
J --> K[Apply patches and upgrade to Reforged]
K --> L[Build the resulting MPQ map]
```

The main workflow is implemented in `Deprotector.Deprotect()`.

## Requirements

### To Run the Application

- Windows;
- [.NET Desktop Runtime 11.0 – Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-desktop-11.0.0-windows-x64-installer);
- Warcraft III installed, if you want to use live scanning;
- World Editor installed, to verify and save the resulting map.

### For Development

- Visual Studio 2026 or VS Code with C# and WPF support;
- .NET 11 SDK;
- access to the local DLLs and binaries in `External\\War3Net`, `External\\Jass2Lua`, and `External\\NAudio`;
- Windows, because the project uses WPF, StormLib, and Windows APIs.

## Running the Application

The distribution contains the `v1.3.0.4` folder; run `WC3MapDeprotector.exe` directly from that folder. The release workflow checks that the .NET 11 Desktop Runtime is present and tests that the application starts before packaging.

Download the application archive from the [latest GitHub release](https://github.com/speige/WC3MapDeprotector/releases/latest/download/WC3MapDeprotector.zip). Do not select **Source code**; download `WC3MapDeprotector.zip`.

On first launch, the application asks for the paths to:

- `Warcraft III.exe`;
- `World Editor.exe`.

In the interface, select the source map and output file, then click **Rebuild Map**. By default, the resulting map is saved as:

```text
<map directory>\\deprotected\\<name>_deprotected.w3x
```

The **Explore** button beside the output path opens in Windows Explorer the folder where the map will be created.

If **Export units to Excel** is selected, the application also creates a `<name>_deprotected.xlsx` file next to the map. The workbook contains the `UnitDefinitions` sheet (complete technical data), `PlacedUnits` (placed units and their instance values), `Simplified Units` (a simplified list containing only units with a positive gold cost, damage in min–max format, and numeric range), and `Abilities` (ID, name, tooltip, description, and area of effect by level). Units with zero or no gold cost are excluded from the simplified sheet. Splash information appears in the `Abilities` column only when actual values are available. Abilities `A774` and `A008` are intentionally ignored.

Select **Only map units** to exclude the default Warcraft III catalog from `Simplified Units` and keep units actually placed on the map, together with the map's custom/overridden units. This also includes standard units such as `Seraphim` if they actually appear in `war3mapUnits.doo`. For the actual placed units and their instance values, see the `PlacedUnits` sheet.

Campaign maps (`.w3n`) are not processed directly. Their missions must first be extracted as `.w3x` maps.

## Development and Build

The `WC3MapDeprotector.sln` solution contains the application project and the test project:

```text
WC3MapDeprotector\\WC3MapDeprotector.csproj
WC3MapDeprotector.Tests\\WC3MapDeprotector.Tests.csproj
```

Important project properties:

- type: `WinExe`;
- framework: `net11.0-windows10.0.26100.0`;
- WPF enabled with `UseWPF=true`;
- `AllowUnsafeBlocks=true`, required for StormLib interop;
- current assembly version: `1.3.0.4`;
- Windows manifest included.

Resources required for building and running are copied to the output, including:

- local runtime DLLs (`FastMDX.dll`, `MdxLib.dll`, `StormLib_x64.dll`, and `StormLib_x86.dll`);
- runtime archives from `RuntimeDependencies\\`;
- auxiliary JASS files `Blizzard.j` and `common.j`;
- the runtime document `GameVersionCompatability.rtf`;
- Warcraft III base-data archives;
- `listfile.zip`;
- Lua templates and RTF files for the interface.

The solution can be built and tested from Visual Studio or with the .NET CLI. `WC3MapDeprotector.Tests` contains headless unit tests and an integration test for `TestData\\HELLHALT--v5.0.80fix.w3x`. The integration test sets `BulkDeprotect=true` and `SkipExternalEditorAutomation=true`, so it verifies deprotection without launching Warcraft III or World Editor, confirms that the Excel file is created, and checks detection of the `Seraphim` unit.

The integration test also checks the `Soul Transfer` and `Sell` abilities in the `Abilities` sheet. For `Soul Transfer`, it verifies the description `Transfer Soul to Seraphim`; for `Sell`, it validates the actual text recovered from the map, including the `50%` value.

## Project Architecture

The application is a desktop monolith with logical separation into components:

| File / component | Responsibility |
|---|---|
| `Program.cs` | Initializes the application and launches `frmMain`. |
| `frmMain.cs` | UI, file selection, logs, cancellation, updates, and JASS/Lua conversion. |
| `Deprotector.cs` | Orchestrates the entire deprotection process. |
| `StormMPQArchive.cs` | Enumerates, extracts, and correlates files in MPQ archives. |
| `StormLibrary.cs` | P/Invoke declarations for StormLib. |
| `MapUtils.cs` | MPQ operations and conversion of a JASS map to Lua. |
| `ObjectEditor.cs` | Parses, combines, and repairs SLK/TXT/Object Editor data. |
| `ObjectManagerDecompiler_Lua.cs` | Processes the AST and reconstructs data from scripts. |
| `MapUnitsDecompiler_Lua.cs` | Units, items, inventories, attributes, and item drops. |
| `MapCamerasDecompiler_Lua.cs` | Cameras and their properties. |
| `MapRegionsDecompiler_Lua.cs` | Regions, weather effects, and ambient sounds. |
| `FileFormatPredictor.cs` | Recognizes formats using binary signatures and parsers. |
| `WorldEditor.cs` | Automates loading and saving in World Editor. |
| `ProcessFileAccessScanner.cs` | Monitors game file access using ETW. |
| `DeprotectionResult.cs` | Counts warnings, protections, and unknown files. |
| `DeprotectionSettings.cs` | Process and brute-force recovery options. |

## Technical Pipeline

### 1. Environment Preparation

`Deprotector.Deprotect()`:

- normalizes file names;
- checks whether World Editor is open and asks the user to close it;
- deletes old temporary directories;
- extracts base-data archives;
- creates an `ObjectEditor` based on Warcraft III data.

### 2. Archive Extraction

`StormMPQArchive` opens the map in read-only mode and enumerates files using StormLib.

For each entry, it tracks:

- file index;
- hash index;
- both partial hashes;
- full hash;
- encryption key;
- content MD5;
- content fuzzy hash.

Files are separated into `discovered` and `unknowns`. For files without a verifiable name, names such as `File00001234.ext` are generated.

### 3. Hashes, Duplicates, and Fake Names

Some MPQ archives contain multiple hash entries or artificial names. Therefore, the project does not use the MPQ hash alone as a unique identifier.

Extracted content is also correlated using:

- MD5, to identify identical content;
- fuzzy hashes, to group nearly identical files;
- the predicted extension, to distinguish real names from fake names;
- file index and encryption key, to verify extraction.

This logic is in `StormMPQArchive.DiscoverFile()` and its related methods.

### 4. Name Recovery

`ProcessListFile()` calculates partial hashes for a list of candidate names and keeps only the names that match the archive.

Candidate name sources include:

- `(listfile)` in the map;
- the global listfile in `%APPDATA%\\WC3MapDeprotector`;
- the listfile included in the distribution;
- references in the Object Editor;
- strings in binary and text files;
- internal references in MDX/MDL models;
- names accessed by Warcraft III while running.

### 5. Iterative Scanning

After each group of discovered files, the content is scanned again. The process continues until no more of the following are found:

- new names;
- new MD5 hashes;
- new directories;
- newly discovered files.

This is necessary because a texture may be referenced by a model, and the model may be referenced by the Object Editor or a script.

### 6. Patches and Reconstruction

In the final stage, the application:

- repairs certain values in `war3map.w3i`;
- removes signature files and protection attributes;
- rebuilds `war3map.imp`;
- restores missing native files from the blank map;
- enables JassHelper in `war3mapExtra.txt`;
- upgrades to Reforged formats;
- preserves the map content without watermarks or markers added by the application;
- builds the final MPQ archive.

## Warcraft III File Formats

Common files found in a map:

| File | Contents |
|---|---|
| `war3map.w3i` | Map name, description, version, and settings. |
| `war3map.j` | Compilable JASS script. |
| `war3map.lua` | Lua script for Reforged maps. |
| `war3map.wtg` | GUI triggers. |
| `war3map.wct` | Text triggers and custom script. |
| `war3mapUnits.doo` | Units and objects placed on the map. |
| `war3map.w3u` | Unit modifications. |
| `war3map.w3a` | Ability modifications. |
| `war3map.w3d` | Destructible modifications. |
| `war3map.w3t` | Item modifications. |
| `war3map.w3b` | Destructible/doodad modifications, depending on the version. |
| `war3map.w3c` | Cameras. |
| `war3map.w3r` | Regions. |
| `war3map.imp` | List of imported resources. |
| `war3mapSkin.txt` | Display settings used by the editor. |
| `war3mapExtra.txt` | Additional options, including JassHelper. |

## Recovering Unknown Files

An “unknown” file is not necessarily corrupt or missing. It means that the original name could not be determined.

`FileFormatPredictor` attempts to identify file types using:

- magic bytes and binary signatures;
- image parsing with ImageSharp;
- audio parsing with NAudio;
- font identification;
- regex for JASS, Lua, FDF, INI, and SLK;
- MDX/MDL parsing with FastMDX and MdxLib;
- Warcraft III signatures such as `W3E!`, `W3do`, `WTG!`, and `MP3W`.

If a name cannot be recovered, the file remains in `unknowns` as `File########.ext`. These files may need to be recovered manually in MPQ Editor or World Editor.

## Reconstructing the Object Editor

`ObjectEditor.cs` combines Blizzard base data with modifications extracted from the map.

Processing includes:

1. reading Object Editor metadata;
2. reading SLK and TXT files;
3. associating properties with FourCC identifiers;
4. combining base values and overrides;
5. resolving parent objects;
6. filling in default values;
7. filling gaps in level-based properties;
8. removing properties incompatible with the parent;
9. converting the data into War3Net binary structures.

It handles objects such as units, items, abilities, buffs, doodads, destructibles, and upgrades.

## Script Decompilation

### JASS

JASS is processed as an abstract syntax tree using War3Net. The application attempts to:

- deobfuscate FourCCs hidden in expressions or hexadecimal values;
- distinguish generated variables (`gg_`) from user variables (`udg_`);
- trace calls starting from `main` and initialization functions;
- identify World Editor native functions renamed by a protector;
- reconstruct triggers, regions, cameras, and objects;
- preserve unrecognized code as custom script text.

The recovered instructions are then transformed into War3Net files such as `war3map.wtg`, `war3map.wct`, and `war3mapUnits.doo`.

To allow manual repair, the decompiled code may contain functions renamed with the `_old` suffix and explanatory comments.

### Lua

The project can detect and parse Lua scripts, but Lua deprotection support is incomplete. Methods such as `DeObfuscateLuaScript()`, `DecompileLuaScriptMetaData()`, and `RenameLuaFunctions()` still contain partial implementations or `todo` items.

Therefore, Lua maps generate warnings and may require manual intervention.

## JASS-to-Lua Conversion

`MapUtils.ConvertJassToLua()` is separate from general deprotection.

The process:

1. extracts `war3map.w3i` and `war3map.j`;
2. checks that the map is not already Lua;
3. converts the main script;
4. converts custom text triggers;
5. converts `CustomScriptCode` in GUI triggers;
6. modifies `war3map.w3i` for the Lua/Reforged format;
7. removes the JASS script;
8. adds `war3map.lua`;
9. rebuilds the MPQ archive.

The interface automatically creates a file with the `_lua` suffix.

## Live Game Scanning

`ProcessFileAccessScanner` uses ETW and `KernelTraceEventParser` to track file creation/open operations.

The application launches a temporary map with Warcraft III's option to use local files and captures the paths accessed by the process. Discovered names are sent back to `StormMPQArchive` for hash validation.

This step depends on the installed game version and may require Windows privileges or manual configuration.

## Temporary Directory Structure

During processing, directories similar to the following are used:

```text
%TEMP%\\WC3MapDeprotector\\<map>.work\\
├── files\\
│   ├── discovered\\   # Files with recovered/verified names
│   ├── unknowns\\      # Files with unknown names
│   └── Deleted\\      # Files replaced or removed from the output
└── ObjectEditorDataFiles\\
```

The global listfile is stored in:

```text
%APPDATA%\\WC3MapDeprotector\\listfile.txt
```

External runtime resources are kept in `WC3MapDeprotector\\RuntimeDependencies\\` and copied to `RuntimeDependencies\\` beside the executable during build. The program looks there for the `BlankMapFiles_2.0.0.22389.zip`, `GameDataFiles_2.0.0.22389.zip`, and `listfile.zip` archives, native/managed DLLs, and RTF documents.

`fdf.g` is not a runtime resource used by the current application. It is a grammar retained for development and research, mentioned only in comments as a possible starting point for a future FDF parser. The file is kept in `RuntimeDependencies\\fdf.g` alongside the other auxiliary resources.

Normally, temporary files are deleted at the start of a new processing run. If warnings or errors occur, the working folder path may be shown in the log.

## Known Limitations

- Results are not guaranteed for every map.
- Lua maps are not fully supported for deprotection.
- `.w3n` campaigns must first be split into `.w3x` maps.
- Some encrypted files may be extracted with incorrect data if the key cannot be determined.
- Some files may remain named `File########`.
- Duplicate units, items, cameras, or regions may occur.
- Some unit attributes may be wrong or missing.
- GUI triggers may need manual fixes.
- World Editor may crash, especially in HD mode; SD mode is more stable for editing.
- Recovered JASS code may have compilation errors or require JassHelper/VJASS.
- Some Lua methods and some format detections are still marked `todo`.
- The project contains unsafe code and native DLLs, so it is effectively Windows-dependent.

## Troubleshooting

Deprotection is not perfect. Always test the resulting map manually in World Editor and then in-game. The most common problems are JASS compilation errors, duplicate or missing objects, incorrect values on pre-placed objects, and resources whose names could not be recovered.

### World Editor Crashes

World Editor may crash, especially in HD mode. For editing, open `File > Preferences` and select `SD` under `Asset Mode`. This setting affects only the editor; the map can still be played in HD mode.

### JASS and JassHelper

Deprotected JASS code is available as plain text in the trigger editor. Before making changes, enable JassHelper; it helps identify errors and troubleshoot them. If errors occur, copy the message and code generated by JassHelper into a code-analysis tool, then replace the affected code in the `Custom Script Code` section. This process may require several iterations.

### Unknown Files

The MPQ format uses hashes instead of file names. Protectors may remove the names, resulting in files such as `File########.blp`, `.mdx`, `.wav`, or `.mp3`. An “unknown” file is not necessarily missing or corrupt; it may be opened with an image editor or model viewer. Unknown models often appear as green squares, and textures as completely white units; purple squares are pathing blockers and can be ignored.

For manual recovery:

1. export `(listfile)` from the deprotected map using MPQEditor and import it into the original map;
2. extract the remaining `File########` files and inspect them with a viewer such as [Hive Model Checker](https://www.hiveworkshop.com/pages/model-checker);
3. choose new names in `Module > Asset Manager` and update references in the Object Editor or JASS;
4. for MDX models, also update references to textures;
5. if the original name can be found, [Hive Asset Scanner](https://www.hiveworkshop.com/asset-scanner) can identify maps with identical data.

To recover more names, use listfile merging in MPQEditor: `Tools > W3X Name Scanner > Scan > Merge Listfiles`, specifying the listfile in `%APPDATA%\\WC3MapDeprotector`. Then run deprotection again. The included listfile is comprehensive, but cannot cover every resource in new maps.

During live scanning, a temporary copy of the map is created in `%TEMP%\\WC3MapDeprotector\\LiveGameScan\\`, and the exact path appears in `Debug Log`. The scanner launches the `Warcraft III.exe` selected in the dialog with the `-loadfile "<temporary map path>"` argument; it does not use `World Editor.exe`. This copy is automatically deleted when the scanner closes; copy it to another folder if you want to open it manually.

### Duplicate Units

World Editor creates pre-placed objects from `war3mapUnits.doo` and the `CreateAllUnits` function in `war3map.j`. If the protector altered the script, both sources may remain active. Search the triggers for the `main_old` function and calls to it, then manually comment out the duplicate creation. The same issue may occur with items, cameras, sounds, and regions.

### Object Manager

Protectors may empty the Object Manager and rename functions such as `CreateUnitsForPlayer1`. The deprotector attempts to decipher them and reconstruct the objects, but some units or attributes may be missing or may revert to default values. Compare the recovered JASS code with the objects in the editor and manually re-add any required objects.

To verify, extract `war3map.j` from the deprotected map and compare it with the triggers saved by World Editor using WinMerge. Partially commented sections often indicate an unsuccessful decryption. Note that Object Manager attributes belong to a placed instance, not to the default values in the Object Editor.

### `.w3n` Campaigns

Campaigns use the same MPQ format but contain multiple `.w3x` maps. The application processes only `.w3x` maps directly; use [Xetanth87's Campaign Splitter](https://www.hiveworkshop.com/threads/xetanth87s-campaign-splitter-turn-custom-campaigns-into-separate-maps-now-with-archon-mode.340521) to split the missions, then deprotect each resulting file.

After generating the map:

1. open it in World Editor;
2. if it crashes, try SD mode under `File > Preferences > Asset Mode`;
3. enable JassHelper and VJASS;
4. check the log and warning tabs;
5. look for remaining files in `unknowns`;
6. check the triggers and Object Manager;
7. test the map in-game before distributing it.

Typical issues:

- **duplicate units** – the original code in `CreateAllUnits` may coexist with recovered `war3mapUnits.doo`;
- **missing units** – the protector may have obfuscated calls the decompiler does not recognize;
- **white textures or green models** – resource names were not recovered correctly;
- **invalid triggers** – the script has JASS errors or depends on unsupported extensions;
- **the map will not load** – an upgrade or reconstruction operation failed.

For reproducible bugs, use the application's **Bug Report** button and attach relevant logs, without personal data or maps you are not authorized to distribute.

## Contributing and Future Improvements

Good areas for future development:

- completing Lua deprotection support;
- adding unit tests for parsers and `FileFormatPredictor`;
- integration tests on reference maps;
- splitting the pipeline in `Deprotector.cs` into smaller services;
- replacing swallowed exceptions with structured logging;
- improving cancellation and asynchronous processing;
- updating packages, especially `SixLabors.ImageSharp`;
- documenting and automating distribution of native DLLs;
- supporting more locales than `enus.w3mod`.

## Responsible Use

Warcraft III maps are protected intellectual works. Use this project only for maps that you are authorized to analyze or maintain.

Do not distribute modified or hacked versions on Battle.net if they may harm the community. For an abandoned map:

- change the map name to avoid confusion with the original;
- credit the original author;
- thoroughly test your changes;
- explain that it is a reconstructed/deprotected version.

The project intentionally adds visible and subtle markers to the resulting map to indicate that it has been deprotected.

## License

This project is distributed under the [MIT License](LICENSE).

## Resources

- [Video tutorial](https://www.youtube.com/watch?v=MiIXexjbcQ0)
- [Latest download](https://github.com/speige/WC3MapDeprotector/releases/latest/download/WC3MapDeprotector.zip)
- [Issue tracker](https://github.com/speige/WC3MapDeprotector/issues)
- [War3Net](https://github.com/Drake53/War3Net)
