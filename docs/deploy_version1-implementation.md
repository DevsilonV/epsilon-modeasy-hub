# Despliegue v1 (releases del programa): plan de implementación

> **Para quien ejecute el plan:** usar superpowers:subagent-driven-development (recomendado) o superpowers:executing-plans, tarea a tarea. Los pasos usan casillas `- [ ]`. **La IA no hace commits ni push** (norma del proyecto): al final de cada tarea hay un **punto de revisión** con el commit sugerido; lo hace el desarrollador. **Una tarea cada vez**: tras cada una se para y se espera la revisión. El avance se apunta en `docs/deploy_version1-progress.md` (mismo formato que `version2-progress.md`).

**Objetivo:** que GitHub compile y publique el programa al subir una etiqueta `vX.Y.Z`, que la app muestre su versión junto al título y que avise al abrirse si hay una versión más nueva.

**Arquitectura:** `core` gana `AppUpdates/` (versión del programa y "¿hay versión nueva?"), que reutiliza `IReleaseSource`. El GUI recibe la versión actual y el comprobador por el constructor de `MainViewModel`, muestra la versión en la cabecera y un aviso flotante abajo a la derecha. Un único workflow `release.yml` en `ubuntu-latest` prueba, compila `win-x64` y `linux-x64` y crea la release.

**Tech Stack:** .NET 10, Avalonia 12.2.0, CommunityToolkit.Mvvm 8.4.0, xUnit 2.9.3, GitHub Actions, `gh` CLI (preinstalado en los runners). Sin paquetes NuGet nuevos.

**Spec:** [deploy_version1.md](deploy_version1.md) (aprobado 2026-12-16).

## Resumen

| Tarea | Contenido | Qué verás al terminarla |
|---|---|---|
| T1 | `AppVersion` y `AppUpdateChecker` en `core` | Solo tests en verde |
| T2 | Versión en la cabecera | `dev` en gris junto a "My games" al ejecutar desde el código |
| T3 | Aviso de nueva versión | Con una versión antigua compilada a mano, la tarjeta abajo a la derecha |
| T4 | Workflow `release.yml` | Run manual con los dos archivos como artefactos; con una etiqueta, la release |

## Global Constraints

- Repositorio del programa, fijo en el código: `DevsilonV/epsilon-modeasy-hub`.
- Etiquetas admitidas: `^v[0-9]+\.[0-9]+\.[0-9]+$`. La versión compilada es la etiqueta sin la `v`.
- Versión por defecto en `ModEasyHub.Gui.csproj`: `0.0.0-dev`; se muestra como `dev`. En `dev` no se consulta GitHub.
- Ningún texto visible en código C#: todo en `Strings.resx` (inglés) y en `Strings.cs`, en la tarea que lo usa; `StringsTests` cuenta las claves (hoy 75).
- Textos exactos (spec): `ModEasy Hub v{0} is available`, `You have v{0}.`, `Download it on GitHub`.
- El aviso nunca muestra un error: cualquier resultado que no sea "hay versión mayor" → no sale nada.
- Cerrar el aviso no se guarda en disco.
- Tests: camino feliz y fallos previsibles. Ningún test usa red real.
- Los tests existentes no deben cambiar de comportamiento: `TestChecking.CreateViewModel` usa versión `dev` (null) por defecto, así `FakeReleaseSource.TotalCalls` no cuenta la consulta del programa.

## Review Focus

1. **Etiqueta del programa con sufijo** (`v0.4.0-beta`, `v0.4`): la app no debe avisar ni fallar. Test en T1 (`Check_TagIsNotAVersion_ReturnsNull`).
2. **Versión instalada más nueva que la última release** (compilación propia con `-p:Version` mayor): no hay aviso. Test en T1 (`Check_LatestIsOlder_ReturnsNull`).
3. **La lista de juegos no carga** (`games.json` corrupto o ilegible): el aviso de versión sale igualmente, porque no depende de la lista. Test en T3 (`Initialize_LoadFailed_StillShowsUpdateNotice`).
4. **Comparar como texto** (`0.10.0` frente a `0.9.0`): debe ganar `0.10.0`. Test en T1 (`CompareTo_UsesNumbersNotText`).
5. **InformationalVersion con `+commit`** (lo añade .NET con SourceLink): debe leerse `0.3.0`, no fallar. Test en T1 (`FromInformationalVersion_StripsCommitSuffix`).

---

### Task 1: `AppVersion` y `AppUpdateChecker` (core)

**Files:**
- Create: `src/core/ModEasyHub.Core/AppUpdates/AppVersion.cs`
- Create: `src/core/ModEasyHub.Core/AppUpdates/AppUpdateChecker.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/AppUpdates/AppVersionTests.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/AppUpdates/AppUpdateCheckerTests.cs`

**Interfaces:**
- Consumes: `IReleaseSource.GetLatestAsync(RepoRef, string? etag, CancellationToken)`, `ReleaseFetchResult`, `FetchStatus`, `ReleaseInfo` (`Repos/`). En tests, `TestDoubles/FakeReleaseSource` de core (`Results`, `CallsFor`).
- Produces (namespace `ModEasyHub.Core.AppUpdates`):
  - `public sealed record AppVersion(int Major, int Minor, int Patch) : IComparable<AppVersion>`
    - `public static bool TryParse(string? text, [NotNullWhen(true)] out AppVersion? version)`
    - `public static AppVersion? FromInformationalVersion(string? informationalVersion)`
    - `public int CompareTo(AppVersion? other)`; `ToString()` → `"0.3.0"`
  - `public sealed record AppUpdate(AppVersion Latest, AppVersion Current, string ReleaseUrl)`
  - `public sealed class AppUpdateChecker(IReleaseSource source)`
    - `public static readonly RepoRef AppRepo = new("DevsilonV", "epsilon-modeasy-hub");`
    - `public Task<AppUpdate?> CheckAsync(AppVersion? current, CancellationToken ct)`

- [ ] **Step 1: Tests de `AppVersion`**

```csharp
[Theory]
[InlineData("0.3.0", 0, 3, 0)]
[InlineData("v0.3.0", 0, 3, 0)]
[InlineData("V1.20.300", 1, 20, 300)]
public void TryParse_ValidVersion(string text, int major, int minor, int patch)
{
    Assert.True(AppVersion.TryParse(text, out var v));
    Assert.Equal(new AppVersion(major, minor, patch), v);
}

[Theory]
[InlineData(null)] [InlineData("")] [InlineData("0.3")] [InlineData("0.3.0.1")]
[InlineData("0.3.0-beta")] [InlineData("0.0.0-dev")] [InlineData(" 0.3.0")] [InlineData("v-1.0.0")]
[InlineData("vv0.3.0")] [InlineData("abc")]
public void TryParse_Invalid_ReturnsFalse(string? text) => Assert.False(AppVersion.TryParse(text, out _));

[Fact] public void CompareTo_UsesNumbersNotText() =>
    Assert.True(new AppVersion(0, 10, 0).CompareTo(new AppVersion(0, 9, 0)) > 0);
// + CompareTo_Equal_IsZero, CompareTo_MajorWinsOverMinor (1.0.0 > 0.99.99), ToString_IsWithoutV ("0.3.0")

[Theory]
[InlineData("0.3.0+abc123", "0.3.0")]   // FromInformationalVersion_StripsCommitSuffix
[InlineData("0.3.0", "0.3.0")]
public void FromInformationalVersion_Release(string info, string expected) =>
    Assert.Equal(expected, AppVersion.FromInformationalVersion(info)!.ToString());

[Theory]
[InlineData(null)] [InlineData("0.0.0-dev")] [InlineData("0.0.0-dev+abc123")] [InlineData("garbage")]
public void FromInformationalVersion_DevOrUnknown_IsNull(string? info) =>
    Assert.Null(AppVersion.FromInformationalVersion(info));
```

- [ ] **Step 2: Tests de `AppUpdateChecker`**

Con `FakeReleaseSource` y `Release(tag) = new ReleaseInfo(1, tag, [])`, `Fetched(tag) = new ReleaseFetchResult(FetchStatus.Fetched, Release(tag))`, `V030 = new AppVersion(0, 3, 0)`:

| Test | Preparación | Esperado |
|---|---|---|
| `Check_NewerRelease_ReturnsUpdate` | `Results[AppRepo] = Fetched("v0.4.0")`, current `V030` | `Latest == 0.4.0`, `Current == V030`, `ReleaseUrl == "https://github.com/DevsilonV/epsilon-modeasy-hub/releases/tag/v0.4.0"` |
| `Check_SameVersion_ReturnsNull` | `Fetched("v0.3.0")` | `null` |
| `Check_LatestIsOlder_ReturnsNull` | `Fetched("v0.2.9")` | `null` |
| `Check_TagIsNotAVersion_ReturnsNull` | `Fetched("v0.4.0-beta")` | `null` |
| `Check_Dev_ReturnsNullWithoutAsking` | current `null` | `null` y `CallsFor(AppRepo) == 0` |
| `Check_FailedFetch_ReturnsNull` (Theory) | `NetworkError`, `RateLimited`, `NoRelease` | `null` |
| `Check_AsksOnlyTheAppRepo` | `Fetched("v0.4.0")` | `CallsFor(AppRepo) == 1`, `TotalCalls == 1` |

- [ ] **Step 3: Ejecutar y ver que fallan**

Run: `dotnet test tests/core/ModEasyHub.Core.Tests --filter "FullyQualifiedName~AppUpdates"`
Expected: no compila (`AppVersion` no existe).

- [ ] **Step 4: Implementar `AppVersion`**

`TryParse` con una regex `^[vV]?(\d+)\.(\d+)\.(\d+)$` (cada número cabe en `int`, si no → `false`). `FromInformationalVersion`: corta en el primer `+` y llama a `TryParse`. `CompareTo` por Major, luego Minor, luego Patch; `null` es menor. Comentarios en español, como el resto de `core`.

- [ ] **Step 5: Implementar `AppUpdateChecker.CheckAsync`**

`current == null` → `null` sin llamar a `source`. Llama a `GetLatestAsync(AppRepo, etag: null, ct)`. Solo si `Status == Fetched`, la etiqueta se entiende y es mayor que `current` devuelve `AppUpdate`; la URL usa la etiqueta tal como viene, con `Uri.EscapeDataString`. Cualquier otro caso → `null`. La cancelación se propaga (no se captura).

- [ ] **Step 6: Ejecutar todos los tests**

Run: `dotnet test` (raíz) y `dotnet build --no-incremental`
Expected: todo en verde (454 + los nuevos), sin advertencias.

- [ ] **Step 7: Punto de revisión.** Commit sugerido (lo hace el desarrollador): `Check whether a newer version of the app is published`

---

### Task 2: Versión en la cabecera (GUI)

**Files:**
- Modify: `src/gui/ModEasyHub.Gui/ModEasyHub.Gui.csproj` (`<Version>0.0.0-dev</Version>` en el `PropertyGroup`)
- Modify: `src/gui/ModEasyHub.Gui/ViewModels/MainViewModel.cs` (constructor y `VersionText`)
- Modify: `src/gui/ModEasyHub.Gui/App.axaml.cs` (leer la versión y pasarla)
- Modify: `src/gui/ModEasyHub.Gui/Views/MainWindow.axaml` (cabecera)
- Modify: `src/gui/ModEasyHub.Gui/Resources/Strings.resx`, `Strings.cs` (clave `DevVersionLabel` = `dev`)
- Modify: `tests/gui/ModEasyHub.Gui.Tests/TestDoubles/TestChecking.cs`, `StringsTests.cs` (75 → 76)
- Test: `tests/gui/ModEasyHub.Gui.Tests/MainViewModelVersionTests.cs`

**Interfaces:**
- Consumes: `AppVersion`, `AppUpdateChecker` (T1).
- Produces:
  - Constructor: `MainViewModel(GameLibrary library, IDialogService dialogs, ReleaseChecker checker, RepoRegistry registry, ModUpdater updater, AppUpdateChecker appUpdates, AppVersion? currentVersion)`. En esta tarea `appUpdates` solo se guarda; T3 lo usa.
  - `public string VersionText` → `"v0.3.0"` o `Strings.DevVersionLabel`.
  - `TestChecking.CreateViewModel(GameLibrary library, IDialogService dialogs, AppVersion? currentVersion = null)`, que crea `new AppUpdateChecker(Source)`.

- [ ] **Step 1: Tests**

```csharp
[Fact] public void VersionText_Release_ShowsVWithVersion() // currentVersion new AppVersion(0, 3, 0)
    => Assert.Equal("v0.3.0", vm.VersionText);
[Fact] public void VersionText_Dev_ShowsDev()              // currentVersion null
    => Assert.Equal("dev", vm.VersionText);
```

- [ ] **Step 2: Ejecutar y ver que fallan** (`dotnet test tests/gui/ModEasyHub.Gui.Tests --filter "FullyQualifiedName~Version"`; no compila).

- [ ] **Step 3: Implementar**

- `App.axaml.cs`: `AppVersion.FromInformationalVersion(typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion)` y `new AppUpdateChecker(source)`, reutilizando el `GitHubReleaseSource` que ya existe.
- `MainWindow.axaml`: en la columna 0 de la cabecera, el título y la versión en un `StackPanel` horizontal; la versión con `Foreground="{DynamicResource AppSecondaryTextBrush}"`, `FontSize="13"`, alineada abajo con el título (como la maqueta A). Ya escala con `UiScale` porque está dentro del `LayoutTransformControl`.

- [ ] **Step 4: Ejecutar todos los tests y compilar** (`dotnet test`, `dotnet build --no-incremental`): todo en verde, sin advertencias.

- [ ] **Step 5: Qué verás:** `dotnet run --project src/gui/ModEasyHub.Gui` → `dev` en gris junto a "My games". `dotnet run --project src/gui/ModEasyHub.Gui -p:Version=0.3.0` → `v0.3.0`.

- [ ] **Step 6: Punto de revisión.** Commit sugerido: `Show the app version next to the title`

---

### Task 3: Aviso de nueva versión (GUI)

**Files:**
- Modify: `src/gui/ModEasyHub.Gui/ViewModels/MainViewModel.cs`
- Modify: `src/gui/ModEasyHub.Gui/Services/IDialogService.cs`, `AvaloniaDialogService.cs`
- Modify: `src/gui/ModEasyHub.Gui/Views/MainWindow.axaml`
- Modify: `Strings.resx`, `Strings.cs` (claves `UpdateNoticeTitle`, `UpdateNoticeMessage`, `UpdateNoticeLink`), `StringsTests.cs` (76 → 79)
- Modify: `tests/gui/ModEasyHub.Gui.Tests/TestDoubles/FakeDialogService.cs`
- Test: `tests/gui/ModEasyHub.Gui.Tests/MainViewModelAppUpdateTests.cs`

**Interfaces:**
- Consumes: `AppUpdateChecker.CheckAsync`, `AppUpdate`, `AppUpdateChecker.AppRepo` (T1); constructor y `TestChecking` (T2).
- Produces:
  - `IDialogService.OpenInBrowserAsync(string url)` (`Task`). En Avalonia: `TopLevel.Launcher.LaunchUriAsync(new Uri(url))`. En `FakeDialogService`: `List<string> OpenedUrls`.
  - En `MainViewModel`: `[ObservableProperty] AppUpdate? _availableUpdate`; `bool ShowUpdateNotice` (`AvailableUpdate is not null`); `string UpdateNoticeTitle` (`string.Format(Strings.UpdateNoticeTitle, Latest)`); `string UpdateNoticeMessage` (`string.Format(Strings.UpdateNoticeMessage, Current)`); `string UpdateNoticeLinkText`; `DismissUpdateNoticeCommand` (pone `AvailableUpdate = null`); `OpenUpdatePageCommand` (abre `ReleaseUrl`).

- [ ] **Step 1: Tests** (con `TestChecking` y `currentVersion = new AppVersion(0, 3, 0)` salvo que se diga otra cosa; la release del programa se programa en `Source.Results[AppUpdateChecker.AppRepo]`)

| Test | Esperado tras `await vm.InitializeAsync()` |
|---|---|
| `Initialize_NewerVersion_ShowsNotice` (`v0.4.0`) | `ShowUpdateNotice`; `UpdateNoticeTitle == "ModEasy Hub v0.4.0 is available"`; `UpdateNoticeMessage == "You have v0.3.0."` |
| `Initialize_SameVersion_NoNotice` (`v0.3.0`) | `!ShowUpdateNotice` |
| `Initialize_NetworkError_NoNoticeAndNoMessage` | `!ShowUpdateNotice`; `dialogs.Messages` vacío |
| `Initialize_Dev_DoesNotAskForTheApp` (`currentVersion` null) | `Source.CallsFor(AppRepo) == 0` |
| `Initialize_LoadFailed_StillShowsUpdateNotice` (store que falla al cargar, como en `MainViewModelLoadTests`) | `IsLoadFailed` y `ShowUpdateNotice` |
| `Initialize_StillChecksModRepos` (un repo de mods con release y la del programa) | el repo de mods se consultó una vez y las tarjetas tienen estado |
| `Dismiss_HidesNotice` | tras `DismissUpdateNoticeCommand.Execute(null)`, `!ShowUpdateNotice` |
| `OpenUpdatePage_OpensReleaseUrl` | `dialogs.OpenedUrls == ["https://github.com/DevsilonV/epsilon-modeasy-hub/releases/tag/v0.4.0"]` |

- [ ] **Step 2: Ejecutar y ver que fallan.**

- [ ] **Step 3: Implementar**

`InitializeAsync` arranca la consulta del programa **antes** de cargar la lista y la espera al final, para no retrasar nada y para que salga aunque la carga falle:

```csharp
var appUpdate = CheckAppUpdateAsync();   // AvailableUpdate = await appUpdates.CheckAsync(currentVersion, CancellationToken.None)
await LoadAsync();
if (!IsLoadFailed)
{
    await RecoverAsync();
    await CheckAsync();
}
await appUpdate;
```

`MainWindow.axaml`: un `Border` en `Grid.Row="1"`, `HorizontalAlignment="Right"`, `VerticalAlignment="Bottom"`, `IsVisible="{Binding ShowUpdateNotice}"`, por encima del `ScrollViewer` (`ZIndex`), con fondo `AppSurfaceColor`, borde `AppBorderBrush`, esquinas redondeadas y un ancho máximo de unos 260 px. Dentro: el título en negrita, el mensaje, un `HyperlinkButton` con `UpdateNoticeLinkText` → `OpenUpdatePageCommand`, y un botón `✕` arriba a la derecha → `DismissUpdateNoticeCommand`. Aspecto: maqueta A del spec.

- [ ] **Step 4: Ejecutar todos los tests y compilar**: todo en verde, sin advertencias.

- [ ] **Step 5: Qué verás:** solo se puede ver cuando exista una release publicada (tras T4). Entonces: `dotnet run --project src/gui/ModEasyHub.Gui -p:Version=0.0.1` → aviso abajo a la derecha; el enlace abre la release en el navegador; la ✕ lo cierra. Sin conexión, no sale nada.

- [ ] **Step 6: Punto de revisión.** Commit sugerido: `Tell the user when a newer version of the app is out`

---

### Task 4: Workflow `release.yml`

**Files:**
- Create: `.github/workflows/release.yml`

**Interfaces:**
- Consumes: `<Version>0.0.0-dev</Version>` del csproj (T2): sin `-p:Version` el binario es `dev`.
- Produces: releases `vX.Y.Z` con `ModEasyHub-vX.Y.Z-win-x64.zip` y `ModEasyHub-vX.Y.Z-linux-x64.tar.gz`.

- [ ] **Step 1: Comprobar en local los comandos de publicación** (antes de escribir el YAML):

```bash
for rid in win-x64 linux-x64; do
  dotnet publish src/gui/ModEasyHub.Gui -c Release -r $rid --self-contained \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
    -p:Version=0.0.1 -o /tmp/claude-1000/s/904950935383/scratchpad/publish/$rid
done
ls -la /tmp/claude-1000/s/904950935383/scratchpad/publish/*
```

Expected: en cada carpeta, un solo ejecutable (`ModEasyHub.Gui.exe` / `ModEasyHub.Gui`) de unos 70–100 MB, sin `.so`/`.dll` sueltas. Si quedan librerías nativas sueltas, parar y avisar al desarrollador antes de seguir (el spec quiere un solo archivo).

- [ ] **Step 2: Escribir `release.yml`**

- `name: Release`; `on: push: tags: ['v*']` y `workflow_dispatch`.
- `permissions: contents: write`. Un único job `release` en `ubuntu-latest`.
- Pasos:
  1. `actions/checkout@v4`, `actions/setup-dotnet@v4` con `dotnet-version: '10.0.x'`.
  2. **Versión:** si `github.ref_type == 'tag'`, comprobar `GITHUB_REF_NAME` contra `^v[0-9]+\.[0-9]+\.[0-9]+$`; si no casa, `::error::Tag must look like v1.2.3` y `exit 1`. `VERSION` = etiqueta sin `v`; `LABEL` = la etiqueta. En `workflow_dispatch`: sin `VERSION` y `LABEL=dev`.
  3. `dotnet test epsilon-modeasy-hub.sln -c Release`.
  4. Publicar las dos plataformas con los parámetros del Step 1 (`-p:Version=$VERSION` solo si hay versión) en `publish/<rid>`.
  5. Empaquetar en `dist/`: `zip -j dist/ModEasyHub-$LABEL-win-x64.zip publish/win-x64/*` y `tar -czf dist/ModEasyHub-$LABEL-linux-x64.tar.gz -C publish/linux-x64 .`
  6. Solo en `workflow_dispatch`: `actions/upload-artifact@v4` con `dist/*`.
  7. Solo con etiqueta: `gh release create "$GITHUB_REF_NAME" dist/* --title "$GITHUB_REF_NAME" --generate-notes --verify-tag` con `GH_TOKEN: ${{ github.token }}`.

- [ ] **Step 3: Validar la sintaxis** con `actionlint` si está instalado; si no, `python3 -c "import yaml,sys; yaml.safe_load(open('.github/workflows/release.yml'))"`. Expected: sin errores.

- [ ] **Step 4: Punto de revisión.** Commit sugerido: `Build and publish releases from version tags`

- [ ] **Step 5: Comprobación manual (la hace el desarrollador, tras el push):**
  1. Actions → Release → "Run workflow": tests en verde y dos artefactos `ModEasyHub-dev-*`.
  2. Descargarlos y abrirlos en Linux y en Windows sin .NET instalado: se ve `dev` junto al título (en Linux, comprobar que el binario del `.tar.gz` conserva el permiso de ejecución).
  3. `git tag v0.1.0 && git push origin v0.1.0`: release `v0.1.0` con los dos archivos y notas automáticas; el binario muestra `v0.1.0`.
  4. Con la app compilada como `-p:Version=0.0.1`: aviso, enlace, ✕ y sin conexión (comprobación de T3).
  5. Una etiqueta mal formada (`v0.1`) hace fallar el workflow sin publicar; borrar la etiqueta después.
