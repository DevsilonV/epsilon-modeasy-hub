# Agentes v1 (Revisor y Doctor): plan de implementación

> **Para quien lo ejecute:** superpowers:executing-plans, con TDD (test que falla, código, test en verde). **Una tarea cada vez:** al terminar, parar y esperar la revisión. **La IA no hace commits ni push**; cada tarea acaba con un commit sugerido.

**Objetivo:** añadir a la app dos agentes de solo lectura: el Doctor explica fallos del log y el Revisor avisa antes de instalar un paquete.

**Arquitectura:** `core` lee mods y logs sin IA. `src/agent/ModEasyHub.Agent` contiene el bucle, las herramientas y los dos agentes. La interfaz los muestra. El Revisor entra en `ModUpdater` por una interfaz de `core` que no menciona la IA.

**Tecnología:** .NET 10, Avalonia 12.2.0, xUnit 2.9.3, `System.Reflection.Metadata` (incluido en .NET). Paquete nuevo: `Microsoft.Extensions.AI.OpenAI`, solo en `agent`.

**Diseño:** `docs/agents-version1.md`. El avance se anota en `docs/agents-progress1.md`.

## Reglas para todas las tareas

- Variables: `MODEASY_AI_KEY`, `MODEASY_AI_ENDPOINT`, `MODEASY_AI_MODEL`. Las tres obligatorias, sin proveedor por defecto.
- Límites: 10 llamadas al modelo; 60 s el Revisor, 120 s el Doctor; 200 líneas de log por petición.
- Ninguna herramienta escribe, ejecuta, acepta rutas ni accede a internet. Los `.dll` nunca se cargan.
- `core` no referencia `agent`. Textos visibles en inglés, en `Strings.resx` y `Strings.cs` (`StringsTests` cuenta las claves).
- Los tests no usan red, clave ni mods de terceros. Los 506 actuales siguen en verde.
- Cada tarea termina con `dotnet test epsilon-modeasy-hub.sln` sin fallos ni advertencias nuevas.

## Casos que más fácil sería pasar por alto

1. El juego está abierto y escribiendo el log: se lee sin bloquearlo ni fallar (T2).
2. Una dependencia opcional ausente no es un problema (T1).
3. El usuario cierra el aviso del Revisor con la ✕: cuenta como "Cancel" y el juego no cambia (T6).
4. El modelo responde con texto y nunca entrega el informe: acaba en error claro, sin bucle infinito (T3).
5. Se pulsa "Skip review" justo cuando llega el resultado: se instala una sola vez, sin aviso (T6).

## T1. Leer los mods (`core/Inspection/`)

- [ ] Tipos: `ModDependency(string Id, string? MinVersion, bool Required)`, `PatchTarget(string Type, string Method)`, `InspectedMod(string Id, string Name, string Version, string File, Dependencies, Incompatibilities, PatchTargets)`, `ModScan(Mods, UnreadableFiles)`.
- [ ] `ModScanner.ScanFolder(string pluginsPath)` y `ScanZip(string zipPath)` devuelven `ModScan`. Leen los atributos `BepInPlugin`, `BepInDependency`, `BepInIncompatibility` y `HarmonyPatch`.
- [ ] `GameAssemblies.Check(string gameFolder, InspectedMod mod)` devuelve `PatchCheck(Missing, Unverifiable)` comparando con `<juego>_Data/Managed/`.
- [ ] Tests con `.dll` generados: obligatoria y opcional, varios mods en un `.dll`, `.dll` corrupto o que no es un mod, zip y carpeta dan lo mismo, método existente, ausente y no comprobable (sin `Managed/`).
- [ ] **Prueba clave:** pasarlo por los mods reales de REPO, solo lectura. Debe listar REPOLib y decir si `SteamManager.Awake` falta. Si no se puede detectar, parar y revisar el diseño contigo antes de T2.
- Commit sugerido: `Read mod metadata and check patches without loading them`

## T2. Leer el log (`core/Inspection/`)

- [ ] `BepInExLog.TryRead(string gameFolder)` devuelve `null` si no hay log. Expone `WrittenAt`, `Summary()` (versiones, errores y avisos agrupados con número de línea) y `Lines(int from, int to)`.
- [ ] Tests: log limpio, errores repetidos agrupados, error de varias líneas, log vacío, inexistente, muy grande, rango fuera de límites y archivo abierto por otro proceso para escribir.
- Commit sugerido: `Read and summarize the BepInEx log`

## T3. Bucle del agente (`src/agent/ModEasyHub.Agent`, tests en `tests/agent/`)

- [x] Crear los dos proyectos, añadirlos a la solución y quitar los `DELETE_ME.md`.
- [x] `AgentSettings.FromEnvironment(...)` devuelve la configuración o las variables que faltan.
- [x] `Redactor.Clean(string)`: oculta el usuario en `/home/x`, `C:\Users\x` y `Z:\home\x`, los SteamID de 17 cifras y el "Player ID" y el "Installation ID" de Unity. Se aplica a todo resultado de herramienta, en un único punto.
- [x] `AgentRunner.RunAsync(AgentDefinition, ToolSet, IProgress<AgentStep>?, CancellationToken)` devuelve `AgentResult(AgentReport? Report, Steps, AgentError? Error, Usage)`. Errores: `KeyRejected`, `RateLimited`, `Network`, `TimedOut`, `NoReport`, `Cancelled`, `ProviderError`.
- [x] `Finding(Title, Severity, Reason, Evidence, Suggestion)`, con `Evidence(ResultId, Quote)`. `EvidenceChecker` descarta citas que no estén literalmente en ese resultado, y los problemas que se queden sin ninguna.
- [x] Herramientas del diseño, sobre T1 y T2.
- [x] Tests con modelo falso: informe normal, última llamada solo con `submit_report`, texto sin informe, herramienta desconocida, argumentos inválidos, 429 con y sin tiempo para reintentar, tiempo agotado, cancelación, cita inventada, y que la clave no salga en ningún error.
- Commit sugerido: `Add the agent loop, read-only tools and evidence check`

## T4. Doctor

- [x] Instrucciones del Doctor y `DoctorAgent.DiagnoseAsync(Game, ...)`. Sin log, no llama a la IA.
- [x] Menú "Diagnose problems…", desactivado mientras se actualizan mods; progreso con los pasos y "Cancel".
- [x] Ventana del informe según la maqueta: prueba, qué intentar, pasos, fecha del log, "AI-generated: it can be wrong", "Copy" y "Close". Texto plano.
- [x] Avisos: faltan variables, consentimiento (se guarda en la carpeta de datos), sin log, log anterior a los mods y cada error de T3.
- [x] Tests de ViewModel para cada aviso, el log limpio y el consentimiento rechazado (se vuelve a preguntar al pulsar).
- [ ] **Tú pruebas:** REPO y Dino Park con tu clave de Gemini. Aquí elegimos el modelo Flash, según cuál use bien las herramientas.
- Commit sugerido: `Diagnose a game's mods from its log`

## T5. Enganche en `ModUpdater` (`core`, sin IA)

- [ ] `IPackageReviewer.ReviewAsync(Game game, string zipPath, CancellationToken ct)` devuelve `ReviewDecision` (`Install` o `Cancel`). Parámetro opcional de `ModUpdater`; nueva fase `UpdatePhase.Reviewing`.
- [ ] Orden: descargar, validar, espacio, **revisar**, `Recover`, `Stage`, instalar. Se puede cancelar hasta que acaba la revisión.
- [ ] Tests: sin revisor todo igual; `Cancel` y cancelación dejan la carpeta idéntica (`FolderSnapshot`) y borran el zip; si el revisor lanza una excepción, se instala; un paquete inválido no se revisa.
- Commit sugerido: `Allow a review step before installing a package`

## T6. Revisor

- [ ] Instrucciones del Revisor y `ReviewerAgent.ReviewAsync(Game, zipPath, ...)`, que lee el paquete desde el zip.
- [ ] Implementación de `IPackageReviewer` en la interfaz. Sin problemas, sin configuración, sin consentimiento o con error de IA: instala sin preguntar.
- [ ] Tarjeta con el paso actual, "Skip review" y "Cancel". Aviso B con "Install anyway" y "Cancel".
- [ ] Tests: cada caso anterior, cerrar con la ✕, "Skip review" a la vez que el resultado, y consentimiento rechazado (no se repite la pregunta).
- [ ] **Tú pruebas:** instalar un paquete correcto y otro al que le falte una dependencia, en un juego de prueba.
- Commit sugerido: `Review a mod package before installing it`

## T7. Evaluación y documentación

- [ ] `src/agent/ModEasyHub.Agent.Eval` (consola): los 8 casos del diseño, 3 veces cada uno, contra un script de reglas con los mismos datos de T1 y T2.
- [ ] Salida en Markdown: aciertos, falsas alarmas, pasos, tiempo y texto consumido. Pausas para respetar el límite gratuito.
- [ ] Tests del corrector de resultados y del script de reglas, sin red. Los logs reales se guardan ya sin datos personales.
- [ ] Comprobar que `dotnet publish` de la app no incluye el evaluador y que ninguna clave aparece en el repo.
- [ ] README principal (qué hacen, qué se envía, variables) y `src/agent/README.md` al día con lo construido.
- Commit sugerido: `Evaluate the agents against fixed rules and document them`
