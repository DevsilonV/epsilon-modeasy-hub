# Versión 2 (actualizar mods): progreso de la implementación (backlog)

Fecha: 2026-12-15 (sesiones 7 a 10; última actualización tras implementar T17, sin commitear)
Estado: **T1 a T10 y el "Extra step" hechos y commiteados (R1, R2 y R3 cerradas). T11 a T15 hechas y commiteadas (R4 cerrada; T14 y T15 se hicieron seguidas, a petición del desarrollador). T16 hecha y commiteada (`de571a6`). T17 hecha, pendiente de revisión y commit: con ella termina el plan de la v2; queda la comprobación manual.** Los commits los hace el desarrollador.

Plan seguido: `version2-implementation.md`. Spec: `version2.md` (revisada en la sesión 6, ver "Cambios tras la revisión").

> Convención: **[Hecho]** implementado y con tests en verde. **[Decidido]** lo dijo o confirmó el desarrollador. **[Decisión de Claude]** detalle que el plan no fijaba y que se resolvió por defecto; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Forma de trabajar

- **[Decidido]** Una tarea cada vez: Claude implementa una, para y espera la revisión del desarrollador antes de la siguiente.
- **[Decidido]** Claude no hace commits ni push. Se trabaja en `main`, sin worktree.

## Estado por tarea

| Tarea | Contenido | Estado | Tests nuevos |
|-------|-----------|--------|-------|
| T1 | `RepoRef` y parseo de enlaces de GitHub | **[Hecho]** | 14 |
| T2 | Modelo v2 (`Repo`, `Installed`) y `games.json` con `schemaVersion` 2 | **[Hecho]** | 5 |
| T3 | Repos en `GameLibrary` | **[Hecho]** | 10 |
| T4 | Ventana "Manage repositories" | **[Hecho]** | 9 |
| T5 | Cliente de GitHub Releases | **[Hecho]** | 19 (14 métodos) |
| T6 | Registro de contenido de los repos | **[Hecho]** | 15 (10 métodos) |
| T7 | Emparejar zips y comprobar repos | **[Hecho]** | 18 (16 métodos) |
| T8 | Asignación automática, hash idéntico y estado del juego | **[Hecho]** | 31 (29 métodos) |
| T9 | Estado en la tarjeta y comprobación al abrir | **[Hecho]** | 20 (17 métodos) |
| T10 | Menú "⋮", selector de repo, quitar repo con juegos y "Check for updates" | **[Hecho]** | 14 (+5 al desactivar "Change repository…") |
| Extra | Cuadrícula adaptable, colores propios (`Theme.axaml`) y borde de la última columna | **[Hecho]** | 23 + 3 (tema) + 1 (holgura) |
| T11 | Validar el zip (`PackageValidator`) | **[Hecho]** | 24 (20 métodos) |
| T12 | Montar el `BepInEx/` final (`PackageStager`) | **[Hecho]** | 15 |
| T13 | Cambio con diario y deshacer (`PackageInstaller`, `InstallJournal`) | **[Hecho]** | 19 (11 métodos) |
| T14 | Orquestador (`ModUpdater`) y carpeta de descargas | **[Hecho]** | 20 (19 + 1 de `AppDataPaths`) |
| T15 | Botón, progreso y cancelar (GUI) | **[Hecho]** | 23 nuevos (14 métodos) |
| T16 | Recuperación al abrir (`Recover`, `RecoverAll`, aviso al abrir) | **[Hecho]** | 27 (24 de core en 18 métodos + 3 del GUI) |
| T17 | Formato para autores (en el README) y checklist manual | **[Hecho]**, sin commitear | 0 (solo documentación) |

Última verificación (sesión 10, tras T17): `dotnet test` → **454 de 454 correctos** (310 de `core` y 144 del GUI); `dotnet build --no-incremental` sin errores ni advertencias. Tras T16 se pasaron 3 veces seguidas sin fallos intermitentes.

Verificación anterior (sesión 9, tras T15): `dotnet test` → **427 de 427 correctos** (286 de `core` y 141 del GUI); `dotnet build --no-incremental` sin errores ni advertencias. Los tests de core y del GUI se pasaron 5 y 6 veces seguidas sin fallos intermitentes. Nota: hasta T13 se arrastraban 2 advertencias de la T6 (CS8619 en `JsonRepoCacheStore.cs`) que las compilaciones incrementales no mostraban; **[Decidido]** corregidas con `ToList<RepoDto?>()` y `ToList<AssetDto?>()` en `Save`, sin cambios al leer ni en el formato. Desde entonces la verificación se hace con `--no-incremental`.

## T1: `RepoRef`

Archivos: `src/core/ModEasyHub.Core/Repos/RepoRef.cs`, `tests/core/ModEasyHub.Core.Tests/Repos/RepoRefTests.cs`.

Decisiones de Claude pendientes de revisar:

1. **Test extra `ToString_KeepsCaseAsWritten`.** El plan fijaba el comportamiento de `ToString()` pero no tenía test.
2. **`[NotNullWhen(true)]` en `TryParse`.** Así el compilador sabe que `repo` no es nulo cuando devuelve `true`.
3. **`.git` sin distinguir mayúsculas.** `modpacks.GIT` también se quita.
4. **El `Equals` del record se sustituye** por uno que ignora mayúsculas en `Owner` y `Name`; `GetHashCode` es coherente con él.

Commit: `cfb10b8` (junto con T2).

## T2: `games.json` v2

Archivos: `Games/Game.cs` (+ `InstalledPackage`, `Repo`, `Installed`, `ExeFileName`), `Storage/IGamesStore.cs`, `Storage/JsonGamesStore.cs`, `Games/GameLibrary.cs` (guarda `[]` como repos hasta T3), los dos `TestDoubles/InMemoryGamesStore.cs`, `Storage/JsonGamesStoreTests.cs` y `Games/GameLibrarySaveFailureTests.cs` (solo la nueva firma de `Save`).

- **[Decidido]** Se mantienen las dos reglas estrictas del plan: `schemaVersion` desconocida → corrupto; juego que apunta a un repo fuera de la lista → corrupto. (Claude propuso suavizarlas; el desarrollador pidió implementar el plan tal cual.)

Decisiones de Claude pendientes de revisar:

1. **Más casos de "corrupto" en v2**, además de los del plan: un archivo v2 sin `repos`; un repo con `owner` o `name` vacíos; un `installed` sin `tag`. Un archivo v1 no necesita `repos`.
2. **Los repos guardados no se vuelven a validar con las reglas de `RepoRef.TryParse`** (caracteres permitidos), solo que no estén vacíos. Tampoco se rechazan repos repetidos en la lista. La app nunca los escribe así.
3. **Los campos vacíos se escriben como `null`** en el JSON (`"repo": null`, `"installed": null`, `"digest": null`) en vez de omitirse.
4. **Test `SaveThenLoad_RoundTripsReposAndGameLinks` ampliado** con un tercer juego sin repo, para cubrir los tres casos en una sola vuelta.

Commit: `cfb10b8` (junto con T1).

## T3: repos en `GameLibrary`

Archivos: `Games/GameLibrary.cs`, `Games/GameLibraryError.cs` (+ `InvalidRepoUrl`, `RepoAlreadyAdded`, `RepoNotInList`), `Games/OperationResult.cs` (+ `RepoOperationResult`), `tests/core/.../Games/GameLibraryRepoTests.cs`.

- **[Decidido]** El desarrollador pidió T3 y T4 seguidas en la sesión 7 (excepción a "una tarea cada vez").

Decisiones de Claude pendientes de revisar:

1. **Dos tests extra**: `GetRepos_KeepsInsertionOrder` y `AddGame_AfterAddRepo_SavesReposToo` (comprueba que `Add` de un juego guarda también los repos).
2. **`RemoveRepo` con `SaveFailed`** devuelve `OperationResult` sin juego (no hay un juego "afectado"); el cambio se queda en memoria, como en `Remove`.
3. **`Persist` se reparte en `TrySave()`**, que usan juegos y repos.

Commit: `90ad013` (junto con T4).

## T4: ventana "Manage repositories"

Archivos nuevos: `ViewModels/RepositoriesViewModel.cs`, `Views/RepositoriesWindow.axaml(.cs)`, `tests/gui/.../RepositoriesViewModelTests.cs`, `tests/gui/.../MainViewModelRepositoriesTests.cs`. Modificados: `IDialogService.cs`, `AvaloniaDialogService.cs`, `MainViewModel.cs`, `ErrorMessages.cs`, `MainWindow.axaml`, `Strings.resx`, `Strings.cs`, `FakeDialogService.cs`, `StringsTests.cs` (22 → 32 claves).

Decisiones de Claude pendientes de revisar:

1. **Los avisos salen sobre la ventana de repos**, no sobre la principal: `AvaloniaDialogService` guarda una pila de ventanas modales abiertas y usa la de arriba como dueña. Sin esto, el aviso de "enlace no válido" podía quedar detrás de la ventana de repos.
2. **Con `SaveFailed` al añadir**: el repo aparece en la lista, se limpia el campo, se lanza `RepoAdded` y se avisa del fallo (igual que al añadir un juego).
3. **El botón "Remove" de cada repo reutiliza la clave `RemoveButton`** (ya existía) en vez de crear una nueva.
4. **Enter en el campo equivale a "Add"** (`IsDefault` en el botón).
5. **"Manage repositories" se oculta con la carga fallida** (además de quedar desactivado), como el resto de la cabecera.
6. **Tests extra**: `Repos_StartWithLibraryRepos`, `AddRepo_Duplicate_ShowsAlreadyAdded`, `AddRepo_SaveFails_ShowsMessageButListsRepo` y `ManageRepositories_OpensWindowWithLibraryRepos`. `ManageRepositories_WhileLoadFailed_CannotExecute` está en `MainViewModelRepositoriesTests.cs` (es de `MainViewModel`), no en `RepositoriesViewModelTests`.
7. **El aviso al quitar un repo aún no dice qué juegos lo usan**; eso llega en T10, según el plan.

**[Pendiente]** **Comprobación manual** (Paso 5 del plan), ver "Cómo comprobarlo" más abajo. Claude no ha abierto la app.

Commit: `90ad013` (junto con T3).

## T5: cliente de GitHub Releases

Archivos nuevos: `Repos/ReleaseInfo.cs`, `Repos/IReleaseSource.cs`, `Repos/GitHubReleaseSource.cs`, `tests/core/.../Repos/GitHubReleaseSourceTests.cs`, `tests/core/.../TestDoubles/FakeHttpHandler.cs`.

Decisiones de Claude pendientes de revisar:

1. **Cancelar `GetLatestAsync` lanza `OperationCanceledException`** (el plan solo lo decía de `DownloadAsync`). Un timeout del `HttpClient`, que también llega como cancelación, se distingue porque nadie canceló el token y da `NetworkError`.
2. **403 sin `x-ratelimit-remaining: 0` → `NetworkError`**, no `RateLimited` (el plan lo dejaba en "otro código").
3. **Un 200 con datos incompletos → `NetworkError`**: falta `id`, `tag_name` o `assets`; un asset sin `name`, `size` o `browser_download_url`; o un `tag_name` vacío. Basta un asset roto para descartar la release entera.
4. **304 devuelve el mismo ETag que se envió** en `ReleaseFetchResult.ETag`.
5. **Cabeceras en cada petición**, no en el `HttpClient`: así sirve cualquier cliente que se le pase. La descarga solo lleva `User-Agent`; las redirecciones de GitHub a su servidor de archivos las sigue el `HttpClient` por defecto.
6. **Si la release no trae `ETag`**, `ETag` queda en `null`: la siguiente comprobación se hace sin `If-None-Match`.
7. **Tests extra**: `GetLatest_NoAssets_IsFetchedWithEmptyList`, `GetLatest_429_IsRateLimited`, `GetLatest_OtherStatus_IsNetworkError` (403 sin cabecera y 500), `GetLatest_Timeout_IsNetworkError`, `GetLatest_Cancelled_Throws`, `Download_ErrorStatus_ThrowsHttpRequestException` y 3 casos más de JSON mal formado.

Ningún test usa la red: todo pasa por `FakeHttpHandler`. Comprobación con GitHub de verdad: en T9 (Paso 5).

Commit: `e486b09`.

## T6: registro de contenido de los repos

Archivos nuevos: `Repos/RepoRegistry.cs` (+ `RepoEntry`), `Repos/JsonRepoCacheStore.cs`, `tests/core/.../Repos/RepoRegistryTests.cs`, `tests/core/.../Repos/JsonRepoCacheStoreTests.cs`. Modificados: `Storage/AppDataPaths.cs` (`GetRepoCacheFilePath`), `Storage/AppDataPathsTests.cs`.

Decisiones de Claude pendientes de revisar:

1. **Formato de `repos-cache.json`**: `{ "schemaVersion": 1, "repos": [ { "owner", "name", "eTag", "release": { "id", "tag", "assets": [ { "name", "size", "downloadUrl", "digest" } ] } } ] }`. Lleva su propia `schemaVersion` (1), independiente de la de `games.json`.
2. **Qué se considera dañado** (se descarta el archivo **entero** y se empieza vacío): JSON roto, `schemaVersion` distinta de 1, sin `repos`, un repo sin `owner`/`name`/`release`/`tag`/`assets`, o un asset sin `name`/`downloadUrl`. Basta una entrada mala para descartar todo; como es una caché, se rehace en la siguiente comprobación.
3. **Un error al leer el archivo** (permisos, archivo bloqueado) también da un registro vacío, sin avisar.
4. **`Set` con otra combinación de mayúsculas sustituye la entrada** y la clave pasa a ser la del último `Set`.
5. **El registro no se limita a los repos de la lista**: si se quita un repo, su entrada sigue en la caché hasta que algo la borre. T8 ya ignora los repos que no están en la lista (`ApplyRegistry_RepoNotInListIgnored`), así que no afecta al resultado; solo deja algo de basura en el archivo.
6. **Tests extra**: `Get_Unknown_ReturnsNull`, `Set_SameRepoDifferentCase_ReplacesEntry`, `Remove_DeletesEntry_AndUnknownIsIgnored`, `Save_CreatesMissingDirectory` y 5 casos más de archivo dañado.

Commit: `899f5f7`.

## T7: emparejar y comprobar repos

Archivos nuevos: `Mods/PackageMatcher.cs` (+ `MatchKind`, `PackageMatch`), `Repos/ReleaseChecker.cs` (+ `RepoCheckStatus`), `tests/core/.../Mods/PackageMatcherTests.cs`, `tests/core/.../Repos/ReleaseCheckerTests.cs`, `tests/core/.../TestDoubles/FakeReleaseSource.cs`.

Decisiones de Claude pendientes de revisar:

1. **Cancelar `CheckAsync` lanza `OperationCanceledException` y no guarda la caché.** Lo que ya se hubiera actualizado se queda en el registro en memoria, pero no se escribe en `repos-cache.json`.
2. **Respuestas incoherentes de la fuente → `NetworkError`** y se mantiene la entrada anterior: un `Fetched` sin release, o un `NotModified` sin nada guardado (no debería pasar, porque sin entrada no se envía ETag).
3. **Con `NotModified` no se cambia el ETag guardado**: la entrada se queda tal cual, como dice el plan.
4. **Las claves del resultado** son el `RepoRef` tal como llega la primera vez (con sus mayúsculas); buscar con otras mayúsculas funciona igual.
5. **`FakeReleaseSource` solo tiene lo que necesita T7.** Un repo sin respuesta programada da `NoRelease` (como un 404). La parte de descargas (`DownloadUrl` → bytes, `FailDownloadAfterBytes`, `DownloadGate`) se añadirá en T14; mientras, `DownloadAsync` lanza `NotSupportedException`. Tiene `CallsFor(repo)` y `TotalCalls` como contadores.
6. **Tests extra**: `Match_EmptyRelease_None`, `Check_Fetched_StoresEntryAndReportsOk`, `Check_UnknownRepo_SendsNoETag`, `Check_Cancelled_Throws` y `RateLimited` como segundo caso del test de error de red.

Commit: `55dc6d9`.

## T8: asignación automática, hash idéntico y estado del juego

Archivos nuevos: `Mods/ModStatus.cs` (+ `ModState`, `ModStatusInfo`), `tests/core/.../Games/GameLibraryRegistryTests.cs`, `tests/core/.../Mods/ModStatusTests.cs`. Modificado: `Games/GameLibrary.cs` (`CandidateRepos`, `ApplyRegistry`, `SetRepo`, `MarkInstalled`).

Decisiones de Claude pendientes de revisar:

1. **`ModStatus.Evaluate` con juego sin repo y un único candidato** (el plan no lo cubría): se evalúa como si ese candidato estuviera asignado, porque es el que `ApplyRegistry` le asignará. En la práctica no debería verse, porque T9 llama a `ApplyRegistry` antes de calcular estados.
2. **`CandidateRepos` cuenta también los paquetes ambiguos** (el plan dice "`MatchKind` distinto de `None`"). Así, un repo con el zip repetido se puede asignar y la tarjeta dice "Package error…" en vez de "No repository with mods".
3. **Si `ApplyRegistry` no puede guardar**, devuelve `true` igualmente y el cambio se queda en memoria (se guarda en la siguiente operación), sin avisar. Mismo criterio que el resto de `GameLibrary`.
4. **Los hashes se comparan distinguiendo mayúsculas** (`Ordinal`). GitHub los da siempre en minúsculas.
5. **`SetRepo` guarda el repo con las mayúsculas de la lista**, no las del argumento, y no toca `Installed`. Si se cambia a otro repo, el estado pasará a "Update available", salvo que el zip tenga el mismo hash (entonces `ApplyRegistry` lo da por al día).
6. **`ModStatusInfo` lleva siempre las dos etiquetas que se conozcan**: `InstalledTag` si hay algo instalado (también en `ExeNotFound`) y `LatestTag` si hay entrada en el registro (también en `NoPackage` por zip ausente). T9 decide cuál mostrar.
7. **`CheckFailed` con entrada vieja en el registro**: se usa la entrada vieja (por ejemplo, "Update available"), como dice el orden del plan. Test `CheckFailedWithOldEntry_UsesOldEntry`.
8. **Tests extra**: `CandidateRepos_OnlyListedReposWithPackage_InListOrder`, `CandidateRepos_UnknownGame_Empty`, `ApplyRegistry_NoStoredDigest_DoesNotChangeInstalled`, `ApplyRegistry_DifferentDigest_DoesNotChangeInstalled`, `ApplyRegistry_LoadFailed_DoesNothing`, 3 de `SetRepo`, 3 de `MarkInstalled` (incluido fallo al guardar) y en `ModStatus`: `NoRepo_SingleCandidate_EvaluatesThatRepo`, `CheckFailedWithOldEntry_UsesOldEntry`, `RateLimited` como segundo caso de `CheckFailed` y `NoPackage` por release sin zip además de por falta de entrada.

Commit: `b73b583`.

## T9: estado en la tarjeta y comprobación al abrir

Archivos nuevos: `ViewModels/ModStatusTexts.cs`, `tests/gui/.../GameCardStatusTests.cs`, `tests/gui/.../MainViewModelCheckTests.cs`, `tests/gui/.../TestDoubles/FakeReleaseSource.cs`, `tests/gui/.../TestDoubles/TestChecking.cs`. Modificados: `App.axaml.cs`, `ViewModels/MainViewModel.cs`, `ViewModels/GameCardViewModel.cs`, `Views/GameCardView.axaml`, `Resources/Strings.resx`, `Resources/Strings.cs`, y los tests del GUI que construyen `MainViewModel` o `GameCardViewModel` (`MainViewModelLoadTests`, `MainViewModelAddTests`, `MainViewModelRemoveTests`, `MainViewModelRepositoriesTests`, `GameCardViewModelTests`, solo la construcción) y `StringsTests` (32 → 41 claves).

Decisiones de Claude pendientes de revisar:

1. **`RepositoriesViewModel` no se ha tocado** (el plan lo listaba): basta con que `MainViewModel` se suscriba a `RepoAdded` al abrir la ventana. La comprobación del repo nuevo se lanza sin esperar (`_ = CheckAsync([repo])`), así que la tarjeta se actualiza aunque la ventana de repos siga abierta.
2. **Puede haber dos comprobaciones a la vez** (la de arranque y la de un repo recién añadido). `IsChecking` lleva un contador y vuelve a `false` cuando terminan todas. No se cancela ninguna.
3. **`_lastCheck` acumula**: una comprobación parcial (un repo nuevo) no borra el resultado de los demás repos.
4. **Qué resultado de comprobación cuenta para cada tarjeta**: el del repo asignado o, si no tiene, el del único candidato (coherente con la decisión 1 de T8).
5. **Con la lista de repos vacía también se llama al comprobador**: no hace peticiones, pero escribe `repos-cache.json` (vacío). Así el archivo existe desde el primer arranque.
6. **`ApplyRegistry` tras añadir un juego solo si `Add` tuvo éxito** (con `SaveFailed` no; el plan dice "tras añadir con éxito").
7. **`ApplyRegistry` y `Refresh` van en un `finally`** tras comprobar: si la comprobación lanzara (no debería: solo lanza al cancelar, y nadie cancela), las tarjetas no se quedan en "Checking…".
8. **Aspecto en la tarjeta**: el estado va debajo del nombre (y de "Not found"), en letra de 12 y color secundario; `CheckFailed` y `AmbiguousPackage` en ámbar (`#FFB74D`). Se parte en varias líneas si no cabe (la tarjeta mide 140 px). Propiedad extra `HasStatusText` para ocultarlo cuando está vacío, y `Status` expone el `ModStatusInfo` (lo usarán T10 y T15).
9. **`IsStatusWarning` es `false` mientras se comprueba**, para que "Checking…" no salga en ámbar.
10. **`TestChecking`** (doble nuevo del GUI): junta `FakeReleaseSource`, registro y caché en una carpeta temporal que se borra al terminar el test; lo usan todos los tests que crean un `MainViewModel`. El `FakeReleaseSource` del GUI es una copia del de `core` con `CheckGate` para retener la comprobación.
11. **Tests extra**: `ModStatusTexts_ExeNotFound_IsEmpty`, `UpdateAvailable_IncludesLatestTag`, `Card_ShowsStatusText`, `Card_WhileChecking_ShowsChecking`, `Card_ExeNotFound_HasNoStatusText_EvenWhileChecking`, `Card_IsStatusWarning_OnlyForErrors`, `Initialize_ShowsEachState`, `Initialize_NetworkError_ShowsCheckFailed` e `Initialize_SavesRepoCache`.

**Comprobación manual:** el desarrollador ha usado la app con su repo real: la tarjeta de REPO dice "Mods available" (visto en sus capturas) tras publicar la release como normal (ver el hallazgo de la pre-release en "Dónde retomar").

Commit: `7354684` (el mensaje dice "untested").

## T10: menú de la tarjeta, selector de repo, quitar repo con juegos y "Check for updates"

Archivos nuevos: `ViewModels/RepoPickerViewModel.cs`, `Views/RepoPickerWindow.axaml(.cs)`, `tests/gui/.../RepoPickerTests.cs`. Modificados: `Services/IDialogService.cs`, `Services/AvaloniaDialogService.cs`, `ViewModels/MainViewModel.cs`, `ViewModels/GameCardViewModel.cs`, `ViewModels/RepositoriesViewModel.cs`, `Views/GameCardView.axaml`, `Views/MainWindow.axaml`, `Resources/Strings.*`; tests: `TestDoubles/FakeDialogService.cs` (`PickRepoAsync`, `RepoToPick`, `RepoPicks`), `RepositoriesViewModelTests.cs`, `MainViewModelRepositoriesTests.cs`, `StringsTests.cs` (41 → 47 claves).

- **[Decidido]** Botón "Check for updates" en la cabecera (añadido al plan en la sesión 8).

Decisiones de Claude pendientes de revisar:

1. **Los comandos del menú "⋮" van en la tarjeta** (`GameCardViewModel.ChangeRepoCommand` y `RemoveCommand`, que `MainViewModel` rellena al crearla) en vez de vincularse con `$parent[Window]` como el botón "Remove" de la v1. Motivo: el menú se abre en un popup aparte y esa vinculación puede no encontrar la ventana. Test `Card_CarriesMenuCommands` (escrito después del cambio, no antes).
2. **El selector empieza con el repo actual seleccionado** si está entre las opciones; si no (juego sin repo), no hay nada seleccionado y "OK" está desactivado hasta elegir. Doble clic en un repo equivale a "OK"; Enter es "OK" y Esc cancela.
3. **Elegir el mismo repo que ya tenía no hace nada** (ni guarda).
4. **El aviso "sin repos con paquete" usa el título `InfoTitle`** ("Notice"), no `ErrorTitle`.
5. **Botones del selector**: reutilizan `OkButton` y `CancelButton` (ya existían), sin claves nuevas.
6. **"Check for updates" va a la izquierda de "Manage repositories"**, visible también con la lista vacía, oculto con la carga fallida; desactivado mientras `IsChecking`.
7. **"Change repository…" usa la misma condición que "Remove"** (`CanModify`: desactivado con la carga fallida), también mientras se comprueba. Con el juego "Not found" también se puede cambiar de repo.
8. **`RemoveGame_StillWorksFromCard` no se ha añadido como test aparte**: los 6 tests de `MainViewModelRemoveTests` ya ejecutan `RemoveGameCommand` sobre una tarjeta y siguen pasando sin cambios.
9. **El test `RemoveRepo_ThenClose_ReassignsWhenSingleCandidateLeft`** comprueba el repo de la tarjeta, no su texto: en esa clase de tests el `.exe` no existe y la tarjeta queda en "Not found".
10. **Tests extra**: `ChangeRepo_PassesCurrentRepo`, `ChangeRepo_WhileLoadFailed_CannotExecute`, `PickerViewModel_TitleOptionsAndInitialSelection`, `PickerViewModel_NoCurrent_SelectsNothing` y `Card_CarriesMenuCommands`.

Cambios pedidos por el desarrollador tras revisar T10 (sesión 8):

- **[Decidido]** El aviso de quitar un repo usado por juegos lleva un salto de línea tras la pregunta y los juegos en lista debajo, uno por línea con `• `. En `Strings.resx` los saltos van como `&#10;` (no como saltos reales) para que la conversión de finales de línea de Git en Windows no los cambie a `\r\n`.
- **[Decidido]** "Change repository…" sale desactivado (oscurecido) en la tarjeta de un juego para el que **ningún repo de la lista tiene paquete** (incluye la lista vacía). Primero se hizo solo para la lista vacía; el desarrollador vio que seguía activo en un juego sin repos con paquete y pidió ampliarlo. Se reevalúa cada vez que se rehacen las tarjetas (al cargar, al terminar una comprobación, al cerrar la ventana de repos). **[Decidido]** Se mantiene el aviso "No repository in your list has a package for this game." como red de seguridad, por si el comando se ejecuta igualmente. Tests `ChangeRepo_NoCandidates_IsDisabled`, `ChangeRepo_WithCandidate_IsEnabled`, `ChangeRepo_NoCandidates_IfRunAnyway_ShowsMessageWithoutPicker`, `ChangeRepo_NoReposInList_CannotExecute`, `ChangeRepo_AfterAddingFirstRepo_CanExecute` y `ChangeRepo_AfterRemovingLastRepo_CannotExecute`.
- **[Decidido]** El botón "⋮" va al lado del nombre del juego, no suelto debajo. **[Decisión de Claude]** Aspecto: sin fondo ni borde, a la derecha del nombre; el nombre se centra en el espacio que queda (ya no exactamente en el centro de la tarjeta) y solo él se atenúa con "Not found", no el botón.

**Comprobación manual:** el desarrollador ha usado el menú "⋮" y "Change repository…" en la app (así encontró que seguía activo sin repos con paquete). Queda sin probar el selector con dos repos con paquete para el mismo juego.

Commit: `06a2858`; la ampliación de "Change repository…" desactivado, en `fa687cb` (lista vacía) y `bdc9121` (sin repos con paquete para ese juego).

## Extra step: cuadrícula de juegos adaptable

- **[Decidido]** Añadido antes de T11 a petición del desarrollador. Elegida la "Opción 2" del mockup (canvas "Cuadrícula de juegos adaptable", https://claude.ai/artifact/BzH4LUMTkEJ2efybpgfcU6): 5 tarjetas por fila con la ventana por defecto (800 × 500), 8 a pantalla completa, sin tope de ancho (las tarjetas crecen hasta llenar la fila) y la cabecera nunca más pequeña que a 800 px, más grande al agrandar. Reglas exactas en el plan.
- Contexto: con la v1 cabían 4 por fila a 800 px (tarjetas fijas de 140 px en un `WrapPanel`); la decisión de "4 por fila" no estaba apuntada en ningún documento.

Archivos nuevos: `ViewModels/GridLayout.cs`, `Converters/ScaleConverter.cs`, `tests/gui/.../GridLayoutTests.cs`, `tests/gui/.../ScaleConverterTests.cs`. Modificados: `ViewModels/MainViewModel.cs` (`GridColumns`, `UiScale`, `CardScale`, `UpdateLayout`), `Views/MainWindow.axaml(.cs)`, `Views/GameCardView.axaml`.

Decisiones de Claude pendientes de revisar:

1. **Cómo se escala**: con `LayoutTransformControl` (la cabecera por `UiScale`, cada tarjeta por `CardScale`). Todo crece a la vez y en proporción (textos, icono, "⋮", márgenes internos), en vez de ajustar cada tamaño por separado.
2. **Un solo convertidor, `ScaleConverter`**, en vez de los dos que decía el plan: según la propiedad de destino devuelve la transformación, un margen (`Thickness`) o un número. Así el view model solo expone números. Sus tests se escribieron **después** del código.
3. **`UniformGrid` con `ColumnSpacing`/`RowSpacing`** (12 × `UiScale`) en vez de margen en cada tarjeta. Con menos juegos que columnas, las tarjetas no se estiran a todo el ancho: ocupan sus celdas y el resto queda vacío.
4. **Todas las filas miden lo que la tarjeta más alta** (así funciona `UniformGrid`): si un estado ocupa dos líneas, toda la cuadrícula usa esa altura.
5. **Por encima de 1920 px** se queda en 8 columnas y escala 1,4 en la cabecera; las tarjetas siguen creciendo para llenar el ancho.
6. **El ancho que cuenta es el del área de la ventana** (`SizeChanged`), sin descontar la barra de desplazamiento (en el tema Fluent se superpone y no ocupa sitio).
7. **Las tarjetas ya no tienen 140 px fijos**; los márgenes exteriores (24) y la separación bajo la cabecera (16) también crecen con `UiScale`.

### Borde derecho cortado en la última columna (sesión 8)

- **Síntoma** (capturas del desarrollador en Linux): el borde derecho de la tarjeta de la última columna se difuminaba y se borraba.
- **Descartado:** el espaciado de `UniformGrid`. Prueba aparte (programa mínimo con Avalonia 12.2.0, fuera del proyecto): con 652 px, 4 columnas y 12 de separación coloca las tarjetas exactamente en 0–154, 166–320, 332–486 y 498–652, también con `LayoutTransformControl`.
- **Causa probable:** la última columna llega justo al límite que recorta el `ScrollViewer`, y el borde, dentro de la escala, acababa en posición con decimales: media línea quedaba fuera del recorte.
- **[Decidido]** Holgura y redondeo. Hecho:
  1. **Holgura:** `ItemsControl` con `Margin="2"` dentro del `ScrollViewer`, y `GridLayout.Inset = 2` descontado (a cada lado) del ancho para las columnas. Con ello, a 800 px cada tarjeta mide exactamente 140 px (escala 1). Test `CardScale_CountsTheInsetInsideTheScrollArea` (falló antes del cambio).
  2. **Redondeo** — **[Decisión de Claude]** en vez de ajustar números, el borde de la tarjeta sale de la escala: el `Border` se maqueta a tamaño normal (Avalonia lo coloca en píxeles enteros, así que se ve nítido en todas las columnas) y solo su contenido va dentro del `LayoutTransformControl`. El relleno interior (12) crece con `CardScale`; el radio de las esquinas (8) y el grosor del borde (1) ya no crecen.
- Sin test automático de cómo se ve (no hay pruebas visuales); **[Pendiente]** comprobarlo en la app (ventana estrecha, como en la primera captura).

### Colores propios de la app (sesión 8, tras el Extra step)

- **Fallo encontrado:** el borde de las tarjetas usaba `SystemControlForegroundBaseLowBrush`, un color del tema Fluent clásico que **no existe en `Fluent2Theme`** (el tema de la app). Avalonia no avisa: no dibuja el borde. Venía de la v1. Los botones no fallaban: en Fluent2 son planos, con un borde casi invisible.
- **[Decidido]** Colores como en el mockup y fáciles de ajustar en el futuro.
- Hecho: `Resources/Theme.axaml` (nuevo), incluido desde `App.axaml`, con todos los colores de la app en un solo sitio, en versión oscura (`Dark`, valores del mockup) y clara (`Light`). Claves propias `App…` (`AppBorderBrush`, `AppSecondaryTextBrush`, `AppWarningBrush`, `AppErrorBrush`, y los colores base `AppBorderColor` y `AppSurface…Color`) y sustitución de los colores de los botones de Fluent2 (`ButtonBackground…`, `ButtonBorderBrush…`, `ButtonThemeBorderThickness` = 1). `GameCardView.axaml` ya no lleva colores escritos a mano.
- Test nuevo `ThemeResourcesTests` (escrito antes que `Theme.axaml`): cada `{DynamicResource}` de las vistas está definido en `Theme.axaml`; `Dark` y `Light` tienen las mismas claves; cada clave de Fluent2 sustituida existe en la librería del tema.

Decisiones de Claude pendientes de revisar:

1. **Los botones con borde y fondo del mockup son los de todas las ventanas** (cabecera, repos, selector, avisos), no solo los de la cabecera: es una sola definición para toda la app.
2. **Colores del tema claro** (el mockup solo tenía oscuro): borde `#C9CCD2`, fondo de botón `#F6F7F9` (ratón encima `#ECEEF1`, pulsado `#E2E5E9`), texto secundario `#5F636B`, aviso `#A15C00` (el ámbar del oscuro no se lee sobre blanco), error `#C62828`.
3. **No se cambian los fondos de las ventanas** ni el color del texto principal: siguen siendo los de Fluent2. El mockup usaba un fondo `#1E1F23`, parecido al de Fluent2 oscuro.
4. **Los botones desactivados** siguen con los colores de Fluent2 (`ButtonBackgroundDisabled`, `ButtonBorderBrushDisabled` no se sustituyen).
5. **El "⋮" de la tarjeta** sigue sin fondo ni borde; al pasar el ratón toma el fondo de botón `AppSurfaceHoverColor`.

**Comprobación manual:** el desarrollador la vio funcionar ("Todo bien, parece") y sus capturas muestran ya los bordes de tarjetas y botones de `Theme.axaml`. **[Pendiente]** Confirmar que tras la holgura y el redondeo el borde derecho de la última columna ya se ve entero. Lo que había que mirar: a 800 × 500 deberían verse 5 tarjetas por fila; al agrandar, más columnas y tarjetas más grandes; a pantalla completa, 8 por fila sin huecos y la cabecera más grande. Conviene mirar también que el menú "⋮" sigue abriéndose bien dentro de una tarjeta escalada.

Commit: `fa687cb` (cuadrícula, colores propios, holgura y redondeo).

## T11: validar el zip

Archivos nuevos: `src/core/ModEasyHub.Core/Mods/PackageValidator.cs` (`PackageProblem`, `PackageValidation`, `PackageValidator`), `tests/core/.../Mods/PackageValidatorTests.cs`, `tests/core/.../TestDoubles/ZipBuilder.cs`, `tests/core/.../TestDoubles/TempDir.cs`. Modificado: `ModEasyHub.Core.csproj` (`InternalsVisibleTo` para el proyecto de tests).

- Los tests se escribieron primero y fallaron con `NotImplementedException` (esqueleto); después, implementación y verde.
- El validador solo lee el directorio del zip: no extrae nada ni toca la carpeta del juego.
- Orden de las comprobaciones: `NotAZip` → `UnsafePath` (todas las entradas, carpetas incluidas) → `WrappedInFolder` → `FileNotAllowed` → `MissingBepInExCore` → `TooLarge`. `UncompressedBytes` se rellena siempre, salvo con `NotAZip` (0).
- Se comprobó que `ZipArchive` guarda los nombres con `\` tal cual (el test `BackslashDotDot_IsUnsafe` lo verifica), así que los tests de barras invertidas prueban de verdad la normalización.

Decisiones de Claude pendientes de revisar:

1. **`InternalsVisibleTo`** en `ModEasyHub.Core.csproj`, para que los tests usen el límite inyectable `internal Validate(path, maxUncompressedBytes)`, como pedía el plan. Es el primer `internal` del proyecto core.
2. **`Entry` también se rellena** con `UnsafePath` (la entrada tal como está escrita en el zip) y con `WrappedInFolder` (el nombre de la carpeta envolvente, p. ej. `Mewgenics`). El plan solo lo pedía para `FileNotAllowed`. Sirve para que el mensaje de T15 pueda nombrarla.
3. **Mayúsculas:** `BepInEx/` y la lista blanca distinguen mayúsculas (`bepinex/plugins/...` → `FileNotAllowed`; `WinHttp.dll` → `FileNotAllowed`). Motivo: en Linux crearía una segunda carpeta junto a la de verdad. Si algún autor real lo hace, se puede relajar.
4. **`BepInEx/core/` debe tener al menos un archivo**: una carpeta `core/` vacía cuenta como `MissingBepInExCore`.
5. **Ruta absoluta** = empieza por `/` (incluye `\\servidor\...` una vez normalizado) o por letra de unidad y `:` (`C:x`, `C:/x`). No se rechazan otros `:` dentro del nombre (flujos alternativos de NTFS, `a:b`): al extraer en T12 .NET fallaría con un error de disco, no escribiría fuera.
6. **Carpeta envolvente**: solo se detecta si **todas** las entradas cuelgan de la misma carpeta y dentro hay `BepInEx/`. Una carpeta sin `BepInEx/` dentro (`Stuff/plugins/A.dll`) da `FileNotAllowed`.
7. **Entradas de carpeta fuera de `BepInEx/`** (p. ej. `docs/` vacía): se aceptan, porque el plan dice que solo se comprueban por seguridad. T12 solo extrae `BepInEx/**` y los archivos de raíz, así que no llegan al juego.
8. **El tamaño se toma de lo que declara el zip** (`Length`). Un zip manipulado podría declarar menos de lo que ocupa al descomprimir. **[Resuelto en T12]** Comprobado con un zip manipulado (declara 100 bytes, contiene 100 000): `ExtractToFile` escribe 100 y se para, sin error. Lo escrito nunca pasa de lo validado.
9. **Un archivo que no existe** no da `NotAZip`: lanza `FileNotFoundException` (en T14 el zip siempre existe porque se acaba de descargar).
10. **Tests extra** además de los del plan: todos los archivos de la lista blanca aceptados, entrada de carpeta con `..`, `AbsolutePath` con 5 variantes (`[Theory]`), carpeta envolvente con `\`, carpeta sin `BepInEx/` dentro, archivo en otra carpeta de raíz (`Mewgenics_Data/...`), `core/` vacía, archivo vacío como `NotAZip`, tamaño justo en el límite y el valor de `MaxUncompressedBytes`.

**Comprobación:** `dotnet test --filter PackageValidatorTests` → 24 correctos. No hay nada que ver en la app hasta T15.

## T12: montar el `BepInEx/` final

Archivos nuevos: `src/core/ModEasyHub.Core/Mods/PackageStager.cs` (`StagedPackage`, `PackageStager`), `tests/core/.../Mods/PackageStagerTests.cs`.

- Los tests se escribieron primero y fallaron (14 con `NotImplementedException`); después, implementación y verde. El test de escape (`Stage_UnsafeEntry_...`) se añadió después de la protección, así que se comprobó quitándola un momento: sin ella falla ("No exception was thrown") y con ella pasa.
- `Stage(zip, juego)`: borra un `.modeasy-staging` anterior; crea `.modeasy-staging/` (oculta en Windows), `BepInEx/` y `root/`; extrae `BepInEx/**` y los archivos de la lista blanca (a `root/`); ignora el resto; copia encima cada archivo de `<juego>/BepInEx/config/**` (el del jugador gana, huérfanos incluidos, también en subcarpetas).
- Lo único que crea en la carpeta del juego es `.modeasy-staging` (test `Stage_OnlyCreatesStagingFolderInGame`); el resto queda idéntico (test `Stage_GameFolderUnchanged`, por contenido).
- **Zip que declara menos de lo que ocupa:** probado con un zip manipulado; .NET escribe solo lo declarado (ver T11, decisión 8).

Decisiones de Claude pendientes de revisar:

1. **Protección extra contra rutas que escapan** (`SafeCombine`): aunque el zip ya pasó por `PackageValidator`, si una entrada fuera a quedar fuera de `.modeasy-staging/BepInEx` lanza `InvalidOperationException` (no `IOException`, para que T14 no lo confunda con "archivos en uso"). Lo que ya se hubiera extraído queda en `.modeasy-staging`, que se borra en el siguiente intento.
2. **`root/` se crea siempre**, aunque el zip no traiga archivos de raíz (`RootFiles` vacío). Así T13 no tiene que comprobar si existe.
3. **Entradas de carpeta del zip** dentro de `BepInEx/` se crean como carpetas vacías (p. ej. `BepInEx/patchers/` vacía).
4. **Entradas repetidas** (mismo nombre tras normalizar `\`): gana la última; `RootFiles` no repite nombres.
5. **Si falla a mitad** (disco lleno, permisos), el staging se queda a medias y la excepción sale tal cual. No se limpia aquí: lo borra el siguiente `Stage` o la recuperación de T16.
6. **Fechas de modificación:** las de los archivos del zip son las que guarda el zip (`ExtractToFile`); los configs del jugador se copian con `File.Copy`.
7. **Ocultar la carpeta en Windows** no tiene test (los tests corren en Linux). **[Pendiente]** Comprobarlo en Windows.
8. **Tests extra** además de los del plan: rutas devueltas, sin archivos de raíz, nombres con `\`, carpeta vacía del zip, staging anterior borrado, solo se crea `.modeasy-staging` y entrada que escapa.

**Comprobación:** `dotnet test --filter PackageStagerTests` → 15 correctos. No hay nada que ver en la app hasta T15.

## T13: cambio con diario y deshacer

Archivos nuevos: `src/core/ModEasyHub.Core/Mods/InstallJournal.cs` (`InstallStep`, `InstallJournal`), `src/core/ModEasyHub.Core/Mods/PackageInstaller.cs` (`InstallError`, `PackageInstaller`), `tests/core/.../Mods/PackageInstallerTests.cs`, `tests/core/.../TestDoubles/FolderSnapshot.cs`.

- Los tests se escribieron primero y fallaron (17 con `NotImplementedException`); después, implementación y verde.
- Pasos tal como en el plan. El gancho `beforeStep(X)` se llama antes de trabajar hacia el paso X; el diario guarda siempre el **último paso terminado** (test `Install_JournalRecordsLastCompletedStepBeforeEachStep`).
- **Fallos a mitad de un paso:** el gancho solo simula fallos entre pasos. Se añadieron dos tests con un fallo real a mitad de copiar los archivos de raíz (se borra del staging el segundo archivo): `Install_FailsMidRootCopy_GameIdenticalToStart` e `Install_FirstInstall_FailsMidRootCopy_CreatedRootFilesDeleted`. Se comprobó quitando un momento la restauración de los archivos de raíz y, aparte, el borrado de los creados: cada test falla sin su parte y pasa con ella. Los tests del gancho no detectan esos fallos.
- "Juego idéntico al empezar" se comprueba con `FolderSnapshot` (rutas y contenido) tomada **antes** del staging: tras un fallo tampoco quedan `.modeasy-staging` ni `.modeasy-backup`.

Decisiones de Claude pendientes de revisar:

1. **Deshacer `BepInEx/` según lo que hay en disco**, no solo según el paso del diario: si existe `.modeasy-backup/BepInEx`, lo que haya en `BepInEx/` es el nuevo (se borra y se devuelve el viejo); en una primera instalación, si `BepInEx/` existe y el del staging ya no, se borra. Así también vale para T16 cuando la app se cierra entre un `Move` y la escritura del diario.
2. **Los archivos de raíz solo se restauran si el diario llegó a `NewPlaced`**, porque hasta el paso 5 no se tocan. Así nunca se restaura una copia que pudo quedar a medias en el paso 2.
3. **Si deshacer también falla**, se conservan `.modeasy-backup` (con el diario) y `.modeasy-staging` para que T16 lo intente al abrir, y se devuelve el error original.
4. **`IOException` → `FilesInUse`** incluye cualquier error de disco (archivo que falta, disco lleno…), como decía el plan. El mensaje de T15 debería ser genérico ("algunos archivos están en uso o no se pudieron escribir").
5. **`InstallJournal.Save` y `TryLoad` son públicos**: `TryLoad` devuelve null si falta, está dañado o le faltan campos. T16 lo usará. JSON en camelCase y pasos como texto (`"step": "OldMoved"`), igual que los otros archivos de la app.
6. **El diario se guarda en el paso `Swapped`** aunque justo después se borre la copia: si la app se cierra entre medias, T16 sabe que tiene que completar la instalación.
7. **`.modeasy-backup` oculta en Windows** sin test (igual que el staging en T12). **[Pendiente]** Comprobarlo en Windows, junto con el caso real de juego abierto (`FilesInUse`).
8. **Tests extra** además de los del plan: primera instalación correcta, excepción inesperada → `Failed`, contenido del diario (paquete y listas de raíz), el `BepInEx/` viejo en la copia hasta el final, `TryLoad` con diario ausente o dañado, y los dos de fallo a mitad de copia. `FolderSnapshot` es un helper nuevo; los tests de T12 siguen con su copia propia (no se tocaron).

**Comprobación:** `dotnet test --filter PackageInstallerTests` → 19 correctos. No hay nada que ver en la app hasta T15.

## T14: orquestador de la actualización

Archivos nuevos: `src/core/ModEasyHub.Core/Mods/ModUpdater.cs` (`UpdatePhase`, `UpdateProgress`, `UpdateError`, `UpdateResult`, `ModUpdater`), `tests/core/.../Mods/ModUpdaterTests.cs`. Modificados: `Storage/AppDataPaths.cs` (`GetDownloadsDirectory()` → `<datos>/downloads`), `tests/core/.../TestDoubles/FakeReleaseSource.cs` (descargas: `Downloads`, `FailDownloadAfterBytes`, `DownloadGate`, `DownloadStarted`, `DownloadCalls`), `tests/core/.../Storage/AppDataPathsTests.cs`.

- Los tests se escribieron primero y fallaron (20 con `NotImplementedException`); después, implementación y verde.
- Orden: una a la vez (`SemaphoreSlim`, sin esperar) → exe → repo → registro/`Match` → descarga a `<descargas>/<id del juego>.zip` → (sin token) `Installing` → validar → espacio → staging → instalar → `MarkInstalled`. El zip se borra siempre.
- Tests de juego intacto con `FolderSnapshot` (cancelar, red caída, paquete inválido, sin espacio, sin permisos).

Decisiones de Claude pendientes de revisar:

1. **Validar, montar e instalar corren en otro hilo** (`Task.Run`), para no congelar la ventana con zips grandes. La descarga y los avisos de progreso de la descarga se quedan en el hilo que llama.
2. **Juego que no está en la lista → `ExeNotFound`** (no hay un valor propio en el enum del plan).
3. **Repo asignado sin nada en el registro** (nunca se comprobó o la última comprobación dijo que no tiene releases) → `NoPackage`.
4. **Si no se puede leer el espacio libre, se sigue adelante**: es solo una comprobación de seguridad. El espacio se mira en la carpeta del juego (`DriveInfo`; en Linux funciona con cualquier ruta, test `DefaultFreeSpace_RealFolder_Positive`).
5. **Cualquier fallo de la descarga que no sea cancelar → `DownloadFailed`**, también si no se puede crear la carpeta de descargas o escribir el zip.
6. **Errores al montar** (T12): `UnauthorizedAccessException` → `PermissionDenied`, `IOException` → `FilesInUse`, cualquier otro (incluida la ruta que escapa) → `InstallFailed`; se intenta borrar `.modeasy-staging`.
7. **El progreso de `Installing`** se informa una vez, con `Bytes = TotalBytes =` tamaño del zip (la barra pasa a indeterminada en el GUI).
8. **`SaveFailed` lleva `Installed`**: los archivos ya están; el GUI lo dice así.
9. **Tests extra**: juego que no está en la lista, repo sin registro, espacio justo suficiente, se puede repetir tras terminar, `FilesInUse`, `SaveFailed`, espacio libre real.

## T15: botón, progreso y cancelar

Archivos nuevos: `src/gui/.../ViewModels/UpdateErrorMessages.cs`, `tests/gui/.../MainViewModelUpdateTests.cs`, `tests/gui/.../TestDoubles/ZipBuilder.cs` y `TempDir.cs` (copias de las de core). Modificados: `App.axaml.cs` (crea `ModUpdater`), `ViewModels/MainViewModel.cs`, `ViewModels/GameCardViewModel.cs` (ahora `ObservableObject`), `Views/GameCardView.axaml`, `Resources/Strings.resx` y `Strings.cs` (25 claves nuevas: 47 → 72), `tests/gui/.../StringsTests.cs` (recuento), `tests/gui/.../TestDoubles/FakeReleaseSource.cs` (descargas, igual que en core) y `TestChecking.cs` (crea el `ModUpdater` con descargas en su carpeta temporal).

- Los tests se escribieron primero y fallaron (24: los 23 nuevos y el recuento de textos); después, implementación y verde.
- Tarjeta: botón "Install mods" / "Update mods"; al pulsarlo, barra con "Downloading… N%" y "Cancel", luego "Installing…" con barra indeterminada; al terminar, aviso "Done — Mods for X are now at vY." o el mensaje del error; cancelar no avisa. Las tarjetas se rehacen siempre al terminar.
- Mientras hay una actualización (`IsBusy`): desactivados actualizar en todas las tarjetas, Add game, Remove, Change repository, Manage repositories y Reload. `Refresh()` durante la actualización reutiliza la tarjeta (test `Update_RefreshDuringUpdate_KeepsTheSameCard`).

Textos (inglés, una frase con la causa y qué hacer). Por `UpdateError`: UpdateInProgress "Another update is already running. Wait for it to finish and try again." · ExeNotFound "The game's executable can't be found. Check that the game is still installed." · NoRepo "This game has no repository. Choose one with ⋮ → Change repository…" · NoPackage "The repository's latest release has no package for this game. Check for updates and try again." · AmbiguousPackage "The latest release has more than one package for this game. Ask the author to keep only one." · DownloadFailed "The package couldn't be downloaded. Check your connection and try again." · Cancelled "The update was cancelled. Nothing was changed." (no se muestra) · InvalidPackage sin detalle "The package isn't valid, so nothing was changed. Ask the author to fix it." · NotEnoughSpace "There isn't enough free space on the game's drive. Free some space and try again." · FilesInUse "Some files are in use. Close the game and try again." (del plan) · PermissionDenied "The app isn't allowed to change the game folder. Check the folder's permissions and try again." · InstallFailed "The mods couldn't be installed. The game was left as it was. Try again." · SaveFailed "The mods were installed, but the list of games couldn't be saved. It will be saved with your next change." Por `PackageProblem`: NotAZip "The downloaded package isn't a valid zip file. Ask the author to check the release." · UnsafePath "The package contains an unsafe path, so it was rejected: {0}" · WrappedInFolder (del plan) · FileNotAllowed (del plan, con la ruta) · MissingBepInExCore "The package doesn't include BepInEx/core, so it isn't a complete BepInEx. Ask the author to add it." · TooLarge "The package is larger than 2 GB once unpacked, so it was rejected."

Decisiones de Claude pendientes de revisar:

1. **El botón se ve si hay paquete** (Not installed, Update available y Up to date) y está desactivado en "Up to date" (no se puede reinstalar, como decía el plan). En el resto de estados (sin repo, sin paquete, elegir repo, fallo de comprobación, ambiguo, "Not found") no se ve.
2. **"Check for updates" no se bloquea** durante una actualización (el plan no lo lista entre lo que modifica). La descarga usa la release que tenía al empezar.
3. **"Cancel" solo se ve mientras se descarga**; instalando, no hay botón (la instalación nunca se corta).
4. **`CancelUpdateCommand` sin parámetro** (solo hay una actualización a la vez); la tarjeta lo lleva como `UpdateCommand`, igual que los comandos del menú "⋮".
5. **El progreso llega con `Progress<T>`**, que lo pasa al hilo de la interfaz. En los tests no hay hilo de interfaz y los avisos llegan un poco después: el test de progreso espera (hasta 5 s) a que la barra se mueva.
6. **`[Theory]` de errores del plan (`Update_Error_ShowsMappedMessage`)**: en vez de provocar cada error de punta a punta en el GUI, se prueba que cada `UpdateError` y cada `PackageProblem` tiene texto propio y distinto, más dos casos completos en el GUI (descarga fallida y paquete inválido con la ruta en el mensaje).
7. **`SaveFailed` se muestra como error** ("Something went wrong") aunque los mods queden instalados; la tarjeta puede decir "Mods available" hasta que se guarde.
8. **La línea de estado se oculta mientras se actualiza** (su sitio lo ocupa el progreso).
9. **Mensaje de éxito con el título "Done"** (clave `UpdateDoneTitle`), con un solo botón OK, como el resto de avisos.

**Comprobación manual (Paso 5 del plan), [Pendiente]:** prepara una carpeta de juego de prueba (una carpeta con cualquier `.exe` renombrado a `Mewgenics.exe`, o una copia del juego) y publica en tu repo una release con `Mewgenics.zip` (contenido: `BepInEx/` con `core/` y, si quieres, `winhttp.dll` y `doorstop_config.ini` en la raíz, sin carpeta envolvente). `dotnet run --project src/gui/ModEasyHub.Gui` → la tarjeta dice "Mods available" con el botón "Install mods" → al pulsarlo, barra de descarga, "Installing…" y aviso "Mods for Mewgenics are now at vX."; la tarjeta queda "Up to date (vX)" con "Update mods" desactivado. La carpeta tiene tu `BepInEx/`; si antes había un `BepInEx/config/*.cfg` modificado, sigue igual. Publica otra release: al reabrir o con "Check for updates", "Update available (vY)" y "Update mods" activo. Mirar también: "Cancel" durante una descarga grande; que mientras se actualiza los botones de cabecera y el menú "⋮" están desactivados; cómo se ve la barra en una tarjeta escalada.

## T16: recuperación al abrir

Archivos nuevos: `tests/core/.../Mods/PackageInstallerRecoveryTests.cs`, `tests/gui/.../MainViewModelRecoveryTests.cs`. Modificados: `Mods/PackageInstaller.cs` (`RecoveryKind`, `RecoveryOutcome`, `Recover`, interruptor `SkipRollback` interno para tests, no instalar con una copia pendiente), `Mods/ModUpdater.cs` (`RecoverAll` y recuperar antes de preparar el paquete), `ViewModels/MainViewModel.cs` (`InitializeAsync`: cargar → recuperar → un aviso → comprobar), `Resources/Strings.resx` y `Strings.cs` (3 claves: 72 → 75), `tests/gui/.../StringsTests.cs` (recuento), `tests/core/.../Mods/ModUpdaterTests.cs` (7 tests nuevos).

- Los tests se escribieron primero y fallaron (no compilaban: faltaban `Recover`, `RecoveryKind`, `RecoverAll` y los textos). Después, implementación y verde.
- `Recover(carpeta)`: carpeta inexistente → `Nothing`; solo `.modeasy-staging` → se borra → `Nothing`; diario en `Swapped` → borra temporales → `Completed(paquete)`; diario en otro paso → deshace con el mismo código que T13 → `RolledBack`; diario ilegible con `.modeasy-backup/BepInEx` → devuelve ese `BepInEx/` y los archivos de raíz copiados → `RolledBack`; cualquier fallo de disco → `Failed` sin borrar nada más.
- `RecoverAll()` recorre los juegos, marca como instalado el paquete de los `Completed` y devuelve solo los que no son `Nothing`.
- Al abrir (y con Reload): un único aviso "Notice" con una línea por juego, antes de la comprobación de repos.
- Tests: rollback tras cada paso anterior a `Swapped` (con BepInEx previo y en primera instalación), caída a mitad de la copia de raíz, `Swapped` → `Completed`, diario corrupto, carpeta de copia sin diario ni BepInEx, carpeta inexistente, fallo de disco → `Failed` con la copia intacta, `Install` con copia pendiente; `RecoverAll` (nada, completado, deshecho, carpeta inexistente); actualización con restos (se recuperan y se instala; si no se pueden recuperar → `InstallFailed`; si estaba completado y la nueva falla, el paquete anterior queda marcado); GUI (un aviso antes de comprobar, aviso de fallo, sin restos no hay aviso).

Decisiones de Claude pendientes de revisar:

1. **[Decisión de Claude] `Install` no llama a `Recover`, a diferencia del plan.** Cuando se llama a `Install`, `PackageStager.Stage` ya ha creado `.modeasy-staging` con el paquete nuevo, y `Recover` la borraría (caso "solo staging"); además, el deshacer usa la carpeta de staging para saber si el `BepInEx/` nuevo ya se movió, y la recién preparada falsearía ese dato. Por eso: `ModUpdater` llama a `Recover` **antes** de `Stage` (si da `Failed` → `InstallFailed`; si da `Completed`, marca ese paquete), e `Install` se niega (`InstallError.Failed`, sin tocar nada) si encuentra una `.modeasy-backup` pendiente. El efecto que pedía el plan (nunca instalar encima de restos) se mantiene.
2. **[Decisión de Claude] Diario ilegible y sin `.modeasy-backup/BepInEx`** (el plan no lo cubre): se borran los temporales y se devuelve `Nothing`, sin aviso. Como el diario se escribe de forma atómica, solo pasa si la app se cerró antes de escribirlo por primera vez (no se había tocado nada) o si alguien editó el archivo. Con diario ilegible, los archivos de raíz que la instalación hubiera creado no se pueden saber y se quedan.
3. **[Decisión de Claude] La recuperación al abrir es síncrona** (como `library.Load()`). Con `Task.Run` la comprobación de repos empezaba más tarde y fallaban dos tests existentes que esperan ver "Checking…" nada más llamar a `InitializeAsync`. Sin restos solo mira si existen dos carpetas por juego; con restos, mueve carpetas dentro del mismo disco.
4. **[Decisión de Claude] `RecoverAll` no hace nada si hay una actualización en curso** (usa el mismo semáforo que `UpdateAsync`, sin esperar). Así un Reload durante una actualización no deshace la instalación que está en marcha.
5. **[Decisión de Claude] El aviso usa el título "Notice"** (`InfoTitle`, como el de `games.json` corrupto), con los textos del plan tal cual.
6. **[Decisión de Claude] Si al marcar el paquete de un `Completed` falla el guardado**, se queda en memoria y se guardará con el siguiente cambio (igual que el resto de la biblioteca); el aviso dice igualmente que se completó.

**Comprobación manual (Paso 5 del plan), [Pendiente]:** con la app cerrada, en la carpeta del juego de prueba (que ya tenga `BepInEx/`), crea `.modeasy-backup/`, mueve dentro `BepInEx` (queda `.modeasy-backup/BepInEx`) y crea `.modeasy-backup/journal.json` con:

```json
{
  "step": "OldMoved",
  "package": { "releaseId": 1, "tag": "v-test", "digest": null },
  "rootFilesReplaced": [],
  "rootFilesCreated": [],
  "hadBepInEx": true
}
```

Al abrir la app: aviso "An update of <juego> was interrupted. The game was restored to how it was.", `BepInEx/` vuelve a su sitio y `.modeasy-backup/` desaparece. Variante: con `"step": "Swapped"` (y `BepInEx/` en su sitio), el aviso dice "…has been completed." y la tarjeta pasa a "Up to date (v-test)" o "Update available", según la release del repo.

## T17: formato para autores y comprobación manual

Archivos modificados: `README.md` (sección "Usage" con "Installing and updating mods" y "Running from source"; sección nueva "Mod package format (for mod authors)", en inglés, enlazada desde el índice), `docs/version2-progress.md` (esta sección).

- **[Decidido]** **El formato va como sección del README, no en `docs/package-format.md`** como decía el plan: `docs/` está en `.gitignore` (`docs/*`), así que ese archivo no se subiría y el enlace no funcionaría en GitHub. El desarrollador eligió meterlo en el README.
- Contenido: releases (solo la última; las pre-releases y borradores no cuentan; una release nueva con todos los zips cada vez; la etiqueta es la versión; zip idéntico no se vuelve a descargar), nombre del zip (`<exe sin extensión>`, espacios → `_`, sin distinguir mayúsculas; ejemplos y aviso de los espacios y de los duplicados), contenido (árbol de ejemplo, `BepInEx/core/` obligatorio, lista blanca de raíz exacta, rutas peligrosas, 2 GiB), tabla de qué se conserva y qué se borra al actualizar (la regla de instalación de la spec) y la consecuencia de los configs.

Decisiones de Claude pendientes de revisar:

1. **[Decisión de Claude] "Usage" se divide en dos subsecciones**: "Installing and updating mods" (4 pasos para el jugador, aviso de qué se conserva y de la recuperación al abrir) y "Running from source" (los comandos `dotnet` que ya había, sin cambios).
2. **[Decisión de Claude] Se avisa a los autores de que las pre-releases no cuentan**, aunque la decisión sobre aceptarlas sigue pendiente (ver "Dónde retomar"); si se cambia, hay que actualizar esa línea.
3. **[Decisión de Claude] Límite escrito como "2 GiB"** (el valor exacto del código, 2 × 1024³ bytes); el aviso al jugador dice "2 GB".

### Checklist manual de la v2 [Pendiente]

A probar en **Linux y Windows** con `dotnet run --project src/gui/ModEasyHub.Gui`, un juego de prueba (una carpeta con un `.exe` renombrado a `Mewgenics.exe`, o una copia del juego) y un repo tuyo con una release que traiga `Mewgenics.zip` válido (ver el formato en el README). Marca cada casilla al comprobarla.

| # | Qué hacer | Qué debe pasar | Linux | Windows |
|---|-----------|----------------|-------|---------|
| 1 | "Manage repositories" → pegar el enlace del repo | Aparece en la lista; al cerrar y reabrir la app sigue ahí | [ ] | [ ] |
| 2 | Pegar un enlace que no es de GitHub, y luego el mismo repo otra vez (con otras mayúsculas o `.git`) | Aviso "That isn't a GitHub repository link…" / "That repository is already in the list." | [ ] | [ ] |
| 3 | Quitar un repo que no usa ningún juego, y otro que sí | El primero pide confirmación simple; el segundo nombra los juegos afectados | [ ] | [ ] |
| 4 | Un juego sin repo y un único repo con su zip | Se asigna solo; la tarjeta dice "Mods available" | [ ] | [ ] |
| 5 | Dos repos con el zip del mismo juego (vale un fork) | "Several repositories: choose one"; "⋮ → Change repository…" ofrece solo esos dos | [ ] | [ ] |
| 6 | "Install mods" | Barra "Downloading… N%", luego "Installing…", aviso "Mods for Mewgenics are now at vX."; tarjeta "Up to date (vX)"; la carpeta tiene el `BepInEx/` y los archivos de raíz del zip; no quedan `.modeasy-staging` ni `.modeasy-backup` | [ ] | [ ] |
| 7 | Cambiar un ajuste en `BepInEx/config/*.cfg`, publicar otra release y "Update mods" | "Update available (vY)" → tras actualizar, el `.cfg` conserva tu cambio | [ ] | [ ] |
| 8 | Poner un `.dll` propio en `BepInEx/plugins/` y actualizar | Ese `.dll` desaparece (el zip no lo trae) | [ ] | [ ] |
| 9 | Publicar una release nueva con el **mismo** `Mewgenics.zip` y "Check for updates" | Pasa a "Up to date (vNueva)" sin descargar nada | [ ] | [ ] |
| 10 | Sin red: abrir la app o "Check for updates" | "Couldn't check for updates" en ámbar; nada falla | [ ] | [ ] |
| 11 | Con un zip grande, "Cancel" durante la descarga | Sin aviso; la tarjeta vuelve a su estado; el juego no cambia | [ ] | [ ] |
| 12 | Solo Windows: con el juego abierto, "Update mods" | Aviso "Some files are in use. Close the game and try again."; el juego queda igual | — | [ ] |
| 13 | Publicar un zip con una carpeta alrededor de `BepInEx/` e instalar | Aviso "The package has an extra folder around BepInEx…"; el juego no cambia | [ ] | [ ] |
| 14 | Cierre a mitad (simulado, ver "T16": `journal.json` con `"step": "OldMoved"`) y abrir la app | Aviso "…was restored to how it was."; `BepInEx/` vuelve a su sitio | [ ] | [ ] |
| 15 | Solo Windows: durante una instalación lenta, mirar la carpeta del juego | `.modeasy-staging` y `.modeasy-backup` aparecen ocultas | — | [ ] |
| 16 | Mientras se actualiza | Add game, Remove, "⋮", Manage repositories, Reload y los otros botones de actualizar, desactivados | [ ] | [ ] |

## Cómo comprobarlo (T3 a T10)

- **Tests:** `dotnet test` → 211 correctos. Por tarea: `--filter GameLibraryRepoTests` (T3), `--filter "RepositoriesViewModelTests|MainViewModelRepositoriesTests"` (T4, en el proyecto del GUI), `--filter GitHubReleaseSourceTests` (T5), `--filter "RepoRegistryTests|JsonRepoCacheStoreTests"` (T6).
- **App (T3 y T4):** `dotnet run --project src/gui/ModEasyHub.Gui` → "Manage repositories": añadir un repo; enlace no válido y repetido (con otras mayúsculas o `.git`) muestran aviso sobre la ventana de repos; cerrar y reabrir la app, el repo sigue; la lista `"repos"` aparece en `games.json` (`~/.config/EpsilonModEasyHub/` en Linux, `%APPDATA%\EpsilonModEasyHub\` en Windows); "Remove" pide confirmación.
- **GitHub real (T5), opcional:** `curl -i -H "Accept: application/vnd.github+json" -H "X-GitHub-Api-Version: 2022-11-28" https://api.github.com/repos/<usuario>/<repo>/releases/latest` → cabecera `etag` y JSON con `id`, `tag_name`, `assets[].name|size|browser_download_url|digest`. Con `-H 'If-None-Match: <etag>'` → 304. La app no lo usa hasta T9.
- **Caché (T6):** desde T9, `repos-cache.json` se crea en la carpeta de datos al abrir la app.
- **App (T9):** `dotnet run --project src/gui/ModEasyHub.Gui` con tu repo en la lista (con una release que tenga `Mewgenics.zip`) y Mewgenics añadido: la tarjeta dice "Checking…" y luego "Mods available". Un juego sin zip en ningún repo dice "No repository with mods". Sin red (o con un repo asignado que no responde) dice "Couldn't check for updates" en ámbar. Al añadir un repo en "Manage repositories", las tarjetas se actualizan sin cerrar la ventana.
- **App (T10):** con dos repos que tengan el zip del mismo juego (puede ser un fork de prueba), la tarjeta de un juego sin repo dice "Several repositories: choose one"; "⋮ → Change repository…" solo ofrece esos dos y al elegir uno pasa a "Mods available". "⋮ → Remove" sigue quitando el juego. Quitar un repo que usa algún juego pide confirmación nombrándolo; al cerrar la ventana, si queda un único repo con paquete, se le asigna. "Check for updates" vuelve a comprobar y se desactiva mientras tanto.

## Dónde retomar

- **R4 cerrada (T11 a T15 commiteadas).** Queda la comprobación manual de T15 en la app (ver "T15").
- **T16 commiteada** (`de571a6`). **T17 hecha (sesión 10), pendiente de revisión y commit** (mensaje del plan: `Document package format and v2 manual checklist`). Con ella se acaban las tareas del plan de la v2.
- **Siguiente:** pasar el "Checklist manual de la v2" (sección "T17") en Linux y Windows, y revisar las decisiones de Claude de T1 a T17.
- Commits de la v2: `cfb10b8` (T1 + T2), `90ad013` (T3 + T4), `e486b09` (T5), `899f5f7` (T6), `55dc6d9` (T7), `b73b583` (T8), `7354684` (T9), `06a2858` (T10), `fa687cb` (Extra step: cuadrícula, colores propios, holgura y redondeo; "Change repository…" desactivado con la lista vacía), `bdc9121` ("Change repository…" desactivado sin repos con paquete para ese juego), `30dabc0` (T11), `20fbb51` (T12), `03ecf79` (T13 + arreglo de las advertencias de `JsonRepoCacheStore`), `6eb6188` (T14), `9d6028d` (T15), `de571a6` (T16). `docs/` está en `.gitignore`, así que estos documentos solo viven en local.
- **Pre-release (hallazgo de la sesión 8):** un repo cuya única release es una pre-release no se encuentra (`GET /releases/latest` responde 404 con pre-releases y borradores). **[Hecho]** El desarrollador publicó `v0.1-test` como release normal (opción 1, sin cambios en la app): la caché ya la tiene con `REPO.zip`. **[Pendiente]** Decidir si más adelante se quiere aceptar pre-releases (opción 2: `GET /releases?per_page=1`, cambiando la spec; opción 3: por repo). Relacionado y sin resolver: que un repo no tenga releases no se ve en ninguna parte si ningún juego lo tiene asignado.

### Pendientes
- **[Pendiente]** Checklist manual de la v2 en Linux y Windows (sección "T17"); incluye las comprobaciones manuales de T4, T10, T15 y T16.
- **[Pendiente]** Revisión de T17.
- **[Pendiente]** Comprobación manual de T15 en la app (instalar, actualizar, cancelar), ver "T15" más arriba.
- **[Pendiente]** Confirmar en la app que el borde derecho de la última columna se ve entero (ventana estrecha).
- **[Pendiente]** Probar el selector de repo con dos repos con paquete para el mismo juego (T10, Paso 5).
- **[Pendiente]** Comprobación manual de T4 en la app ("Manage repositories": enlace no válido o repetido, persistencia al reabrir).
- **[Pendiente]** Revisión de las "Decisiones de Claude" de T1 a T17 y del Extra step.
- Pendiente de decidir: si se añaden tests para los casos extra de "corrupto" de T2 (decisión de Claude n.º 1).
- Pendiente de la v1 de iconos: revisión final del código por un revisor nuevo y comprobación en Windows (ver `icons-progress1.md`).
