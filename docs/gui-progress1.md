# GUI v1: progreso de la implementación (backlog)

Fecha: 2026-11-25
Estado: **en curso. Tareas 0 a 4 hechas de 8 (T0 a T7). T0 a T3 commiteadas; T4 hecha, pendiente de revisión y commit.** Siguiente: T5.

Plan seguido: `gui-implementation1.md` (reordenado en rebanadas verticales el 2026-11-25). Spec: `gui-version1.md`. Hermano: `core-progress1.md` (`core` v1 completo, sin lo cual el GUI no arranca).

> Convención: **[Hecho]** implementado y con tests en verde. **[Decisión de Claude]** detalle que el plan no fijaba y que se resolvió por defecto; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Forma de trabajar

- **[Decidido]** Se ejecuta el plan con `superpowers:executing-plans`, **tarea a tarea**: al terminar cada una, Claude se detiene y el desarrollador revisa antes de pasar a la siguiente.
- **[Decidido]** Para el GUI no se hace `/brainstorming`: ya existe `gui-implementation1.md`.
- **[Decidido]** (2026-11-25) El plan se reordenó en **rebanadas verticales**: cada tarea añade una capacidad completa (ViewModel, vista y diálogos) y termina con la app ejecutable y un paso "Qué verás al ejecutar", para ver la mejora en cada paso. El alcance, las 22 claves de texto y los tests no cambiaron; solo el orden.
- **[Decidido]** Los tests se escriben primero y se comprueba que fallan antes de implementar.
- **[Decidido]** Claude no hace commits ni push. Los commits los hace el desarrollador.
- Se trabaja directamente en `main`, sin worktree.

## Entorno

- SDK de .NET `10.0.113`. Avalonia `12.2.0` (la plantilla usa `net11.0` por defecto; se fuerza `net10.0`). `CommunityToolkit.Mvvm` `8.4.0`. xUnit.
- Los comandos `dotnet` sin ruta de proyecto tardan: `dotnet build`/`dotnet test` sobre la solución pueden superar los 2 minutos la primera vez.

## Estado por tarea

| Tarea | Contenido | Estado | Tests |
|-------|-----------|--------|-------|
| T0 | Proyectos Avalonia y de tests, solución, `TestPaths` | **[Hecho]**, revisada y commiteada | 0 (compila; la app arranca) |
| T1 | `Strings.resx` (22 claves), `MainViewModel` mínimo, `MainWindow` con estado vacío, composición en `App` | **[Hecho]**, pendiente de revisión y commit | 5 |
| T2 | Selector real, `AddGameCommand`, tarjetas y persistencia | **[Hecho]**, pendiente de revisión y commit | 6 |
| T3 | `MessageDialog`, `ErrorMessages`, avisos de error al añadir | **[Hecho]**, pendiente de revisión y commit | 11 |
| T4 | Quitar con confirmación | **[Hecho]**, pendiente de revisión y commit | 6 |
| T5 | Texto "Not found" en la tarjeta | Pendiente | - |
| T6 | Archivo corrupto, carga fallida y "Reload" | Pendiente | - |
| T7 | Comprobación manual y cierre | Pendiente | - |

Última verificación: `dotnet test` → **82 de 82 correctos** (54 de `core` y 28 del GUI), sin errores ni advertencias. La app (`dotnet run`) arranca sin fallar; **Claude no ha visto la ventana**, el desarrollador debe comprobarla.

## Qué hay en el repositorio

Commiteado por el desarrollador: T0. Sin commitear: T1.

```
src/gui/ModEasyHub.Gui/
  ModEasyHub.Gui.csproj, Program.cs, App.axaml, App.axaml.cs, app.manifest
  Resources/Strings.resx, Strings.cs
  ViewModels/MainViewModel.cs
  Views/MainWindow.axaml(.cs)
tests/gui/ModEasyHub.Gui.Tests/
  ModEasyHub.Gui.Tests.csproj
  TestDoubles/TestPaths.cs, FakeFileSystem.cs, InMemoryGamesStore.cs
  StringsTests.cs, MainViewModelLoadTests.cs
```

- Se borró `src/gui/DELETE_ME.md`.
- La solución tiene carpetas `gui` bajo `src` y bajo `tests`.

## Decisiones de Claude pendientes de revisar

1. **Avalonia sin plantilla MVVM (T0).** Se usó `avalonia.app`, no `avalonia.mvvm`, porque el MVVM lo aporta `CommunityToolkit.Mvvm`.
2. **`MainWindow` en `Views/` (T0).** Se movió fuera de la raíz, con namespace `ModEasyHub.Gui.Views`, para seguir la estructura del plan.
3. **`app.manifest` y `AvaloniaUI.DiagnosticsSupport` (T0).** Se dejaron como vienen de la plantilla. El segundo solo se incluye en Debug.
4. **Plantillas actualizadas (T0).** Instalar `Avalonia.Templates` reemplazó la 12.2.0 por la más reciente. Es un cambio local de `dotnet new`, no del repositorio.
5. **`Strings.cs` escrito a mano (T1).** El plan decía `Strings.Designer.cs`. Se escribió una clase estática con un `ResourceManager` y una propiedad por clave; los textos siguen saliendo del `.resx`. Para traducir bastará con añadir `Strings.<cultura>.resx`.
6. **`ImplicitUsings` activado en el GUI (T1)**, igual que en `core`.
7. **`IsEmpty` empieza en `false` (T1).** Pasa a `true` solo tras cargar y comprobar que no hay juegos, para que el estado vacío no parpadee al arrancar.
8. **Tamaño de ventana (T1).** 800×500 con mínimo 480×320. El diseño visual final no está decidido.
9. **`IDialogService` crece por tareas.** `PickExeAsync` en la T2, `ShowMessageAsync` en la T3, `ConfirmAsync` en la T4. El constructor de `MainViewModel` pasa de `(library)` a `(library, dialogs)` en la T2, y `Load()` pasa a `LoadAsync()` en la T6.
10. **Fallos al añadir en silencio (provisional).** En la T2 un fallo de `Add` no muestra aviso; la T3 lo cierra.

## Puntos abiertos

- **[Pendiente]** La decoración de "Not found" no está decidida (se decide al cerrar la T7).
- **[Pendiente]** Confirmar los textos de `LoadFailedMessage` y `ReloadButton`, propuestos por Claude.
- **[Asumido]** El filtro del selector (`*.exe` y `*.EXE`) no mostraría `Game.Exe` en Linux; se acepta para la v1. El nombre del filtro "Windows executable (*.exe)" también se verá en Linux.
- **[Asumido]** El estado "Not found" se refresca solo al iniciar, añadir o quitar, no en vivo.
- **[Asumido]** El aviso de "no es `.exe`" no se puede probar a mano en la T3, porque el selector solo deja elegir `.exe`; solo lo cubre un test.
- **[Hecho]** Estado vacío (solo el botón central) reflejado en `gui-version1.md`. La corrección `tests/agents` → `tests/agent` ya consta en el `CLAUDE.md`.
- **[Pendiente]** `.gitignore` ignora `docs/*`, así que esta carpeta no se trackea en git. Es intencionado, según el desarrollador.

## Commits sugeridos (los hace el desarrollador)

- T0: `Add Avalonia GUI project and GUI test project` (ya commiteada).
- T1: `Add GUI strings, empty state and composition`.

## Siguiente paso

El desarrollador revisa y commitea T1. Después, T2 (selector de archivos real, `AddGameCommand`, tarjetas y persistencia).

## Notas de T2 y T3 (2026-12-02)

- **[Hecho]** T2: `IDialogService.PickExeAsync`, `AvaloniaDialogService` (filtro `*.exe` y `*.EXE`), `GameCardViewModel`, `GameCardView` (icono vectorial genérico, nombre recortado, tooltip con la ruta), `Games`/`Refresh()`/`AddGameCommand`, cuadrícula con `WrapPanel` y botón de cabecera visible solo con juegos.
- **[Hecho]** T3: `ShowMessageAsync`, `MessageDialog` (modal, botón OK), `ErrorMessages.For` (6 errores, 22 claves sin cambios). `AddGameCommand` avisa en cada fallo y hace `Refresh()` siempre (necesario con `SaveFailed`).
- **[Decisión de Claude]** El icono genérico es un mando de juego dibujado con un `Path` sencillo; el diseño visual no está decidido.
- **[Decisión de Claude]** `MessageDialog` usa `SizeToContent="Height"` con ancho fijo de 420 y se cierra con Enter/Esc (`IsDefault`/`IsCancel`).
- **[Pendiente]** Claude no ha visto las ventanas: la app arranca 8 s sin fallar, pero el selector, las tarjetas y el aviso de duplicado los debe comprobar el desarrollador.
- Commits sugeridos: T2 `Add game picker, cards and add command`; T3 `Add error dialogs when adding a game`.

## Notas de T4 (2026-12-02)

- **[Hecho]** `ConfirmAsync` (interfaz, real y doble), `RemoveText`, `RemoveGameCommand` (confirmar → `Remove` → aviso si falla → `Refresh()` siempre) y botón "Remove" en cada tarjeta, enlazado al comando de `MainViewModel` mediante `$parent[Window].DataContext`.
- **[Decisión de Claude]** `MessageDialog` sirve para aviso y para confirmación (`CreateConfirm`). En la confirmación **Enter y Esc cancelan**; confirmar exige pulsar el botón, por ser una acción destructiva.
- **[Decisión de Claude]** Cerrar la ventana de confirmación con la X equivale a cancelar (`ShowDialog<bool>` devuelve `false`).
- **[Pendiente]** Claude no ha visto la ventana: el desarrollador debe comprobar que "Remove" aparece en la tarjeta y que cancelar/aceptar funcionan.
- Commit sugerido: `Remove games with confirmation`.

## Notas de T5, T6 y T7 (2026-12-06)

- **[Hecho]** T5: `GameCardViewModel.IsNotFound` y `NotFoundText`; la tarjeta muestra "Not found" solo si el `.exe` no existe. Tests: 2 en `GameCardViewModelTests`, 1 en `MainViewModelLoadTests`.
- **[Hecho]** T6: `LoadAsync()` sustituye a `Load()`; `InitializeAsync` y `ReloadCommand` lo usan. `IsLoadFailed`, `LoadFailedText`, `ReloadText`. Con `RecoveredFromCorruption` se avisa una vez; con `Failed` no se avisa y se muestra el mensaje con "Reload". `AddGameCommand` y `RemoveGameCommand` quedan bloqueados con `IsLoadFailed`. `IsEmpty` es `false` si la carga falló.
- **[Decisión de Claude]** Propiedad nueva `ShowGames` (`!IsEmpty && !IsLoadFailed`) para ocultar cuadrícula y botón de cabecera con carga fallida. El plan no la contemplaba: sin ella se veía la cuadrícula vacía.
- **[Decisión de Claude]** Se descartó el test `AddGame_WhileLoadFailed_DoesNotOpenPicker`: `ExecuteAsync` ignora `CanExecute`, así que fallaba sin ser un fallo real. Lo cubre el test de `CanExecute`.
- **[Decidido]** (desarrollador, T7) Decoración de "Not found" = opción A: icono y nombre al 50 % de opacidad y texto "Not found" en rojo suave (`#E57373`). El botón "Remove" queda normal. Implementado con estilos en `GameCardView.axaml`.
- **[Hecho]** T7, punto "Textos": `grep` sobre `src/gui`; sin texto fijo ni español visible fuera de `Strings.resx` (solo comentarios de código y patrones `*.exe`).
- **[Hecho]** T7, resto de la lista manual: el desarrollador la ha probado y funciona ("parece que funciona todo bien"). No se anotó punto por punto.
- **[Asumido]** No consta si se probó en Windows y en Linux; el plan pedía ambos.
- **GUI v1 cerrado.** Tests: 54 de core y 40 de GUI, todos en verde.
- Commits sugeridos: T5 `Show Not found state on game cards`; T6 `Handle corrupt and unreadable games file with Reload`; T7 `Style Not found game cards`.
