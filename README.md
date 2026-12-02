# Epsilon-ModEasy-Hub

> Epsilon-ModEasy-Hub is a personal project. It's purpose is to speed up the modding sessions me and my friends have sometimes.

![Estado](https://img.shields.io/badge/Status-In_development-yellow)
[![Licencia](https://img.shields.io/badge/License-GPLv3-blue)](LICENSE)
![Version](https://img.shields.io/badge/Version-null-darkgreen)
![Plataformas](https://img.shields.io/badge/Platform-Wiindows_|_Linux-lightgray)
[![Instagram](https://img.shields.io/badge/Instagram-DevsilonV-darkmagenta)](https://www.instagram.com/devsilonv)

## Content

- [Description](#description)
- [Structure](#structure)
- [Details](#details)
- [Instalation](#instalation)
- [Usage](#usage)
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
│   ├── agent/   → AI: tools wrapping core, agent loop, human confirmation gate (TBD)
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
```

> The first `dotnet build` / `dotnet test` can take a couple of minutes while NuGet packages are restored.

## Config

> TODO

## Contribute

Not accepting contributions at the moment. Thank you!

## License

> Copyright (C) 2026 DevsilonV

> This project is licensed under the GNU General Public License v3.0 (GPLv3). See the [LICENSE](LICENSE) file for the full text.

> In short, you may use, study, modify and share this software, provided that any distributed version is also released under GPLv3 with its source code available. The software is provided without any warranty, and the developer cannot be held liable for any problem arising from its use.
