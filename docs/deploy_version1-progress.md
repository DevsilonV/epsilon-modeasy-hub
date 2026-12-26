# Despliegue v1 (releases del programa): progreso de la implementación (backlog)

Fecha: 2026-12-16
Estado: **T1 a T4 hechas y commiteadas, más un commit de correcciones tras la revisión final.** Sin push. Queda la comprobación manual (T4, paso 5).

Plan seguido: `deploy_version1-implementation.md`. Spec: `deploy_version1.md`.

> Convención: **[Hecho]** implementado y con tests en verde. **[Decisión de Claude]** detalle que el plan no fijaba; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Forma de trabajar

- El desarrollador pidió las cuatro tareas seguidas, con TDD, un commit por tarea hecho por Claude **sin atribución de IA** y sin push. Ejecución nativa (en la sesión) con una revisión final de todo por un revisor independiente.

## Estado por tarea

| Tarea | Contenido | Commit | Tests nuevos |
|-------|-----------|--------|--------------|
| T1 | `AppVersion` y `AppUpdateChecker` (`core/AppUpdates/`) | `dfc7aa3` | 35 |
| T2 | Versión junto a "My games" (`0.0.0-dev` → "dev") | `db489f9` | 2 (+1 clave en `StringsTests`) |
| T3 | Aviso de nueva versión abajo a la derecha | `974474c` | 8 (+3 claves) |
| T4 | `.github/workflows/release.yml` | `d70b0fa` | 0 (comprobado en local) |
| Revisión | Correcciones de la revisión final | `3798f96` | 4 |
| Extra | Ejecutable `ModEasyHub(.exe)` y carpeta dentro de cada archivo | ver `git log` | 3 |

Última verificación: `dotnet test` → **506 de 506 correctos** (348 de `core` y 158 del GUI), también con `-c Release`; `dotnet build --no-incremental` sin advertencias. La app abre sin errores.

Comprobado en local (T4): `dotnet publish` de `win-x64` y `linux-x64` da un único ejecutable (~100 MB; ~42–44 MB comprimido); la versión queda grabada (`0.0.1+<commit>`); el binario de Linux arranca; el `.tar.gz` conserva el permiso de ejecución; las etiquetas `v0.3` y `v0.4.0-beta` se rechazan.

## Decisiones de Claude

1. **T2:** el commit de T2 tiene una advertencia (CS9113, `appUpdates` sin leer): el plan fijaba el constructor en T2 y su uso en T3. Desaparece en T3.
2. **T3:** el fondo del aviso usa `ButtonBackground` (ya en `Theme.axaml`) en vez de una clave nueva. Si cambia el fondo de los botones, cambia el del aviso.
3. **T4:** el workflow borra los `.pdb` tras publicar: en `win-x64` quedaban sueltos `libSkiaSharp.pdb` y `libHarfBuzzSharp.pdb` (símbolos, no librerías). Sin ellos no hay símbolos nativos para depurar un fallo de Skia en Windows.

## Revisión final (corregido)

- Un "Run workflow" lanzado eligiendo una etiqueta habría publicado una release. Ahora solo publica un **push** de etiqueta (`github.event_name == 'push'`).
- Una excepción inesperada al consultar GitHub (proxy o TLS rotos) habría cerrado la app al abrirla. `AppUpdateChecker` la trata como "sin aviso" (la cancelación sigue propagándose). Test `Check_UnexpectedException_ReturnsNull`.
- Si abrir el navegador falla (Linux sin `xdg-open`), pulsar el enlace habría cerrado la app. Ahora no pasa nada y el aviso sigue a la vista. Test `OpenUpdatePage_BrowserFails_DoesNotThrow`.

## Extra (tras la ejecución manual del workflow)

- **[Decidido]** El ejecutable se llama `ModEasyHub` (sin ε): `ModEasyHub.exe` en Windows. `AssemblyName` = `ModEasyHub`; `RootNamespace` sigue en `ModEasyHub.Gui` para que `Strings.resx` se siga encontrando; la URI del tema pasa a `avares://ModEasyHub/...`. Tests `AssemblyNameTests` (nombre, URIs `avares://` y textos).
- **[Decidido]** Cada archivo lleva su carpeta: `ModEasyHub-vX.Y.Z-win-x64/ModEasyHub.exe` y `ModEasyHub-vX.Y.Z-linux-x64/ModEasyHub`. Windows y Linux siguen en descargas separadas. Comprobado en local: los dos archivos se generan con su carpeta y el binario de Linux extraído arranca.
- **[Hecho]** El desarrollador lanzó el workflow a mano en GitHub: funcionó y el artefacto de Linux abre con `dev`.

## Pendiente

- **[Hecho]** Probado en Windows y en Linux (confirmado por el desarrollador el 2026-12-26). Primera etiqueta, `v0.1.0`, creada.
- **[Pendiente]** Resto de la comprobación manual (plan, T4 paso 5): aviso con una versión compilada como `0.0.1` y etiqueta mal formada.
- **[Pendiente]** Detalles que señaló la revisión y no se tocaron (decide el desarrollador):
  - El aviso tapa parte de la última tarjeta hasta cerrarlo (es la opción A elegida).
  - La regex de versión acepta un salto de línea final (`$` en vez de `\z`); inofensivo con etiquetas de GitHub.
  - Nada impide añadir `DevsilonV/epsilon-modeasy-hub` como repo de mods (el spec dice que no debe hacerse).
