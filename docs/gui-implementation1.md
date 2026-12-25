# GUI v1 Implementation Plan

> **Para quien ejecute el plan:** usar superpowers:subagent-driven-development (recomendado) o superpowers:executing-plans, tarea a tarea. Los pasos usan casillas `- [ ]`. **La IA no hace commits ni push** (norma del proyecto): al final de cada tarea hay un punto de revisión para el desarrollador.

**Objetivo:** una ventana Avalonia de una sola pantalla en la que se ve la lista de juegos como tarjetas, se añade un juego eligiendo su `.exe`, se quita con confirmación, se marca "Not found" el que ya no existe y, si la lista no se puede leer, se avisa y se ofrece "Reload".

**Cómo está ordenado (rebanadas verticales):** cada tarea añade una capacidad completa (ViewModel + vista + diálogos que necesite) y termina con la app ejecutable, para que el desarrollador **vea la mejora en cada paso**. Cada tarea incluye un paso "Qué verás al ejecutar". Los tests se escriben primero, igual que antes.

**Arquitectura:** patrón MVVM. La vista solo dibuja. `MainViewModel` y `GameCardViewModel` contienen la lógica de la pantalla y llaman a `GameLibrary` de `core`. Todo lo que abre ventanas (selector de archivos, confirmación, avisos) va detrás de `IDialogService`, para poder probar los ViewModels sin ventanas. `IDialogService` crece por tareas: `PickExeAsync` (T2), `ShowMessageAsync` (T3), `ConfirmAsync` (T4).

**Tech Stack:** .NET 10, Avalonia 12.2.0, CommunityToolkit.Mvvm 8.4.0, xUnit.

**Specs:** [gui-version1.md](gui-version1.md) y [core-version1.md](core-version1.md). **Depende de:** [core-implementation1.md](core-implementation1.md) completo (usa `GameLibrary`, `LoadOutcome`, `GameItem`, `GameStatus`, `OperationResult`, `GameLibraryError`, `JsonGamesStore`, `AppDataPaths`, `PhysicalFileSystem`). Contexto: [idea_inicial.md](idea_inicial.md).

## Resumen de tareas

| Tarea | Qué se añade | Qué verás al ejecutar |
|---|---|---|
| **T0** (hecha) | Proyectos Avalonia y de tests | Ventana vacía "ModEasy Hub" |
| **T1** | `Strings.resx`, `MainViewModel` mínimo, `MainWindow` con estado vacío, composición en `App` | "My games", "No games added yet." y "+ Add game" centrado (aún sin función) |
| **T2** | Selector de archivos real, `AddGameCommand` (cancelar, sin reentrada), tarjetas y cuadrícula | Eliges un `.exe` y aparece la tarjeta; al reabrir sigue ahí |
| **T3** | `MessageDialog`, `ErrorMessages`, avisos de error al añadir | Duplicado o archivo que no es `.exe`: aviso claro |
| **T4** | Quitar con confirmación | Quitas un juego tras confirmar; vuelve el estado vacío si era el último |
| **T5** | Texto "Not found" en la tarjeta | Renombras el `.exe`, abres la app y la tarjeta lo marca |
| **T6** | Aviso de archivo corrupto, carga fallida y "Reload" | Estropeas `games.json` y ves el aviso o el botón "Reload" |
| **T7** | Comprobación manual y cierre | Checklist completa en Windows y Linux |

## Global Constraints

- Una sola pantalla. Sin segunda pantalla, sin editar nombre, sin lanzar juego, sin iconos reales.
- Todos los textos en **inglés** y **ninguno fijo en el código de las pantallas**: salen de `Resources/Strings.resx`, para poder añadir traducciones después (`Strings.<cultura>.resx`). Las 22 claves se crean todas en la T1; cada tarea posterior solo las usa.
- Selector de archivos: solo `.exe`, en Windows y en Linux.
- Quitar siempre pide confirmación y solo quita la entrada de la lista.
- **Carga fallida** (`LoadOutcome.Failed`: el archivo existe pero no se pudo leer): se muestra un mensaje con un botón "Reload" que reintenta la carga; mientras dure, "+ Add game" y "Remove" no se pueden usar, para no sobrescribir el `games.json` real con una lista vacía. Decisión del desarrollador (sesión 3). `GameLibrary` además lo rechaza por sí mismo (`LoadFailed`).
- **Estado vacío**: solo el botón "+ Add game" en el centro de la pantalla (sin el de la cabecera). Decisión del desarrollador (sesión 3).
- La interfaz no contiene lógica de negocio: valida y guarda siempre a través de `GameLibrary`.
- La decoración de "Not found" **no está decidida**: la tarjeta solo muestra el texto, sin estilo especial.
- Windows primero, Linux como alcance adicional. Mac fuera.
- Prerrequisito: SDK de .NET 10 instalado y `core` hecho.
- **Cambios de contrato entre tareas** (esperados, no son fallos del plan): el constructor de `MainViewModel` pasa de `(GameLibrary)` en la T1 a `(GameLibrary, IDialogService)` en la T2; el método privado `Load()` de la T1 se convierte en `LoadAsync()` en la T6, cuando hay que esperar un diálogo.

## Review Focus

1. Cancelar el selector de archivos no hace nada ni rompe (T2).
2. Pulsar "Add game" varias veces seguidas no abre varios selectores (el comando no se reentra) (T2).
3. Un juego "Not found" se puede quitar igual que los demás (T4).
4. Añadir y cerrar/reabrir la app mantiene el juego: prueba con dos `MainViewModel` sobre el mismo archivo (T2).
5. Nombres o rutas muy largos no desbordan la tarjeta (comprobación manual, T7).
6. Ninguna clave de texto queda vacía o ausente (T1).
7. Carga fallida: aviso con "Reload", Add y Remove bloqueados, y tras recargar con éxito la lista aparece y se desbloquea todo (T6).
8. Recargar tras un fallo y encontrarse con un archivo corrupto muestra el aviso de la copia `.bak` igualmente (T6).
9. Hasta la T3, un fallo al añadir no muestra aviso (se ignora en silencio): es provisional y se cierra en la T3.

## Estructura de archivos

```
src/gui/ModEasyHub.Gui/
  ModEasyHub.Gui.csproj
  Program.cs, App.axaml, App.axaml.cs       arranque y composición (T1, se amplía en T2)
  Resources/Strings.resx (+ Strings.Designer.cs)   (T1)
  Services/IDialogService.cs                contrato de diálogos (T2, crece en T3 y T4)
  Services/AvaloniaDialogService.cs         implementación real (T2, crece en T3 y T4)
  ViewModels/MainViewModel.cs               (T1, crece en cada tarea)
  ViewModels/GameCardViewModel.cs           (T2, crece en T4 y T5)
  ViewModels/ErrorMessages.cs               GameLibraryError → texto (T3)
  Views/MainWindow.axaml(.cs)               (movida a Views/ en T0; se rellena en T1)
  Views/GameCardView.axaml(.cs)             (T2, crece en T4 y T5)
  Views/MessageDialog.axaml(.cs)            aviso y confirmación (T3, confirmación en T4)
tests/gui/ModEasyHub.Gui.Tests/
  ModEasyHub.Gui.Tests.csproj
  TestDoubles/TestPaths.cs (T0), FakeFileSystem.cs, InMemoryGamesStore.cs, FakeDialogService.cs (T1/T2)
  StringsTests.cs, GameCardViewModelTests.cs, MainViewModel*Tests.cs, ErrorMessagesTests.cs
```

Decisiones mías (revisar): `tests/gui/` no estaba en la estructura del proyecto y se crea aquí (aprobada por el desarrollador el 2026-11-23 y ya reflejada en el `README.md`); `TestPaths` se duplica también en los tests del GUI; los dobles de test (`FakeFileSystem`, `InMemoryGamesStore`) se **duplican** en los tests del GUI para no acoplar los dos proyectos de test; `IDialogService` crece por tareas en lugar de definirse entero al principio, para que cada tarea deje la app con diálogos reales y funcionando.

---

### Tarea 0: Proyecto Avalonia y proyecto de tests — **[Hecha]**

**Files:**
- Create: `src/gui/ModEasyHub.Gui/…` (proyecto Avalonia), `tests/gui/ModEasyHub.Gui.Tests/ModEasyHub.Gui.Tests.csproj`
- Create: `tests/gui/ModEasyHub.Gui.Tests/TestDoubles/TestPaths.cs` (copia de la de core, con la misma firma `TestPaths.Exe(string name)`)
- Modify: `epsilon-modeasy-hub.sln`
- Delete: `src/gui/DELETE_ME.md`

**Interfaces:**
- Produces: aplicación que arranca y muestra una ventana vacía titulada "ModEasy Hub"; el proyecto GUI referencia a `ModEasyHub.Core` y añade `CommunityToolkit.Mvvm`; el proyecto de tests referencia al GUI.

- [x] **Paso 1: Decidir la versión de Avalonia.** Plantillas instaladas; versión 12.2.0, que soporta `net10.0` (la plantilla usa `net11.0` por defecto, se fuerza `-f net10.0`).
- [x] **Paso 2: Crear el proyecto GUI** `ModEasyHub.Gui` en `src/gui/`, añadido a la solución y con referencia a `ModEasyHub.Core`. `MainWindow` movida a `Views/` (namespace `ModEasyHub.Gui.Views`), título "ModEasy Hub".
- [x] **Paso 3: Añadir `CommunityToolkit.Mvvm`** (8.4.0).
- [x] **Paso 4: Crear el proyecto de tests** `ModEasyHub.Gui.Tests` (xUnit, `net10.0`) en `tests/gui/`, referenciando al GUI y a core, y añadirlo a la solución (carpetas `gui` bajo `src` y `tests`).
- [x] **Paso 5: Verificar.** `dotnet build` sin errores ni avisos; `dotnet test` 54 de 54 (los de core); `dotnet run` arranca la app.
- [ ] **Paso 6: Punto de revisión del desarrollador.** Mensaje de commit sugerido: `Add Avalonia GUI project and GUI test project`.

---

### Tarea 1: Recursos de texto, estado vacío y composición

**Files:**
- Create: `Resources/Strings.resx`, `Resources/Strings.Designer.cs`, `ViewModels/MainViewModel.cs`
- Create: `tests/gui/ModEasyHub.Gui.Tests/TestDoubles/FakeFileSystem.cs`, `InMemoryGamesStore.cs`
- Modify: `Views/MainWindow.axaml`, `App.axaml.cs`
- Test: `tests/gui/ModEasyHub.Gui.Tests/StringsTests.cs`, `MainViewModelLoadTests.cs`

**Interfaces:**
- Produces: clase estática `Strings` con una propiedad `string` por clave. Claves y valores exactos (los textos de `LoadFailedMessage` y `ReloadButton` son propuesta mía, a confirmar):

| Clave | Texto |
|---|---|
| `AppTitle` | ModEasy Hub |
| `MyGamesTitle` | My games |
| `AddGameButton` | + Add game |
| `EmptyState` | No games added yet. |
| `NotFoundLabel` | Not found |
| `RemoveButton` | Remove |
| `RemoveConfirmTitle` | Remove game |
| `RemoveConfirmMessage` | Remove this game from the list? Your game files will not be deleted. |
| `CancelButton` | Cancel |
| `OkButton` | OK |
| `ErrorTitle` | Something went wrong |
| `InfoTitle` | Notice |
| `PickExeTitle` | Select a game executable |
| `PickExeFilterName` | Windows executable (*.exe) |
| `ErrorNotExeFile` | Please select an .exe file. |
| `ErrorFileNotFound` | The selected file does not exist. |
| `ErrorAlreadyAdded` | This game is already added. |
| `ErrorGameNotInList` | This game is no longer in the list. |
| `ErrorSaveFailed` | The games list could not be saved. Your changes may be lost if the app closes. |
| `CorruptConfigMessage` | The games list file could not be read. It was kept as a backup and a new empty list was started. |
| `LoadFailedMessage` | The games list could not be loaded. Your saved games have not been changed. |
| `ReloadButton` | Reload |

- Produces: `public sealed partial class MainViewModel : ObservableObject` con constructor `MainViewModel(GameLibrary library)`, `bool IsEmpty` (observable; `true` cuando la lista no tiene juegos), `Task InitializeAsync()` (llama a `library.Load()` y actualiza `IsEmpty`) y los textos `Title`, `AddGameText`, `EmptyStateText` (desde `Strings`).
- Pantalla (`MainWindow`): título de la ventana `Strings.AppTitle`; con `IsEmpty`, mensaje "No games added yet." y, **en el centro, el único botón "+ Add game"**. El botón **todavía no hace nada**. Ningún texto fijo en el XAML: todo con `{x:Static}` o `{Binding}`. Tamaño inicial razonable con mínimo (decisión del builder).
- Composición en `App.OnFrameworkInitializationCompleted`: `JsonGamesStore(AppDataPaths.GetGamesFilePath())`, `PhysicalFileSystem`, `GameLibrary`, `MainViewModel`; asignar el `DataContext` de la ventana y llamar a `InitializeAsync()` cuando la ventana se abre.
- Dobles de test: `FakeFileSystem(params string[] existing)` con `Add(string)`/`Remove(string)`; `InMemoryGamesStore` con `Games` inicial opcional, `RecoveredFromCorruption`, `SaveCalls`, `ThrowOnLoad` y `ThrowOnSave` (iguales a los de core).

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
// StringsTests
[Fact] public void EveryStringKey_IsNonEmpty()
{ var props = typeof(Strings).GetProperties(BindingFlags.Public | BindingFlags.Static)
                             .Where(p => p.PropertyType == typeof(string));
  Assert.Equal(22, props.Count());
  foreach (var p in props) Assert.False(string.IsNullOrWhiteSpace((string?)p.GetValue(null)), p.Name); }

[Fact] public void AddGameButton_IsExactEnglishText() { Assert.Equal("+ Add game", Strings.AddGameButton); }

// MainViewModelLoadTests
[Fact] public async Task Initialize_NoGames_IsEmptyTrue()
{ await vm.InitializeAsync(); Assert.True(vm.IsEmpty); }

[Fact] public async Task Initialize_WithStoredGames_IsEmptyFalse()
{ /* store con Alpha y Beta, fs con ambos */ await vm.InitializeAsync(); Assert.False(vm.IsEmpty); }

[Fact] public void Texts_AreEnglishFromStrings() { Assert.Equal("My games", vm.Title); Assert.Equal("+ Add game", vm.AddGameText); Assert.Equal("No games added yet.", vm.EmptyStateText); }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "StringsTests|MainViewModelLoadTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** `Strings.resx` (cultura neutra, inglés, 22 claves, usable con `{x:Static}`), `MainViewModel`, los dobles de test, `MainWindow.axaml` y la composición en `App.axaml.cs`.
- [ ] **Paso 4: Ejecutar.** Run: `dotnet test`. Esperado: PASAN.
- [ ] **Paso 5: Qué verás al ejecutar.** Run: `dotnet run --project src/gui/ModEasyHub.Gui`. Esperado: ventana "ModEasy Hub" con "My games", "No games added yet." y un único botón "+ Add game" centrado (que aún no hace nada).
- [ ] **Paso 6: Punto de revisión del desarrollador.**

---

### Tarea 2: Añadir un juego y verlo en tarjetas

**Files:**
- Create: `Services/IDialogService.cs`, `Services/AvaloniaDialogService.cs`, `ViewModels/GameCardViewModel.cs`, `Views/GameCardView.axaml(.cs)`
- Create: `tests/gui/ModEasyHub.Gui.Tests/TestDoubles/FakeDialogService.cs`
- Modify: `ViewModels/MainViewModel.cs`, `Views/MainWindow.axaml`, `App.axaml.cs`
- Test: `GameCardViewModelTests.cs`, `MainViewModelLoadTests.cs` (ampliar), `MainViewModelAddTests.cs`

**Interfaces:**
- Consumes: `GameLibrary`, `GameItem`, `GameStatus` (core).
- Produces:
  - `public interface IDialogService { Task<string?> PickExeAsync(); }` (crece en T3 y T4).
  - `AvaloniaDialogService(Window owner) : IDialogService`: `PickExeAsync` abre el selector del `StorageProvider` de la ventana, una sola selección, título `Strings.PickExeTitle`, filtro de nombre `Strings.PickExeFilterName` y **patrones `*.exe` y `*.EXE`** (en Linux los patrones distinguen mayúsculas); devuelve la ruta local o `null` si se cancela.
  - `public sealed class GameCardViewModel(GameItem item)` con `Guid Id`, `string Name` y `string ExePath` (para el tooltip). (`IsNotFound` y `NotFoundText` llegan en la T5; `RemoveText` en la T4.)
  - `MainViewModel` pasa a `MainViewModel(GameLibrary library, IDialogService dialogs)`, y gana `ObservableCollection<GameCardViewModel> Games`, un método privado `Refresh()` (rellena `Games` desde `library.GetGames()` y actualiza `IsEmpty`) e `IAsyncRelayCommand AddGameCommand`.
  - Flujo de `AddGameCommand`: `dialogs.PickExeAsync()`; si devuelve `null` (cancelar), no hace nada; si devuelve una ruta, `library.Add(ruta)`; si tiene éxito, `Refresh()`. **Provisional:** si `Add` falla, de momento se ignora sin aviso (la T3 lo cubre). Mientras el selector está abierto, `CanExecute` es `false` (comportamiento por defecto de `AsyncRelayCommand`).
  - `FakeDialogService`: `string? PathToPick`, contador `PickCalls` y, para el test de reentrada, un `TaskCompletionSource` opcional en `PickExeAsync`.
- Pantalla: cuadrícula de tarjetas (`ItemsControl` sobre `Games` con `WrapPanel`, con scroll). Cada `GameCardView` muestra, de arriba abajo: icono genérico (vector sencillo, igual para todos), nombre con recorte con puntos suspensivos si es largo; tooltip con `ExePath`. Cabecera con título "My games" y botón "+ Add game" a la derecha, **visible solo cuando hay juegos**. Con la lista vacía, solo el botón central de la T1; ahora **con función** (`AddGameCommand`).
- Composición: `AvaloniaDialogService(window)` y `MainViewModel(library, dialogs)`.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
// GameCardViewModelTests
[Fact] public void ExposesGameData()
{ var g = Game.FromExePath(TestPaths.Exe("Alpha")); var vm = new GameCardViewModel(new(g, GameStatus.Found));
  Assert.Equal(g.Id, vm.Id); Assert.Equal("Alpha", vm.Name); Assert.Equal(g.ExePath, vm.ExePath); }

// MainViewModelLoadTests (ampliar; el constructor ya lleva dialogs)
[Fact] public async Task Initialize_WithStoredGames_ShowsOneCardPerGame()
{ /* store con Alpha y Beta, fs con ambos */ await vm.InitializeAsync();
  Assert.Equal(new[]{"Alpha","Beta"}, vm.Games.Select(g => g.Name)); }

// MainViewModelAddTests
[Fact] public async Task AddGame_ValidExe_AppearsInGamesAndIsNotEmpty()
{ dialogs.PathToPick = exe; fs.Add(exe); await vm.InitializeAsync();
  await vm.AddGameCommand.ExecuteAsync(null);
  Assert.Equal("Alpha", Assert.Single(vm.Games).Name); Assert.False(vm.IsEmpty); }

[Fact] public async Task AddGame_Persists_AcrossNewViewModelOnSameFile()
{ /* JsonGamesStore real en carpeta temporal + PhysicalFileSystem con un .exe vacío real;
     vm1 añade; se crea vm2 nueva con otra GameLibrary sobre el mismo archivo; vm2.InitializeAsync() → 1 tarjeta "Alpha" */ }

[Fact] public async Task AddGame_PickerCancelled_DoesNothing()
{ dialogs.PathToPick = null; await vm.AddGameCommand.ExecuteAsync(null);
  Assert.Empty(vm.Games); Assert.Equal(0, store.SaveCalls); }

[Fact] public async Task AddGame_WhilePickerOpen_CannotExecuteAgain()
{ /* FakeDialogService con TaskCompletionSource en PickExeAsync;
     var running = vm.AddGameCommand.ExecuteAsync(null);
     Assert.False(vm.AddGameCommand.CanExecute(null));
     liberar el TCS con null; await running; Assert.True(vm.AddGameCommand.CanExecute(null));
     Assert.Equal(1, dialogs.PickCalls); */ }
```

(`TestPaths.Exe(name)` está duplicado en los tests del GUI con la misma firma que en core.)

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "GameCardViewModelTests|MainViewModel"`. Esperado: FALLA. El test de reentrada probablemente pase ya al implementar el comando, porque `AsyncRelayCommand` bloquea la reentrada por defecto: sirve como test de regresión, no como paso rojo.
- [ ] **Paso 3: Implementar** `IDialogService` (solo `PickExeAsync`), `AvaloniaDialogService`, `GameCardViewModel`, `Games`/`Refresh()`/`AddGameCommand`, `GameCardView`, la cuadrícula en `MainWindow` y la composición.
- [ ] **Paso 4: Ejecutar.** Run: `dotnet test`. Esperado: PASAN.
- [ ] **Paso 5: Qué verás al ejecutar.** Run: `dotnet run --project src/gui/ModEasyHub.Gui`. Esperado: "+ Add game" abre el selector y solo deja elegir `.exe`; al elegir uno aparece una tarjeta con el nombre sin extensión y, al pasar el ratón, la ruta completa. Cancelar no hace nada. Cierras la app, la abres y el juego sigue ahí. Con un juego, el botón pasa a la cabecera. (Un duplicado o un archivo no válido todavía no muestra aviso: es la T3.)
- [ ] **Paso 6: Punto de revisión del desarrollador.**

---

### Tarea 3: Avisos de error al añadir

**Files:**
- Create: `ViewModels/ErrorMessages.cs`, `Views/MessageDialog.axaml(.cs)`
- Modify: `Services/IDialogService.cs`, `Services/AvaloniaDialogService.cs`, `ViewModels/MainViewModel.cs`, `TestDoubles/FakeDialogService.cs`
- Test: `ErrorMessagesTests.cs`, `MainViewModelAddTests.cs` (ampliar)

**Interfaces:**
- Produces:
  - `IDialogService` gana `Task ShowMessageAsync(string title, string message)`. `AvaloniaDialogService.ShowMessageAsync` abre un `MessageDialog` modal con un único botón `Strings.OkButton`.
  - `FakeDialogService` gana `List<(string Title, string Message)> Messages`.
  - `public static class ErrorMessages { public static string For(GameLibraryError error); }` con la correspondencia: `NotExeFile`→`Strings.ErrorNotExeFile`, `FileNotFound`→`Strings.ErrorFileNotFound`, `AlreadyAdded`→`Strings.ErrorAlreadyAdded`, `GameNotInList`→`Strings.ErrorGameNotInList`, `SaveFailed`→`Strings.ErrorSaveFailed`, `LoadFailed`→`Strings.LoadFailedMessage` (reutiliza la clave existente; siguen siendo 22 claves). `LoadFailed` no debería llegar desde `Add`/`Remove` porque los comandos se bloquean con la carga fallida (T6), pero el mapeo debe existir.
- Comportamiento: si `library.Add` falla, `dialogs.ShowMessageAsync(Strings.ErrorTitle, ErrorMessages.For(error))` y después `Refresh()` (necesario en `SaveFailed`, porque el juego queda en memoria). Esto sustituye al "ignorar en silencio" provisional de la T2.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Theory]
[InlineData(GameLibraryError.NotExeFile, "Please select an .exe file.")]
[InlineData(GameLibraryError.FileNotFound, "The selected file does not exist.")]
[InlineData(GameLibraryError.AlreadyAdded, "This game is already added.")]
[InlineData(GameLibraryError.GameNotInList, "This game is no longer in the list.")]
[InlineData(GameLibraryError.SaveFailed, "The games list could not be saved. Your changes may be lost if the app closes.")]
[InlineData(GameLibraryError.LoadFailed, "The games list could not be loaded. Your saved games have not been changed.")]
public void For_MapsEveryError(GameLibraryError e, string text) { Assert.Equal(text, ErrorMessages.For(e)); }

[Fact] public void For_CoversEveryEnumValue()
{ foreach (var e in Enum.GetValues<GameLibraryError>()) Assert.False(string.IsNullOrWhiteSpace(ErrorMessages.For(e))); }

[Fact] public async Task AddGame_Duplicate_ShowsAlreadyAddedMessage_AndKeepsOneCard()
{ /* añadir dos veces el mismo exe */
  var (title, msg) = Assert.Single(dialogs.Messages);
  Assert.Equal("Something went wrong", title); Assert.Equal("This game is already added.", msg);
  Assert.Single(vm.Games); }

[Fact] public async Task AddGame_NotAnExe_ShowsNotExeMessage() { /* PathToPick = ruta .txt */ }

[Fact] public async Task AddGame_Success_ShowsNoMessage() { /* Assert.Empty(dialogs.Messages) */ }

[Fact] public async Task AddGame_SaveFails_ShowsMessage_AndCardStillShown()
{ store.ThrowOnSave = true; /* tras Add: 1 mensaje ErrorSaveFailed y 1 tarjeta */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "ErrorMessagesTests|MainViewModelAddTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** `ErrorMessages.For`, `ShowMessageAsync` (interfaz, real y doble), `MessageDialog` y el manejo de errores en `AddGameCommand`.
- [ ] **Paso 4: Ejecutar.** Run: `dotnet test`. Esperado: PASAN.
- [ ] **Paso 5: Qué verás al ejecutar.** Elegir el mismo `.exe` dos veces muestra "This game is already added." en una ventana modal con "OK", sin tarjeta duplicada. (Un archivo que no es `.exe` no se puede elegir con el selector; ese caso queda cubierto por el test.)
- [ ] **Paso 6: Punto de revisión del desarrollador.**

---

### Tarea 4: Quitar un juego con confirmación

**Files:**
- Modify: `Services/IDialogService.cs`, `Services/AvaloniaDialogService.cs`, `Views/MessageDialog.axaml(.cs)`, `ViewModels/GameCardViewModel.cs`, `ViewModels/MainViewModel.cs`, `Views/GameCardView.axaml`, `TestDoubles/FakeDialogService.cs`
- Test: `MainViewModelRemoveTests.cs`, `GameCardViewModelTests.cs` (ampliar)

**Interfaces:**
- Produces:
  - `IDialogService` gana `Task<bool> ConfirmAsync(string title, string message, string confirmText)`. `AvaloniaDialogService.ConfirmAsync` abre un `MessageDialog` modal con el título y el mensaje dados, botón de confirmar con `confirmText` y botón `Strings.CancelButton`; devuelve `true` solo si se pulsa confirmar. Cerrar la ventana equivale a cancelar.
  - `FakeDialogService` gana `bool ConfirmResult`, contador `ConfirmCalls` y `string? LastConfirmMessage`.
  - `GameCardViewModel` gana `string RemoveText` (= `Strings.RemoveButton`).
  - `IAsyncRelayCommand<GameCardViewModel> RemoveGameCommand`. Flujo: `dialogs.ConfirmAsync(Strings.RemoveConfirmTitle, Strings.RemoveConfirmMessage, Strings.RemoveButton)`; si es `true`, `library.Remove(card.Id)`; si falla, mensaje con `ErrorMessages.For`; siempre `Refresh()` al terminar. Si es `false`, no se hace nada.
- Pantalla: cada tarjeta gana un botón "Remove" con `Command` apuntando al `RemoveGameCommand` del `MainViewModel` y `CommandParameter` = la propia tarjeta.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void Card_RemoveText_ComesFromStrings() { Assert.Equal("Remove", cardVm.RemoveText); }

[Fact] public async Task Remove_Confirmed_RemovesCard_AndShowsEmptyStateWhenLast()
{ dialogs.ConfirmResult = true; /* vm con Alpha */
  await vm.RemoveGameCommand.ExecuteAsync(vm.Games[0]);
  Assert.Empty(vm.Games); Assert.True(vm.IsEmpty); }

[Fact] public async Task Remove_AsksConfirmation_WithListOnlyMessage()
{ await vm.RemoveGameCommand.ExecuteAsync(vm.Games[0]);
  Assert.Equal(1, dialogs.ConfirmCalls);
  Assert.Equal("Remove this game from the list? Your game files will not be deleted.", dialogs.LastConfirmMessage); }

[Fact] public async Task Remove_Declined_ChangesNothing()
{ dialogs.ConfirmResult = false; /* tras Execute: sigue la tarjeta y store.SaveCalls no aumenta */ }

[Fact] public async Task Remove_NotFoundGame_CanBeRemoved()
{ /* fs sin el exe; ConfirmResult = true; la tarjeta desaparece */ }

[Fact] public async Task Remove_SaveFails_ShowsMessage_AndCardIsGone()
{ /* store.ThrowOnSave = true tras Initialize; mensaje ErrorSaveFailed; Games vacío */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "MainViewModelRemoveTests|GameCardViewModelTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** `ConfirmAsync` (interfaz, real y doble), el botón de confirmación en `MessageDialog`, `RemoveText`, `RemoveGameCommand` y el botón en `GameCardView`.
- [ ] **Paso 4: Ejecutar.** Run: `dotnet test`. Esperado: PASAN.
- [ ] **Paso 5: Qué verás al ejecutar.** "Remove" pide confirmación con el mensaje de "solo de la lista"; cancelar no cambia nada; aceptar quita la tarjeta (y, si era la última, vuelve el estado vacío con el botón central). El `.exe` sigue en el disco.
- [ ] **Paso 6: Punto de revisión del desarrollador.**

---

### Tarea 5: Estado "Not found" en la tarjeta

**Files:**
- Modify: `ViewModels/GameCardViewModel.cs`, `Views/GameCardView.axaml`
- Test: `GameCardViewModelTests.cs` (ampliar), `MainViewModelLoadTests.cs` (ampliar)

**Interfaces:**
- Produces: `GameCardViewModel` gana `bool IsNotFound` (`true` si `GameStatus.NotFound`) y `string NotFoundText` (= `Strings.NotFoundLabel`).
- Pantalla: la tarjeta muestra el texto "Not found" solo si `IsNotFound`, **sin estilo especial** (la decoración no está decidida). La entrada se conserva y se puede quitar como cualquier otra.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void NotFoundStatus_SetsIsNotFound() { /* GameStatus.NotFound → IsNotFound == true; Found → false */ }

[Fact] public void NotFoundText_ComesFromStrings() { Assert.Equal("Not found", cardVm.NotFoundText); }

[Fact] public async Task Initialize_MissingExe_ShowsNotFoundCard()
{ /* store con Alpha; fs sin el exe */ await vm.InitializeAsync(); Assert.True(Assert.Single(vm.Games).IsNotFound); }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "GameCardViewModelTests|MainViewModelLoadTests"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** `IsNotFound`, `NotFoundText` y el texto condicional en `GameCardView`.
- [ ] **Paso 4: Ejecutar.** Run: `dotnet test`. Esperado: PASAN.
- [ ] **Paso 5: Qué verás al ejecutar.** Con la app cerrada, renombra el `.exe` de un juego añadido y ábrela: la tarjeta sigue ahí con el texto "Not found". Se puede quitar con normalidad.
- [ ] **Paso 6: Punto de revisión del desarrollador.**

---

### Tarea 6: Archivo corrupto y carga fallida con "Reload"

**Files:**
- Modify: `ViewModels/MainViewModel.cs`, `Views/MainWindow.axaml`
- Test: `MainViewModelLoadTests.cs` (ampliar), `MainViewModelAddTests.cs` y `MainViewModelRemoveTests.cs` (un test cada uno)

**Interfaces:**
- Produces, en `MainViewModel`:
  - `bool IsLoadFailed` (observable; `true` si la última carga devolvió `LoadOutcome.Failed`). `IsEmpty` pasa a ser `true` cuando `Games` está vacío **y la carga no falló**.
  - `Task LoadAsync()` (sustituye al `Load()` de las tareas anteriores): llama a `library.Load()`, guarda el `LoadOutcome` (fija `IsLoadFailed`), si es `RecoveredFromCorruption` muestra una vez `dialogs.ShowMessageAsync(Strings.InfoTitle, Strings.CorruptConfigMessage)` y llama a `Refresh()`. Con `Failed` **no** se muestra el aviso de corrupto: se muestra el estado de carga fallida. `InitializeAsync` y `ReloadCommand` lo usan (con `await`).
  - `IAsyncRelayCommand ReloadCommand` (asíncrono porque puede mostrar el aviso de corrupto): vuelve a llamar a `LoadAsync()`.
  - Textos `LoadFailedText` y `ReloadText` (desde `Strings`).
  - `AddGameCommand` y `RemoveGameCommand`: `CanExecute` es `false` mientras `IsLoadFailed` sea `true` (usar `NotifyCanExecuteChangedFor`).
- Pantalla: con `IsLoadFailed`, mensaje `LoadFailedText` y botón "Reload" (`ReloadCommand`) en el centro; se ocultan la cuadrícula, el estado vacío y el botón de añadir.

- [ ] **Paso 1: Escribir los tests que fallan**

```csharp
[Fact] public void Texts_Reload_AreEnglishFromStrings() { Assert.Equal("Reload", vm.ReloadText); }

[Fact] public async Task Initialize_LoadFails_IsLoadFailedTrue_NotEmpty_NoCards()
{ store.ThrowOnLoad = true; await vm.InitializeAsync();
  Assert.True(vm.IsLoadFailed); Assert.False(vm.IsEmpty); Assert.Empty(vm.Games); Assert.Equal(0, store.SaveCalls); }

[Fact] public async Task Reload_AfterFailure_ShowsGames_AndClearsFailedState()
{ /* store con Alpha, ThrowOnLoad = true; Initialize; ThrowOnLoad = false; await vm.ReloadCommand.ExecuteAsync(null);
     Assert.False(vm.IsLoadFailed); Assert.Single(vm.Games); }

[Fact] public async Task Reload_StillFailing_KeepsFailedState() { /* ThrowOnLoad sigue en true tras `await ReloadCommand.ExecuteAsync(null)` → IsLoadFailed true */ }

[Fact] public async Task AddGame_WhileLoadFailed_CannotExecute()
{ store.ThrowOnLoad = true; await vm.InitializeAsync(); Assert.False(vm.AddGameCommand.CanExecute(null)); }

[Fact] public async Task Remove_WhileLoadFailed_CannotExecute() { /* ThrowOnLoad = true; Initialize; RemoveGameCommand.CanExecute(cualquier tarjeta) == false (o sin tarjetas: comprobar IsLoadFailed) */ }

[Fact] public async Task Initialize_RecoveredFromCorruption_ShowsNoticeOnce_AndEmptyList()
{ store.RecoveredFromCorruption = true; await vm.InitializeAsync();
  var (title, msg) = Assert.Single(dialogs.Messages);
  Assert.Equal("Notice", title);
  Assert.Equal("The games list file could not be read. It was kept as a backup and a new empty list was started.", msg);
  Assert.True(vm.IsEmpty); }

[Fact] public async Task Initialize_Normal_ShowsNoNotice() { await vm.InitializeAsync(); Assert.Empty(dialogs.Messages); }

[Fact] public async Task Initialize_LoadFailed_ShowsNoCorruptNotice() { store.ThrowOnLoad = true; await vm.InitializeAsync(); Assert.Empty(dialogs.Messages); }

[Fact] public async Task Reload_FindsCorruptFile_ShowsNotice() { /* Initialize con ThrowOnLoad; luego ThrowOnLoad=false y RecoveredFromCorruption=true; `await ReloadCommand.ExecuteAsync(null)` → 1 aviso */ }
```

- [ ] **Paso 2: Ejecutar.** Run: `dotnet test --filter "MainViewModel"`. Esperado: FALLA.
- [ ] **Paso 3: Implementar** `LoadAsync`, `IsLoadFailed`, `ReloadCommand`, el bloqueo de los comandos y el estado de carga fallida en `MainWindow`.
- [ ] **Paso 4: Ejecutar toda la suite.** Run: `dotnet test`. Esperado: todos los tests (core y GUI) PASAN.
- [ ] **Paso 5: Qué verás al ejecutar.** Con la app cerrada, estropea `games.json`: al abrir sale el aviso de la copia de seguridad, la lista queda vacía y existe `games.json.<fecha>.bak`. Con el archivo ilegible (en Linux, `chmod 000`): se ve el mensaje de carga fallida y "Reload", sin poder añadir ni quitar; al devolver los permisos y pulsar "Reload" aparece la lista y todo se desbloquea.
- [ ] **Paso 6: Punto de revisión del desarrollador.**

---

### Tarea 7: Comprobación manual y cierre

**Files:**
- Create: `docs/gui-smoke-checklist1.md` solo si el desarrollador lo pide (si no, la lista queda aquí y se marca a mano).

Hacer en **Windows** y en **Linux** (en Linux, con un `.exe` cualquiera, aunque no se pueda ejecutar):

- [ ] **Primera ejecución:** sin archivo de configuración, aparece el estado vacío sin errores, con un solo botón "+ Add game" en el centro.
- [ ] **Carga fallida:** con la app cerrada, hacer ilegible `games.json` (en Linux, `chmod 000`); al abrir se ve el mensaje de carga fallida y "Reload", y no se puede añadir ni quitar. Devolver los permisos y pulsar "Reload": aparece la lista y todo se desbloquea. El archivo no se ha modificado.
- [ ] **Añadir:** "+ Add game" abre el selector y solo deja elegir `.exe`; al elegir uno aparece una tarjeta con el nombre sin extensión.
- [ ] **Tooltip:** al pasar el ratón por la tarjeta se ve la ruta completa.
- [ ] **Cancelar el selector:** no pasa nada.
- [ ] **Duplicado:** elegir el mismo `.exe` muestra "This game is already added." y no crea otra tarjeta.
- [ ] **Persistencia:** cerrar la app, volver a abrirla; el juego sigue ahí. El archivo `games.json` está en la ruta estándar de datos de usuario (`%APPDATA%\EpsilonModEasyHub\` en Windows, `~/.config/EpsilonModEasyHub/` en Linux).
- [ ] **No encontrado:** cerrar la app, renombrar el `.exe`, abrirla; la tarjeta sigue con el texto "Not found".
- [ ] **Quitar:** "Remove" pide confirmación con el mensaje de "solo de la lista"; cancelar no cambia nada; aceptar quita la tarjeta y **no borra el `.exe` del disco**.
- [ ] **Archivo corrupto:** con la app cerrada, estropear `games.json`; al abrir se muestra el aviso, la lista queda vacía y existe una copia `games.json.<fecha>.bak`.
- [ ] **Nombre y ruta largos:** un `.exe` con nombre muy largo no desborda la tarjeta.
- [ ] **Textos:** no hay ningún texto en español ni fijo fuera de `Strings.resx`.

- [ ] **Paso final: Punto de revisión del desarrollador** y decisión sobre la decoración de "Not found" (queda pendiente por tu decisión, según [gui-version1.md](gui-version1.md)).

---

## Auto-revisión (hecha al reescribir el plan)

- **Cobertura de la spec:** pantalla única con título, botón y tarjetas (T1, T2); icono genérico y tooltip con la ruta (T2); estado vacío (T1); añadir con selector solo `.exe` (T2); duplicados y errores con aviso (T3); quitar con confirmación solo de la lista (T4); "Not found" sin decoración (T5); persistencia (T2); archivo corrupto (T6); carga fallida con "Reload" (T6); textos en inglés y traducibles (T1); MVVM con diálogos sustituibles (T2, T3, T4). Todos los tests de la spec tienen tarea.
- **Qué cambió respecto al plan anterior:** el orden, no el alcance. Los 22 textos, los nombres de clases y los tests son los mismos; solo se reparten por rebanadas. La antigua T9 (ventana), T10 (tarjeta) y T11 (diálogos y composición) se reparten entre T1 a T4; la antigua T8 (corrupto) se une a la carga fallida en la T6.
- **Fuera del plan, a propósito:** segunda pantalla, editar nombre, lanzar juego, icono real, decoración de "Not found", pruebas de ventanas reales.
- **Consistencia con core:** usa exactamente `GameLibrary(IGamesStore, IFileSystem)`, `Load() -> LoadOutcome`, `GetGames()`, `Add(string)`, `Remove(Guid)`, `OperationResult`, `GameLibraryError` (incluido `LoadFailed`) y `GameItem/GameStatus`.
- **Decisiones mías** (revisar): `IDialogService` crece por tareas (un método por tarea); patrón `*.exe` y `*.EXE` en el selector; el título de las ventanas de aviso y error sale de `ErrorTitle` e `InfoTitle`; hasta la T3 los fallos al añadir se ignoran en silencio (provisional); la T7 es una lista manual, no un archivo aparte.
