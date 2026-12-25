# Iconos de los juegos: diseño de la versión 1

Fecha: 2026-12-06 (sesión 4)
Estado: **implementado (2026-12-09).** Ver `icons-progress1.md`. Cambio respecto a lo escrito aquí: tras recuperar un archivo corrupto no se limpian huérfanos (solo con carga normal).

> Convención: **[Decidido]** lo dijo o confirmó el desarrollador. **[Propuesta]** lo propuso Claude y el desarrollador la aceptó. **[Criterio de Claude]** es un detalle resuelto por defecto que conviene revisar.

Documentos relacionados: `core-version1.md`, `gui-version1.md` (que dejaba "iconos reales de los juegos" fuera de la v1; este documento lo añade).

## Intención

**[Decidido]** Que cada tarjeta muestre una imagen propia del juego en vez del mando genérico. La idea original era una carátula vertical de una base de datos gratuita (una consulta al añadir, imagen guardada en local, borrada al quitar el juego). Se cambió, tras comprobar que el nombre del `.exe` no es fiable para buscar y que las bases con carátulas piden clave de API, por **el icono del propio `.exe`**: sin red, sin claves y sin búsqueda por nombre.

**[Decidido]** El icono se guarda en local al añadir el juego, de modo que **sigue viéndose aunque el `.exe` se pierda**. El motivo: reconocer de un vistazo qué juegos ya no están, junto con el atenuado y el texto "Not found".

## Objetivos

- **[Decidido]** Al añadir un juego se extrae el icono del `.exe` y se guarda en local.
- **[Decidido]** Al quitar el juego se borra su icono.
- **[Decidido]** Un juego con el `.exe` perdido conserva su icono (atenuado, con "Not found").
- **[Decidido]** Al arrancar, si a un juego de la lista le falta el icono y su `.exe` existe, se extrae y se guarda (sirve para los juegos añadidos antes de esta función).
- **[Propuesta]** Funciona igual en Windows y en Linux, sin llamadas propias de Windows.

## No objetivos

- Carátulas verticales ni ninguna consulta a internet.
- Elegir o cambiar el icono a mano.
- Iconos de otras fuentes (por ejemplo, los de Steam).
- Que el icono sirva de base para ejecutar el juego (eso es otra función).

## Anti-objetivos (fracasaría aunque "funcione")

- **[Criterio de Claude]** Que un fallo con el icono (el `.exe` no tiene, está truncado, no se puede escribir) impida añadir o quitar un juego, o muestre un error al usuario.
- **[Criterio de Claude]** Que `core` escriba o borre algo en la carpeta del juego. Solo escribe en la carpeta `icons/` de los datos de la app.
- **[Criterio de Claude]** Que la limpieza de huérfanos borre todos los iconos cuando la carga de `games.json` ha fallado: en ese caso la lista está vacía y todo parecería huérfano. **No se limpia si la carga falló.**
- Que quitar un juego borre algo que no sea su propio icono.

## Punto de partida (el spike)

Hay un spike desechable en `src/gui/ModEasyHub.Gui/Spike/ExeIconSpike.cs` y cableado provisional en `GameCardViewModel` y `GameCardView.axaml`. Sacó bien el icono de Mewgenics (PNG de 256×256) y de Very Safe Dino Park (DIB de 256×256), y devolvió `null` sin fallar con un `.exe` sin icono (`clock.exe` de wine). Se lee el `.exe` entero con `ReadAllBytes`, sin caché, en cada `Refresh`, y no tiene tests. **El código definitivo lo sustituye; el spike se borra.**

## Enfoques considerados

- **A. Extraer en cada `Refresh`.** El más simple. Repite el trabajo en cada refresco y el icono desaparece si falta el `.exe`. No cumple el objetivo de ver el icono con el juego perdido.
- **B. Extraer al añadir, guardar en disco y borrar al quitar. — ELEGIDO (desarrollador).** Cumple el objetivo del icono con el `.exe` perdido. Cuesta más: guardar, borrar, limpiar huérfanos, manejar fallos de escritura y rellenar los juegos antiguos.
- **C. Extraer una vez y guardar en memoria durante la sesión.** Recomendada por Claude por simple, pero con el `.exe` perdido solo se ve el mando genérico. Descartada por el desarrollador.

## Diseño

- **[Criterio de Claude]** **Lector del icono, en `core`:** lógica pura sobre un `Stream` del `.exe`, sin Avalonia. Lee solo las cabeceras y la sección de recursos (no el archivo entero: los juegos pueden pesar varios GB). Devuelve los bytes de la imagen más grande del grupo de iconos (PNG tal cual, o DIB envuelto en un `.ico` de una imagen) o "no hay icono". Ante cualquier `.exe` inválido o truncado devuelve "no hay icono", nunca lanza.
- **[Criterio de Claude]** **Almacén de iconos, en `core`, detrás de una interfaz** (para poder sustituirlo en tests): guardar los bytes de un icono por `Id`, devolver la ruta del icono de un `Id` si existe, borrar el de un `Id`, y listar los `Id` que tienen icono (para la limpieza). La carpeta es `icons/` dentro de `AppDataPaths.GetDataDirectory()`. El nombre del archivo sale del `Id`; **`games.json` no cambia**.
- **[Criterio de Claude]** `IFileSystem` sigue siendo solo de lectura para los archivos del juego; se le añade abrir un archivo en solo lectura para que el lector pueda leer el `.exe`. Escribir y borrar iconos es responsabilidad del almacén de iconos, que no toca nada fuera de `icons/`.
- **Al añadir (`GameLibrary.Add`):** tras añadir el juego a la lista, se intenta extraer y guardar su icono. Si no hay icono o falla algo, el juego se añade igualmente y no se avisa.
- **Al quitar (`GameLibrary.Remove`):** tras quitar el juego, se borra su icono (mejor esfuerzo; un fallo no cambia el resultado de `Remove`).
- **Al cargar (`GameLibrary.Load`):** si la carga fue correcta (`Loaded` o `RecoveredFromCorruption`, **no** `Failed`), para cada juego sin icono guardado cuyo `.exe` exista se extrae y se guarda; y se borran los iconos cuyo `Id` no esté en la lista.
- **GUI:** `GameCardViewModel` pide al almacén la ruta del icono de su juego y, si existe, crea el `Bitmap` desde ese archivo. Si no, muestra el mando genérico como hasta ahora. Se muestra a 96 px con interpolación de alta calidad. El atenuado y el "Not found" de la T5 no cambian.

## Restricciones

- **[Decidido]** Una sola extracción por juego (al añadir, o al arrancar si falta), nunca en cada refresco.
- C# y Avalonia, sin dependencias nuevas salvo que haga falta una de verdad (el spike no usó ninguna).
- Solo se prueba el comportamiento en Linux por ahora; el diseño no usa nada exclusivo de Windows.
- Tests de camino feliz y de fallos previsibles (`CLAUDE.md`).

## Tests previstos (a concretar en el plan)

- **Lector:** `.exe` mínimos construidos a mano en el test, con icono PNG, con icono DIB, sin recursos, sin grupo de iconos, truncado, y un archivo que no es PE. Elige el icono más grande.
- **`GameLibrary`:** añadir guarda el icono; añadir sin icono funciona sin error; fallo al guardar el icono no impide añadir; quitar borra el icono y un fallo al borrar no cambia el resultado; la carga rellena los iconos que faltan solo si el `.exe` existe; la carga limpia huérfanos; **la carga fallida no borra ningún icono**.
- **Almacén:** guardar, leer la ruta, borrar, listar y sobrescribir, con una carpeta temporal.
- **GUI:** la tarjeta usa el icono si existe y el mando si no; un juego "Not found" con icono guardado lo conserva.

## Se deja al que lo construya

- La extensión del archivo guardado (`.png` o `.ico` según el contenido, o una sola) y cómo busca el almacén por `Id`.
- La forma exacta de la interfaz del almacén y de la ampliación de `IFileSystem`.
- Qué hace `GameLibrary` si no hay almacén de iconos (por ejemplo, en los tests existentes): lo más simple es una implementación que no haga nada.

## Puntos abiertos

- **[Asumido]** Un juego cuyo `.exe` no tiene icono se reintenta en cada arranque mientras el `.exe` exista (una lectura pequeña de las cabeceras). Se acepta por simple; guardar una marca de "sin icono" queda como mejora.
- **[Asumido]** Si el usuario cambia el icono del `.exe` (por una actualización del juego), el icono guardado no se refresca. Se acepta para la v1.
- **[Pendiente]** Comprobación en Windows.
