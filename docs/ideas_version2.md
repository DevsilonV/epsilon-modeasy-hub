# Ideas para la versión 2 (backlog)

Fecha: 2026-11-23 (sesión 3)
Estado: **todo por decidir**. Nada implementado ni cerrado.

> Convención: todo lo de este documento está **[Por decidir]**. Donde el desarrollador dio una respuesta durante el cuestionario de la sesión 3, se anota como *respuesta provisional*, para retomarla y confirmarla antes de diseñar la v2. La v2 sería la que añade la funcionalidad de actualizar mods (la v1 solo gestiona la lista de juegos).

Documentos relacionados: `idea_inicial.md`, `core-version1.md`, `gui-version1.md`, `session2_chat.md`.

## Fuente del paquete

- **[Por decidir]** Fuente soportada. *Respuesta provisional:* solo GitHub Releases. Google Drive queda fuera por los enlaces directos y los archivos grandes.
- **[Por decidir]** Cómo se relacionan enlace y juegos. *Respuesta provisional:* un repositorio con varios zips, uno por juego, en lugar de un enlace por juego.
  - Esto **contradice** lo escrito en `idea_inicial.md` y `core-version1.md` ("enlace de actualizaciones" por juego). Habría que corregir el modelo de `Game` y esos documentos.
  - **Pregunta abierta:** cómo se empareja un zip con un juego. Si se hace por el nombre del zip, depende de que coincida con el nombre deducido del `.exe` (`Game.exe` da "Game"), lo cual es frágil.
- **[Por decidir]** Repos públicos o privados. *Respuesta provisional:* públicos, sin token. Hay que tener en cuenta el límite de peticiones anónimas de la API de GitHub (unas 60 por hora).

## Formato del nombre y versión

- **[Por decidir]** Formato del nombre versionado del `.zip`. *Ejemplo del desarrollador:* `nombreDelJuego_05-12-2026.zip`, "por determinar".
- **[Por decidir]** Si la versión es una fecha (DD-MM-AAAA o similar) o semver. El ejemplo dado es una fecha, aunque se eligió la opción "semver" en el cuestionario.
- **[Por decidir]** Qué significa "más nuevo" (fecha posterior) y qué hacer si el nombre no encaja con el patrón: avisar y no actualizar, o tratarlo como una versión distinta.
- **[Por decidir]** Dónde se guarda la versión instalada. Hasta ahora: en la lista de juegos de la config de la app (ver `idea_inicial.md`).
- **Nota de diseño:** el parseo de la versión debería quedar aislado en una sola función fácil de cambiar mientras el formato siga abierto.

## Archivos fuera de `BepInEx/`

- **[Por decidir]** Qué puede tocar la app fuera de `BepInEx/`. *Respuesta provisional:* lista blanca fija de archivos de raíz conocidos de BepInEx (por ejemplo `winhttp.dll`, `doorstop_config.ini`). Cualquier otra ruta fuera de `BepInEx/` se rechaza.
- **[Por decidir]** Contenido exacto de esa lista blanca.
- **[Por decidir]** Qué ocurre con los archivos de la lista blanca que ya existan en el juego (sobrescribir o no) y cómo entran en la copia de seguridad y en la reversión.

## Lanzar el juego

- **[Por decidir]** Lanzar el juego desde la interfaz (ya previsto como posterior a la actualización de mods).
- **[Por decidir]** Linux. *Respuesta provisional:* lanzar vía Steam (`steam://`), con Proton ya configurado en Steam.
  - **Límite conocido:** solo serviría para juegos de Steam. Un juego fuera de Steam en Linux quedaría sin lanzador.

## Preguntas que aún no se han hecho

- Emparejamiento zip-juego (ver arriba): por nombre, por un campo guardado en la lista o por otro mecanismo.
- Comportamiento exacto de la restauración automática si falla a mitad de la actualización.
- Dónde y cómo se guarda la copia de seguridad (ruta, tamaño, cuándo se sobrescribe la anterior).
- Qué se muestra al usuario durante la descarga y la instalación (progreso, cancelación).
- Qué hacer sin conexión o con el enlace caído.
- Si el nombre del juego se podrá editar para facilitar el emparejamiento.
