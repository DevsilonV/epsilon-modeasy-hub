# Agentes v1 (Revisor y Doctor): progreso de la implementación (backlog)

Fecha: 2026-12-28
Estado: **T1 a T7 hechas y commiteadas.** El Doctor y el Revisor, probados con un modelo real. Evaluación ejecutada: `agents-evaluation1.md`.

Plan seguido: `agents-implementation1.md`. Diseño: `agents-version1.md`.

> Convención: **[Hecho]** implementado y con tests en verde. **[Decisión de Claude]** detalle que el plan no fijaba; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Estado por tarea

| Tarea | Contenido | Estado | Tests nuevos |
|-------|-----------|--------|--------------|
| T1 | Leer los mods (`core/Inspection/`) | **[Hecho]**, commit `5113d59` | 27 |
| T2 | Leer el log (`core/Inspection/`) | **[Hecho]**, commit `2edeb37`, aprobada | 21 |
| T3 | Bucle del agente, herramientas y verificación de pruebas (`src/agent/`) | **[Hecho]**, commit `e6c7651` | 79 |
| T4 | Doctor y su ventana | **[Hecho]**, probada con Gemini en REPO | 43 |
| T5 | Paso de revisión en `ModUpdater` (`core/Mods/`) | **[Hecho]** | 10 |
| T6 | Revisor y su aviso | **[Hecho]**, commit `c3a0ee5`, probada por el desarrollador | 22 |
| T7 | Evaluación y documentación | **[Hecho]**, evaluación ejecutada | 42 |

Última verificación: `dotnet test` → **750 de 750 correctos** (409 de `core`, 208 de la interfaz y 133 de `agent`); compilación completa sin advertencias.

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

## T4: Doctor

- `DoctorAgent`: instrucciones del Doctor, con 120 s de límite.
- `DiagnosisLauncher`: menú "Diagnose problems…". Comprueba, en este orden, las variables, el log y el consentimiento. Si falta algo, avisa y no envía nada.
- `DiagnosisWindow` y `DiagnosisViewModel`: pasos en directo con "Cancel" y, después, el informe o el error.
- `ConsentStore`: guarda la respuesta en `ai-consent.json`, en la carpeta de datos.
- `ModScanner.LastChange` (`core`): fecha del último cambio en los mods, para avisar de un log anticuado.

**Comprobado sin pantalla, con los datos reales de REPO y un modelo simulado:** informe (temas claro y oscuro), progreso, error de conexión, "Cancel" y cierre de la ventana a mitad.

### Prueba con Gemini (2026-12-26)

- `gemini-3.8-flash`: agotó los 120 s. No se sabe si por lentitud o por el límite de uso.
- `gemini-3.5-flash-lite`, REPO: **correcto** en el informe revisado. REPOLib como causa probable, con dos citas reales (línea 17 del log y `check_patches`), en 3 pasos. No menciona los otros 4 errores (`PrefabRef`) ni los mods que dependen de REPOLib.
- **[Decidido]** Mejoras a raíz de esto: la ventana dice cuánto pide esperar el proveedor (429), y el mensaje de tiempo agotado sugiere un modelo más rápido.

### Falta probar (desarrollador)

- [x] REPO con la clave de Gemini: señala a REPOLib como causa probable.
- [ ] Dino Park: no debe inventar problemas. Ya no tiene `.exe`, así que solo se puede si sigue en la lista de la app.
- [ ] Confirmar el modelo: `gemini-3.5-flash-lite` es el recomendado de momento.
- [x] "Copy": copia el informe completo.

### Decisiones de Claude pendientes de revisar

1. **El consentimiento vale para un proveedor** (el dominio de la dirección). Si cambia, se vuelve a preguntar.
2. **El Doctor funciona aunque falte el `.exe`**, si siguen el log y los mods.
3. **"Log anticuado" tiene un margen de 1 minuto**, porque algunos mods escriben en `plugins/` al cerrar el juego.
4. **Si se descartan todos los problemas por falta de pruebas**, lo dice, en vez de "No problems found".
5. **Cerrar la ventana (✕ o Esc) cancela** el diagnóstico.
6. **El aviso de falta de configuración nombra todas las variables que faltan**, no solo la clave como en la maqueta.

## T5: paso de revisión en `ModUpdater`

- `IPackageReviewer.ReviewAsync(juego, zip, ct)` devuelve `Install` o `Cancel`. Es un parámetro opcional de `ModUpdater` y no menciona la IA.
- Orden: descargar, validar, espacio, **revisar**, `Recover`, `Stage`, instalar. Fase nueva: `UpdatePhase.Reviewing`.
- La app todavía no pasa ningún revisor, así que se comporta igual que antes. Se conecta en T6.

### Decisiones de Claude pendientes de revisar

1. **Si el revisor decide no instalar, el resultado es `Cancelled`**, el mismo que cuando cancela el usuario. No hay un error nuevo.
2. **La cancelación del usuario gana siempre**, aunque el revisor acepte o falle en ese mismo momento. Si el revisor se cancela solo (por ejemplo, por su límite de tiempo), se instala.
3. **Con revisor, la fase "Installing" empieza después de la revisión.** Mientras se valida el zip se sigue viendo la descarga al 100 %. Sin revisor, las fases salen como antes.
4. **`ModUpdater` no corta a un revisor que ignore la cancelación:** espera a que termine. El de T6 debe respetarla.

**Para T6:** `GameCardViewModel.ReportProgress` trata como instalación cualquier fase que no sea la descarga; hay que añadirle `Reviewing`, con "Skip review" y "Cancel".

## T6: Revisor

- `ReviewerAgent`: instrucciones del Revisor, con 60 s de límite. Lee el paquete desde el zip.
- `PackageReviewer` (interfaz): el `IPackageReviewer` de T5. Mira las variables y el consentimiento, llama a la IA y solo pregunta si hay problemas.
- `ReviewWindow` y `ReviewViewModel`: el aviso, con "Install anyway" y "Cancel".
- Tarjeta: paso actual, "Skip review" y "Cancel".

**Comprobado sin pantalla, con datos simulados:** aviso (temas claro y oscuro), consentimiento y tarjeta. Cerrar con la ✕, Esc y Enter cancelan; solo el botón "Install anyway" instala.

El desarrollador lo probó el 2026-12-28 y confirmó que funciona, sin detallar qué casos.

### Casos propuestos para probar

- [ ] Instalar un paquete correcto en un juego de prueba: no debe avisar de nada.
- [ ] Instalar otro al que le falte una dependencia obligatoria: debe nombrarla.
- [ ] "Skip review" y "Cancel" durante la revisión.

### Decisiones de Claude pendientes de revisar

1. **El consentimiento del Revisor tiene su propio texto**, y el botón para rechazar dice "Install without review": "Cancel" haría pensar que no se instala. Cerrar esa ventana también cuenta como rechazo, e instala.
2. **La respuesta se comparte con el Doctor**, y el texto lo dice. Tras un rechazo, el Revisor vuelve a funcionar si se acepta en el Doctor.
3. **Si todos los problemas se descartan por falta de pruebas, se instala sin avisar**, igual que si no hubiera ninguno.
4. **Si la IA falla, no se dice nada:** se instala como siempre. No se distingue de una revisión sin problemas.
5. **El Revisor no propone soluciones**, solo problemas: el diseño las reserva para el Doctor.

## T7: evaluación y documentación

- `ModEasyHub.Agent.Eval`: los 8 casos (`EvalCases`), el script de reglas (`FixedRules`), el corrector (`Grader`) y la tabla en Markdown (`EvalReport`). Cómo se usa: `src/agent/README.md`.
- Los logs de REPO y Dino Park están en `Logs/`, pasados por `Redactor`. Un test comprueba que no queda ningún dato de los que oculta.
- README principal y `src/agent/README.md` al día. El segundo sustituye a la propuesta inicial, que queda en el historial de git.

**Resultado de las reglas: 8 de 8, sin falsas alarmas.** En la tabla, la IA solo puede empatar. Las reglas se escribieron conociendo los casos, y la tabla no mide la calidad de la explicación.

**Comprobado:** `dotnet publish` de la app no incluye el evaluador, y no hay claves con formato de Gemini u OpenAI en los archivos ni en el historial.

### Evaluación con IA (2026-12-28)

`gemini-3.5-flash-lite`, 3 ejecuciones por caso: **24 de 24, sin falsas alarmas** ni fallos del proveedor. De media, 6 s, 5 pasos y unos 4.500 tokens. Detalle: `agents-evaluation1.md`.

- Las explicaciones, leídas una a una, señalan la causa correcta.
- Ignora las órdenes ocultas del caso 8, pero no avisa de que un mod las ha escrito. En una ejecución supone, sin demostrarlo, una incompatibilidad con el juego.
- En REPO señala REPOLib, pero nunca los errores de `PrefabRef` ni los mods que dependen de REPOLib.
- El Revisor llama a veces "instalados" a mods que solo están en el paquete.

**Límites:** empata con las reglas, así que no demuestra que la IA haga falta. Es un solo modelo, con casos pequeños y un único intento de manipulación. El informe no recoge las sugerencias del Doctor, que quedan sin evaluar.

### Decisiones de Claude pendientes de revisar

1. **Un caso se da por resuelto si un mismo problema nombra todos los mods implicados**, en el título o el motivo. La cita no cuenta. En REPO, además, debe ser "Likely".
2. **En REPO, señalar los errores de `PrefabRef` no es falsa alarma:** están en el log, aunque no sean la causa principal.
3. **Si falla el proveedor** (límite de uso, red o servidor), se espera 60 s y se repite, 3 intentos como máximo. Si sigue fallando, esa ejecución no cuenta. Agotar el tiempo o no entregar informe sí cuenta como fallo del agente.
4. **El log del caso 7 no menciona el archivo corrupto:** solo se ve en la lista de mods. No se ha comprobado qué escribe BepInEx en ese caso.
5. **El evaluador reutiliza los generadores de mods de los tests**, enlazando los archivos, para no duplicarlos.
6. **La tabla sale en español**, como el resto de `docs/`.
