# Agentes v1 (Revisor y Doctor): progreso de la implementación (backlog)

Fecha: 2026-12-26
Estado: **T1, T2 y T3 hechas y commiteadas.** Siguiente: T4.

Plan seguido: `agents-implementation1.md`. Diseño: `agents-version1.md`.

> Convención: **[Hecho]** implementado y con tests en verde. **[Decisión de Claude]** detalle que el plan no fijaba; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Estado por tarea

| Tarea | Contenido | Estado | Tests nuevos |
|-------|-----------|--------|--------------|
| T1 | Leer los mods (`core/Inspection/`) | **[Hecho]**, commit `5113d59` | 27 |
| T2 | Leer el log (`core/Inspection/`) | **[Hecho]**, commit `2edeb37`, aprobada | 21 |
| T3 | Bucle del agente, herramientas y verificación de pruebas (`src/agent/`) | **[Hecho]** | 79 |
| T4 a T7 | Ver el plan | Pendiente | - |

Última verificación: `dotnet test` → **633 de 633 correctos** (396 de `core`, 158 de la interfaz y 79 de `agent`); compilación completa sin advertencias.

## T1: leer los mods

- `ModScanner.ScanFolder` / `ScanZip`: id, nombre, versión, dependencias, incompatibilidades y métodos que cada mod modifica, leídos de los `.dll` sin cargarlos ni extraerlos.
- `GameAssemblies.Check`: qué métodos de esos no existen en el juego (`Missing`) y cuáles no se pueden comprobar o son dudosos (`Unverifiable`).

**Prueba clave con REPO (solo lectura, ningún archivo cambió): superada.**
- Encuentra los 9 plugins que el juego cargó según su log.
- El único método que da por ausente es `SteamManager.Awake`, de REPOLib 4.0.3: el mismo error del log. En esa versión del juego, `SteamManager` solo tiene `get_instance`.
- WesleysEnemies y ExtractionPointConfirmButton dependen de REPOLib.

Dino Park ya no está instalado (solo queda `BepInEx/`): sus métodos salen como no comprobables, que es lo correcto.

### Decisiones de Claude pendientes de revisar

1. **Dos cambios en los tipos del plan.** `PatchTarget` incluye también el ensamblado (sin él no se sabe en qué `.dll` del juego buscar), e `InspectedMod` incluye `UndeclaredPatches`, las clases que eligen su objetivo en el código.
2. **Un método heredado no cuenta como ausente**, sino como dudoso, con la nota "(inherited from X)". Pasa con `PrefabRef.get_Prefab` en REPOLib. Harmony solo busca en la propia clase, así que podría fallar, pero no está comprobado.
3. **Solo se compara el nombre del método**, no sus parámetros: si un método cambió de parámetros, no se detecta.
4. **Un `.dll` con varios mods** da a todos los mismos métodos modificados: no se puede saber cuál es de cuál (pasa con `SillyValuables.dll`).
5. **Un `.dll` sin ningún mod** (librería) se ignora. Uno de más de 200 MB dentro de un zip se da por ilegible.

## T2: leer el log

- `BepInExLog.TryRead(carpeta)`: lee `BepInEx/LogOutput.log`, también con el juego abierto. `null` si no hay log.
- `Summary()`: versiones de BepInEx y Unity, y errores y avisos agrupados con sus números de línea. `Lines(desde, hasta)`: líneas literales, 200 como máximo.

**Con los logs reales:** en REPO, 5 errores en 3 grupos y 1 aviso, con el de `SteamManager.Awake` el primero; en Dino Park, ninguno.

### Decisiones de Claude pendientes de revisar

1. **La fecha del log es la del archivo**, no la de su primera línea. La maqueta del Doctor decía "Log from 12/12/2026" y era un error: la última partida es del 15/12.
2. **Límites:** se leen los primeros 20 MB (si se corta, `IsTruncated` lo indica), 100 grupos de problemas (con errores antes que avisos, y contando los omitidos), 15 líneas de detalle por problema y 1000 caracteres por línea.
3. **Se agrupa por nivel, origen y primera línea del mensaje.** Dos errores con el mismo texto y distinta traza cuentan como uno; se guarda la primera traza.
4. **Si el log existe pero no se puede leer**, `TryRead` lanza la excepción en vez de decir que no hay log. El Doctor (T4) tendrá que mostrar su propio aviso.

## T3: bucle del agente

Proyectos nuevos `ModEasyHub.Agent` y `ModEasyHub.Agent.Tests`, con `Microsoft.Extensions.AI.OpenAI` 11.1.0. La interfaz todavía no los usa.

- `AgentRunner`: el bucle, con sus límites de llamadas y tiempo, y el reintento ante un 429.
- `GameTools`: las seis herramientas del Doctor (`ForGame`) y las cuatro del Revisor (`ForPackage`).
- `EvidenceChecker`: descarta las citas inventadas. `Redactor`: oculta los datos personales.
- `AgentSettings` y `ModelClient`: las tres variables y la conexión con el proveedor.

**Con REPO (solo lectura, sin llamar a ninguna IA):** las seis herramientas responden bien, `check_patches` señala `SteamManager.Awake` y los tres identificadores del log salen ocultos.

**Sin probar:** ninguna llamada a un modelo real. Se hará en T4 con la clave de Gemini.

**Encontrado con los tests:** la librería pierde un dato (`extra_content`, con una firma) que Gemini puede añadir a sus llamadas a herramientas y que algunos de sus modelos exigen de vuelta. `ModelClient` lo conserva. Está comprobado con un servidor falso, no con Gemini.

### Decisiones de Claude pendientes de revisar

1. **[Decidido]** Además del usuario y el SteamID, se ocultan el "Player ID" y el "Installation ID" de Unity. También el usuario en `/run/media/x`, que no estaba en el plan.
2. **Error nuevo, `ProviderError`:** modelo o dirección incorrectos, o servidor del proveedor caído. Ninguno de los seis del plan lo describía.
3. **`AgentReport` cuenta los problemas descartados.** Si se descartan todos, el Doctor (T4) no debería decir que no hay problemas.
4. **Los errores de las herramientas no sirven como prueba:** el modelo podría provocarlos con el texto que quisiera citar.
5. **Una cita necesita 5 caracteres como mínimo** y se compara sin tener en cuenta espacios ni saltos de línea.
6. **Cada resultado se corta a 40.000 caracteres**, para no agotar el límite gratuito con un log lleno de errores.
7. **La dirección del proveedor debe ser `https`**, salvo en el propio ordenador. Si no es válida, cuenta como variable que falta.
8. **El reintento ante un 429 es uno por ejecución**, no por llamada, y no gasta una de las 10. Si el proveedor no dice cuánto esperar, 5 segundos.
