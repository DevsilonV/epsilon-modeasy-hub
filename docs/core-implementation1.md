# Core v1 Implementation Plan

> **Para quien ejecute el plan:** usar superpowers:subagent-driven-development (recomendado) o superpowers:executing-plans, tarea a tarea. Los pasos usan casillas `- [ ]`. **La IA no hace commits ni push** (norma del proyecto): al final de cada tarea hay un punto de revisión para el desarrollador.

**Objetivo:** biblioteca `core` que guarda y gestiona la lista de juegos (añadir `.exe`, quitar, estado "no encontrado", persistencia y recuperación de archivo corrupto).

**Arquitectura:** biblioteca de clases C# sin dependencias de interfaz. `GameLibrary` orquesta la lógica; el almacenamiento (`IGamesStore`) y la comprobación de archivos (`IFileSystem`) van detrás de interfaces para poder sustituirlas en los tests. Los errores se devuelven como códigos (`GameLibraryError`), nunca como texto.

**Tech Stack:** .NET 10 (`net10.0`), C#, `System.Text.Json`, xUnit.

**Spec:** [core-version1.md](core-version1.md). Documento hermano: [gui-version1.md](gui-version1.md) (su plan: [gui-implementation1.md](gui-implementation1.md)). Contexto: [idea_inicial.md](idea_inicial.md).

## Global Constraints

- Solo `.exe` en Windows y en Linux. Mac fuera.
- `core` no muestra mensajes: devuelve resultados y códigos de error.
- `core` nunca escribe, crea ni borra nada dentro de la carpeta de un juego. Quitar un juego solo borra la entrada de la lista.
- Archivo de configuración corrupto: nunca se borra ni se sobrescribe; se renombra a una copia `.bak`, la lista arranca vacía y se avisa.
- Formato JSON con número de versión de esquema (`schemaVersion`).
- Sin dependencias de interfaz ni de IA. Un solo namespace raíz: `ModEasyHub.Core`.
- Prerrequisito: SDK de .NET 10 instalado (`dotnet --version` debe empezar por `10.`). No instalado a fecha de 2026-11-18.

## Review Focus

Entradas o condiciones que la spec implica y que ninguna tarea de camino feliz cubre. Cada una tiene su test en la tarea indicada:

1. Ruta vacía o solo espacios al añadir → `NotExeFile`, sin excepción (Tarea 6).
2. Misma ruta escrita de forma distinta (`..`, mayúsculas en Windows) → se detecta como duplicado (Tarea 6).
3. JSON válido pero con forma incorrecta (`null`, `[]`, sin `games`, entrada sin nombre o ruta) → se trata como corrupto (Tarea 3).
4. `schemaVersion` mayor que el conocido → se trata como corrupto y no se sobrescribe sin copia (Tarea 3).
5. Fallo al guardar (carpeta sin permisos) → la lista en memoria no se pierde y se devuelve `SaveFailed` (Tarea 8).

## Estructura de archivos

```
epsilon-modeasy-hub.sln                                  (raíz del repo)
src/core/ModEasyHub.Core/
  ModEasyHub.Core.csproj
  Games/Game.cs                  modelo Game + FromExePath
  Games/GameItem.cs              GameItem + GameStatus
  Games/GameLibraryError.cs      enum de errores
  Games/OperationResult.cs       resultado de Add/Remove
  Games/GameLibrary.cs           lógica: Load, GetGames, Add, Remove
  IO/IFileSystem.cs              FileExists
  IO/PhysicalFileSystem.cs       implementación real
  Storage/IGamesStore.cs         interfaz + StoreLoadResult + GamesStoreException
  Storage/JsonGamesStore.cs      persistencia JSON + recuperación de corrupción
  Storage/AppDataPaths.cs        carpeta de datos de la app
tests/core/ModEasyHub.Core.Tests/
  ModEasyHub.Core.Tests.csproj
  TestDoubles/FakeFileSystem.cs, InMemoryGamesStore.cs, TestPaths.cs
  Games/…Tests.cs, Storage/…Tests.cs
```

Decisiones mías (revisar): los proyectos se nombran `ModEasyHub.Core` y `ModEasyHub.Core.Tests`; la solución va en la raíz; se borran los `DELETE_ME.md` de las carpetas que se rellenan (`src/gui`, `tests/core`), y `src/core/TODO.md` se deja hasta que lo decidas tú.

---

### Tarea 0: Esqueleto de solución, proyectos y utilidades de test

**Files:**
- Create: `epsilon-modeasy-hub.sln`, `src/core/ModEasyHub.Core/ModEasyHub.Core.csproj`, `tests/core/ModEasyHub.Core.Tests/ModEasyHub.Core.Tests.csproj`
- Create: `tests/core/ModEasyHub.Core.Tests/TestDoubles/TestPaths.cs`
- Delete: `tests/core/DELETE_ME.md`
- Modify: `.gitignore` (añadir `bin/`, `obj/` y lo habitual de .NET; ahora es genérico)

**Interfaces:**
- Produces: `TestPaths.Exe(string name) -> string` (ruta absoluta `.exe` válida para el sistema actual: `C:\Games\{name}\{name}.exe` en Windows, `/games/{name}/{name}.exe` en Linux).

- [ ] **Paso 1: Comprobar el SDK.** Ejecutar `dotnet --version`. Esperado: empieza por `10.`. Si no, parar y avisar.
- [ ] **Paso 2: Crear la solución y los dos proyectos** (`classlib` y `xunit`, ambos `net10.0`), el de tests referenciando al de core, y añadirlos a la solución.
- [ ] **Paso 3: Implementar `TestPaths.Exe(string name)`** en `TestDoubles/TestPaths.cs` según la firma de arriba.
- [ ] **Paso 4: Actualizar `.gitignore`** con las entradas estándar de .NET.
- [ ] **Paso 5: Verificar.** Run: `dotnet build`. Esperado: `Build succeeded`, 0 errores. Run: `dotnet test`. Esperado: 0 tests, sin fallos.
- [ ] **Paso 6: Punto de revisión del desarrollador** (revisar y hacer commit él mismo).

---

### Tarea 1: Modelo `Game`

**Files:**
- Create: `src/core/ModEasyHub.Core/Games/Game.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Games/GameTests.cs`

**Interfaces:**
- Produces: `public sealed record Game(Guid Id, string Name, string ExePath)` con propiedad `string FolderPath` (carpeta que contiene el `.exe`) y `public static Game FromExePath(string exePath)` (ruta normalizada con `Path.GetFullPath`, `Id = Guid.NewGuid()`, `Name` = nombre del archivo sin extensión).

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void FromExePath_DeducesNameWithoutExtension()
{ var g = Game.FromExePath(TestPaths.Exe("Alpha")); Assert.Equal("Alpha", g.Name); }

[Fact] public void FromExePath_FolderPathIsDirectoryOfExe()
{ var p = TestPaths.Exe("Alpha"); Assert.Equal(Path.GetDirectoryName(p), Game.FromExePath(p).FolderPath); }

[Fact] public void FromExePath_GeneratesDistinctIds()
{ var p = TestPaths.Exe("Alpha"); Assert.NotEqual(Game.FromExePath(p).Id, Game.FromExePath(p).Id); }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter GameTests`. Esperado: FALLA (no compila: `Game` no existe).
- [ ] **Paso 3: Implementar `Game` y `Game.FromExePath`** en `Games/Game.cs` con la firma de arriba.
- [ ] **Paso 4: Ejecutar.** Mismo comando. Esperado: 3 tests PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

### Tarea 2: Contrato de errores, resultados y estado

**Files:**
- Create: `Games/GameLibraryError.cs`, `Games/OperationResult.cs`, `Games/GameItem.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Games/OperationResultTests.cs`

**Interfaces:**
- Produces:
  - `public enum GameLibraryError { NotExeFile, FileNotFound, AlreadyAdded, GameNotInList, SaveFailed }`
  - `public sealed record OperationResult(GameLibraryError? Error, Game? Game)` con `bool IsSuccess => Error is null`, `static OperationResult Success(Game? game = null)`, `static OperationResult Failure(GameLibraryError error, Game? game = null)`.
  - `public enum GameStatus { Found, NotFound }` y `public sealed record GameItem(Game Game, GameStatus Status)`.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void Success_IsSuccessAndHasNoError()
{ var r = OperationResult.Success(); Assert.True(r.IsSuccess); Assert.Null(r.Error); }

[Fact] public void Failure_IsNotSuccessAndKeepsError()
{ var r = OperationResult.Failure(GameLibraryError.AlreadyAdded);
  Assert.False(r.IsSuccess); Assert.Equal(GameLibraryError.AlreadyAdded, r.Error); }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter OperationResultTests`. Esperado: FALLA.
- [ ] **Paso 3: Implementar los tipos** de arriba, uno por archivo.
- [ ] **Paso 4: Ejecutar.** Esperado: PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

### Tarea 3: Almacén JSON (guardar, cargar, archivo corrupto)

**Files:**
- Create: `Storage/IGamesStore.cs`, `Storage/JsonGamesStore.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Storage/JsonGamesStoreTests.cs`

**Interfaces:**
- Consumes: `Game` (Tarea 1).
- Produces:
  - `public interface IGamesStore { StoreLoadResult Load(); void Save(IReadOnlyList<Game> games); }`
  - `public sealed record StoreLoadResult(IReadOnlyList<Game> Games, bool RecoveredFromCorruption)`
  - `public sealed class GamesStoreException(string message, Exception? inner = null) : Exception(message, inner)`
  - `public sealed class JsonGamesStore(string filePath) : IGamesStore`

Formato del archivo: `{ "schemaVersion": 1, "games": [ { "id": "...", "name": "...", "exePath": "..." } ] }`.

Comportamiento de `Load`: archivo inexistente → lista vacía, `false`. Contenido ilegible o con forma incorrecta → mover el archivo a `<ruta>.<yyyyMMddHHmmss>.bak`, devolver lista vacía y `true`. Se considera forma incorrecta: JSON inválido, raíz que no es objeto, falta `games`, `schemaVersion` distinto de 1, o una entrada con `id` vacío o `name`/`exePath` vacíos. `Save` escribe a un archivo temporal en la misma carpeta y lo mueve sobre el definitivo (así un corte a mitad no deja el archivo truncado); crea la carpeta si no existe; ante cualquier fallo de E/S lanza `GamesStoreException`.

Los tests usan una carpeta temporal única por test, borrada al terminar.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void Load_NoFile_ReturnsEmptyNotRecovered()
{ var r = Store().Load(); Assert.Empty(r.Games); Assert.False(r.RecoveredFromCorruption); }

[Fact] public void SaveThenLoad_RoundTripsGames()
{ var g = Game.FromExePath(TestPaths.Exe("Alpha")); var s = Store(); s.Save([g]);
  var r = Store().Load(); Assert.Equal([g], r.Games); Assert.False(r.RecoveredFromCorruption); }

[Fact] public void Save_CreatesMissingDirectory() { /* ruta con subcarpeta inexistente; tras Save, el archivo existe */ }

[Theory]
[InlineData("not json {{{")]
[InlineData("null")]
[InlineData("[]")]
[InlineData("{\"schemaVersion\":1}")]                                   // sin games
[InlineData("{\"schemaVersion\":99,\"games\":[]}")]                     // versión mayor
[InlineData("{\"schemaVersion\":1,\"games\":[{\"id\":\"00000000-0000-0000-0000-000000000000\",\"name\":\"\",\"exePath\":\"\"}]}")]
public void Load_Corrupt_BacksUpAndReturnsEmpty(string content)
{ /* escribir content en el archivo; r = Load();
     Assert.Empty(r.Games); Assert.True(r.RecoveredFromCorruption);
     Assert.False(File.Exists(path));
     Assert.Single(Directory.GetFiles(dir, "*.bak"));
     Assert.Equal(content, File.ReadAllText(esaCopia)); */ }

[Fact] public void Save_AfterCorruptRecovery_DoesNotTouchBackup() { /* tras recuperar, Save([g]); la copia .bak sigue con el contenido original */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter JsonGamesStoreTests`. Esperado: FALLA.
- [ ] **Paso 3: Implementar `IGamesStore`, `StoreLoadResult`, `GamesStoreException` y `JsonGamesStore`** según el comportamiento de arriba. Usar `System.Text.Json` con tipos DTO privados para el archivo (no serializar `Game` directamente, para que el formato no dependa del modelo).
- [ ] **Paso 4: Ejecutar.** Esperado: todos PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

### Tarea 4: Carpeta de datos de la app

**Files:**
- Create: `Storage/AppDataPaths.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Storage/AppDataPathsTests.cs`

**Interfaces:**
- Produces: `public static class AppDataPaths { public const string AppFolderName = "EpsilonModEasyHub"; public static string GetDataDirectory(string? baseOverride = null); public static string GetGamesFilePath(string? baseOverride = null); }`
  - Base por defecto: `Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)` (en Windows `%APPDATA%`; en Linux `$XDG_CONFIG_HOME` o `~/.config`).
  - `GetDataDirectory()` = base + `AppFolderName`. `GetGamesFilePath()` = directorio + `games.json`.
  - Solo calcula rutas: no crea carpetas.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void GetDataDirectory_UsesOverrideAndAppFolderName()
{ Assert.Equal(Path.Combine(@base, "EpsilonModEasyHub"), AppDataPaths.GetDataDirectory(@base)); }

[Fact] public void GetGamesFilePath_IsGamesJsonInsideDataDirectory()
{ Assert.Equal(Path.Combine(@base, "EpsilonModEasyHub", "games.json"), AppDataPaths.GetGamesFilePath(@base)); }

[Fact] public void GetDataDirectory_DefaultIsNotEmpty() { Assert.False(string.IsNullOrWhiteSpace(AppDataPaths.GetDataDirectory())); }

[Fact] public void GetDataDirectory_DoesNotCreateDirectory() { /* con base temporal inexistente, tras la llamada no existe */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter AppDataPathsTests`. Esperado: FALLA.
- [ ] **Paso 3: Implementar `AppDataPaths`.**
- [ ] **Paso 4: Ejecutar.** Esperado: PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

### Tarea 5: `GameLibrary` — cargar y estado "no encontrado"

**Files:**
- Create: `IO/IFileSystem.cs`, `IO/PhysicalFileSystem.cs`, `Games/GameLibrary.cs`
- Create: `tests/core/ModEasyHub.Core.Tests/TestDoubles/FakeFileSystem.cs`, `InMemoryGamesStore.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Games/GameLibraryLoadTests.cs`

**Interfaces:**
- Consumes: `IGamesStore`, `StoreLoadResult`, `Game`, `GameItem`, `GameStatus`.
- Produces:
  - `public interface IFileSystem { bool FileExists(string path); }` y `public sealed class PhysicalFileSystem : IFileSystem`.
  - `public sealed class GameLibrary(IGamesStore store, IFileSystem fileSystem)` con, por ahora, `LoadOutcome Load()` (enum `LoadOutcome { Loaded, RecoveredFromCorruption, Failed }`, en `Games/LoadOutcome.cs`; `Failed` si el almacén lanza `GamesStoreException`, sin tocar el archivo; llamar de nuevo a `Load()` recarga)  y `IReadOnlyList<GameItem> GetGames()` (el estado se calcula en cada llamada con `fileSystem.FileExists`, no se guarda).
  - Dobles de test: `FakeFileSystem(params string[] existing)` con `Add(string)`/`Remove(string)`; `InMemoryGamesStore` con `Games` inicial opcional, `RecoveredFromCorruption` configurable, `SaveCalls` (contador), `ThrowOnLoad` y `ThrowOnSave` (bool).

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void GetGames_BeforeLoad_IsEmpty() { Assert.Empty(Lib().GetGames()); }

[Fact] public void Load_ReturnsStoredGames_WithFoundStatus()
{ /* store con Alpha y fs que contiene su exe */
  var recovered = lib.Load();
  Assert.False(recovered);
  Assert.Equal(GameStatus.Found, Assert.Single(lib.GetGames()).Status); }

[Fact] public void GetGames_MissingExe_IsNotFoundButStillListed()
{ /* fs sin el exe */ Assert.Equal(GameStatus.NotFound, Assert.Single(lib.GetGames()).Status); }

[Fact] public void GetGames_StatusFollowsFileSystemChanges()
{ /* tras Load: Found; fs.Remove(exe); GetGames → NotFound */ }

[Fact] public void Load_WhenStoreRecoveredFromCorruption_ReturnsTrue() { /* flag true → Load() == true y lista vacía */ }

[Fact] public void Load_NeverModifiesStore() { Assert.Equal(0, store.SaveCalls); }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter GameLibraryLoadTests`. Esperado: FALLA.
- [ ] **Paso 3: Implementar `IFileSystem`, `PhysicalFileSystem` (`File.Exists`) y `GameLibrary.Load/GetGames`.** `GameLibrary` guarda la lista en memoria en un `List<Game>` privado; `GetGames` devuelve copias de solo lectura.
- [ ] **Paso 4: Ejecutar.** Esperado: PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

### Tarea 6: `GameLibrary.Add`

**Files:**
- Modify: `Games/GameLibrary.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Games/GameLibraryAddTests.cs`

**Interfaces:**
- Consumes: todo lo de la Tarea 5, `OperationResult`, `GameLibraryError`.
- Produces: `public OperationResult Add(string exePath)`.

Orden de validación (el primero que falle decide): ruta nula, vacía o solo espacios → `NotExeFile`; extensión distinta de `.exe` (sin distinguir mayúsculas, en ambos sistemas) → `NotExeFile`; `!fileSystem.FileExists(ruta)` → `FileNotFound`; ruta ya presente → `AlreadyAdded`. Ruta ya presente = igualdad de la ruta normalizada con `Path.GetFullPath`, con comparación sin distinguir mayúsculas en Windows y distinguiéndolas en Linux. Si todo va bien: se crea con `Game.FromExePath`, se añade a la lista, se llama a `store.Save` y se devuelve `Success(game)`.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void Add_ValidExe_AddsAndPersists()
{ var r = lib.Add(exe); Assert.True(r.IsSuccess); Assert.Equal("Alpha", r.Game!.Name);
  Assert.Single(lib.GetGames()); Assert.Equal(1, store.SaveCalls); }

[Theory] [InlineData("")] [InlineData("   ")] [InlineData(null)]
public void Add_EmptyPath_FailsNotExeFile(string? p) { Assert.Equal(GameLibraryError.NotExeFile, lib.Add(p!).Error); }

[Fact] public void Add_NotExeExtension_FailsNotExeFile() { /* TestPaths.Exe("A").Replace(".exe", ".txt") */ }

[Fact] public void Add_UppercaseExeExtension_IsAccepted() { /* "...\A.EXE" existente en fs → éxito */ }

[Fact] public void Add_MissingFile_FailsFileNotFound() { /* fs vacío */ }

[Fact] public void Add_SameExeTwice_FailsAlreadyAdded_AndDoesNotSaveAgain()
{ lib.Add(exe); var r = lib.Add(exe); Assert.Equal(GameLibraryError.AlreadyAdded, r.Error);
  Assert.Single(lib.GetGames()); Assert.Equal(1, store.SaveCalls); }

[Fact] public void Add_SamePathWithDotDotSegments_FailsAlreadyAdded()
{ /* añadir ruta normal; luego <carpeta>/../<carpeta>/Alpha.exe */ }

[Fact] public void Add_SamePathDifferentCase_OnWindowsOnly_FailsAlreadyAdded()
{ /* Skip si !OperatingSystem.IsWindows(); en Linux comprobar que dos mayúsculas distintas NO son duplicado */ }

[Fact] public void Add_Failure_DoesNotChangeListOrSave() { /* tras error, GetGames igual y SaveCalls == 0 */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter GameLibraryAddTests`. Esperado: FALLA.
- [ ] **Paso 3: Implementar `GameLibrary.Add`** con el orden de validación de arriba.
- [ ] **Paso 4: Ejecutar.** Esperado: PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

### Tarea 7: `GameLibrary.Remove`

**Files:**
- Modify: `Games/GameLibrary.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Games/GameLibraryRemoveTests.cs`

**Interfaces:**
- Produces: `public OperationResult Remove(Guid id)`. Si la última carga falló (`_loadFailed`) → `Failure(LoadFailed)` sin tocar la lista ni guardar (primera comprobación, igual que en `Add`; solo `Load()` con éxito la levanta). Si el id no está → `Failure(GameNotInList)` sin guardar. Si está → se quita de la lista, se llama a `store.Save` y se devuelve `Success(juegoQuitado)`. Nunca toca archivos del juego (no recibe ni usa `IFileSystem` para borrar: la interfaz no tiene operaciones de escritura).

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void Remove_ExistingGame_RemovesAndPersists()
{ var g = lib.Add(exe).Game!; var r = lib.Remove(g.Id);
  Assert.True(r.IsSuccess); Assert.Empty(lib.GetGames()); Assert.Equal(2, store.SaveCalls); }

[Fact] public void Remove_UnknownId_FailsGameNotInList_WithoutSaving()
{ var r = lib.Remove(Guid.NewGuid()); Assert.Equal(GameLibraryError.GameNotInList, r.Error); Assert.Equal(0, store.SaveCalls); }

[Fact] public void Remove_NotFoundGame_CanBeRemoved() { /* juego cuyo exe ya no existe: Remove con éxito */ }

[Fact] public void Remove_ThenAddSameExe_Succeeds() { /* tras quitar, se puede volver a añadir */ }

[Fact] public void Remove_AfterFailedLoad_FailsLoadFailed_AndDoesNotSave()
{ /* store.ThrowOnLoad; lib.Load() → Failed; Remove(cualquier id) → LoadFailed; SaveCalls == 0 */ }

[Fact] public void Remove_AfterSuccessfulReload_WorksAgain()
{ /* carga fallida, luego ThrowOnLoad=false y Load() correcto; Remove de un juego existente tiene éxito */ }

[Fact] public void Remove_DoesNotTouchGameFiles()
{ /* con PhysicalFileSystem y un .exe vacío en carpeta temporal: tras Add+Remove, el archivo y su carpeta siguen igual */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter GameLibraryRemoveTests`. Esperado: FALLA.
- [ ] **Paso 3: Implementar `GameLibrary.Remove`.**
- [ ] **Paso 4: Ejecutar.** Esperado: PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

### Tarea 8: Fallo al guardar

**Files:**
- Modify: `Games/GameLibrary.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Games/GameLibrarySaveFailureTests.cs`

**Interfaces:**
- Consumes: `GamesStoreException`.
- Comportamiento: si `store.Save` lanza `GamesStoreException` durante `Add` o `Remove`, el cambio **se mantiene en memoria** y se devuelve `Failure(SaveFailed, game)` (con el juego afectado). La excepción no sale de `GameLibrary`. El siguiente `Add`/`Remove` vuelve a intentar guardar la lista completa.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void Add_WhenSaveFails_ReturnsSaveFailed_AndKeepsGameInMemory()
{ store.ThrowOnSave = true; var r = lib.Add(exe);
  Assert.Equal(GameLibraryError.SaveFailed, r.Error); Assert.NotNull(r.Game); Assert.Single(lib.GetGames()); }

[Fact] public void Remove_WhenSaveFails_ReturnsSaveFailed_AndGameStaysRemoved() { /* lista vacía en memoria */ }

[Fact] public void NextOperation_AfterFailedSave_SavesFullList()
{ /* Add falla; store.ThrowOnSave=false; Add otro; el store guardó 2 juegos */ }

[Fact] public void JsonStore_UnwritableDirectory_ThrowsGamesStoreException()
{ /* con JsonGamesStore real: ruta cuyo "directorio" es en realidad un archivo → Save lanza GamesStoreException */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter GameLibrarySaveFailureTests`. Esperado: FALLA (los dos primeros; el del store puede pasar ya).
- [ ] **Paso 3: Implementar el `try/catch` de `GamesStoreException`** en `Add` y `Remove`, devolviendo `OperationResult.Failure(SaveFailed, game)`.
- [ ] **Paso 4: Ejecutar toda la suite.** Run: `dotnet test`. Esperado: todos los tests de core PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.**

---

## Auto-revisión (hecha al escribir el plan)

- **Cobertura de la spec:** modelo y nombre deducido (T1), añadir con tres rechazos y duplicado (T6), quitar sin tocar archivos (T7), estado "no encontrado" sin modificar entradas (T5), persistencia JSON con versión de esquema (T3), carpeta de datos estándar (T4), archivo corrupto a `.bak` con aviso (T3, T5), errores como códigos (T2), fallo al guardar sin perder la lista (T8). Todos los tests listados en la spec tienen tarea.
- **Fuera del plan, a propósito:** enlace de actualizaciones y versión instalada (la spec los excluye), iconos y nombres editables.
- **Decisiones mías** (revisar): copia `.bak` con marca de fecha para no pisar copias anteriores; guardado vía archivo temporal; `schemaVersion` desconocido se trata como corrupto; `GameNotInList` y `SaveFailed` como códigos extra; extensión `.exe` aceptada sin distinguir mayúsculas también en Linux.
- **No cubierto aquí:** pruebas en un Windows real y en Linux real de la carpeta de datos (se comprueban a mano en el plan del GUI, Tarea 12).
