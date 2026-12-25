# Versión 2: actualizar mods

Fecha: 2026-12-09 (sesión 4)
Estado: **aprobado por el desarrollador** (2026-12-09). Plan: `version2-implementation.md`. Nada implementado.
Revisión de puntos abiertos: 2026-12-09 (sesión 6). Ver "Cambios tras la revisión" al final.

> Convención: **[Decidido]** lo dijo o confirmó el desarrollador. **[Asumido]** el desarrollador lo acepta de momento, a revisar más adelante. **[Propuesta]** lo propuso Claude durante el brainstorming y el desarrollador no la discutió (conviene confirmarla al revisar). **[Criterio de Claude]** es un detalle resuelto por defecto que conviene revisar.

Documentos relacionados: `idea_inicial.md`, `core-version1.md`, `gui-version1.md`, `icons-version1.md`, `ideas_version2.md` (backlog de la sesión 3; este documento lo sustituye donde se contradigan).

## Intención

La v1 solo gestiona la lista de juegos. La v2 hace lo que la app promete: **actualizar los mods de un juego con un clic** a partir de paquetes que prepara un autor (el desarrollador, para sus amigos) y publica en GitHub.

El proyecto es de código abierto: cualquiera puede preparar sus propios paquetes. Por eso **el formato del paquete lo fija la app** y se documenta para autores; un paquete que no lo cumpla se rechaza con un motivo claro, sin intentar adivinar.

Éxito: un amigo añade el juego, pega el enlace del repo una vez, y a partir de ahí la app le dice cuándo hay una versión nueva y la instala sin romper nada ni perder sus ajustes.

## Objetivos

- **[Decidido]** La app guarda una **lista global de repos públicos de GitHub** ("Manage repositories"): cada enlace se pega una sola vez. Cada juego queda **vinculado a un repo de esa lista** (una sola fuente por juego). Si hay varios autores para el mismo juego, sus paquetes son **alternativos**, no se combinan.
- **[Decidido]** Si **solo un repo** de la lista tiene paquete para un juego, se le asigna **automáticamente**. Si hay **varios**, el usuario elige uno en el selector de la tarjeta.
- **[Decidido]** Dentro del repo, la app busca **sola** el zip de ese juego en la **última release**.
- **[Decidido]** El autor publica **una release nueva con los zips de todos sus juegos** cada vez que actualiza algo.
- **[Decidido]** El zip trae **BepInEx entero**: `BepInEx/` (con `core/`, `plugins/`, `config/`) y los archivos de raíz del cargador.
- **[Decidido]** Regla de instalación (ver detalle abajo): `plugins/` queda igual que el zip; en `config/` se conservan los archivos que el jugador ya tenga; BepInEx se sustituye.
- **[Decidido]** La copia de seguridad es **solo red de seguridad** durante la actualización. Si un paquete nuevo rompe el juego, lo arregla el autor publicando otra release; no hay botón de "deshacer".
- **[Decidido]** La app **comprueba sola al abrirse** si hay versión nueva y lo marca en la tarjeta.

## No objetivos (v2)

- **[Decidido]** Lanzar el juego desde la app (queda para después).
- Botón de deshacer / historial de versiones.
- Combinar paquetes de varios autores en un mismo juego.
- Repos privados o con token; otras fuentes (Google Drive, etc.).
- Detectar si el juego está en ejecución (ver "Juego abierto").
- Nada de IA (`src/agent`).
- **[Decidido]** **BepInEx 6** (incluidos los juegos IL2CPP, que traen una carpeta `dotnet/` en la raíz). La v2 solo soporta paquetes de **BepInEx 5**.

## Anti-objetivos

- Que la app toque cualquier ruta de la carpeta del juego **fuera de `BepInEx/` y de la lista blanca** de archivos de raíz. (Sustituye al anti-objetivo de la v1 "core nunca escribe en la carpeta del juego", que en la v2 es inevitable romper. Excepción: la carpeta temporal de trabajo, ver abajo.)
- Que una actualización fallida deje el juego en un estado mezclado o sin `BepInEx/`.
- Que se pierdan los configs que el jugador ya tenía.
- Que un zip malicioso escriba fuera de su sitio (rutas `../`, rutas absolutas, enlaces).
- Que la app cambie la fuente de un juego sin que el usuario lo pida.

## Restricciones

- C#, .NET 10, Avalonia (como la v1). Windows y Linux; Mac fuera.
- `core` sin dependencias de interfaz; devuelve resultados y códigos de error que el GUI traduce (textos en `Strings.resx`, en inglés).
- API REST de GitHub **sin autenticación**: límite de ~60 peticiones/hora por IP. La API GraphQL queda descartada porque exige token.

## Enfoques considerados (instalación)

- **A. Modificar en el sitio con copia previa.** Copiar `BepInEx/` y los archivos de raíz a una copia, modificar `BepInEx/` directamente y restaurar si falla. Más directo, pero el juego queda en estado mezclado durante el proceso y se copian cientos de MB en cada actualización.
- **B. Montar aparte y cambiar de golpe (staging + renombrado).** Montar el `BepInEx/` final completo en una carpeta temporal dentro del juego y, cuando esté listo, renombrar `BepInEx/` → copia y temporal → `BepInEx/`. Los renombrados en el mismo disco son casi instantáneos, todo lo que puede fallar falla antes de tocar el `BepInEx/` real, y revertir es otro renombrado. Coste: espacio para dos `BepInEx/` durante un momento y una carpeta temporal oculta en el juego.

**[Decidido]** Enfoque **B**.

## Diseño

### Fuente: GitHub Releases

- **[Decidido]** Los repos se añaden y quitan en "Manage repositories". **[Decidido]** Se acepta `https://github.com/<owner>/<repo>` (con o sin `/` final, `.git` o subrutas como `/releases`), y se normaliza a `owner/repo`. Cualquier otro formato se rechaza al añadirlo, igual que un repo ya presente en la lista.
- **[Decidido]** Se consulta solo la **última release** (`GET /repos/{owner}/{repo}/releases/latest`), que devuelve todos sus assets.
- **[Decidido]** **Una petición por repo, no por juego**: si varios juegos comparten repo, se consulta una vez y se reutiliza la respuesta.
- **[Decidido]** **Peticiones condicionales con ETag**: se guarda el `ETag` de la última respuesta por repo y se envía `If-None-Match`. Una respuesta 304 no cuenta para el límite.
### Registro de contenido de los repos

- **[Decidido]** La app guarda un **registro interno** de qué contiene cada repo, sacado de la respuesta de la última release (no hay que descargar nada). Por repo: `owner/repo`, `ETag`, id y etiqueta de la última release, y la lista de zips (nombre, y lo necesario para descargarlo).
- **[Decidido]** **No se muestra** al usuario de momento.
- Se actualiza en cada comprobación; con un 304 sigue valiendo tal cual.
- Sirve para la asignación automática y para el selector **al instante y sin red** (por ejemplo, al añadir un juego nuevo).
- **[Decidido]** Es una caché: si se pierde o está dañado, se descarta sin avisar y se reconstruye en la siguiente comprobación. No recibe la protección de `games.json`.

### Asignación de repo a cada juego

- **[Decidido]** Juego sin repo asignado y **un solo** repo con paquete para él → se asigna automáticamente.
- **[Decidido]** Varios repos con paquete → el usuario elige en el selector, que **solo muestra los repos con paquete para ese juego**.
- **[Decidido]** Una asignación existente **nunca cambia sola**: si después aparece otro repo con paquete para ese juego, se mantiene la actual (anti-objetivo "cambiar la fuente sin que el usuario lo pida").
- **[Decidido]** Si la última release del repo asignado deja de traer el zip del juego, la asignación se mantiene y la tarjeta muestra "sin paquete para este juego".
- **[Decidido]** Quitar un repo de la lista pide confirmación indicando qué juegos lo usan. Esos juegos quedan sin repo asignado (y pueden recibir otro automáticamente si solo queda uno con paquete); sus mods instalados **no se tocan**.
- **[Decidido]** Momentos en que se intenta la asignación automática: al añadir un juego, al añadir un repo, al quitar un repo y tras cada comprobación.

### Acceso a GitHub

- **[Decidido]** GitHub está detrás de una interfaz en `core` (al estilo de `IFileSystem`), para probar sin red. La implementación real usa `HttpClient`, con un `User-Agent` genérico de la app (la API lo exige).

### Formato del paquete (para autores)

- **[Decidido]** Emparejamiento **por nombre del zip**: el zip del juego es el asset de la última release que se llama como el `.exe` sin extensión, **con los espacios cambiados por `_`**, y extensión `.zip`, **sin distinguir mayúsculas y minúsculas** (`Mewgenics.exe` → `Mewgenics.zip`; `Very Safe Dino Park.exe` → `Very_Safe_Dino_Park.zip`).
  - Motivo: GitHub cambia los espacios de los nombres de los assets por puntos al subirlos, así que un `Very Safe Dino Park.zip` acabaría como `Very.Safe.Dino.Park.zip` y no coincidiría. Con `_` el nombre se conserva tal cual. Un zip subido con espacios (convertidos en puntos) **no** se reconoce: el autor debe usar `_`, y así se documenta en el formato para autores. GitHub da los nombres de los assets en la misma petición de la release, así que la comprobación al abrir no descarga nada. El nombre no lleva fecha ni versión: la versión es la release.
- **[Decidido]** **Sin manifiesto** dentro del zip: su único dato repetiría el nombre del zip. Si el formato cambia en el futuro, se podrá añadir uno; un zip sin manifiesto se tratará como formato v2.
- **[Decidido]** Ningún zip coincide → la tarjeta indica "sin paquete para este juego" y no se toca nada.
- **[Decidido]** Dos o más zips coinciden (solo posible si difieren en mayúsculas, p. ej. `Mewgenics.zip` y `mewgenics.zip`) → error del autor: no se instala ninguno y se avisa.
- Contenido permitido del zip:
  - Todo lo que cuelgue de `BepInEx/`.
  - Archivos de raíz de la **lista blanca** (ver abajo).
  - **[Decidido]** Cualquier otra ruta → el zip se rechaza entero.
- **[Decidido]** El zip debe contener `BepInEx/core/` (si no, no es "BepInEx entero" y se rechaza).
- El formato se documenta en `docs/` (y en el README) para que otros autores lo sigan.

### Lista blanca de archivos de raíz

- **[Decidido]** Lista fija de archivos conocidos del cargador de BepInEx 5 (Doorstop):
  `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `run_bepinex.sh`, `libdoorstop.so`.
  Se quitaron `changelog.txt` (nombre demasiado común: podría pisar el del propio juego) y `libdoorstop.dylib` (solo Mac, fuera del proyecto). BepInEx 6 no se soporta (ver "No objetivos").
- Los archivos de la lista blanca **presentes en el zip** sustituyen a los del juego. Los que el zip no trae no se tocan.

### Regla de instalación

**[Decidido]** Con el contenido del zip y el `BepInEx/` actual del juego:

| Zona | Comportamiento |
|------|----------------|
| `BepInEx/plugins/` | Queda **igual que en el zip**: se añade lo nuevo, se sustituye lo existente y **se borra lo que el zip no trae** (incluidos mods que añadió el jugador). |
| `BepInEx/config/` | Archivo que el jugador **ya tiene** → se conserva el suyo. Archivo que no tiene → se añade el del zip. **[Asumido]** (confirmado de momento, 2026-12-09) Configs del jugador que el zip no trae (por ejemplo, de un mod eliminado) → se conservan. |
| Resto de `BepInEx/` (`core/`, `patchers/`, etc.) | Queda **igual que en el zip**: lo que el zip no trae se borra. |
| Archivos de raíz de la lista blanca | Se sustituyen por los del zip si este los trae. |

- **[Decidido]** Todo lo que el jugador tenga en `BepInEx/` y el zip no traiga **se borra**, salvo dentro de `config/`. Esto incluye `patchers/`, carpetas de datos que creen los mods (con posible progreso guardado), `cache/` y `LogOutput.log`. En la práctica, el `BepInEx/` final es el del zip más los configs que el jugador ya tenía.
- Consecuencia aceptada: si el autor cambia un ajuste en un config que el jugador ya tiene, el jugador no recibe el cambio.

### Proceso de actualización (enfoque B)

1. **Descarga** del zip a una carpeta temporal de la app (fuera del juego), con progreso. **Cancelable** en esta fase.
2. **Validación** completa del zip antes de tocar el juego: rutas permitidas, sin `..`, rutas absolutas ni enlaces, **[Decidido]** límite de tamaño descomprimido de **2 GiB** (para empezar) y comprobación de espacio libre en el disco del juego (tamaño descomprimido + 100 MiB).
3. **Montaje** del `BepInEx/` final en una carpeta temporal oculta dentro del juego (**[Decidido]** `.modeasy-staging/`; el nombre le es indiferente al desarrollador): contenido del zip + configs que el jugador ya tenía, según la regla. Desde aquí, **no cancelable**.
4. **Cambio**: renombrar `BepInEx/` → `.modeasy-backup/BepInEx/`, copiar a la copia los archivos de raíz que se van a sustituir, renombrar `.modeasy-staging/BepInEx/` → `BepInEx/`, sustituir los archivos de raíz.
5. **Éxito** → borrar `.modeasy-backup/` y `.modeasy-staging/`, guardar la versión instalada y avisar.
6. **Fallo en 3–4** → deshacer los renombrados, restaurar los archivos de raíz, borrar temporales, avisar. El juego queda exactamente como estaba.

- Primera instalación (el juego no tiene `BepInEx/`): mismo proceso; no hay nada que conservar.
- **[Decidido]** **Cierre inesperado** a mitad (apagón, crash): al abrirse, la app detecta `.modeasy-backup/` o `.modeasy-staging/` en la carpeta de algún juego de la lista y, antes de nada más, lo resuelve y avisa al usuario. La app escribe un pequeño diario de pasos dentro de `.modeasy-backup/` para saber en qué punto se quedó:
  - **[Decidido]** Si el cierre fue **antes** de colocar el `BepInEx/` nuevo → **restaura** el estado anterior.
  - **[Decidido]** Si fue **después** (el `BepInEx/` nuevo y los archivos de raíz ya están en su sitio) → **termina** la actualización: borra temporales y guarda la versión instalada. Para eso, el diario registra la release que se estaba instalando.
- **[Decidido]** **Juego abierto**: no se detecta el proceso. Si un archivo está bloqueado, el renombrado falla, se revierte y se pide cerrar el juego.
- **[Decidido]** **Sin conexión, enlace caído, repo sin releases, límite de GitHub agotado**: aviso con motivo claro; no se toca nada.
- **[Decidido]** Solo una actualización a la vez en toda la app.
- **[Decidido]** En Windows y Linux; los renombrados de carpeta deben estar en el mismo disco (lo están, porque todo vive dentro de la carpeta del juego).

### Versión instalada y "actualización disponible"

- **[Decidido]** La versión es la **release** de la que salió el zip. **[Decidido]** Se guarda por juego el `id` numérico de la release y su etiqueta (para mostrarla).
- **[Decidido]** "Actualización disponible" = la última release **es distinta** de la instalada (no "más nueva"): si el autor borra la última release y vuelve la anterior, también se ofrece.
- **[Decidido]** **Zip idéntico, no se reinstala.** GitHub da un hash (`digest`, SHA-256) de cada asset en la respuesta de la release. Se guarda por juego el hash del zip instalado. Si la release es nueva pero el zip del juego tiene el mismo hash, el juego se considera **al día**: se actualiza la release instalada guardada, sin descargar ni tocar archivos.
  - **[Decidido]** Si GitHub no da hash para ese asset (assets antiguos pueden no tenerlo) o no hay hash guardado, se trata como distinto (se ofrece actualizar).
- Un juego con repo asignado pero sin versión instalada (nunca actualizado por la app, aunque tenga BepInEx puesto a mano) muestra "Instalar mods".

### Comprobación al abrir

- **[Decidido]** Al abrir la app se consultan **todos los repos de la lista** (una petición por repo, condicional con ETag) y se actualiza el registro. La comprobación no bloquea la interfaz.
- Fallo en la comprobación (sin red, límite): la tarjeta lo indica discretamente; no se muestra un diálogo por juego.
- **[Decidido]** También se comprueba al añadir un repo (solo ese repo) y con el botón "Reload" existente.

### Persistencia

- `games.json` pasa a **schemaVersion 2**: añade la **lista de repos** (`owner/repo`) y, por juego, campos opcionales: repo asignado (referencia a la lista, no el enlace) y release instalada (id y etiqueta) y hash del zip instalado.
- **[Decidido]** El registro de contenido de los repos va en un archivo aparte de caché (p. ej. `repos-cache.json`); perderlo solo cuesta peticiones.
- Un `games.json` v1 se lee sin problemas (campos vacíos) y se guarda como v2. El tratamiento de archivo corrupto de la v1 se mantiene.

### Interfaz (GUI)

- **[Decidido]** En la pantalla principal, botón **"Manage repositories"**, que abre una ventana para añadir (pegando el enlace) y quitar repos.
- **[Decidido]** En cada tarjeta:
  - Icono de desplegable. Dentro, acción para **cambiar el repo** (selector con los repos que tienen paquete para ese juego).
  - **[Decidido]** El botón "Remove" de la v1 pasa a este desplegable, para no llenar la tarjeta de botones.
  - Estado: sin repo con paquete / varios repos, elige uno / comprobando / al día (con etiqueta de la versión) / **actualización disponible** / sin paquete para este juego / error de comprobación.
  - Botón **"Update mods"** (o "Install mods" si no hay versión instalada), activo cuando hay repo asignado y paquete.
- Durante la actualización: progreso de la descarga con **Cancelar**; después "Installing…" sin cancelar. Al terminar, aviso de éxito o del motivo del fallo.
- **[Decidido]** **Sin confirmación** antes de actualizar: el botón actualiza directamente.
- Todos los textos nuevos en `Strings.resx`.

## Tests (camino feliz y fallos previsibles)

Core (sin red, con dobles de la fuente y del sistema de archivos donde haga falta):

- Normalizar enlaces válidos; rechazar enlaces que no son de un repo de GitHub y repos duplicados.
- Asignación: un solo repo con paquete → automática; varios → sin asignar hasta que el usuario elige; una asignación existente no cambia al aparecer otro repo; quitar un repo deja sus juegos sin asignar sin tocar archivos.
- Registro: se construye desde la release; 304 lo mantiene; registro dañado se descarta y se reconstruye.
- Emparejar zip por nombre sin distinguir mayúsculas; espacios del `.exe` ↔ `_` del zip; un zip con puntos en lugar de espacios no coincide; ninguno coincide; dos coinciden.
- Validación: ruta `../`; ruta absoluta; archivo de raíz fuera de la lista blanca; sin `BepInEx/core/`; tamaño excesivo.
- Regla de instalación: plugin nuevo, sustituido y eliminado; otra carpeta del jugador (p. ej. `patchers/`) eliminada; config existente conservado; config nuevo añadido; config huérfano conservado; archivos de raíz sustituidos.
- Primera instalación sin `BepInEx/`.
- Release nueva con zip de hash idéntico → al día sin descargar; sin hash → se ofrece actualizar.
- Fallo durante el montaje y durante el cambio → el juego queda idéntico al de partida.
- Recuperación al abrir tras un cierre en cada paso del diario: antes del cambio se restaura; después, se termina.
- Comprobación: una petición por repo compartido; 304 reutiliza la caché; error de red y límite agotado.
- Lectura de `games.json` v1 (sin repos) y guardado como v2.

GUI: ventana de repos (añadir, rechazar inválido, quitar con confirmación), selector filtrado, estados de la tarjeta, habilitación del botón, cancelación en la descarga, textos sin cadenas fijas fuera de `Strings.resx`.

## Lo que queda al constructor

- Organización interna de clases y proyectos dentro de `src/core` y `src/gui`.
- Librería de zip (la de .NET `System.IO.Compression` debería bastar).
- Diseño visual de los nuevos estados de la tarjeta, siguiendo el estilo de la v1.
- Cifras concretas (límite de tamaño, tiempos de espera de red).

## Cambios tras la revisión (2026-12-09, sesión 6)

El desarrollador revisó los puntos [Criterio de Claude] y [Asumido]. Todos quedan confirmados ([Decidido]) salvo estos cambios:

- **Emparejamiento:** los espacios del nombre del `.exe` se escriben como `_` en el nombre del zip (GitHub convierte los espacios en puntos al subir assets). Propuesta del desarrollador.
- **BepInEx 6:** sin soporte en la v2. Solo paquetes de BepInEx 5.
- **Lista blanca:** se quitan `changelog.txt` y `libdoorstop.dylib`.
- **Configs huérfanos:** se siguen conservando "de momento" (sigue [Asumido]).
- **Nombre del `.exe` o de la carpeta:** se mantiene el `.exe`. En Unity, el `.exe` va ligado a su carpeta `<nombre>_Data/` y es igual en todas las tiendas; la carpeta cambia según la tienda (Steam, GOG, itch) y el usuario puede renombrarla. Queda como posible mejora futura usar la carpeta como segunda opción si el `.exe` no coincide.
