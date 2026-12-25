# Despliegue v1: compilar y publicar releases del programa

Fecha: 2026-12-16 (brainstorming)
Estado: **aprobado por el desarrollador** (2026-12-16). Nada implementado.

> Convención: **[Decidido]** lo dijo o confirmó el desarrollador. Todo lo que propuso Claude en el brainstorming fue aceptado, salvo la sección "Download" del README (descartada).

Documentos relacionados: `version2.md` y `version2-progress.md` (la v2 de mods, cuyo cliente de GitHub Releases se reutiliza aquí).

## Intención

Hoy la app solo se puede usar compilándola desde el código fuente con el SDK de .NET 10. Se quiere que **GitHub compile y publique** el programa como una release descargable, para que **cualquier persona** (también jugadores que no saben qué es .NET) pueda bajarlo y usarlo, y que la app **avise** cuando haya una versión nueva.

Éxito: el desarrollador sube una etiqueta `v0.3.0`; unos minutos después hay en GitHub una release `v0.3.0` con un `.zip` para Windows y un `.tar.gz` para Linux. Quien lo descarga lo descomprime y lo abre sin instalar nada más; ve `v0.3.0` junto al título, y cuando salga la `v0.4.0` la app se lo dice al abrirse.

## Objetivos

- **[Decidido]** Un workflow de GitHub Actions compila y publica la release del programa.
- **[Decidido]** Las releases son para **cualquier persona**.
- **[Decidido]** El programa tiene **versión propia, la de la etiqueta** de la release.
- **[Decidido]** La versión se muestra en la interfaz **en gris, pequeña, junto al título "My games"** (opción A de las maquetas).
- **[Decidido]** Al abrir la app, si hay una versión más nueva del programa, sale un **aviso descartable en la esquina inferior derecha**, flotando sobre las tarjetas, con **enlace al repositorio** (a la página de la release). Opción A de las maquetas.
- **[Decidido]** En Linux, el programa se distribuye **como ejecutable que se lanza desde la carpeta** (sin integración en el menú de aplicaciones).
- **[Decidido]** Enfoque del workflow: **un único runner de Linux** que compila las dos plataformas (ver "Enfoques").

## No objetivos

- Integración en el escritorio de Linux (AppImage, `.desktop`, Flatpak…). **[Decidido]** "De momento".
- Instalador de Windows (MSI, Inno Setup…) y actualización automática del programa: el aviso solo enlaza; el usuario descarga y sustituye a mano. **[Decidido]**
- Firmar el `.exe` (requiere un certificado de pago). **[Decidido]** Windows mostrará el aviso de SmartScreen.
- ARM (`win-arm64`, `linux-arm64`). **[Decidido]** Solo `win-x64` y `linux-x64`.
- macOS (fuera del proyecto según el CLAUDE.md).
- Un workflow de integración continua que pase los tests en cada push o PR. **[Decidido]** Los tests se pasan solo al publicar una release.

## Anti-objetivos

- Que se publique una release con tests en rojo.
- Que el aviso de actualización moleste cuando no hay nada que hacer: sin conexión, GitHub caído, límite de peticiones o ejecutando desde el código fuente, **no sale nada**. **[Decidido]**
- Que una versión compilada en local se confunda con una publicada. **[Decidido]**
- Que el workflow haga commits o push al repositorio (los commits los hace el desarrollador, CLAUDE.md).

## Restricciones

- .NET 10, Avalonia 12, `OutputType` `WinExe` (ya existe). Sin AOT nativo, así que se puede compilar para Windows desde Linux.
- **[Decidido]** El repositorio `DevsilonV/epsilon-modeasy-hub` es **público**: cualquiera puede descargar las releases y la app las consulta sin token.
- Licencia GPLv3: la release de GitHub incluye automáticamente el código fuente de la etiqueta, lo que cumple la licencia.
- El cliente de GitHub de `core` (`GitHubReleaseSource`) va sin token: ~60 peticiones por hora e IP, compartidas con la comprobación de los repos de mods. El aviso añade **una** petición por arranque.
- `GitHubReleaseSource` usa `/releases/latest`, que ignora pre-releases y borradores (ver `version2-progress.md`, "Pre-release").
- Las releases del programa van en `DevsilonV/epsilon-modeasy-hub`; los paquetes de mods del desarrollador están en otro repositorio (`DevsilonV/epsilon-modeasy-modpacks`), así que las dos clases de release no se mezclan. **Nunca** se debe añadir el repositorio del programa como repositorio de mods: su "última release" sería la del programa.

## Enfoques considerados (workflow)

1. **Un solo runner `ubuntu-latest` que compila `win-x64` y `linux-x64`** y crea la release. **[Decidido]** Elegido.
   - A favor: un solo trabajo y un YAML corto; rápido; fácil de mantener.
   - En contra: los tests no se ejecutan en Windows. Hoy no se pierde nada: ya se pasan en Linux y lo específico de Windows (carpetas ocultas, `FilesInUse`) no tiene tests automáticos.
2. Dos runners en paralelo (Windows y Linux) y un tercer trabajo que crea la release. Descartado: el doble de YAML y pasar artefactos entre trabajos, para ganar solo los tests en Windows.
3. Release creada a mano en la web y el workflow adjunta los archivos al publicarla. Descartado: durante unos minutos la release existe sin archivos y el aviso de la app ya la daría por nueva. Las notas se pueden editar en la web igualmente con el enfoque 1.

## Diseño

### Workflow (`.github/workflows/release.yml`)

- **Disparo:**
  - Push de una etiqueta `v*`: compila, prueba y **publica**.
  - **[Decidido]** Botón manual (`workflow_dispatch`): compila y prueba, y deja los dos archivos como *artefactos* del run, **sin publicar** release. Sirve para probar el workflow antes de la primera etiqueta.
- **Pasos:**
  1. `actions/checkout` y `actions/setup-dotnet` (10.0).
  2. `dotnet test` de la solución. Si falla, el workflow termina sin publicar.
  3. `dotnet publish src/gui/ModEasyHub.Gui -c Release -r <rid> --self-contained -p:PublishSingleFile=true -p:Version=<versión>` para `win-x64` y `linux-x64`.
  4. Empaquetar: `ModEasyHub-v<versión>-win-x64.zip` y `ModEasyHub-v<versión>-linux-x64.tar.gz`. **[Decidido]** `.tar.gz` en Linux porque conserva el permiso de ejecución (un `.zip` lo pierde).
  5. Crear la release con el nombre de la etiqueta, **notas generadas por GitHub** a partir de los commits (editables después en la web) y los dos archivos adjuntos. **[Decidido]**
- **[Decidido]** *Self-contained* y archivo único: el usuario no instala .NET; cada descarga pesa unos 70–100 MB.
- **[Decidido]** Formato de etiqueta admitido: `vMAJOR.MINOR.PATCH` (por ejemplo `v0.3.0`). Cualquier otra etiqueta `v*` hace fallar el workflow antes de compilar, con un mensaje claro.
- **[Decidido]** Las librerías nativas de Avalonia (SkiaSharp, HarfBuzz) se incluyen dentro del archivo único (`IncludeNativeLibrariesForSelfExtract`), para que la carpeta tenga solo el ejecutable. A comprobar en la verificación manual.
- **[Decidido]** Permiso del workflow: `contents: write` (lo necesita para crear la release), nada más.

### Versión del programa

- **[Decidido]** La versión compilada es la de la etiqueta sin la `v`: etiqueta `v0.3.0` → versión `0.3.0`, y la interfaz muestra `v0.3.0`.
- **[Decidido]** Compilado en local o desde el código fuente (sin `-p:Version`), la interfaz muestra **`dev`**. **[Decidido]** Se consigue fijando en el `.csproj` del GUI una versión por defecto que no pueda ser de una release (por ejemplo `0.0.0-dev`) y tratándola como "dev" al leerla.
- **[Decidido]** La versión se lee en ejecución de los metadatos del ensamblado (`AssemblyInformationalVersion`, quitando el `+<commit>` que añade .NET).

### Versión en la interfaz

- **[Decidido]** Junto a "My games", en gris (`AppSecondaryTextBrush`) y más pequeña que el título. Escala con la cabecera como el resto (`UiScale`).

### Aviso de nueva versión

- **[Decidido]** Al abrir la app se consulta la **última release del repositorio de ModEasy Hub**. Si su versión es **mayor** que la instalada, sale una tarjeta flotante en la **esquina inferior derecha**:
  - "ModEasy Hub v0.4.0 is available" / "You have v0.3.0." / enlace "Download it on GitHub".
  - **[Decidido]** Textos en inglés, como el resto de la interfaz (en `Strings.resx`).
  - El enlace abre en el navegador la página de esa release.
  - Una ✕ lo cierra.
- **[Decidido]** Cerrarlo vale **hasta el siguiente arranque**: si sigue habiendo versión nueva, vuelve a salir. No se guarda nada.
- **[Decidido]** Sin conexión, error de GitHub, límite de peticiones, repo sin releases o etiqueta que no se entiende: **no sale nada** (ni aviso ni error).
- **[Decidido]** En versión `dev` no se consulta nada ni sale el aviso.
- **[Decidido]** Las versiones se comparan **por número** (`0.10.0` > `0.9.0`), no como texto.
- **[Decidido]** Se reutiliza `IReleaseSource` / `GitHubReleaseSource` de `core` (sin ETag ni caché). **[Decidido]** La comparación de versiones y la decisión "¿hay aviso?" van en `core` (sin IA, con tests); el GUI solo la muestra.
- **[Decidido]** El repositorio a consultar (`DevsilonV/epsilon-modeasy-hub`, público) va fijo en el código. Un fork que publique sus propias releases tendría que cambiarlo.
- **[Decidido]** La comprobación no retrasa la apertura: va en segundo plano, igual que la de los mods, y el aviso aparece cuando llega la respuesta.

## Tests (camino feliz y fallos previsibles)

- Comparación de versiones: mayor, igual, menor, `0.10.0` frente a `0.9.0`, etiqueta con y sin `v`, etiqueta que no es una versión.
- "¿Hay aviso?": versión nueva → aviso con su versión y su enlace; misma versión o anterior → nada; `dev` → nada y sin consultar; `NetworkError`, `RateLimited`, `NoRelease` → nada.
- GUI: la versión que se muestra (`v0.3.0` o `dev`); el aviso aparece cuando corresponde y la ✕ lo oculta.
- El workflow no tiene tests automáticos: se comprueba con el botón manual y con una primera etiqueta (ver abajo).

## Comprobación manual

1. Lanzar el workflow a mano: debe pasar los tests y dejar los dos archivos como artefactos.
2. Descargar los dos archivos; en Linux y en Windows (sin .NET instalado), descomprimir y abrir. Ver `v<versión>` junto al título.
3. Subir una primera etiqueta y ver la release con sus archivos y notas.
4. Con una versión anterior abierta, ver el aviso, abrir el enlace y cerrarlo con la ✕. Sin conexión, no debe salir nada.

## Lo que queda al constructor

- Las acciones concretas de GitHub (`softprops/action-gh-release` o `gh release create`) y sus versiones.
- Cómo se pasan la versión del programa y el `IReleaseSource` al `MainViewModel`.
- El aspecto exacto de la tarjeta del aviso dentro del tema (`Theme.axaml`), partiendo de la maqueta A.

## Fuera de este diseño

- **[Decidido]** No se añade al README una sección "Download" ni instrucciones para publicar una versión.
