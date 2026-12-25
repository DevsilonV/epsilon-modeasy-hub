# Iconos de los juegos v1: progreso de la implementación (backlog)

Fecha: 2026-12-09 (sesión 5)
Estado: **hecho. Las 6 tareas (T1 a T6) están hechas. Nada commiteado todavía**: los commits los hace el desarrollador.

Plan seguido: `icons-implementation1.md`. Spec: `icons-version1.md`. Hermanos: `core-progress1.md`, `gui-progress1.md`.

> Convención: **[Hecho]** implementado y con tests en verde. **[Decidido]** lo dijo o confirmó el desarrollador. **[Decisión de Claude]** detalle que el plan no fijaba y que se resolvió por defecto; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Forma de trabajar

- **[Decidido]** Se ejecuta el plan con `superpowers:executing-plans`. El desarrollador pidió **T1 a T4 seguidas** (todo `core`), parar, luego T5 y luego T6.
- **[Decidido]** Claude no hace commits ni push. Se trabaja en `main`, sin worktree.
- Al empezar, el diseño (`icons-version1.md`) figuraba como "pendiente de aprobación"; el desarrollador lo dio por bueno al pedir la implementación, con el cambio de abajo sobre la limpieza tras corrupción.

## Decisiones del desarrollador en esta sesión

- **[Decidido]** **Tras recuperar un `games.json` corrupto no se limpian iconos huérfanos.** La spec decía que sí; se cambió porque la lista recuperada está vacía y todos los iconos parecerían huérfanos (aunque sus juegos sigan en el `.bak`). Solo se limpia con la carga normal (`Loaded`). El relleno de iconos que faltan sí se hace en los dos casos. Test: `Load_RecoveredFromCorruption_DeletesNoIcons` (comprobado con una mutación: si se limpia, el test falla).
- **[Decidido]** Los estilos de "Not found" (opacidad 50 % y rojo `#E57373`), que estaban sin commitear junto al spike, se conservan en `GameCardView.axaml`.

## Estado por tarea

| Tarea | Contenido | Estado | Tests nuevos |
|-------|-----------|--------|-------|
| T1 | `ExeIconReader`: icono más grande del PE, sobre `Stream`, sin leer el archivo entero | **[Hecho]** | 12 |
| T2 | `IFileSystem.OpenRead` (solo lectura, `FileShare.Read`) y dobles ampliados | **[Hecho]** | 3 |
| T3 | `IIconStore`, `FileIconStore`, `AppDataPaths.GetIconsDirectory` | **[Hecho]** | 10 |
| T4 | `GameLibrary` guarda, rellena, borra y limpia iconos; `GameItem.IconPath` | **[Hecho]** | 17 |
| T5 | GUI: `IconPath`/`HasIcon`, `IconPathToBitmapConverter`, composición; spike borrado | **[Hecho]** | 3 |
| T6 | Comprobación manual y este documento | **[Hecho]** | - |

Última verificación: `dotnet test` → **139 de 139 correctos** (96 de `core` y 43 del GUI), sin errores ni advertencias.

## Qué hay en el repositorio

```
src/core/ModEasyHub.Core/
  Icons/ExeIconReader.cs, IIconStore.cs, FileIconStore.cs      (nuevos)
  IO/IFileSystem.cs, PhysicalFileSystem.cs                      (+ OpenRead)
  Storage/AppDataPaths.cs                                       (+ GetIconsDirectory)
  Games/GameItem.cs                                             (+ IconPath)
  Games/GameLibrary.cs                                          (+ IIconStore opcional)
src/gui/ModEasyHub.Gui/
  Converters/IconPathToBitmapConverter.cs                       (nuevo)
  ViewModels/GameCardViewModel.cs, Views/GameCardView.axaml, App.axaml.cs
  Spike/                                                        (BORRADO)
tests/core/ModEasyHub.Core.Tests/
  Icons/ExeIconReaderTests.cs, FileIconStoreTests.cs
  IO/PhysicalFileSystemTests.cs
  Games/GameLibraryIconTests.cs
  TestDoubles/PeTestFile.cs, CountingStream.cs, InMemoryIconStore.cs, FakeFileSystem.cs (ampliado)
  Storage/AppDataPathsTests.cs (ampliado)
tests/gui/ModEasyHub.Gui.Tests/
  GameCardViewModelTests.cs (ampliado), TestDoubles/FakeFileSystem.cs (ampliado)
```

## Decisiones de Claude pendientes de revisar

1. **Test del icono mayor que el archivo (T1).** El plan decía "un recurso de 10 MB"; se usó 2 MiB, porque 10 MB lo rechaza el tope de 4 MiB y no la comprobación contra la longitud del archivo, que es lo que el test quiere probar. Para construirlo se añadió `PeTestFile.WithOversizedIconEntry()`.
2. **Errores de E/S en el lector (T1).** `ExeIconReader` devuelve `null` ante datos inválidos, pero deja pasar los errores de E/S del propio stream (`IOException`). `GameLibrary` los captura.
3. **Entrada del `.ico` (T1).** Copia los 12 primeros bytes de la entrada del grupo (tamaño, colores, planos, bits) en vez de recalcularlos del DIB como hacía el spike.
4. **Profundidad del directorio de recursos (T1).** Tipo → nombre → idioma → datos, con la forma exacta; lo que no encaje (por ejemplo, un subdirectorio donde debería haber datos) da "sin icono". Por eso un directorio cíclico termina.
5. **`FakeFileSystem` con contenido (T2).** Pasó de `HashSet` a `Dictionary`; se añadió `Distinct()` porque un test existente (`Add_SamePathWithDotDotSegments_FailsAlreadyAdded`) pasa la misma ruta dos veces al constructor.
6. **Test extra `Load_WhenOrphanDeleteFails_StillLoads` (T4).** Un fallo al borrar un huérfano no afecta a `Load`.
7. **`GetPath` en mejor esfuerzo (T4).** Un fallo de disco al buscar el icono en `GetGames` deja la tarjeta sin icono en vez de romper el listado.
8. **El convertidor captura cualquier excepción (T5).** Avalonia puede lanzar varios tipos al decodificar; el icono es decorativo. Coste: un fallo raro pasa en silencio.

## Comprobación manual (T6)

Hecha en Linux (Fedora).

- **[Hecho]** (desarrollador) Ventana: iconos en las tarjetas, añadir, `.exe` sin icono, `.exe` perdido, quitar y arranque con juego grande. Sin detalle punto por punto.
- **[Hecho]** (Claude, por terminal) Relleno al arrancar: sin carpeta `icons/`, la app creó un icono por juego (Mewgenics `.png`; Very Safe Dino Park `.ico` 256×256 desde DIB; wordpad y cmd `.png`). `file` los reconoce como imágenes válidas.
- **[Hecho]** (Claude) **Huérfano:** se copió `11111111-2222-3333-4444-555555555555.png` a `icons/`; al abrir la app se borró y los iconos de la lista quedaron intactos. `games.json` sin cambios.
- **[Hecho]** (Claude) **Carga fallida:** con `games.json` en `chmod 000` y un huérfano de prueba en `icons/`, al abrir la app **no se borró nada** (ni el huérfano) y `games.json` no cambió. Tras devolver los permisos, un arranque normal (en lugar de "Reload", que Claude no puede pulsar) limpió el huérfano.
- Se hizo copia de seguridad de `~/.config/EpsilonModEasyHub` antes de estas pruebas; al terminar, los datos quedaron idénticos a la copia.
- **[Pendiente]** Comprobación en Windows.

## Puntos abiertos (heredados del plan)

- **[Asumido]** Un `.exe` sin icono se reintenta en cada arranque (lectura pequeña de cabeceras). Guardar una marca de "sin icono" queda como mejora.
- **[Asumido]** Si una actualización del juego cambia el icono del `.exe`, el guardado no se refresca.
- **[Pendiente]** Revisión final del código por un revisor con contexto nuevo (ver abajo).

## Commits sugeridos

1. `Add PE icon reader` (T1)
2. `Add read-only OpenRead to IFileSystem` (T2)
3. `Add file-based icon store` (T3)
4. `Save, backfill and remove game icons in GameLibrary` (T4)
5. `Show game icons on cards and remove icon spike` (T5; incluye los estilos de "Not found")
