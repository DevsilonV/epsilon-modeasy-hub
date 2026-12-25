# Iconos de los juegos: plan de implementación v1

> **Para quien ejecute:** usar superpowers:subagent-driven-development (recomendado) o superpowers:executing-plans, tarea por tarea. Los pasos usan casillas `- [ ]`. **Nadie hace commits ni push: los hace el desarrollador** (`CLAUDE.md`). Cada tarea termina con un punto de revisión y un mensaje de commit sugerido.

**Objetivo:** que cada tarjeta muestre el icono del `.exe` del juego, guardado en local al añadirlo, borrado al quitarlo, y visible aunque el `.exe` se pierda.

**Arquitectura:** `core` gana un lector de iconos del PE (puro, sobre un `Stream`), un almacén de iconos en disco detrás de una interfaz, y `GameLibrary` los usa en `Add`, `Remove` y `Load`. La GUI solo convierte la ruta del icono en `Bitmap` con un convertidor. `games.json` no cambia.

**Tecnología:** C# / .NET 10, Avalonia 12, xUnit. Sin dependencias nuevas.

**Spec:** [icons-version1.md](icons-version1.md). Contexto: `core-version1.md`, `gui-version1.md` (no se modifican).

## Global Constraints

- Una sola extracción por juego: al añadir, o al arrancar si falta el icono. Nunca en cada refresco.
- Icono guardado en `icons/` dentro de `AppDataPaths.GetDataDirectory()`; el nombre del archivo sale del `Id` del juego. `games.json` no cambia.
- `core` nunca escribe ni borra nada en la carpeta del juego. `IFileSystem` solo gana lectura (`OpenRead`).
- Un fallo con el icono (sin icono, `.exe` truncado, error de escritura o de borrado) **nunca** impide añadir o quitar un juego ni muestra error.
- No se limpian iconos huérfanos si la carga de `games.json` devolvió `Failed`.
- Sin llamadas exclusivas de Windows; sin red; sin dependencias nuevas.
- Textos en inglés y en `Strings.resx`; esta función no añade textos.
- Tests de camino feliz y de fallos previsibles. Las carpetas temporales de los tests se borran al terminar.
- Se borra el spike `src/gui/ModEasyHub.Gui/Spike/ExeIconSpike.cs`.

## Review Focus

Lo que la spec implica y ninguna tarea probaría por sí sola, de más a menos probable:

1. **Carga fallida con iconos guardados:** no se borra ninguno (lista vacía ≠ todos huérfanos). Test en T4.
2. **`.exe` truncado o con tamaños mentirosos en el PE** (un recurso que dice ocupar más que el archivo, o un número de entradas enorme): devuelve "sin icono", sin excepción y sin reservar memoria gigante. Tests en T1.
3. **Directorio de recursos cíclico o demasiado profundo:** el lector termina. Test en T1.
4. **Fallo de escritura al guardar el icono al añadir, o de borrado al quitar:** el juego se añade o se quita igualmente y el resultado es éxito. Tests en T4.
5. **Juego con `.exe` perdido que conserva icono:** `GetGames` devuelve `IconPath` aunque `Status` sea `NotFound`. Tests en T4 y T5.

## Estructura de archivos

```
src/core/ModEasyHub.Core/
  Icons/ExeIconReader.cs        lector del icono del PE (T1)
  Icons/IIconStore.cs           contrato del almacén (T3)
  Icons/FileIconStore.cs        almacén en disco (T3)
  IO/IFileSystem.cs             + OpenRead (T2)
  IO/PhysicalFileSystem.cs      + OpenRead (T2)
  Storage/AppDataPaths.cs       + GetIconsDirectory (T3)
  Games/GameItem.cs             + IconPath (T4)
  Games/GameLibrary.cs          usa el almacén en Add/Remove/Load/GetGames (T4)
src/gui/ModEasyHub.Gui/
  Converters/IconPathToBitmapConverter.cs   (T5)
  ViewModels/GameCardViewModel.cs           IconPath/HasIcon (T5)
  Views/GameCardView.axaml                  (T5)
  App.axaml.cs                              composición (T5)
  Spike/ExeIconSpike.cs                     SE BORRA (T5)
tests/core/ModEasyHub.Core.Tests/
  TestDoubles/PeTestFile.cs, CountingStream.cs, InMemoryIconStore.cs, FakeFileSystem.cs (ampliar)
  Icons/ExeIconReaderTests.cs, FileIconStoreTests.cs
  IO/PhysicalFileSystemTests.cs
  Games/GameLibraryIconTests.cs
  Storage/AppDataPathsTests.cs (ampliar)
tests/gui/ModEasyHub.Gui.Tests/
  TestDoubles/FakeFileSystem.cs (ampliar), GameCardViewModelTests.cs (ampliar)
```

---

### Tarea 1: Lector del icono del PE

**Files:**
- Create: `src/core/ModEasyHub.Core/Icons/ExeIconReader.cs`
- Create: `tests/core/ModEasyHub.Core.Tests/TestDoubles/PeTestFile.cs`, `TestDoubles/CountingStream.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Icons/ExeIconReaderTests.cs`

**Interfaces:**
- Produces: `public static class ExeIconReader { public static byte[]? TryReadLargestIcon(Stream exe); }` en `ModEasyHub.Core.Icons`. Devuelve los bytes de la imagen más grande del primer grupo de iconos: el PNG tal cual si el recurso es PNG, o el DIB envuelto en un `.ico` de una sola imagen (cabecera de 6 bytes + entrada de 16 + DIB; la entrada apunta al desplazamiento 22). Devuelve `null` si no hay icono. **Nunca lanza** ante datos inválidos.
- Produces (solo tests): `PeTestFile` con `static byte[] WithIcons(IconSpec[] icons, bool pe32 = false, int paddingBytes = 0)`, `static byte[] WithoutResources()`, `static byte[] WithoutGroupIcon()`, `static byte[] WithCyclicResourceDirectory()`, `static byte[] Png(int size)`, `static byte[] Dib(int size, int bits = 32)`; y `public sealed record IconSpec(int Width, int Bits, byte[] Data)`. `CountingStream(Stream inner)` con `long BytesRead`.

**Algoritmo que el código fija** (el resto lo decide quien implementa):
- Se recorre el stream con `Seek`/`Read` de rangos pequeños; **nunca** se carga el archivo entero. Soporta PE32 (magic `0x10B`) y PE32+ (`0x20B`); el directorio de recursos es la entrada 2 de los directorios de datos.
- El directorio de recursos se baja como máximo **3 niveles** (tipo → nombre → idioma) y se rechaza lo que no cuadre. Tipos: `14` (RT_GROUP_ICON) y `3` (RT_ICON). Del primer grupo se elige la entrada con mayor ancho (ancho `0` = 256) y, a igual ancho, más bits por píxel.
- Se valida cada desplazamiento y tamaño contra la longitud del stream **antes** de reservar memoria. Además, un icono de más de 4 MiB se descarta.

- [ ] **Paso 1: Escribir los tests que fallan** (`ExeIconReaderTests`; cada uno construye el `.exe` con `PeTestFile` y lo lee con `new MemoryStream(bytes)`):

```csharp
[Fact] public void PngIcon_ReturnsPngBytesAsIs()            // Assert.Equal(PeTestFile.Png(256), result)
[Fact] public void DibIcon_ReturnsSingleImageIco()           // result[0..6] = 00 00 01 00 01 00; result[18..22] = 22 (LE); result.Length == 22 + dib.Length; result[22..] == dib
[Fact] public void SeveralIcons_PicksTheLargest()            // anchos 16, 48, 256 con datos distintos → devuelve los del 256
[Fact] public void SameWidth_PrefersMoreBitsPerPixel()       // 48 px con 8 y con 32 bits → los de 32
[Fact] public void Pe32_IsSupported()                        // WithIcons(..., pe32: true)
[Fact] public void NoResources_ReturnsNull()
[Fact] public void NoGroupIcon_ReturnsNull()
[Fact] public void NotAPeFile_ReturnsNull()                  // "MZ" + basura; y un stream vacío
[Fact] public void TruncatedAtAnyPoint_ReturnsNullWithoutThrowing()  // valid.Take(n) para n en {0,1,2,0x3C,0x40,0x80,0x100,valid.Length-1}: no lanza
[Fact] public void IconLargerThanFile_ReturnsNull()          // el PE declara un recurso de 10 MB en un archivo pequeño
[Fact] public void CyclicResourceDirectory_TerminatesWithNull()  // WithCyclicResourceDirectory()
[Fact] public void LargeExe_DoesNotReadTheWholeFile()        // WithIcons(..., paddingBytes: 8 * 1024 * 1024) envuelto en CountingStream: BytesRead < 1 MiB y resultado no nulo
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "ExeIconReaderTests"`. Esperado: no compila o FALLA (la clase no existe).
- [ ] **Paso 3: Implementar** `PeTestFile`, `CountingStream` y `ExeIconReader` con la firma de arriba. El spike `Spike/ExeIconSpike.cs` sirve de referencia del formato (offsets de cabeceras, directorio de recursos, `GRPICONDIR`), pero se reescribe sobre `Stream` con las comprobaciones de límites.
- [ ] **Paso 4: Ejecutar.** Run: `dotnet test --filter "ExeIconReaderTests"`. Esperado: PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.** Commit sugerido: `Add PE icon reader`.

---

### Tarea 2: `IFileSystem.OpenRead`

**Files:**
- Modify: `src/core/ModEasyHub.Core/IO/IFileSystem.cs`, `IO/PhysicalFileSystem.cs`
- Modify: `tests/core/ModEasyHub.Core.Tests/TestDoubles/FakeFileSystem.cs`, `tests/gui/ModEasyHub.Gui.Tests/TestDoubles/FakeFileSystem.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/IO/PhysicalFileSystemTests.cs`

**Interfaces:**
- Produces: `Stream OpenRead(string path);` en `IFileSystem` (lectura, `FileShare.Read`). `PhysicalFileSystem` abre el archivo; si no existe lanza la excepción normal de .NET (`FileNotFoundException`, que es `IOException`).
- Produces (solo tests): en ambos `FakeFileSystem`, `void Add(string path, byte[] content)` y `OpenRead` que devuelve `new MemoryStream(content)` (vacío si se añadió sin contenido) y lanza `FileNotFoundException` si la ruta no existe. Los usos actuales (`new FakeFileSystem(paths...)`, `Add(path)`) siguen compilando.
- El comentario de `IFileSystem` sigue diciendo "solo lectura": `OpenRead` lo respeta.

- [ ] **Paso 1: Escribir los tests que fallan** (`PhysicalFileSystemTests`, con un archivo en una carpeta temporal que se borra al final):

```csharp
[Fact] public void OpenRead_ExistingFile_ReturnsItsContent()
[Fact] public void OpenRead_MissingFile_ThrowsFileNotFoundException()
[Fact] public void OpenRead_DoesNotLockFileAgainstOtherReaders()   // abrir dos veces a la vez no lanza
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "PhysicalFileSystemTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** el método en la interfaz, en `PhysicalFileSystem` y en los dos dobles.
- [ ] **Paso 4: Ejecutar toda la suite.** Run: `dotnet test`. Esperado: PASAN (los demás tests no se tocan).
- [ ] **Paso 5: Punto de revisión del desarrollador.** Commit sugerido: `Add read-only OpenRead to IFileSystem`.

---

### Tarea 3: Almacén de iconos en disco

**Files:**
- Create: `src/core/ModEasyHub.Core/Icons/IIconStore.cs`, `Icons/FileIconStore.cs`
- Modify: `src/core/ModEasyHub.Core/Storage/AppDataPaths.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Icons/FileIconStoreTests.cs`, `Storage/AppDataPathsTests.cs` (ampliar)

**Interfaces:**
- Produces: en `ModEasyHub.Core.Icons`:
  ```csharp
  public interface IIconStore
  {
      void Save(Guid gameId, byte[] image);          // sobrescribe
      string? GetPath(Guid gameId);                  // null si no hay icono guardado
      void Delete(Guid gameId);                      // no falla si no existe
      IReadOnlyCollection<Guid> ListIds();           // ids con icono guardado
  }
  ```
  Los fallos de disco salen como `IOException` o `UnauthorizedAccessException` (los captura quien llama).
- Produces: `public sealed class FileIconStore(string directory) : IIconStore`. Guarda `<Id>.png` si los bytes empiezan por la firma PNG (`89 50 4E 47`), si no `<Id>.ico`. Al guardar crea la carpeta si no existe, escribe a un `.tmp` y hace `File.Move(..., overwrite: true)` (como `JsonGamesStore`), y borra el archivo del otro formato si existía. `ListIds` solo cuenta archivos `.png`/`.ico` cuyo nombre sin extensión sea un `Guid`; ignora `.tmp` y cualquier otra cosa; si la carpeta no existe devuelve vacío.
- Produces: `AppDataPaths.GetIconsDirectory(string? baseOverride = null)` = `Path.Combine(GetDataDirectory(baseOverride), "icons")`.

- [ ] **Paso 1: Escribir los tests que fallan** (carpeta temporal por test, borrada al final):

```csharp
[Fact] public void Save_PngBytes_WritesPngFile_AndGetPathReturnsIt()
[Fact] public void Save_NonPngBytes_WritesIcoFile()
[Fact] public void Save_Overwrites_AndRemovesTheOtherExtension()      // primero png, luego ico del mismo Id: solo queda el .ico
[Fact] public void Save_CreatesDirectoryWhenMissing()
[Fact] public void GetPath_NothingSaved_ReturnsNull()
[Fact] public void Delete_RemovesTheIcon_AndIsIdempotent()           // dos Delete seguidos no lanzan
[Fact] public void Delete_DoesNotTouchOtherGamesIcons()
[Fact] public void ListIds_ReturnsOnlyGuidNamedImages()              // con un .tmp, un "notes.txt" y un "abc.png" no-Guid en la carpeta
[Fact] public void ListIds_DirectoryMissing_ReturnsEmpty()
// AppDataPathsTests:
[Fact] public void GetIconsDirectory_IsIconsFolderInsideDataDirectory()
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "FileIconStoreTests|AppDataPathsTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** `IIconStore`, `FileIconStore` y `GetIconsDirectory` con las firmas de arriba.
- [ ] **Paso 4: Ejecutar.** Run: `dotnet test --filter "FileIconStoreTests|AppDataPathsTests"`. Esperado: PASAN.
- [ ] **Paso 5: Punto de revisión del desarrollador.** Commit sugerido: `Add file-based icon store`.

---

### Tarea 4: `GameLibrary` usa los iconos

**Files:**
- Modify: `src/core/ModEasyHub.Core/Games/GameLibrary.cs`, `Games/GameItem.cs`
- Create: `tests/core/ModEasyHub.Core.Tests/TestDoubles/InMemoryIconStore.cs`
- Test: `tests/core/ModEasyHub.Core.Tests/Games/GameLibraryIconTests.cs`

**Interfaces:**
- Consumes: `IIconStore` (T3), `ExeIconReader.TryReadLargestIcon` (T1), `IFileSystem.OpenRead` (T2).
- Produces: `public sealed class GameLibrary(IGamesStore store, IFileSystem fileSystem, IIconStore? iconStore = null)`. El tercer parámetro es opcional: los ~30 usos actuales de `new GameLibrary(store, fs)` no cambian y sin almacén no pasa nada con los iconos.
- Produces: `public sealed record GameItem(Game Game, GameStatus Status, string? IconPath = null)`. `GetGames()` rellena `IconPath` con `iconStore?.GetPath(g.Id)`, **también** cuando `Status` es `NotFound`.
- Produces (solo tests): `InMemoryIconStore : IIconStore` con un diccionario `Guid → byte[]`, `bool ThrowOnSave`, `bool ThrowOnDelete` (lanzan `IOException`), contador `DeleteCalls`, y `GetPath` que devuelve una ruta ficticia (`"/icons/<id>.png"`) si hay icono.
- Comportamiento (privado, mejor esfuerzo; cada llamada al almacén o al `.exe` va en `try/catch` de `IOException` y `UnauthorizedAccessException`, que se ignoran):
  - `Add`: `var result = Persist(game); TryStoreIcon(game); return result;`. `TryStoreIcon` abre el `.exe` con `fileSystem.OpenRead`, llama al lector y, si devuelve bytes, `iconStore.Save(game.Id, bytes)`.
  - `Remove`: tras `Persist`, `iconStore.Delete(id)` en mejor esfuerzo. El resultado es el de `Persist`.
  - `Load`: solo si el resultado es `Loaded` o `RecoveredFromCorruption` (**no** `Failed`): para cada juego sin icono guardado cuyo `.exe` exista, `TryStoreIcon`; y se borra cada id de `iconStore.ListIds()` que no esté en la lista.

- [ ] **Paso 1: Escribir los tests que fallan** (`GameLibraryIconTests`; el `.exe` válido sale de `PeTestFile.WithIcons`, añadido al `FakeFileSystem` con `Add(path, content)`):

```csharp
[Fact] public void Add_ExeWithIcon_SavesTheIcon()
[Fact] public void Add_ExeWithoutIcon_AddsGameAndSavesNothing()
[Fact] public void Add_WhenIconSaveFails_StillSucceeds()               // ThrowOnSave = true → IsSuccess y el juego está en la lista
[Fact] public void Add_WhenIconSaveFails_AndListSaveFails_ReturnsSaveFailedAsBefore()
[Fact] public void Remove_DeletesTheIcon()
[Fact] public void Remove_WhenIconDeleteFails_StillSucceeds()          // ThrowOnDelete = true
[Fact] public void Remove_OnlyDeletesThatGamesIcon()
[Fact] public void Load_BackfillsMissingIcon_WhenExeExists()
[Fact] public void Load_DoesNotBackfill_WhenExeIsMissing()
[Fact] public void Load_DoesNotOverwriteAnExistingIcon()               // el almacén ya tenía bytes distintos: no cambian
[Fact] public void Load_DeletesOrphanIcons()
[Fact] public void Load_Failed_DeletesNoIcons()                        // ThrowOnLoad = true con iconos guardados: DeleteCalls == 0 y siguen todos
[Fact] public void Load_RecoveredFromCorruption_DeletesIconsOfGamesNoLongerInList()   // documenta el comportamiento de la spec
[Fact] public void GetGames_NotFoundGame_KeepsItsIconPath()            // .exe ausente, icono guardado → Status NotFound e IconPath no nulo
[Fact] public void GetGames_GameWithoutIcon_HasNullIconPath()
[Fact] public void WithoutIconStore_EverythingStillWorks()             // new GameLibrary(store, fs): Add, Remove, Load, GetGames sin excepción
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "GameLibraryIconTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** los cambios de `GameLibrary` y `GameItem` según el comportamiento de arriba.
- [ ] **Paso 4: Ejecutar toda la suite.** Run: `dotnet test`. Esperado: PASAN (core y GUI; los tests existentes no cambian).
- [ ] **Paso 5: Punto de revisión del desarrollador.** Commit sugerido: `Save, backfill and remove game icons in GameLibrary`.

---

### Tarea 5: GUI y limpieza del spike

**Files:**
- Create: `src/gui/ModEasyHub.Gui/Converters/IconPathToBitmapConverter.cs`
- Modify: `src/gui/ModEasyHub.Gui/ViewModels/GameCardViewModel.cs`, `Views/GameCardView.axaml`, `App.axaml.cs`
- Delete: `src/gui/ModEasyHub.Gui/Spike/ExeIconSpike.cs` (y la carpeta `Spike/`)
- Test: `tests/gui/ModEasyHub.Gui.Tests/GameCardViewModelTests.cs` (ampliar)

**Interfaces:**
- Consumes: `GameItem.IconPath` (T4), `FileIconStore`, `AppDataPaths.GetIconsDirectory` (T3).
- Produces: `GameCardViewModel` pierde `Icon` (`Bitmap`) y gana `string? IconPath => item.IconPath` y `bool HasIcon => IconPath is not null`. Así el view model sigue sin depender de Avalonia y se prueba sin ventana.
- Produces: `public sealed class IconPathToBitmapConverter : IValueConverter` que convierte `string?` en `Bitmap?` (`new Bitmap(path)`); devuelve `null` si la ruta es nula o el archivo no se puede decodificar (captura la excepción).
- Pantalla: el `Image` de 96 px (interpolación `HighQuality`) usa `Source="{Binding IconPath, Converter={StaticResource ...}}"` y `IsVisible="{Binding HasIcon}"`; el mando genérico se ve con `!HasIcon`. El atenuado y el "Not found" no cambian.
- Composición en `App.axaml.cs`: `new GameLibrary(new JsonGamesStore(AppDataPaths.GetGamesFilePath()), new PhysicalFileSystem(), new FileIconStore(AppDataPaths.GetIconsDirectory()))`.

- [ ] **Paso 1: Escribir los tests que fallan** (`GameCardViewModelTests`):

```csharp
[Fact] public void IconPath_ComesFromTheItem_AndHasIconIsTrue()
[Fact] public void NoIconPath_HasIconIsFalse()
[Fact] public void NotFoundGameWithIcon_KeepsIcon()          // Status NotFound + IconPath → IsNotFound true y HasIcon true
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "GameCardViewModelTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** el view model, el convertidor, el XAML y la composición; **borrar** `Spike/ExeIconSpike.cs`.
- [ ] **Paso 4: Ejecutar toda la suite.** Run: `dotnet test`. Esperado: PASAN, y `grep -rn "ExeIconSpike\|Spike" src tests` no devuelve nada.
- [ ] **Paso 5: Qué verás al ejecutar.** Run: `dotnet run --project src/gui/ModEasyHub.Gui`. Tus juegos ya añadidos salen con su icono (se extrae al arrancar) y aparecen archivos en `~/.config/EpsilonModEasyHub/icons/`.
- [ ] **Paso 6: Punto de revisión del desarrollador.** Commit sugerido: `Show game icons on cards and remove icon spike`.

---

### Tarea 6: Comprobación manual y cierre

**Files:**
- Create: `docs/icons-progress1.md` al terminar (decisiones y cómo se probó, en el estilo de `gui-progress1.md`).

Hacer en Linux (y en Windows cuando se pueda):

- [ ] **Backfill:** con juegos ya añadidos y sin carpeta `icons/`, al abrir la app salen los iconos y aparecen los archivos `<Id>.png`/`.ico`.
- [ ] **Añadir:** un juego nuevo sale con su icono en cuanto se añade.
- [ ] **Sin icono:** un `.exe` sin icono se añade y la tarjeta muestra el mando genérico, sin error.
- [ ] **`.exe` perdido:** renombrar el `.exe` de un juego y abrir la app; la tarjeta sigue con su icono, atenuada y con "Not found".
- [ ] **Quitar:** al quitar un juego desaparece su archivo de `icons/`; el `.exe` del disco no se toca.
- [ ] **Huérfano:** copiar un `<Guid-cualquiera>.png` a `icons/` y abrir la app; se borra.
- [ ] **Carga fallida:** con `games.json` ilegible (`chmod 000`) y la carpeta `icons/` llena, abrir la app; `icons/` queda intacta. Devolver permisos y "Reload".
- [ ] **Archivo grande:** abrir con un juego de varios GB y comprobar que el arranque no se nota más lento.
- [ ] **Paso final:** anotar en `icons-progress1.md` y revisar con el desarrollador.

---

## Auto-revisión (hecha al escribir el plan)

- **Cobertura de la spec:** guardar al añadir (T4), borrar al quitar (T4), icono con `.exe` perdido (T4, T5), rellenar al arrancar y limpiar huérfanos (T4), no limpiar con carga fallida (T4), lector sin leer el archivo entero y a prueba de datos inválidos (T1), almacén en `icons/` sin tocar `games.json` (T3), `core` no escribe en la carpeta del juego (T2 solo añade lectura), GUI con 96 px y mando de respaldo (T5), spike borrado (T5). Tests previstos de la spec: todos tienen tarea.
- **Cambios de contrato esperados:** `IFileSystem` gana `OpenRead` (T2, obliga a ampliar los dos `FakeFileSystem`); `GameItem` gana `IconPath` con valor por defecto, y `GameLibrary` gana un tercer parámetro opcional, así que los tests existentes no cambian.
- **Decisiones mías** (revisar): `IconPath` en `GameItem` en vez de un método aparte de `GameLibrary`; el convertidor de `string` a `Bitmap` en la GUI para que el view model no dependa de Avalonia; límite de 4 MiB por icono y de 3 niveles en el directorio de recursos; extensión `.png`/`.ico` según la firma de los bytes; el tercer parámetro de `GameLibrary` es opcional.
- **Punto delicado de la spec:** tras `RecoveredFromCorruption` la lista queda vacía y la limpieza borra los iconos de los juegos que no estén en ella (aunque estén en la copia `.bak`). Se sigue la spec y un test lo documenta; si prefieres no limpiar en ese caso, se cambia en la T4.
