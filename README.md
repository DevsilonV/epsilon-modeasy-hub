# Epsilon-ModEasy-Hub

> Epsilon-ModEasy-Hub is a personal project. It's purpose is to speed up the modding sessions me and my friends have sometimes.

![Estado](https://img.shields.io/badge/Status-In_development-yellow)
[![Licencia](https://img.shields.io/badge/License-GPLv3-blue)](LICENSE)
[![Version](https://img.shields.io/github/v/release/DevsilonV/epsilon-modeasy-hub?label=Version&color=darkgreen)](https://github.com/DevsilonV/epsilon-modeasy-hub/releases/latest)
![Plataformas](https://img.shields.io/badge/Platform-Windows_|_Linux-lightgray)
[![Instagram](https://img.shields.io/badge/Instagram-DevsilonV-darkmagenta)](https://www.instagram.com/devsilonv)

## Content

- [Description](#description)
- [Structure](#structure)
- [Details](#details)
- [Instalation](#instalation)
- [Usage](#usage)
- [Mod package format (for mod authors)](#mod-package-format-for-mod-authors)
- [Config](#config)
- [Contribute](#contribute)
- [License](#license)

## Description

> TODO

## Structure

```
epsilon-modeasy-hub
├── src/
│   ├── core/    → no AI: game selection, safe zip extraction, install, backups, rollback...
│   ├── agent/   → AI (optional): read-only agents that review packages and diagnose problems
│   └── gui/     → user interface (Avalonia UI)
├── tests/
│   ├── core/
│   ├── gui/
│   └── agent/
├── LICENSE
├── .gitignore
└── README.md
```

## Details

> TODO

## Instalation

> TODO

## Usage

### Installing and updating mods

1. Click **+ Add game** and pick the game's `.exe`.
2. Click **Manage repositories** and paste the GitHub link of a mods repository (`https://github.com/owner/repo`). You can add several.
3. The app checks the latest release of every repository (when it opens, when you add a repository and with **Check for updates**). If only one repository has a package for the game, it is assigned automatically; if several have one, the card says "Several repositories: choose one": use **⋮ → Change repository…**.
4. Click **Install mods** on the game's card (or **Update mods** when it says "Update available"). The package is downloaded, checked and installed; you can cancel while it downloads.

When updating, the game's `BepInEx/` is replaced by the package's, **except your config files** in `BepInEx/config/`, which are kept. Mods you added yourself to `BepInEx/plugins/` are removed. See [what an update keeps and removes](#what-an-update-keeps-and-removes).

If the app is closed in the middle of an update, the next time it opens it either restores the game as it was or finishes the update, and tells you.

### AI assistants (optional)

Two agents help with the mods. They only read: they never change your game, and the decision is always yours. Everything else works without them.

- **Reviewer**: looks at a package after it is downloaded and before it is installed. If it finds problems (a missing dependency, a mod made for another version of the game…) it shows them, and you choose **Install anyway** or **Cancel**. If it finds none, or the AI fails, the mods are installed as usual. **Skip review** installs right away.
- **Doctor**: **⋮ → Diagnose problems…** on a game's card reads the log of the last time you played and explains which mod fails and why.

Each problem comes with a literal quote as evidence, and the ones without a real quote are discarded. The explanation can still be wrong.

To use them, set these three environment variables and restart the app. There is no default provider and no key is included:

| Variable | Value |
|----------|-------|
| `MODEASY_AI_KEY` | Your own API key |
| `MODEASY_AI_ENDPOINT` | Address of an API compatible with OpenAI's, for example `https://generativelanguage.googleapis.com/v1beta/openai/` |
| `MODEASY_AI_MODEL` | Name of the model |

**What is sent to that provider:** the name of the game, its Unity and BepInEx versions, the list of mods with what they need and which methods of the game they change and, only for the Doctor, the log. Your user name, your Steam ID and Unity's player and installation IDs are hidden first. No files are sent. The app asks for permission before the first time. Check your provider's terms and prices.

### Running from source

Requires the [.NET SDK 10](https://dotnet.microsoft.com/download) (run all commands from the repository root).

Run the app:

```
dotnet run --project src/gui/ModEasyHub.Gui
```

Build everything:

```
dotnet build
```

Run all tests:

```
dotnet test
```

Run only one test project:

```
dotnet test tests/core/ModEasyHub.Core.Tests
dotnet test tests/gui/ModEasyHub.Gui.Tests
dotnet test tests/agent/ModEasyHub.Agent.Tests
```

> The first `dotnet build` / `dotnet test` can take a couple of minutes while NuGet packages are restored.

## Mod package format (for mod authors)

How to publish mods so the app can install them. Only **BepInEx 5** is supported.

### Releases

- Mods are published as **GitHub releases** of a public repository. The app only looks at the repository's **latest release** (pre-releases and drafts are ignored).
- Every time you update anything, publish **a new release with the zips of all your games**, not only the changed one. A game whose zip is missing from the latest release shows "No package for this game".
- The release is the version: its tag is what players see ("Up to date (v12)"). If a game's zip is byte-for-byte the same as in the previous release, players who have it are not asked to download it again.

### Zip name

One zip per game, named after the game's executable without `.exe`, **with spaces replaced by `_`**, ending in `.zip`. Case doesn't matter.

| Executable | Zip |
|------------|-----|
| `Game.exe` | `Game.zip` |
| `Game With More Words.exe` | `Game_With_More_Words.zip` |
| `ExeWithCaPletTers.exe` | `ExeWithCaPletTers.zip` |

Don't use spaces: GitHub turns them into dots when uploading, and the zip would not be found. Don't upload two zips whose names differ only in case: the game would not be installed.

### Zip contents

The zip holds what goes **in the game folder**: a whole `BepInEx/` folder and, at the top level, the loader's files. Zip the **contents**, not the folder that holds them.

```
Game.zip
├── BepInEx/
│   ├── core/          (required)
│   ├── plugins/
│   ├── config/
│   └── ...
├── winhttp.dll
└── doorstop_config.ini
```

- `BepInEx/` must contain `BepInEx/core/` (a complete BepInEx, not only plugins).
- Top-level files allowed (exact names, case-sensitive): `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `run_bepinex.sh`, `libdoorstop.so`. Any other path outside `BepInEx/` makes the whole package rejected.
- No absolute paths, `..` or symbolic links.
- At most **2 GiB** uncompressed.

A package that breaks these rules is rejected before anything in the game is touched, and the player sees why (for example, "The package has an extra folder around BepInEx. Zip the contents, not the folder.").

### What an update keeps and removes

| Part of the game | After installing the package |
|------------------|------------------------------|
| `BepInEx/plugins/` | Exactly as in the zip: new files added, existing ones replaced, **files the zip doesn't have are removed** (including mods the player added). |
| `BepInEx/config/` | Config files the player **already has are kept** (the player's settings win). Files the player doesn't have are added from the zip. Player configs the zip doesn't have are kept. |
| Rest of `BepInEx/` (`core/`, `patchers/`, mod data, `cache/`, `LogOutput.log`…) | Exactly as in the zip: anything else is removed. |
| Allowed top-level files | Replaced by the zip's if the zip has them; otherwise left alone. |
| Everything else in the game folder | Never touched. |

As a consequence, if you change a setting in a config file that players already have, they won't get the change.

## Config

> TODO

## Contribute

Not accepting contributions at the moment. Thank you!

## License

> Copyright (C) 2026 DevsilonV

> This project is licensed under the GNU General Public License v3.0 (GPLv3). See the [LICENSE](LICENSE) file for the full text.

> In short, you may use, study, modify and share this software, provided that any distributed version is also released under GPLv3 with its source code available. The software is provided without any warranty, and the developer cannot be held liable for any problem arising from its use.
