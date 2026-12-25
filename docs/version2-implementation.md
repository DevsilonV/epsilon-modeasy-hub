# Versión 2 (actualizar mods): plan de implementación

> **Para quien ejecute el plan:** usar superpowers:subagent-driven-development (recomendado) o superpowers:executing-plans, tarea a tarea. Los pasos usan casillas `- [ ]`. **La IA no hace commits ni push** (norma del proyecto): al final de cada tarea hay un **punto de revisión** con el commit sugerido; lo hace el desarrollador.

**Objetivo:** que un juego de la lista se pueda vincular a un repo de GitHub y actualizar sus mods (BepInEx entero) con un clic, de forma segura y sin perder los configs del jugador.

**Cómo está ordenado (rebanadas verticales):** cinco rebanadas; cada una termina con la app ejecutable y algo nuevo **visible y comprobable**. Dentro de cada rebanada, las tareas de `core` van primero (con tests) y la tarea de GUI cierra la rebanada con un paso "Qué verás al ejecutar".

**Arquitectura:** `core` gana tres zonas: `Repos/` (enlace, registro de contenido y comprobación contra GitHub), `Mods/` (emparejar, validar, montar, cambiar, recuperar y orquestar la actualización) y cambios en `Games/` + `Storage/` (modelo y `games.json` v2). GitHub queda detrás de `IReleaseSource`. La instalación escribe en disco con `System.IO` directamente (no por `IFileSystem`, que sigue siendo de solo lectura) y se prueba con carpetas temporales reales. El GUI sigue en MVVM: ventana nueva de repos, tarjeta con estado, desplegable y botón de actualizar.

**Tech Stack:** .NET 10, Avalonia 12.2.0, CommunityToolkit.Mvvm 8.4.0, xUnit 2.9.3, `System.Net.Http`, `System.IO.Compression`, `System.Text.Json`. Sin paquetes nuevos.

**Spec:** [version2.md](version2.md) (aprobado 2026-12-09). Contexto: [core-version1.md](core-version1.md), [gui-version1.md](gui-version1.md).

## Resumen

| Rebanada | Tareas | Qué verás al ejecutar |
|---|---|---|
| **R1 Repos** | T1 `RepoRef` y enlaces · T2 `games.json` v2 · T3 repos en `GameLibrary` · T4 ventana "Manage repositories" | Añades y quitas repos; enlaces inválidos o repetidos se rechazan; persisten al reabrir |
| **R2 Comprobación y estado** | T5 cliente GitHub · T6 registro de contenido · T7 emparejar y comprobar · T8 asignación y estado de cada juego · T9 tarjeta con estado y comprobación al abrir | Al abrir, cada tarjeta dice "Checking…" y luego "Install available", "No package", "Choose a repository"… |
| **R3 Elegir repo** | T10 desplegable, selector y quitar repo con juegos | Desplegable "⋮" con "Change repository…" y "Remove"; el selector solo lista repos con paquete |
| **R4 Instalar** | T11 validar zip · T12 montar · T13 cambiar con diario · T14 orquestador · T15 botón, progreso y cancelar | "Install mods" descarga, instala y la tarjeta pasa a "Up to date (v12)" |
| **R5 Recuperación y cierre** | T16 recuperación al abrir · T17 formato para autores y checklist manual | Simulas un cierre a mitad y al abrir la app lo arregla y avisa |

## Global Constraints

- `core` no depende de interfaz; devuelve enums/records que el GUI traduce. Ningún texto visible en código: todo en `Strings.resx` (inglés). Cada clave nueva se añade a `Strings.resx` **y** a `Strings.cs` en la tarea que la usa, y `StringsTests` debe seguir en verde.
- Windows y Linux; Mac fuera. Comparaciones de rutas del juego: `OrdinalIgnoreCase` en Windows, `Ordinal` en Linux (como `GameLibrary.PathComparison`).
- La app **solo** escribe en la carpeta del juego dentro de `BepInEx/`, los archivos de raíz de la lista blanca, `.modeasy-staging/` y `.modeasy-backup/`. Nada más, nunca.
- Lista blanca de raíz (exacta, distingue mayúsculas): `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `run_bepinex.sh`, `libdoorstop.so`. Solo BepInEx 5.
- Límite de tamaño descomprimido: **2 GiB** (`2L * 1024 * 1024 * 1024`). Espacio libre exigido en el disco del juego: tamaño descomprimido + **100 MiB**.
- GitHub: `GET https://api.github.com/repos/{owner}/{repo}/releases/latest`, cabeceras `Accept: application/vnd.github+json`, `X-GitHub-Api-Version: 2022-11-28`, `User-Agent: EpsilonModEasyHub`. Sin token. Una petición por repo y comprobación; `If-None-Match` con el ETag guardado.
- Emparejamiento: asset llamado `Path.GetFileNameWithoutExtension(exe).Replace(' ', '_') + ".zip"`, `OrdinalIgnoreCase` (GitHub convierte los espacios de los assets en puntos; por eso el autor usa `_`).
- Una sola actualización a la vez en toda la app. Cancelable solo durante la descarga. Sin confirmación antes de actualizar.
- Una asignación juego→repo **nunca cambia sola**. Quitar un repo nunca toca archivos del juego.
- Tests: camino feliz y fallos previsibles. Ningún test de `core` usa red real.

## Review Focus

1. **Zip envuelto en una carpeta** (el autor comprimió `Mewgenics/BepInEx/...` en vez del contenido): se rechaza con un motivo propio (`WrappedInFolder`), no con un genérico "ruta no permitida". Test en T11.
2. **Rutas con `\`** (zips creados con algunas herramientas de Windows): se normalizan a `/` y un zip legítimo se acepta; `..\x` se rechaza igual que `../x`. Test en T11.
3. **Sin permiso de escritura en la carpeta del juego** (juego en `Program Files`): error claro `PermissionDenied`, carpeta intacta, sin excepción hacia el GUI. Test en T13 y T14.
4. **Se corta la red a mitad de descarga:** `DownloadFailed`, el zip parcial se borra y el juego no se toca. Test en T14.
5. **Juego "Not found"** (exe perdido): no se puede actualizar, la recuperación lo salta si la carpeta no existe y nada falla. Tests en T8, T15 y T16.

## Estructura de archivos

```
src/core/ModEasyHub.Core/
  Repos/RepoRef.cs              T1  owner/repo + parseo de enlaces
  Repos/ReleaseInfo.cs          T5  ReleaseInfo, ReleaseAsset
  Repos/IReleaseSource.cs       T5  interfaz + ReleaseFetchResult
  Repos/GitHubReleaseSource.cs  T5  implementación HttpClient
  Repos/RepoRegistry.cs         T6  registro en memoria
  Repos/JsonRepoCacheStore.cs   T6  repos-cache.json
  Repos/ReleaseChecker.cs       T7  comprobación de repos
  Mods/PackageMatcher.cs        T7  emparejar zip ↔ juego
  Mods/ModStatus.cs             T8  estado de cada juego
  Mods/PackageValidator.cs      T11 validación del zip
  Mods/PackageStager.cs         T12 montaje en .modeasy-staging
  Mods/PackageInstaller.cs      T13 cambio, diario, deshacer, recuperar (T16)
  Mods/InstallJournal.cs        T13 diario
  Mods/ModUpdater.cs            T14 orquestador
  Games/Game.cs, GameLibrary.cs, GameLibraryError.cs   T2, T3, T8 (se amplían)
  Storage/IGamesStore.cs, JsonGamesStore.cs, AppDataPaths.cs   T2, T6, T14
src/gui/ModEasyHub.Gui/
  ViewModels/RepositoriesViewModel.cs, Views/RepositoriesWindow.axaml   T4
  ViewModels/RepoPickerViewModel.cs, Views/RepoPickerWindow.axaml       T10
  ViewModels/GameCardViewModel.cs, MainViewModel.cs, ModStatusTexts.cs  T9, T10, T15, T16
  Views/GameCardView.axaml, MainWindow.axaml                            T4, T9, T10, T15
  Services/IDialogService.cs, AvaloniaDialogService.cs                  T4, T10
tests/core/ModEasyHub.Core.Tests/
  Repos/*, Mods/*, Games/GameLibraryRepoTests.cs, Storage/JsonGamesStoreTests.cs
  TestDoubles/FakeHttpHandler.cs (T5), FakeReleaseSource.cs (T7), ZipBuilder.cs (T11), TempDir.cs (T11)
tests/gui/ModEasyHub.Gui.Tests/
  RepositoriesViewModelTests.cs, GameCardStatusTests.cs, MainViewModelCheckTests.cs,
  RepoPickerTests.cs, MainViewModelUpdateTests.cs, MainViewModelRecoveryTests.cs
  TestDoubles/FakeReleaseSource.cs (copia de la de core, como en la v1)
```

---

# R1 — Repos

### Tarea 1: `RepoRef` y parseo de enlaces

**Files:** Create `src/core/ModEasyHub.Core/Repos/RepoRef.cs` · Test `tests/core/ModEasyHub.Core.Tests/Repos/RepoRefTests.cs`

**Interfaces — Produces:**
- `public sealed record RepoRef(string Owner, string Name)`: `Equals`/`GetHashCode` **ignoran mayúsculas** (GitHub no las distingue); `ToString()` → `"Owner/Name"` tal como se escribió.
- `public static bool RepoRef.TryParse(string? url, out RepoRef? repo)`.

- [ ] **Paso 1: tests que fallan**

```csharp
[Theory]
[InlineData("https://github.com/DevsilonV/modpacks", "DevsilonV", "modpacks")]
[InlineData("  https://github.com/DevsilonV/modpacks/  ", "DevsilonV", "modpacks")]
[InlineData("https://github.com/DevsilonV/modpacks.git", "DevsilonV", "modpacks")]
[InlineData("https://github.com/DevsilonV/modpacks/releases/tag/v3", "DevsilonV", "modpacks")]
[InlineData("http://www.github.com/DevsilonV/my.mod-pack_2", "DevsilonV", "my.mod-pack_2")]
public void TryParse_ValidUrls(string url, string owner, string name) { /* true, Owner y Name exactos */ }

[Theory]
[InlineData(null)] [InlineData("")] [InlineData("github.com/a/b")] [InlineData("https://gitlab.com/a/b")]
[InlineData("https://github.com/a")] [InlineData("https://github.com/")] [InlineData("https://github.com/a b/c")]
public void TryParse_InvalidUrls_ReturnsFalse(string? url) { /* false, repo null */ }

[Fact] public void Equality_IgnoresCase() // new RepoRef("A","B") == new RepoRef("a","b") y mismo hash
```

- [ ] **Paso 2:** `dotnet test tests/core/ModEasyHub.Core.Tests --filter RepoRefTests` → FALLA (no compila).
- [ ] **Paso 3:** implementar con `Uri.TryCreate` (esquema http/https, host `github.com` o `www.github.com`), primeros dos segmentos; quitar `.git` final del nombre. Owner `^[A-Za-z0-9-]+$`, nombre `^[A-Za-z0-9._-]+$`.
- [ ] **Paso 4:** mismo comando → PASA.
- [ ] **Punto de revisión.** Commit sugerido: `Add RepoRef and GitHub repo URL parsing`.

### Tarea 2: Modelo v2 y `games.json` v2

**Files:** Modify `Games/Game.cs`, `Storage/IGamesStore.cs`, `Storage/JsonGamesStore.cs`, ambos `TestDoubles/InMemoryGamesStore.cs` (core y gui) y sus usos · Test `tests/core/.../Storage/JsonGamesStoreTests.cs`

**Interfaces — Produces:**
- `public sealed record InstalledPackage(long ReleaseId, string Tag, string? Digest)` (en `Games/Game.cs`).
- `public sealed record Game(Guid Id, string Name, string ExePath, RepoRef? Repo = null, InstalledPackage? Installed = null)`. `FromExePath` sin cambios. Nueva propiedad `ExeFileName => Path.GetFileName(ExePath)`.
- `StoreLoadResult(IReadOnlyList<Game> Games, IReadOnlyList<RepoRef> Repos, bool RecoveredFromCorruption)`.
- `IGamesStore.Save(IReadOnlyList<Game> games, IReadOnlyList<RepoRef> repos)`.

Formato v2 (camelCase, como hoy):
```json
{ "schemaVersion": 2,
  "repos": [ { "owner": "DevsilonV", "name": "modpacks" } ],
  "games": [ { "id": "…", "name": "Mewgenics", "exePath": "…",
               "repo": { "owner": "DevsilonV", "name": "modpacks" },
               "installed": { "releaseId": 123, "tag": "v12", "digest": "sha256:…" } } ] }
```

- [ ] **Paso 1: tests que fallan** (añadir a `JsonGamesStoreTests`):
  - `SaveThenLoad_RoundTripsReposAndGameLinks`: guarda 2 repos y un juego con `Repo` e `Installed` (digest `null` en otro juego) → `Load` los devuelve iguales.
  - `Load_SchemaV1File_LoadsGamesWithNoRepos`: escribe a mano un JSON v1 → juegos iguales, `Repos` vacío, `Repo`/`Installed` null, `RecoveredFromCorruption == false`.
  - `Save_AlwaysWritesSchemaV2`: tras cargar v1 y guardar, el texto contiene `"schemaVersion": 2`.
  - `Load_SchemaV3_TreatedAsCorrupt`: `RecoveredFromCorruption == true` y existe un `.bak`.
  - `Load_GameRepoNotInRepoList_TreatedAsCorrupt`.
- [ ] **Paso 2:** `dotnet test tests/core/ModEasyHub.Core.Tests --filter JsonGamesStoreTests` → FALLA.
- [ ] **Paso 3:** implementar. Acepta `schemaVersion` 1 o 2; guarda siempre 2. Adaptar las dos `InMemoryGamesStore` (guardan también `Repos`) y `GameLibrary.Persist` (por ahora pasa `[]` como repos; T3 lo completa).
- [ ] **Paso 4:** `dotnet test` (solución entera) → todo en verde, incluidos los 94 tests de la v1.
- [ ] **Punto de revisión.** Commit: `games.json schema v2 with repos and installed package`.

### Tarea 3: Repos en `GameLibrary`

**Files:** Modify `Games/GameLibrary.cs`, `Games/GameLibraryError.cs`, `Games/OperationResult.cs` · Test `tests/core/.../Games/GameLibraryRepoTests.cs`

**Interfaces — Produces:**
- `GameLibraryError` + `InvalidRepoUrl`, `RepoAlreadyAdded`, `RepoNotInList`.
- `public sealed record RepoOperationResult(GameLibraryError? Error, RepoRef? Repo)` con `IsSuccess` (en `OperationResult.cs`).
- `IReadOnlyList<RepoRef> GameLibrary.GetRepos()` (orden de inserción).
- `RepoOperationResult AddRepo(string url)`; `OperationResult RemoveRepo(RepoRef repo)` (quita el repo y pone `Repo = null` en los juegos que lo usaban; no toca `Installed` ni archivos); `IReadOnlyList<Game> GamesUsingRepo(RepoRef repo)`.
- Todas rechazan con `LoadFailed` si la última carga falló; `SaveFailed` igual que `Add` (cambio en memoria).

- [ ] **Paso 1: tests que fallan**
  - `AddRepo_Valid_PersistsAndReturnsRepo` (recargar con otra `GameLibrary` sobre el mismo store → `GetRepos()` lo contiene).
  - `AddRepo_InvalidUrl_ReturnsInvalidRepoUrl`; `AddRepo_SameRepoDifferentCase_ReturnsRepoAlreadyAdded`.
  - `RemoveRepo_UnlinksGamesButKeepsInstalled`: juego con `Repo` e `Installed` → tras quitar, `Repo == null` e `Installed` igual.
  - `RemoveRepo_NotInList_ReturnsRepoNotInList`; `GamesUsingRepo_ReturnsOnlyLinkedGames`.
  - `RepoOps_AfterFailedLoad_ReturnLoadFailed`; `AddRepo_SaveFails_ReturnsSaveFailedAndKeepsInMemory`.
- [ ] **Paso 2:** `--filter GameLibraryRepoTests` → FALLA.
- [ ] **Paso 3:** implementar; `Load` guarda también los repos; `Persist` guarda juegos y repos.
- [ ] **Paso 4:** `dotnet test` → verde.
- [ ] **Punto de revisión.** Commit: `Add and remove repositories in GameLibrary`.

### Tarea 4: Ventana "Manage repositories"

**Files:** Create `ViewModels/RepositoriesViewModel.cs`, `Views/RepositoriesWindow.axaml(.cs)` · Modify `Services/IDialogService.cs`, `AvaloniaDialogService.cs`, `ViewModels/MainViewModel.cs`, `ViewModels/ErrorMessages.cs`, `Views/MainWindow.axaml`, `Resources/Strings.resx`, `Resources/Strings.cs`, `tests/gui/.../TestDoubles/FakeDialogService.cs` · Test `tests/gui/.../RepositoriesViewModelTests.cs`

**Interfaces — Produces:**
- `RepositoriesViewModel(GameLibrary library, IDialogService dialogs)`: `ObservableCollection<RepoRef> Repos`, `string NewRepoUrl` (observable), `IAsyncRelayCommand AddRepoCommand`, `IAsyncRelayCommand<RepoRef> RemoveRepoCommand`, `event Action<RepoRef>? RepoAdded` (T9 lo usa para comprobar ese repo).
- `IDialogService.ShowRepositoriesAsync(RepositoriesViewModel vm) : Task` (modal; vuelve al cerrarse).
- `MainViewModel.ManageRepositoriesCommand` (bloqueado con `IsLoadFailed`); al cerrar la ventana llama a `Refresh()`.
- Claves nuevas: `ManageRepositoriesButton` "Manage repositories", `RepositoriesTitle` "Repositories", `RepoUrlWatermark` "https://github.com/owner/repo", `AddRepoButton` "Add", `NoReposText` "No repositories yet. Paste a GitHub link to add one.", `RemoveRepoConfirmTitle` "Remove repository", `RemoveRepoConfirmMessage` "Remove {0} from the list? Installed mods are not touched.", `ErrorInvalidRepoUrl` "That isn't a GitHub repository link. It should look like https://github.com/owner/repo.", `ErrorRepoAlreadyAdded` "That repository is already in the list.", `ErrorRepoNotInList` "That repository is no longer in the list.".

- [ ] **Paso 1: tests que fallan**
  - `AddRepo_Valid_AddsToListClearsFieldAndRaisesRepoAdded`.
  - `AddRepo_Invalid_ShowsErrorAndKeepsText` (mensaje == `Strings.ErrorInvalidRepoUrl`).
  - `RemoveRepo_Confirmed_RemovesFromList`; `RemoveRepo_Cancelled_KeepsIt`.
  - `ManageRepositories_WhileLoadFailed_CannotExecute` (en `MainViewModel`).
- [ ] **Paso 2:** `dotnet test tests/gui/ModEasyHub.Gui.Tests --filter RepositoriesViewModelTests` → FALLA.
- [ ] **Paso 3:** implementar. Ventana: campo de texto + "Add" arriba, lista con botón "Remove" por fila, texto `NoReposText` si está vacía. Botón `ManageRepositoriesButton` en la cabecera junto a "+ Add game", visible también con la lista de juegos vacía. `ErrorMessages.For` cubre los 3 errores nuevos.
- [ ] **Paso 4:** `dotnet test` → verde.
- [ ] **Paso 5 — Qué verás al ejecutar** (`dotnet run --project src/gui/ModEasyHub.Gui`): botón "Manage repositories"; añades `https://github.com/<tu-usuario>/<tu-repo>`, aparece en la lista; un enlace mal escrito o repetido muestra el aviso; al cerrar y reabrir la app el repo sigue; "Remove" lo quita tras confirmar.
- [ ] **Punto de revisión.** Commit: `Manage repositories window`.

---

# R2 — Comprobación y estado

### Tarea 5: Cliente de GitHub Releases

**Files:** Create `Repos/ReleaseInfo.cs`, `Repos/IReleaseSource.cs`, `Repos/GitHubReleaseSource.cs` · Test `tests/core/.../Repos/GitHubReleaseSourceTests.cs`, `TestDoubles/FakeHttpHandler.cs`

**Interfaces — Produces:**
- `public sealed record ReleaseAsset(string Name, long Size, string DownloadUrl, string? Digest)`.
- `public sealed record ReleaseInfo(long Id, string Tag, IReadOnlyList<ReleaseAsset> Assets)`.
- `public enum FetchStatus { Fetched, NotModified, NoRelease, RateLimited, NetworkError }`.
- `public sealed record ReleaseFetchResult(FetchStatus Status, ReleaseInfo? Release = null, string? ETag = null)`.
- `public interface IReleaseSource { Task<ReleaseFetchResult> GetLatestAsync(RepoRef repo, string? etag, CancellationToken ct); Task DownloadAsync(ReleaseAsset asset, Stream destination, IProgress<long>? bytesDownloaded, CancellationToken ct); }`. `DownloadAsync` lanza `HttpRequestException`/`IOException` si falla y `OperationCanceledException` si se cancela.
- `GitHubReleaseSource(HttpClient http)`.

Mapeo de respuestas: 200 → `Fetched` (JSON: `id`, `tag_name`, `assets[].name|size|browser_download_url|digest`; ETag de la cabecera). 304 → `NotModified`. 404 → `NoRelease`. 403 o 429 con `x-ratelimit-remaining: 0` (o 429 a secas) → `RateLimited`. Excepción de red, timeout u otro código → `NetworkError`.

- [ ] **Paso 1: tests que fallan** (con `FakeHttpHandler`, que registra la última petición y devuelve una respuesta programada):
  - `GetLatest_Ok_ParsesReleaseAndETag` (incluye un asset con `"digest": null`).
  - `GetLatest_SendsRequiredHeadersAndUrl` (URL exacta y las tres cabeceras de Global Constraints).
  - `GetLatest_WithETag_SendsIfNoneMatch_And304IsNotModified`.
  - `GetLatest_404_IsNoRelease`; `GetLatest_403WithRemainingZero_IsRateLimited`; `GetLatest_HandlerThrows_IsNetworkError`; `GetLatest_MalformedJson_IsNetworkError`.
  - `Download_CopiesBytesAndReportsProgress`; `Download_Cancelled_Throws`.
- [ ] **Paso 2:** `--filter GitHubReleaseSourceTests` → FALLA.
- [ ] **Paso 3:** implementar.
- [ ] **Paso 4:** → PASA.
- [ ] **Punto de revisión.** Commit: `GitHub releases client`.

### Tarea 6: Registro de contenido de los repos

**Files:** Create `Repos/RepoRegistry.cs`, `Repos/JsonRepoCacheStore.cs` · Modify `Storage/AppDataPaths.cs` · Test `tests/core/.../Repos/RepoRegistryTests.cs`, `JsonRepoCacheStoreTests.cs`

**Interfaces — Produces:**
- `public sealed record RepoEntry(string? ETag, ReleaseInfo Release)`.
- `RepoRegistry`: `RepoEntry? Get(RepoRef)`, `void Set(RepoRef, RepoEntry)`, `void Remove(RepoRef)`, `IReadOnlyDictionary<RepoRef, RepoEntry> All`.
- `JsonRepoCacheStore(string filePath)`: `RepoRegistry Load()` (sin archivo, ilegible o corrupto → registro vacío **sin avisar ni hacer copia**); `void Save(RepoRegistry)` (escritura atómica `.tmp` + `Move`; errores de disco se ignoran).
- `AppDataPaths.GetRepoCacheFilePath()` → `<datos>/repos-cache.json`.

- [ ] **Paso 1: tests que fallan:** `SaveThenLoad_RoundTrips`; `Load_CorruptFile_ReturnsEmptyAndLeavesNoBak`; `Load_NoFile_ReturnsEmpty`; `Save_UnwritableDirectory_DoesNotThrow`; `Registry_GetIgnoresRepoCase`; `AppDataPaths_RepoCacheFile_IsInDataDirectory`.
- [ ] **Paso 2–4:** `--filter "RepoRegistryTests|JsonRepoCacheStoreTests|AppDataPathsTests"` FALLA → implementar → PASA.
- [ ] **Punto de revisión.** Commit: `Repo content registry and cache file`.

### Tarea 7: Emparejar y comprobar repos

**Files:** Create `Mods/PackageMatcher.cs`, `Repos/ReleaseChecker.cs` · Test `tests/core/.../Mods/PackageMatcherTests.cs`, `Repos/ReleaseCheckerTests.cs`, `TestDoubles/FakeReleaseSource.cs`

**Interfaces — Produces:**
- `public enum MatchKind { None, One, Ambiguous }`; `public sealed record PackageMatch(MatchKind Kind, ReleaseAsset? Asset)`; `static PackageMatch PackageMatcher.Match(ReleaseInfo release, string exeFileName)`.
- `public enum RepoCheckStatus { Ok, NoRelease, RateLimited, NetworkError }`.
- `ReleaseChecker(IReleaseSource source, RepoRegistry registry, JsonRepoCacheStore cache)`: `Task<IReadOnlyDictionary<RepoRef, RepoCheckStatus>> CheckAsync(IEnumerable<RepoRef> repos, CancellationToken ct)`. Repos repetidos (sin distinguir mayúsculas) se consultan una vez. `Fetched` → `Set`; `NotModified` → se queda la entrada; `NoRelease` → `Remove`; `RateLimited`/`NetworkError` → la entrada anterior se mantiene. Guarda la caché una vez al final.
- `FakeReleaseSource`: diccionario `RepoRef → ReleaseFetchResult`, contador de llamadas por repo, `LastETagSent`, y para T14: bytes por `DownloadUrl`, `FailDownloadAfterBytes`, `DownloadGate`.

- [ ] **Paso 1: tests que fallan**
  - Matcher: `Match_ExactName_One`; `Match_DifferentCase_One` (`MEWGENICS.ZIP` para `Mewgenics.exe`); `Match_NoZip_None`; `Match_TwoCaseVariants_Ambiguous`; `Match_IgnoresNonZipWithSameStem` (`Mewgenics.7z`); `Match_SpacesInExe_MatchUnderscores` (`Very Safe Dino Park.exe` → `Very_Safe_Dino_Park.zip`); `Match_DotsInsteadOfSpaces_None` (`Very.Safe.Dino.Park.zip` no coincide).
  - Checker: `Check_SameRepoTwice_OneRequest`; `Check_SendsStoredETag`; `Check_NotModified_KeepsEntry`; `Check_NoRelease_RemovesEntry`; `Check_NetworkError_KeepsOldEntryAndReportsError`; `Check_SavesCache`.
- [ ] **Paso 2–4:** `--filter "PackageMatcherTests|ReleaseCheckerTests"` FALLA → implementar → PASA.
- [ ] **Punto de revisión.** Commit: `Match packages and check repositories`.

### Tarea 8: Asignación automática, hash idéntico y estado del juego

**Files:** Create `Mods/ModStatus.cs` · Modify `Games/GameLibrary.cs` · Test `tests/core/.../Games/GameLibraryRegistryTests.cs`, `Mods/ModStatusTests.cs`

**Interfaces — Produces:**
- `IReadOnlyList<RepoRef> GameLibrary.CandidateRepos(Guid gameId, RepoRegistry registry)`: repos **de la lista** cuya release tiene `MatchKind` distinto de `None` para el exe.
- `bool GameLibrary.ApplyRegistry(RepoRegistry registry)`:
  1. **Auto-asignación:** juego con `Repo == null` y exactamente 1 candidato → se asigna.
  2. **Hash idéntico:** juego con `Repo` e `Installed`, asset `One` en la release del registro, `asset.Digest != null`, `asset.Digest == Installed.Digest` y `Release.Id != Installed.ReleaseId` → `Installed = new(Release.Id, Release.Tag, Installed.Digest)`.
  Guarda una vez si cambió algo; devuelve si cambió. No hace nada si la carga falló.
- `OperationResult GameLibrary.SetRepo(Guid gameId, RepoRef repo)` (`RepoNotInList` si no está en la lista); `OperationResult MarkInstalled(Guid gameId, InstalledPackage pkg)`.
- `public enum ModState { ExeNotFound, NoRepoWithPackage, ChooseRepo, CheckFailed, NoPackage, AmbiguousPackage, NotInstalled, UpdateAvailable, UpToDate }`.
- `public sealed record ModStatusInfo(ModState State, string? InstalledTag, string? LatestTag)`.
- `static ModStatusInfo ModStatus.Evaluate(GameItem item, IReadOnlyList<RepoRef> candidates, RepoRegistry registry, RepoCheckStatus? repoCheck)`. Orden: `ExeNotFound` → sin `Repo`: 0 candidatos `NoRepoWithPackage`, ≥2 `ChooseRepo` → `repoCheck` es `RateLimited`/`NetworkError` **y** no hay entrada en el registro: `CheckFailed` → sin entrada: `NoPackage` → `Match`: `None` `NoPackage`, `Ambiguous` `AmbiguousPackage` → `Installed == null`: `NotInstalled` → `Installed.ReleaseId == Release.Id`: `UpToDate` → si no, `UpdateAvailable`.

- [ ] **Paso 1: tests que fallan**
  - `ApplyRegistry_SingleCandidate_Assigns`; `ApplyRegistry_TwoCandidates_LeavesUnassigned`; `ApplyRegistry_ExistingAssignment_NeverChanges` (aparece otro repo con paquete); `ApplyRegistry_RepoNotInListIgnored`.
  - `ApplyRegistry_SameDigestNewRelease_MarksUpToDateWithoutDownload` (Installed pasa a la release nueva); `ApplyRegistry_NullDigest_DoesNotChangeInstalled`.
  - `ApplyRegistry_NoChanges_DoesNotSave` (cuenta `SaveCalls`).
  - Una prueba de `ModStatus.Evaluate` por cada valor de `ModState`, incluida `ExeNotFound` con repo asignado y paquete disponible.
- [ ] **Paso 2–4:** `--filter "GameLibraryRegistryTests|ModStatusTests"` FALLA → implementar → PASA.
- [ ] **Punto de revisión.** Commit: `Auto-assign repositories and compute mod status`.

### Tarea 9: Estado en la tarjeta y comprobación al abrir

**Files:** Create `ViewModels/ModStatusTexts.cs` · Modify `App.axaml.cs`, `ViewModels/MainViewModel.cs`, `ViewModels/GameCardViewModel.cs`, `ViewModels/RepositoriesViewModel.cs`, `Views/GameCardView.axaml`, `Resources/Strings.*` · Test `tests/gui/.../GameCardStatusTests.cs`, `MainViewModelCheckTests.cs`, `TestDoubles/FakeReleaseSource.cs`

**Interfaces:**
- Consumes: T5–T8.
- Produces:
  - `MainViewModel(GameLibrary library, IDialogService dialogs, ReleaseChecker checker, RepoRegistry registry)`. En App: `RepoRegistry` cargado con `JsonRepoCacheStore(AppDataPaths.GetRepoCacheFilePath()).Load()`, `GitHubReleaseSource(new HttpClient { Timeout = 30 s })`.
  - `bool MainViewModel.IsChecking`; `Task CheckAsync(IEnumerable<RepoRef>? repos = null)` (null = todos los repos de la lista): marca `IsChecking`, llama a `checker.CheckAsync`, guarda los estados en `_lastCheck`, `library.ApplyRegistry(registry)` y `Refresh()`.
  - `InitializeAsync` = `LoadAsync` + (si no falló) `CheckAsync()`. La interfaz está usable mientras se comprueba. `ReloadCommand` hace lo mismo. `AddGameCommand`, tras añadir con éxito, llama a `ApplyRegistry` (sin red). `RepositoriesViewModel.RepoAdded` → `CheckAsync([repo])`.
  - `GameCardViewModel(GameItem item, ModStatusInfo status, bool isChecking)` → `string StatusText` y `bool IsStatusWarning` (true en `CheckFailed`, `AmbiguousPackage`). Con `isChecking` y estado distinto de `ExeNotFound`, el texto es `CheckingText`.
  - `static string ModStatusTexts.For(ModStatusInfo s)`.
- Claves: `CheckingText` "Checking…", `StatusNoRepo` "No repository with mods", `StatusChooseRepo` "Several repositories: choose one", `StatusCheckFailed` "Couldn't check for updates", `StatusNoPackage` "No package for this game", `StatusAmbiguous` "Package error: duplicated zip in the release", `StatusNotInstalled` "Mods available", `StatusUpdateAvailable` "Update available ({0})", `StatusUpToDate` "Up to date ({0})". En `ExeNotFound` la tarjeta sigue mostrando solo "Not found" (`StatusText` vacío).

- [ ] **Paso 1: tests que fallan**
  - `ModStatusTexts_EveryStateHasNonEmptyText` (salvo `ExeNotFound`); `UpToDate_IncludesInstalledTag`.
  - `Initialize_ChecksAllReposOnce_ThenCardsShowStatus` (2 juegos del mismo repo → 1 llamada en `FakeReleaseSource`).
  - `Initialize_WhileChecking_CardsShowChecking` (con `DownloadGate`/gate del fake en `GetLatestAsync`).
  - `Initialize_LoadFailed_DoesNotCheck`; `Reload_ChecksAgain`.
  - `AddGame_WithRegistryAlreadyHavingPackage_AutoAssignsWithoutNetwork` (0 llamadas nuevas al fake).
  - `RepoAdded_ChecksOnlyThatRepo`.
- [ ] **Paso 2–4:** `dotnet test tests/gui/ModEasyHub.Gui.Tests` FALLA → implementar → PASA (y `StringsTests`).
- [ ] **Paso 5 — Qué verás al ejecutar:** con tu repo real en la lista (con una release que tenga `Mewgenics.zip`) y Mewgenics añadido, al abrir la tarjeta dice "Checking…" y luego "Mods available". Un juego sin zip en ningún repo dice "No repository with mods". Sin red: "Couldn't check for updates".
- [ ] **Punto de revisión.** Commit: `Show mod status on cards and check repositories on startup`.

---

# R3 — Elegir repo

### Tarea 10: Desplegable, selector de repo y quitar repo con juegos

**Files:** Create `ViewModels/RepoPickerViewModel.cs`, `Views/RepoPickerWindow.axaml(.cs)` · Modify `IDialogService.cs`, `AvaloniaDialogService.cs`, `FakeDialogService.cs`, `MainViewModel.cs`, `RepositoriesViewModel.cs`, `GameCardView.axaml`, `Strings.*` · Test `tests/gui/.../RepoPickerTests.cs`, `RepositoriesViewModelTests.cs`

**Interfaces — Produces:**
- `IDialogService.PickRepoAsync(string gameName, IReadOnlyList<RepoRef> options, RepoRef? current) : Task<RepoRef?>` (null = cancelado).
- `MainViewModel.ChangeRepoCommand : IAsyncRelayCommand<GameCardViewModel>`: opciones = `library.CandidateRepos`. Si no hay opciones → aviso `NoCandidateReposMessage` y no abre el selector. Si se elige otro → `SetRepo` + `Refresh`.
- Tarjeta: botón "⋮" con `MenuFlyout`: `ChangeRepoMenuItem` "Change repository…" y "Remove" (el botón suelto de la v1 desaparece).
- `RepositoriesViewModel.RemoveRepoCommand`: si `GamesUsingRepo` no está vacío, el mensaje es `RemoveRepoUsedConfirmMessage` "Remove {0}? These games will be left without a repository (their installed mods are not touched): {1}" (nombres separados por coma). Al cerrar la ventana, `MainViewModel` llama a `ApplyRegistry` + `Refresh` (los juegos sin repo con un único candidato se reasignan).
- **[Añadido en la sesión 8, a petición del desarrollador]** `MainViewModel.CheckForUpdatesCommand`: botón "Check for updates" en la cabecera, junto a "Manage repositories". Llama a `CheckAsync()` (todos los repos de la lista); desactivado mientras `IsChecking` o con la carga fallida, y oculto con la carga fallida como el resto de la cabecera. Motivo: el botón "Reload" solo aparece cuando falla la carga, así que sin esto la única forma de volver a comprobar era reiniciar la app.
- Claves: `ChangeRepoMenuItem`, `PickRepoTitle` "Choose a repository for {0}", `NoCandidateReposMessage` "No repository in your list has a package for this game.", `RemoveRepoUsedConfirmMessage`, `MoreOptionsTooltip` "More options", `CheckForUpdatesButton` "Check for updates".

- [ ] **Paso 1: tests que fallan**
  - `ChangeRepo_ShowsOnlyCandidates` (opciones pasadas al fake == candidatos).
  - `ChangeRepo_Pick_SetsRepoAndRefreshes`; `ChangeRepo_Cancel_KeepsRepo`; `ChangeRepo_NoCandidates_ShowsMessageWithoutPicker`.
  - `RemoveRepo_UsedByGames_MessageListsGameNames`; `RemoveRepo_ThenClose_ReassignsWhenSingleCandidateLeft`.
  - `RemoveGame_StillWorksFromCard` (el test de la v1 sigue pasando sin cambios de comportamiento).
  - `CheckForUpdates_ChecksAllRepos`; `CheckForUpdates_WhileChecking_CannotExecute`; `CheckForUpdates_WhileLoadFailed_CannotExecute`.
- [ ] **Paso 2–4:** FALLA → implementar → PASA.
- [ ] **Paso 5 — Qué verás al ejecutar:** añade un segundo repo con el mismo juego (puede ser un fork de prueba de tu repo): la tarjeta de un juego nuevo dice "Several repositories: choose one"; con "⋮ → Change repository…" eliges uno y pasa a "Mods available". Quitar ese repo pide confirmación nombrando el juego.
- [ ] **Punto de revisión.** Commit: `Choose repository per game from the card menu`.

---

# R4 — Instalar

### Extra step: cuadrícula de juegos adaptable (añadido en la sesión 8, a petición del desarrollador)

**Motivo:** con tarjetas fijas de 140 px y `WrapPanel`, a pantalla completa caben muchas tarjetas pequeñas pegadas a la izquierda. El desarrollador eligió la "Opción 2" del mockup (canvas "Cuadrícula de juegos adaptable").

**Files:** Create `ViewModels/GridLayout.cs`, `Converters/ScaleConverter.cs` · Modify `ViewModels/MainViewModel.cs`, `Views/MainWindow.axaml(.cs)`, `Views/GameCardView.axaml` · Test `tests/gui/.../GridLayoutTests.cs`, `ScaleConverterTests.cs`

**Reglas:**
- Escala de la interfaz `ui` = 1 a 800 px de ancho de ventana (nunca menos) y 1,4 a 1920 px, lineal entre medias; por encima de 1920 se queda en 1,4.
- Margen exterior `24·ui`, separación entre tarjetas `12·ui`.
- Columnas: 5 a 800 px y una más cada 360 px (6 desde 1160, 7 desde 1520, 8 desde 1880); nunca más de 8. Por debajo de 800 px, las que quepan con tarjetas de al menos 128 px (máximo 5, mínimo 1).
- Las tarjetas llenan todo el ancho (sin tope) y su contenido crece en proporción: escala `k` = ancho de tarjeta / 140, nunca menos de 0,9.
- La cabecera ("My games" y sus botones) se escala por `ui`: nunca más pequeña que a 800 px.

**Interfaces — Produces:**
- `public sealed record GridLayout(int Columns, double UiScale, double CardScale)` con `static GridLayout For(double windowWidth)`.
- `MainViewModel`: `int GridColumns`, `double UiScale`, `double CardScale` (observables; al empezar, los de 800 px) y `void UpdateLayout(double windowWidth)`. `MainWindow` la llama al cambiar de tamaño.
- Vista: `UniformGrid` con `Columns` = `GridColumns`; cabecera dentro de un `LayoutTransformControl` con escala `UiScale`; cada tarjeta, sin ancho fijo, dentro de un `LayoutTransformControl` con escala `CardScale`.

- [ ] **Paso 1: tests que fallan:** columnas a 480, 600, 800, 1159, 1160, 1520, 1880, 1920 y 2560; `UiScale` 1 a 600 y 800, 1,2 a 1360, 1,4 a 1920 y 2560; `CardScale` ≈ 1 a 800 y > 1,4 a 1920, nunca < 0,9; `UpdateLayout` cambia las propiedades del `MainViewModel` y avisa de los cambios.
- [ ] **Paso 2–4:** FALLA → implementar → PASA.
- [ ] **Paso 5 — Qué verás al ejecutar:** a 800 × 500, 5 tarjetas por fila; al agrandar la ventana, más columnas y tarjetas más grandes; a pantalla completa (1920), 8 por fila sin huecos a los lados y la cabecera más grande.
- [ ] **Punto de revisión.** Commit: `Adaptive game grid`.

### Tarea 11: Validar el zip

**Files:** Create `Mods/PackageValidator.cs` · Test `tests/core/.../Mods/PackageValidatorTests.cs`, `TestDoubles/ZipBuilder.cs`, `TestDoubles/TempDir.cs`

**Interfaces — Produces:**
- `public enum PackageProblem { NotAZip, UnsafePath, WrappedInFolder, FileNotAllowed, MissingBepInExCore, TooLarge }`.
- `public sealed record PackageValidation(PackageProblem? Problem, string? Entry, long UncompressedBytes)` con `IsValid`.
- `static PackageValidation PackageValidator.Validate(string zipPath)`; `public static readonly IReadOnlySet<string> RootWhitelist`; `public const long MaxUncompressedBytes = 2L * 1024 * 1024 * 1024`.
- `ZipBuilder`: crea un zip en una ruta con entradas `(nombre, bytes)` y permite marcar una entrada como enlace simbólico (`ExternalAttributes = 0xA1FF << 16`). `TempDir : IDisposable`: carpeta temporal única que se borra al terminar.

Reglas, por entrada (nombre con `\` normalizado a `/`; las entradas de carpeta, terminadas en `/`, solo se comprueban por seguridad):
1. Ruta absoluta (`/x`, `C:`…), segmento `..` o enlace simbólico → `UnsafePath`.
2. Empieza por `BepInEx/` → permitida. Archivo de raíz (sin `/`) en `RootWhitelist` → permitido. Si no → `FileNotAllowed` con `Entry`.
3. Antes de la regla 2: si ninguna entrada empieza por `BepInEx/` pero todas cuelgan de una misma carpeta que contiene `BepInEx/` → `WrappedInFolder`.
4. Sin ninguna entrada bajo `BepInEx/core/` → `MissingBepInExCore`.
5. Suma de `Length` > `MaxUncompressedBytes` → `TooLarge`. Archivo que no abre como zip → `NotAZip`.

- [ ] **Paso 1: tests que fallan:** `Valid_FullBepInExPackage` (con `winhttp.dll`, `doorstop_config.ini`, `BepInEx/core/BepInEx.dll`, `BepInEx/plugins/A.dll`, `BepInEx/config/A.cfg`; `UncompressedBytes` correcto); `DotDot_IsUnsafe`; `BackslashDotDot_IsUnsafe` (`BepInEx\..\..\x.dll`); `Backslashes_LegitPackage_IsValid`; `AbsolutePath_IsUnsafe`; `Symlink_IsUnsafe`; `WrappedInFolder_Detected`; `UnknownRootFile_FileNotAllowedWithEntry` (`readme.txt`); `NoCore_MissingBepInExCore`; `NotAZip`; `TooLarge` (validador con límite inyectable `internal` para no crear 2 GiB).
- [ ] **Paso 2–4:** `--filter PackageValidatorTests` FALLA → implementar → PASA.
- [ ] **Punto de revisión.** Commit: `Validate mod packages`.

### Tarea 12: Montar el `BepInEx/` final

**Files:** Create `Mods/PackageStager.cs` · Test `tests/core/.../Mods/PackageStagerTests.cs`

**Interfaces — Produces:**
- `public const string StagingFolderName = ".modeasy-staging"`.
- `static StagedPackage PackageStager.Stage(string zipPath, string gameFolder)` → `public sealed record StagedPackage(string StagingPath, string BepInExPath, IReadOnlyList<string> RootFiles)` (`RootFiles` = nombres de raíz que trae el zip, ya extraídos en `<staging>/root/`).
- Comportamiento: borra un `.modeasy-staging` previo; extrae `BepInEx/**` a `<staging>/BepInEx`; luego copia **cada archivo** de `<game>/BepInEx/config/**` al staging, **sobrescribiendo** el del zip (el del jugador gana) y añadiendo los huérfanos. En Windows marca la carpeta como oculta. No toca nada fuera de `.modeasy-staging`. Los errores de disco salen como `IOException`/`UnauthorizedAccessException`.

- [ ] **Paso 1: tests que fallan** (juego falso en `TempDir`):
  - `Stage_PluginsEqualZip` (plugin del jugador no presente en el zip no está en el staging; plugin del zip sí).
  - `Stage_ExistingConfigKeptFromPlayer`; `Stage_NewConfigFromZip`; `Stage_OrphanPlayerConfigKept`.
  - `Stage_PlayerPatchersAndCacheNotCarried` (`patchers/x.dll`, `cache/`, `LogOutput.log` del jugador no aparecen).
  - `Stage_RootFilesExtractedToRootFolder`; `Stage_NoExistingBepInEx_Works`.
  - `Stage_GameFolderUnchanged` (instantánea de rutas y contenidos antes/después, excluyendo `.modeasy-staging`).
- [ ] **Paso 2–4:** FALLA → implementar → PASA.
- [ ] **Punto de revisión.** Commit: `Stage final BepInEx folder preserving player configs`.

### Tarea 13: Cambio con diario y deshacer

**Files:** Create `Mods/InstallJournal.cs`, `Mods/PackageInstaller.cs` · Test `tests/core/.../Mods/PackageInstallerTests.cs`

**Interfaces — Produces:**
- `public enum InstallStep { Started, RootBackedUp, OldMoved, NewPlaced, Swapped }`.
- `public sealed record InstallJournal(InstallStep Step, InstalledPackage Package, IReadOnlyList<string> RootFilesReplaced, IReadOnlyList<string> RootFilesCreated, bool HadBepInEx)`. Archivo `.modeasy-backup/journal.json`, escritura atómica (`.tmp` + `Move`).
- `public enum InstallError { FilesInUse, PermissionDenied, Failed }`.
- `PackageInstaller(Action<InstallStep>? beforeStep = null)` (gancho solo para tests: se llama antes de pasar a cada paso y puede lanzar).
- `InstallError? Install(StagedPackage staged, string gameFolder, InstalledPackage package)`. Pasos:
  1. Crear `.modeasy-backup/` (oculta en Windows), diario `Started`.
  2. Copiar a `.modeasy-backup/root/` los archivos de raíz que existen y se van a sustituir; anotar los que se crearán → `RootBackedUp`.
  3. Si existe, mover `BepInEx/` → `.modeasy-backup/BepInEx` → `OldMoved`.
  4. Mover `<staging>/BepInEx` → `BepInEx/` → `NewPlaced`.
  5. Copiar `<staging>/root/*` a la raíz del juego → `Swapped`.
  6. Borrar `.modeasy-staging/` y luego `.modeasy-backup/` (de mejor esfuerzo: si falla, la recuperación de T16 lo termina).
  - Si algo falla antes de `Swapped`: deshacer (borrar `BepInEx/` nuevo si se colocó, devolver el viejo, restaurar raíz desde la copia, borrar los creados, borrar temporales). `IOException` → `FilesInUse`, `UnauthorizedAccessException` → `PermissionDenied`, otra → `Failed`.
  - El guardado de `Installed` en `games.json` **no** lo hace el instalador, sino T14 cuando `Install` termina. Si la app se cierra entre el paso 5 y ese guardado, la recuperación de T16 lo completa con el paquete del diario. Si se cierra después de borrar la copia pero antes de guardar, el juego aparecerá como "Update available" y reinstalar es inofensivo (caso aceptado).

- [ ] **Paso 1: tests que fallan**
  - `Install_Success_GameHasStagedContentAndNoTempFolders`.
  - `Install_RootFilesReplacedAndOthersUntouched` (un `UnityPlayer.dll` en la raíz no cambia).
  - Por cada paso `RootBackedUp`, `OldMoved`, `NewPlaced`, `Swapped` con `beforeStep` lanzando `IOException`: `Install_FailsBefore{Step}_GameIdenticalToStart` y devuelve `FilesInUse`.
  - `Install_UnauthorizedAtStart_PermissionDeniedAndUnchanged`.
  - `Install_FirstInstall_FailureLeavesNoBepInEx`.
- [ ] **Paso 2–4:** FALLA → implementar → PASA.
- [ ] **Punto de revisión.** Commit: `Swap staged BepInEx with journal and rollback`.

### Tarea 14: Orquestador de la actualización

**Files:** Create `Mods/ModUpdater.cs` · Modify `Storage/AppDataPaths.cs` · Test `tests/core/.../Mods/ModUpdaterTests.cs`

**Interfaces — Produces:**
- `public enum UpdatePhase { Downloading, Installing }`; `public sealed record UpdateProgress(UpdatePhase Phase, long Bytes, long TotalBytes)`.
- `public enum UpdateError { UpdateInProgress, ExeNotFound, NoRepo, NoPackage, AmbiguousPackage, DownloadFailed, Cancelled, InvalidPackage, NotEnoughSpace, FilesInUse, PermissionDenied, InstallFailed, SaveFailed }`.
- `public sealed record UpdateResult(UpdateError? Error, PackageValidation? Validation = null, InstalledPackage? Installed = null)` con `IsSuccess`.
- `ModUpdater(GameLibrary library, RepoRegistry registry, IReleaseSource source, PackageInstaller installer, string downloadDirectory, Func<string, long>? freeSpace = null)` (por defecto `new DriveInfo(path).AvailableFreeSpace`).
- `Task<UpdateResult> UpdateAsync(Guid gameId, IProgress<UpdateProgress>? progress, CancellationToken ct)`:
  1. `SemaphoreSlim(1)` sin esperar → ocupado: `UpdateInProgress`.
  2. Exe inexistente → `ExeNotFound`; sin `Repo` → `NoRepo`; registro/`Match` → `NoPackage` / `AmbiguousPackage`.
  3. Descarga a `<downloadDirectory>/<gameId>.zip` con progreso (`Downloading`). `OperationCanceledException` → `Cancelled`; otro fallo → `DownloadFailed`. En ambos casos se borra el zip parcial.
  4. Desde aquí **no** se usa `ct`. Progreso `Installing`. `Validate` → `InvalidPackage` (+ `Validation`). Espacio libre < descomprimido + 100 MiB → `NotEnoughSpace`.
  5. `Stage` (errores de disco → `PermissionDenied`/`FilesInUse`) e `Install`.
  6. Éxito → `library.MarkInstalled(gameId, new InstalledPackage(release.Id, release.Tag, asset.Digest))`; si falla, `SaveFailed` (los archivos ya están bien). Borrar siempre el zip descargado.
- `AppDataPaths.GetDownloadsDirectory()` → `<datos>/downloads`.

- [ ] **Paso 1: tests que fallan** (con `FakeReleaseSource`, `InMemoryGamesStore` y juego en `TempDir`):
  - `Update_Success_InstallsMarksInstalledAndDeletesZip`.
  - `Update_ReportsDownloadingThenInstalling`.
  - `Update_CancelDuringDownload_CancelledGameUntouchedZipDeleted`.
  - `Update_NetworkDropMidDownload_DownloadFailedGameUntouchedZipDeleted` (`FailDownloadAfterBytes`).
  - `Update_InvalidPackage_ReturnsProblem`; `Update_NotEnoughSpace` (con `freeSpace` falso).
  - `Update_SecondWhileFirstRunning_UpdateInProgress` (con `DownloadGate`).
  - `Update_ExeNotFound`; `Update_NoRepo`; `Update_NoPackage`; `Update_AmbiguousPackage`.
  - `Update_ReadOnlyGameFolder_PermissionDenied` (gancho del instalador que lanza `UnauthorizedAccessException`).
- [ ] **Paso 2–4:** FALLA → implementar → PASA.
- [ ] **Punto de revisión.** Commit: `Orchestrate mod updates`.

### Tarea 15: Botón, progreso y cancelar

**Files:** Modify `App.axaml.cs`, `MainViewModel.cs`, `GameCardViewModel.cs`, `GameCardView.axaml`, `ErrorMessages.cs`, `Strings.*` · Test `tests/gui/.../MainViewModelUpdateTests.cs`

**Interfaces — Produces:**
- `MainViewModel(GameLibrary, IDialogService, ReleaseChecker, RepoRegistry, ModUpdater)`.
- `GameCardViewModel` pasa a `ObservableObject`: `UpdateButtonText` (`InstallModsButton` si `NotInstalled`, `UpdateModsButton` en el resto), `CanUpdate` (solo en `NotInstalled` o `UpdateAvailable`, y sin `IsBusy`), `IsUpdating`, `ProgressValue` (0–100), `IsDownloading`, `ProgressText`.
- `Refresh()` **reutiliza** la tarjeta del juego que se está actualizando (mismo `Id`) para no perder el progreso.
- `MainViewModel.UpdateModsCommand : IAsyncRelayCommand<GameCardViewModel>` y `CancelUpdateCommand`. `IsBusy` mientras hay una actualización: bloquea Update en todas las tarjetas, Add game, Remove, Change repository, Manage repositories y Reload.
- Al terminar: éxito → `UpdateDoneMessage` "Mods for {0} are now at {1}."; error → `UpdateErrorMessages.For(UpdateResult)`; `Cancelled` → sin aviso. Siempre `Refresh()`.
- Claves: `InstallModsButton` "Install mods", `UpdateModsButton` "Update mods", `CancelButton` (ya existe), `DownloadingText` "Downloading… {0}%", `InstallingText` "Installing…", `UpdateDoneTitle` "Done", `UpdateDoneMessage`, y un texto por `UpdateError` y por `PackageProblem` (para `FileNotAllowed` incluye la ruta: "The package contains a file that isn't allowed: {0}"; `FilesInUse`: "Some files are in use. Close the game and try again."; `WrappedInFolder`: "The package has an extra folder around BepInEx. Zip the contents, not the folder."). Redacción exacta: a criterio de quien implemente, en inglés, una frase con la causa y qué hacer.

- [ ] **Paso 1: tests que fallan:** `Update_Success_ShowsDoneAndCardUpToDate`; `Update_WhileRunning_AllModifyingCommandsDisabled`; `Update_Progress_UpdatesCard`; `Cancel_DuringDownload_NoMessageCardBackToAvailable`; `Update_Error_ShowsMappedMessage` (una por `UpdateError` vía `[Theory]`); `Update_ExeNotFoundCard_CannotUpdate`; `UpdateErrorMessages_EveryValueHasText`.
- [ ] **Paso 2–4:** FALLA → implementar → PASA.
- [ ] **Paso 5 — Qué verás al ejecutar:** prepara una carpeta de juego de prueba (copia de un juego o una carpeta con un `.exe` cualquiera renombrado a `Mewgenics.exe`) y publica en tu repo una release con `Mewgenics.zip`. "Install mods" muestra la barra de descarga, luego "Installing…", y la tarjeta queda "Up to date (vX)". La carpeta tiene tu `BepInEx/`; si antes había un `BepInEx/config/*.cfg` modificado, sigue igual. Publica otra release: al reabrir, "Update available (vY)".
- [ ] **Punto de revisión.** Commit: `Install and update mods from the game card`.

---

# R5 — Recuperación y cierre

### Tarea 16: Recuperación al abrir

**Files:** Modify `Mods/PackageInstaller.cs`, `Mods/ModUpdater.cs`, `MainViewModel.cs`, `Strings.*` · Test `tests/core/.../Mods/PackageInstallerRecoveryTests.cs`, `tests/gui/.../MainViewModelRecoveryTests.cs`

**Interfaces — Produces:**
- `public enum RecoveryKind { Nothing, RolledBack, Completed, Failed }`; `public sealed record RecoveryOutcome(RecoveryKind Kind, InstalledPackage? Package = null)`.
- `RecoveryOutcome PackageInstaller.Recover(string gameFolder)`:
  - Carpeta inexistente o sin `.modeasy-*` → `Nothing`.
  - Solo `.modeasy-staging` → borrarla → `Nothing`.
  - Diario en paso `Swapped` → borrar temporales → `Completed(Package)`.
  - Diario en otro paso, o ilegible pero con `.modeasy-backup/BepInEx` → deshacer igual que en T13 → `RolledBack`.
  - Cualquier fallo de disco → `Failed` (no se borra nada más).
- `PackageInstaller.Install` llama a `Recover` sobre la carpeta antes de empezar; si devuelve `Failed` → `InstallError.Failed`.
- `IReadOnlyList<(Game Game, RecoveryOutcome Outcome)> ModUpdater.RecoverAll()`: recorre los juegos; `Completed` → `MarkInstalled`. Devuelve solo los que no son `Nothing`.
- `MainViewModel.InitializeAsync`: `LoadAsync` → (si no falló) `RecoverAll()` → un único aviso si hay resultados (`RecoveryRolledBackMessage` "An update of {0} was interrupted. The game was restored to how it was.", `RecoveryCompletedMessage` "An update of {0} was interrupted after installing. It has been completed.", `RecoveryFailedMessage` "An interrupted update of {0} could not be cleaned up. Check the game folder for .modeasy-backup."), una línea por juego → `CheckAsync()`.

- [ ] **Paso 1: tests que fallan:** `Recover_NothingPending_Nothing`; `Recover_OnlyStaging_DeletesIt`; para cada paso de `InstallStep` anterior a `Swapped` (creando el estado en disco con el gancho de T13 que lanza **sin** deshacer, mediante un `internal` `skipRollback` solo para tests): `Recover_After{Step}_RolledBackGameIdentical`; `Recover_AfterSwapped_CompletedWithPackage`; `Recover_CorruptJournal_RollsBack`; `Recover_MissingGameFolder_Nothing`; `RecoverAll_Completed_MarksInstalled`; GUI: `Initialize_WithInterruptedUpdate_ShowsOneMessageThenChecks`.
- [ ] **Paso 2–4:** FALLA → implementar → PASA.
- [ ] **Paso 5 — Qué verás al ejecutar:** con la app cerrada, en la carpeta del juego de prueba renombra `BepInEx` a `.modeasy-backup/BepInEx` y crea `.modeasy-backup/journal.json` con `"step": "OldMoved"` (plantilla en `docs/version2-progress.md` cuando se implemente). Al abrir la app, aviso "…was restored…" y `BepInEx/` vuelve a su sitio.
- [ ] **Punto de revisión.** Commit: `Recover interrupted updates on startup`.

### Tarea 17: Formato para autores y comprobación manual

**Files:** Create `docs/package-format.md` · Modify `README.md` (sección "Usage": cómo añadir un repo y actualizar; enlace al formato) · Create `docs/version2-progress.md`

- [ ] **Paso 1:** `docs/package-format.md` (inglés, porque es para autores de fuera): una release por actualización con todos los zips; nombre `<NombreDelExe>.zip`; contenido = `BepInEx/` completo con `core/` + archivos de raíz de la lista blanca, sin carpeta envolvente; qué se borra y qué se conserva al actualizar (tabla de la regla de instalación); límite de 2 GiB.
- [ ] **Paso 2:** checklist manual en `docs/version2-progress.md`, a probar en **Linux y Windows**: añadir/quitar repo; enlace inválido; juego con un solo repo (asignación automática); dos repos (elegir); instalar; actualizar con config modificado (se conserva); mod del jugador en `plugins/` (se borra); release nueva con zip idéntico (pasa a "Up to date" sin descargar); sin red; cancelar descarga; juego abierto en Windows (aviso `FilesInUse`, juego intacto); zip inválido (envuelto en carpeta); cierre a mitad (T16).
- [ ] **Paso 3:** `dotnet test` completo → todo verde; anotar el número de tests en `version2-progress.md`.
- [ ] **Punto de revisión.** Commit: `Document package format and v2 manual checklist`.

---

## Auto-revisión (hecha al escribir el plan)

- **Cobertura del spec:** repos globales y asignación (T3, T8, T10); última release, una petición por repo, ETag (T5, T7); registro interno y caché descartable (T6); emparejamiento por nombre y ambiguo (T7); sin manifiesto (T11 no lo busca); lista blanca y `BepInEx/core` (T11); regla de instalación, incluidos `patchers/` y configs huérfanos (T12); enfoque B con diario, cierre antes/después del cambio (T13, T16); hash idéntico (T8); comprobación al abrir, al añadir repo y con Reload (T9); juego abierto → `FilesInUse` (T13–T15); sin red / límite (T5, T9); una actualización a la vez (T14, T15); sin confirmación (T15); "Remove" en el desplegable (T10); `games.json` v1 → v2 (T2); formato documentado (T17).
- **Decisiones de Claude en este plan** (revisar): `RepoRef` sin distinguir mayúsculas; versión `UpToDate` no permite reinstalar; mientras se actualiza se bloquean todas las acciones que modifican; el texto de la tarjeta "Not found" tapa el estado de mods; la descarga usa el registro de la última comprobación (no vuelve a consultar la release antes de descargar); el diario se guarda dentro de `.modeasy-backup/`; `.modeasy-*` ocultas en Windows; los mensajes de error exactos se redactan al implementar.
- **Consistencia de tipos:** `RepoRef`, `ReleaseInfo`/`ReleaseAsset`, `RepoRegistry`/`RepoEntry`, `InstalledPackage`, `ModState`/`ModStatusInfo`, `StagedPackage`, `InstallStep`/`InstallJournal`, `UpdateResult` se definen una vez y se usan con el mismo nombre en tareas posteriores.
