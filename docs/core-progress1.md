# Core v1: progreso de la implementación (backlog)

Fecha: 2026-11-23 (sesión 3)
Estado: **en curso. Las 9 tareas (T0 a T8) están hechas. T0 a T6 commiteadas; T7 y T8 hechas, pendientes de revisión y commit.** `core` v1 completo.

Plan seguido: `core-implementation1.md`. Spec: `core-version1.md`. Contexto: `idea_inicial.md`.

> Convención: **[Hecho]** implementado y con tests en verde. **[Decisión de Claude]** detalle que el plan no fijaba y que se resolvió por defecto; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Forma de trabajar

- **[Decidido]** Se ejecuta el plan con `superpowers:executing-plans`, **tarea a tarea**: al terminar cada una, Claude se detiene y el desarrollador revisa antes de pasar a la siguiente. Excepción: el desarrollador puede pedir varias tareas juntas (se hicieron así la 2 y la 3).
- **[Decidido]** Claude explica el código en cada paso de cada tarea.
- **[Decidido]** Claude no hace commits ni push. Los commits los hace el desarrollador.
- Primer intento descartado: en una primera pasada Claude encadenó las tareas 0, 1 y parte de la 2 sin parar. El desarrollador lo interrumpió y se **borró todo** para rehacerlo tarea a tarea.
- Se trabaja directamente en `main`, sin worktree, para que el desarrollador revise el árbol de trabajo.

## Entorno

- SDK de .NET `10.0.113` instalado (comprobado con `dotnet --version`).
- Se usa el formato de solución `.sln` clásico (`dotnet new sln --format sln`), como indica el plan, porque .NET 10 genera `.slnx` por defecto.

## Estado por tarea

| Tarea | Contenido | Estado | Tests |
|-------|-----------|--------|-------|
| T0 | Esqueleto de solución, proyectos y `TestPaths` | **[Hecho]**, revisada | 0 (compila sin errores) |
| T1 | Modelo `Game` | **[Hecho]**, revisada | 3 |
| T2 | `GameLibraryError`, `OperationResult`, `GameItem`/`GameStatus` | **[Hecho]**, commiteada | 2 |
| T3 | `IGamesStore`, `JsonGamesStore` (guardar, cargar, corrupto; incluye el arreglo del `.tmp`) | **[Hecho]**, commiteada | 11 (5 sueltos + 6 casos de `Theory`) |
| T4 | `AppDataPaths` | **[Hecho]**, commiteada | 4 |
| T5 | `GameLibrary`: cargar y estado "no encontrado" (+ `LoadOutcome`) | **[Hecho]**, commiteada | 9 |
| T6 | `GameLibrary.Add` (incluye rechazo con carga fallida) | **[Hecho]**, commiteada | 11 |
| T7 | `GameLibrary.Remove` (incluye rechazo con carga fallida) | **[Hecho]**, pendiente de revisión y commit | 8 |
| T8 | Fallo al guardar (`SaveFailed`) | **[Hecho]**, pendiente de revisión y commit | 4 |

Última verificación: `dotnet test` → **54 de 54 correctos**, sin errores ni advertencias.

## Qué hay en el repositorio

Commiteado por el desarrollador: T0 a T6 (últimos commits: `GameLibrary and its stuff` y `GameLibrary - more funcions`). Sin commitear: T7 (`GameLibrary.Remove` y `GameLibraryRemoveTests.cs`) y T8 (`Persist` en `GameLibrary.cs` y `GameLibrarySaveFailureTests.cs`).

```
epsilon-modeasy-hub.sln
src/core/ModEasyHub.Core/
  Games/Game.cs, GameLibraryError.cs, OperationResult.cs, GameItem.cs, LoadOutcome.cs, GameLibrary.cs
  IO/IFileSystem.cs, PhysicalFileSystem.cs
  Storage/IGamesStore.cs, JsonGamesStore.cs, AppDataPaths.cs
tests/core/ModEasyHub.Core.Tests/
  TestDoubles/TestPaths.cs, FakeFileSystem.cs, InMemoryGamesStore.cs
  Games/GameTests.cs, OperationResultTests.cs, GameLibraryLoadTests.cs, GameLibraryAddTests.cs
  Storage/JsonGamesStoreTests.cs, AppDataPathsTests.cs
.gitignore   (añadidas entradas de .NET: bin/, obj/, *.user, TestResults/)
```

- Se borró `tests/core/DELETE_ME.md`. `src/core/TODO.md` se deja hasta que el desarrollador decida.
- `README.md`: nuevo apartado `## Structure` (sin `docs/`, que no se trackea) con `tests/gui/` incluida.

## Decisiones de Claude pendientes de revisar

1. **Error al leer el archivo de juegos (T3).** Si `games.json` existe pero no se puede leer (bloqueo por antivirus o sincronización, permisos, disco), se lanza `GamesStoreException`, no se trata como corrupto: el archivo no está dañado y arrancar con lista vacía haría que el siguiente guardado lo sobrescribiera. **[Decidido]** (sesión 3) En T5, `GameLibrary.Load()` captura la excepción y devuelve un resultado con estado `LoadFailed` (en lugar del `bool` actual). El GUI muestra un aviso con un botón **"Reload"** que reintenta la carga, y mientras tanto Add y Remove quedan bloqueados para no sobrescribir el archivo. Implica: nuevo texto en `Strings.resx` (y botón), test en T5 y ajuste de `InitializeAsync` en el plan del GUI (T3/T8). **[Hecho en T5]** `Load()` devuelve `LoadOutcome { Loaded, RecoveredFromCorruption, Failed }` en lugar del `bool`. Volver a llamar a `Load()` es la recarga (reemplaza la lista, no duplica). **[Decidido]** (sesión 3) (a) `GameLibrary` rechaza por sí mismo `Add` y `Remove` con `Failure(LoadFailed)` mientras la última carga haya fallado, para no sobrescribir un archivo ilegible (no depende solo del GUI). Solo un `Load()` con éxito lo levanta. **[Hecho en T6]** para `Add` (tests `Add_AfterFailedLoad_…` y `Add_AfterSuccessfulReload_…`). **[Hecho en T7]** también para `Remove` (tests `Remove_AfterFailedLoad_…` y `Remove_AfterSuccessfulReload_…`). (b) **[Hecho]** `gui-implementation1.md` ajustado al `LoadOutcome` y al botón "Reload".
2. **Copias `.bak` con el mismo segundo (T3).** Si ya existe una copia con el mismo sello de fecha, se añade `-1`, `-2`... al nombre para no pisarla.
3. **GUID inválido en el archivo (T3).** Un `id` que no sea un GUID válido hace fallar la deserialización y se trata como archivo corrupto, igual que un `id` vacío.

## Puntos abiertos

- **[Hecho]** Archivo `games.json.tmp` huérfano: `Save` lo borra en un `finally` (limpieza de mejor esfuerzo, sin ocultar el error original). Test `Save_WhenMoveFails_ThrowsAndLeavesNoTmpFile`. Ya commiteado.
- **[Asumido]** Una entrada "Not found" no se actualiza si el `.exe` se mueve: hay que quitarla y volver a añadirlo (el juego recibe otro `Id`). Una opción "Relocate" queda como idea futura, no apuntada aún en `ideas_version2.md`.
- **[Asumido]** El filtro del selector de archivos del GUI usa `*.exe` y `*.EXE`; en Linux no mostraría `Game.Exe`. Se acepta para la v1.
- **[Asumido]** El estado "Not found" del GUI se refresca solo al iniciar, añadir o quitar, no en vivo.
- **[Decidido]** (sesión 3) Estado vacío del GUI: solo el botón "+ Add game" en medio de la pantalla, sin duplicado en la cabecera. **[Hecho]** en `gui-implementation1.md` (T9). **[Hecho]** reflejado en `gui-version1.md`.
- **[Decidido]** (sesión 3) La carpeta de tests del agente es `tests/agent`. **[Pendiente]** corregir `tests/agents` en el `CLAUDE.md`.
- **[Decidido]** (sesión 3) La decoración de "Not found" se decide más adelante.
- **[Decidido]** (sesión 3) Se ignora `ideas_version2.md` por ahora.
- **[Pendiente]** `.gitignore` ignora `docs/*`, así que esta carpeta no se trackea en git. Es intencionado, según el desarrollador.

## Commits sugeridos (los hace el desarrollador)

- T0 a T4: ya commiteadas por el desarrollador.
- (referencia, T0): `Add solution skeleton and core projects` (el cambio del `README.md` va en un commit aparte: `Add Structure section to README`).
- T5 y T6: ya commiteadas por el desarrollador.
- T7: `Add GameLibrary.Remove`.
- T8: `Handle save failures in GameLibrary`.

## Siguiente paso

El desarrollador revisa y commitea T7 y T8. Con eso `core` v1 queda cerrado; el siguiente paso es el GUI (`gui-implementation1.md`).
