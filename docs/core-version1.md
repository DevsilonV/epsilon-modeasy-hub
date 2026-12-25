# Core: alcance de la versión 1

Fecha: 2026-11-18 (sesión 2)
Estado: alcance acordado y **aprobado por el desarrollador** (2026-11-23). Plan: `core-implementation1.md`. Nada implementado.

> Convención: **[Decidido]** lo dijo o confirmó el desarrollador. **[Propuesta]** lo propuso Claude y el desarrollador la aceptó durante la sesión de brainstorming, salvo que se indique lo contrario. **[Criterio de Claude]** es un detalle menor que se ha resuelto por defecto y conviene revisar.

Documento hermano: `gui-version1.md`. Contexto general: `idea_inicial.md`.

## Intención

La versión 1 no cumple todavía la funcionalidad de la aplicación (actualizar mods). Es una versión inicial en la que el usuario abre la app, añade un juego y lo ve en la pantalla principal, y ese juego sigue ahí al cerrar y volver a abrir. `core` aporta la lógica y el almacenamiento de esa lista de juegos, sin ninguna dependencia de interfaz ni de IA.

## Alcance

### Dentro de la v1
- **[Decidido]** Modelo de **juego**: nombre, ruta del `.exe` y carpeta del juego.
  - El nombre se deduce del nombre del archivo, sin extensión (`Game.exe` pasa a ser "Game"). No se edita en la v1.
  - La carpeta del juego es la que contiene el `.exe`.
  - **[Propuesta]** Cada juego tiene además un identificador interno, para que quitar un juego no dependa del nombre.
- **[Decidido]** **Añadir juego** a partir de la ruta de un `.exe`. Se rechaza, con un motivo claro que el GUI pueda mostrar, si:
  - la ruta no termina en `.exe` (en Windows y en Linux, solo `.exe` de momento);
  - el archivo no existe;
  - el `.exe` ya está en la lista (no se duplica).
- **[Decidido]** **Quitar juego** de la lista. Solo elimina la entrada. Nunca toca archivos del juego.
- **[Decidido]** **Estado "no encontrado"**: al cargar la lista, `core` indica si el `.exe` de cada juego sigue existiendo. Si no existe, la entrada se conserva. `core` nunca la elimina ni la modifica por su cuenta.
- **[Decidido]** **Persistencia**: la lista se guarda y se recupera entre ejecuciones, en un archivo de configuración de la app, en la ruta estándar de datos de usuario de cada sistema (decisión de la sesión 2 ya recogida en `idea_inicial.md`).
  - **[Propuesta]** Formato JSON con un número de versión del esquema, para poder cambiarlo más adelante sin romper listas antiguas.
- **[Decidido]** **Archivo de configuración corrupto o ilegible**: no se borra ni se sobrescribe. Se renombra a una copia (por ejemplo con extensión `.bak`), se arranca con la lista vacía y se avisa al usuario. Así no se pierden datos (anti-objetivo 3).

### Fuera de la v1
- Descargar, descomprimir o instalar mods, copias de seguridad y reversión.
- Enlace de actualizaciones y versión instalada: la lista de juegos de la app los guardará más adelante, pero en la v1 no se usan.
- Lanzar el juego, editar el nombre, extraer iconos del `.exe`, juegos nativos de Linux (sin `.exe`).
- Nada de IA (`src/agent`).

## Anti-objetivos de esta versión
- Que quitar un juego borre algo fuera del archivo de configuración de la app.
- Que un archivo de configuración dañado haga perder la lista sin dejar copia.
- Que `core` toque, escriba o cree nada dentro de la carpeta de un juego.

## Restricciones
- C#, biblioteca de clases en `src/core`, sin dependencias de interfaz.
- Funciona en Windows y Linux. Mac queda fuera.
- No muestra mensajes por sí mismo: devuelve resultados y motivos de error que el GUI traduce y presenta.
- **[Criterio de Claude]** Los motivos de error se devuelven como códigos o tipos (no como texto), para que el GUI los muestre en inglés y sean traducibles después.
- `dotnet` no está instalado en la máquina de desarrollo actual. Es un requisito previo para empezar a implementar. No se ha instalado nada.

## Enfoques considerados

Se decidió la organización del GUI (ver `gui-version1.md`). Para `core` solo había una forma razonable: una biblioteca de clases sin dependencias de interfaz, con el almacén de datos detrás de una abstracción que se pueda sustituir en los tests. No se consideró necesario plantear alternativas.

## Tests (camino feliz y fallos previsibles)
- Añadir un juego válido, guardar, recargar y encontrarlo en la lista.
- Quitar un juego y comprobar que no reaparece al recargar.
- Rechazar una ruta que no es `.exe`.
- Rechazar un archivo que no existe.
- Rechazar un duplicado.
- Cargar un juego cuyo `.exe` ya no existe: sigue en la lista y se marca como no encontrado.
- Archivo de configuración corrupto: se conserva como copia, la lista arranca vacía y se avisa.
- Primera ejecución sin archivo de configuración: lista vacía sin error.

## Lo que queda para quien construya
- Estructura exacta de clases y nombres.
- Valor exacto de la carpeta de datos en cada sistema, siguiendo la ruta estándar de datos de usuario.
- Comportamiento exacto si se añaden dos `.exe` iguales con rutas escritas de forma distinta (mayúsculas, `..`): se espera normalizar la ruta antes de comparar. **[Criterio de Claude]**
- Si la carpeta de datos de la app no se puede escribir: se espera un error claro, sin perder la lista en memoria. **[Criterio de Claude]**
