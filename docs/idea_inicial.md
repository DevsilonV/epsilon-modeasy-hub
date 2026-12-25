# Idea inicial (backlog)

Fecha: 2026-11-16
Estado: borrador surgido de una sesión de preguntas. Nada implementado todavía.

> Convención: lo marcado como **[Decidido]** lo dijo o confirmó el desarrollador. Lo marcado como **[Propuesta]** lo propuso Claude y está pendiente de confirmar. Lo marcado como **[Descartada]** se propuso y el desarrollador lo rechazó. Las actualizaciones de la segunda sesión llevan la marca (sesión 2).

## Propósito

Agilizar las sesiones de modding entre el desarrollador y sus amigos: que todos tengan los mismos mods de BepInEx en un juego sin instalarlos a mano.

## Alcance de la primera versión

### Plataformas
- **[Decidido]** Windows primero, Linux como alcance adicional. Mac queda fuera.
- **[Decidido]** C# para todo lo posible.
- **[Decidido]** Interfaz con **Avalonia UI** (en `src/gui`), separada de `core`. Se descartó WPF (solo Windows), Uno Platform (demasiado pesado) y MAUI (sin soporte oficial en Linux).

### Gestión de juegos
- **[Decidido]** No hay juegos fijados. Un flujo "Añadir juego" pide la carpeta del juego y el enlace de actualizaciones. Se pueden añadir los que se quiera.

### Flujo de actualización
1. Elegir juego.
2. Pulsar "Actualizar mods".
3. **[Decidido]** Comprobar primero si hay versión nueva (por el nombre del `.zip`). Si ya está al día, avisar y no descargar nada.
4. Descargar el `.zip`, descomprimirlo y sustituir los mods anteriores por los nuevos.

### Paquete de mods
- **[Decidido]** El `.zip` contiene **BepInEx entero** (no solo los mods), así que la app puede dejar un juego limpio y listo desde cero.
- **[Decidido]** Fuente probable: un GitHub (Releases) con un `.zip` de nombre versionado. Google Drive es posible pero menos probable.
- **Abierto:** el formato exacto del nombre versionado.
- **Abierto:** si se soporta Google Drive (los enlaces directos y los archivos grandes dan problemas).

### Configuración de los mods (`BepInEx/config`)
- **[Decidido]** Se conserva la configuración local al actualizar:
  - Si el archivo ya existe en local, **gana el local**.
  - Si el `.zip` trae uno que no existe en local, se **añade**.
  - Si existe en local pero el `.zip` ya no lo trae, se **borra**.
- **[Decidido]** Si el juego aún no tiene `config`, se usa la del `.zip`.

### Copia de seguridad y reversión
- **[Decidido]** Antes de actualizar se hace una copia del estado actual.
- **[Decidido]** Reversión de **una sola versión**: se guarda una única copia (la anterior) y cada actualización sobrescribe la anterior.

### Fuera de la primera versión
- **[Decidido]** Lanzar el juego desde la interfaz (ejecutar el `.exe`). Se hará cuando la actualización de mods funcione.
- **[Decidido]** La parte con IA agéntica (ver `src/agent/README.md`). Es un ejercicio de curso y no se plantea una implementación completa.

## Anti-objetivos (qué sería un fracaso aunque funcione)
Dicho por el desarrollador:
1. Que el juego se rompa y haya que reinstalarlo.
2. Que se instalen archivos donde no deben (lo considera una brecha de seguridad).
3. Que se pierdan archivos o queden archivos basura.

## Propuestas de Claude (resueltas en la sesión 2)

Estas ideas salen de los anti-objetivos. En la sesión 2 el desarrollador confirmó seis y descartó una (sesión 2):

- **[Decidido]** (sesión 2) Extracción segura: validar cada ruta del `.zip` para impedir escapar de la carpeta de destino (por ejemplo, entradas con `../` o rutas absolutas). Es la protección frente a la "brecha" del anti-objetivo 2.
- **[Decidido]** (sesión 2) Descomprimir primero en una carpeta temporal y solo tocar el juego cuando todo esté validado, para no dejarlo a medias si algo falla.
- **[Descartada]** (sesión 2) Límite de tamaño para la descarga y la extracción.
- **[Decidido]** (sesión 2) Si la actualización falla a mitad, restaurar automáticamente desde la copia.
- **[Decidido]** (sesión 2) Limpieza de temporales siempre, haya éxito o error (anti-objetivo 3).
- **[Decidido]** (sesión 2) Guardar la lista de juegos (carpeta + enlace + versión instalada) en un archivo de configuración de la app, en la ruta estándar de datos de usuario de cada sistema.
- **[Decidido]** (sesión 2) Guardar la copia de seguridad fuera de la carpeta del juego, para que una instalación rota no se lleve también la copia.

## Tests
Según las normas del proyecto: camino feliz y fallos previsibles. Candidatos derivados de lo anterior:
- Actualización correcta con juego limpio.
- Actualización con versión ya instalada (no hace nada y avisa).
- Reglas de `config` (conservar, añadir, borrar sobrantes).
- `.zip` con rutas maliciosas (`../`).
- `.zip` corrupto o descarga cortada.
- Fallo a mitad de instalación y reversión automática.
- Reversión manual a la versión anterior.
- Enlace caído o sin conexión.

## Preguntas abiertas
- Formato del nombre versionado del `.zip`.
- ¿Se soporta Google Drive o solo GitHub?
- ¿Cómo se detecta la versión instalada? (sesión 2) Resuelta en parte: la versión se guarda en la lista de juegos de la config de la app. Falta confirmar si basta con eso.
- En Linux, ¿cómo se gestionará más adelante el lanzamiento de juegos de Windows (Proton/Wine)?
- Qué archivos fuera de `BepInEx/` puede tocar la app (el `.zip` completo de BepInEx trae archivos en la raíz del juego, como `winhttp.dll`).
