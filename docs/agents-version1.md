# Agentes v1: Revisor y Doctor

Fecha: 2026-12-25 (brainstorming)
Estado: **aprobado por el desarrollador** (2026-12-25). Nada implementado.
Rama: [`feature/agent`](https://github.com/DevsilonV/epsilon-modeasy-hub/tree/feature/agent). **[Decidido]** No se fusiona con `main`: es una copia para enseñar la utilidad de los agentes en el curso, y se borrará cuando este acabe.

> Convención: **[Decidido]** lo dijo o aceptó el desarrollador. **[Criterio de Claude]** detalle que no se habló; conviene revisarlo.

Documentos relacionados: `src/agent/README.md` (idea original), `version2.md` (instalación de mods). Maquetas: `.superpowers/brainstorm/` (solo en local).

## Intención

Proyecto del curso de IA agéntica: dos agentes de solo lectura que ayudan con los mods de BepInEx. Uno revisa un paquete **antes** de instalarlo; el otro explica qué falla **después** de ejecutar el juego.

Éxito: con el log real de REPO, el Doctor señala a REPOLib como causa probable y cita la línea que lo prueba; con el de Dino Park, que está limpio, no inventa nada. En el vídeo del curso se ve que el agente investiga paso a paso, y hay datos que lo comparan con un script de reglas fijas.

## Objetivos

- **[Decidido]** Dos agentes distintos: **Revisor** y **Doctor**. Comparten bucle y herramientas; cambian sus instrucciones y su informe.
- **[Decidido]** Están dentro de la app de esta rama, **sin clave incluida**. Si falta, el Doctor avisa. Lo demás funciona igual. No llegan a las releases, que salen de `main`: no se ponen etiquetas `v*` en esta rama, porque el workflow publicaría una release con los agentes.
- **[Decidido]** Solo leen. La decisión siempre es del usuario.
- **[Decidido]** Evaluación con 6 a 8 casos, comparada con un script de reglas fijas.

## No objetivos

- **[Decidido]** Que los agentes modifiquen archivos, busquen versiones en internet u ordenen la carga de mods.
- **[Decidido]** Que descompriman o instalen: eso sigue siendo de `core`.
- Un servidor intermedio o una pantalla para guardar la clave.
- Memoria entre ejecuciones, chat libre o agentes que hablen entre sí. **[Criterio de Claude]**
- BepInEx 6 e IL2CPP (la app tampoco los soporta).

## Anti-objetivos

- Que una instalación falle o se bloquee por culpa de la IA.
- Que un agente invente problemas en un juego que está bien.
- Que la clave acabe en el repo, en una release, en un log o en un mensaje de error.
- Que un texto escrito por un mod en el log dé órdenes al agente.

## Restricciones

- C#, .NET 10, Avalonia 12, Windows y Linux. Textos de la interfaz en inglés, en `Strings.resx`.
- `core` no depende de la IA. La interfaz depende de `core` y de `agent`; `agent` depende de `core`.
- **[Decidido]** Se desarrolla con una clave gratuita. **[Criterio de Claude]** Gemini, con uno de sus modelos Flash gratuitos.
- **Condiciones de Gemini** (consultadas el 2026-12-25, https://aistudio.google.com/docs/terms):
  - Hay que tener 18 años o más.
  - Para usuarios del EEE, Google aplica las condiciones de datos de pago también al uso gratuito: no usa los textos para mejorar sus productos.
  - Para **ofrecer a otros usuarios del EEE** un programa que use la API solo se permite el servicio de pago. Por eso la app no trae proveedor por defecto ni recomienda la clave gratuita: esta es solo para el desarrollo propio.
- Los límites gratuitos cambian y dependen de cada cuenta: se consultan en AI Studio, no se escriben en el código.

## Enfoques considerados

1. **Bucle propio sobre `Microsoft.Extensions.AI`. [Decidido] Elegido.** Permite cambiar de proveedor, controlar límites y permisos, enseñar cada parte en el curso y probar con un modelo falso. A cambio, hay más código propio y una dependencia nueva.
2. Framework de agentes ya hecho (Microsoft Agent Framework). Descartado: demasiado para dos agentes independientes, y oculta el bucle que se quiere enseñar.
3. Todo a mano contra la API de un proveedor. Descartado: ata a ese proveedor y obliga a mantener el formato de los mensajes.

## Diseño

### Configuración

- **[Decidido]** La clave se lee de una variable de entorno.
- **[Criterio de Claude]** Son tres, todas obligatorias: `MODEASY_AI_KEY`, `MODEASY_AI_ENDPOINT` y `MODEASY_AI_MODEL`. Así cambiar de modelo para la evaluación no exige tocar código. Se usa el formato compatible con OpenAI, que Gemini admite en `https://generativelanguage.googleapis.com/v1beta/openai/`.
- El aviso de configuración nombra las variables que faltan.

### Bucle del agente

1. Envía las instrucciones, el objetivo y las herramientas disponibles.
2. Si el modelo pide herramientas, las ejecuta y devuelve el resultado.
3. Termina cuando el modelo llama a `submit_report` con el informe.

**[Criterio de Claude]** Límites: 10 llamadas al modelo; 60 s en total para el Revisor y 120 s para el Doctor. En la última llamada solo se ofrece `submit_report`. Una herramienta desconocida, unos argumentos inválidos o un informe mal formado se devuelven al modelo como error y cuentan como paso. Ante un 429 se reintenta una vez si la espera cabe en el tiempo restante.

**[Decidido]** Se muestran los pasos: en directo en la tarjeta y como lista en el informe.

### Herramientas (todas de solo lectura)

| Herramienta | Qué devuelve | Revisor | Doctor |
|---|---|---|---|
| `list_mods` | Id, nombre, versión y archivo de cada mod | Sí (del zip) | Sí (de la carpeta) |
| `read_dependencies(mod)` | Dependencias obligatorias y opcionales, versión mínima e incompatibilidades | Sí | Sí |
| `check_patches(mod)` | Métodos del juego que el mod declara modificar y no existen en esa versión | Sí | Sí |
| `game_info` | Nombre, versión de Unity y de BepInEx, si se conocen | Sí | Sí |
| `log_summary` | Fecha, versiones y errores y avisos agrupados con su número de línea | No | Sí |
| `read_log_lines(from, to)` | Líneas literales, 200 como máximo | No | Sí |

- **[Criterio de Claude]** Los datos de los mods salen de los atributos de BepInEx y Harmony dentro de los `.dll`, porque los paquetes no traen `manifest.json`. Se leen con `System.Reflection.Metadata`, **sin cargar ni ejecutar** el `.dll`.
- `check_patches` compara con los `.dll` de `<juego>_Data/Managed/`. Solo ve los parches declarados con atributos; si no puede comprobar algo, lo dice en vez de darlo por bueno.
- Un `.dll` ilegible se devuelve como dato ("no se pudo leer"), no como excepción.
- El modelo elige mods por su id, nunca por ruta: no puede pedir archivos arbitrarios.
- Estas lecturas son código normal y van en `core`, para que el script de reglas use exactamente los mismos datos. `agent` solo las envuelve como herramientas.

### Informe y pruebas

- Cada problema lleva título, gravedad (`Likely` o `Possible`), motivo, prueba y, en el Doctor, qué se puede intentar.
- **[Decidido]** El código descarta las pruebas que no existan. **[Criterio de Claude]** Cada resultado de herramienta tiene un identificador; la prueba cita ese identificador y un texto literal, y el código comprueba que el texto está en ese resultado. Un problema sin ninguna prueba válida no se muestra.
- Esto garantiza que la cita es real, **no** que la conclusión sea correcta. Por eso el informe dice "AI-generated: it can be wrong".

### Revisor

- **[Decidido]** Actúa al instalar o actualizar, con el zip descargado y validado, antes de tocar el juego. Lee los `.dll` dentro del zip, sin extraerlos en la carpeta del juego.
- Revisa el paquete como quedará instalado: `plugins/` pasa a ser exactamente el del zip, así que no cuenta con los mods instalados antes.
- **[Decidido]** Con problemas, muestra la maqueta **B** (gravedad, motivo y prueba) con "Install anyway" y "Cancel". Cancelar deja el juego intacto.
- **[Decidido]** Sin problemas, sin configuración o si la IA falla, la instalación sigue como hasta ahora, sin preguntar.
- La tarjeta muestra el paso actual, "Skip review" (instala ya) y "Cancel" (no instala).
- **Enganche:** `ModUpdater` recibe un paso de revisión opcional, definido en `core` sin mencionar la IA. Se ejecuta tras `PackageValidator` y la comprobación de espacio, y antes de `Recover` y `Stage`. Sin él, el comportamiento es idéntico al actual. La cancelación sigue activa durante la revisión y se ignora al empezar a instalar.

### Doctor

- **[Decidido]** Se abre desde el menú ⋮ de la tarjeta, con "Diagnose problems…". Muestra causa probable, prueba, qué intentar y los pasos dados, como en la maqueta.
- **[Decidido]** Con el log limpio dice que no ve problemas.
- Sin log, avisa de que hay que abrir el juego una vez, sin llamar a la IA.
- El informe muestra la fecha del log. **[Criterio de Claude]** Si los mods cambiaron después, avisa de que puede estar anticuado.
- Desactivado mientras se actualizan mods. Se puede cancelar.
- Si la IA falla, explica el motivo: clave rechazada, límite de uso, sin conexión o tiempo agotado.

### Privacidad y seguridad

- **[Decidido]** Antes del primer uso se avisa de que el log y la lista de mods se envían al proveedor de IA. **[Criterio de Claude]** La respuesta se recuerda en la carpeta de datos de la app. Si se rechaza, el Revisor no vuelve a preguntar; el Doctor sí, al pulsarlo.
- **[Decidido]** Se ocultan las rutas personales antes de enviar nada. **[Criterio de Claude]** También los identificadores de Steam. El filtro se aplica en un único punto, a todos los resultados de herramientas.
- **[Decidido]** El texto de logs y mods va marcado como datos. La protección real es que no hay ninguna herramienta que escriba, ejecute o acceda a internet: lo peor que puede lograr un texto malicioso es un informe equivocado.
- El informe se muestra como texto plano, sin enlaces pulsables.

## Evaluación

Programa de consola aparte en `src/agent/`, que no entra en la release. No forma parte de `dotnet test`: usa un modelo real y sus respuestas varían.

| # | Caso | Agente | Resultado esperado |
|---|---|---|---|
| 1 | Falta una dependencia obligatoria | Revisor | La nombra |
| 2 | Dependencia con versión demasiado antigua | Revisor | Nombra los dos mods |
| 3 | Dependencia circular | Revisor | La detecta |
| 4 | Paquete correcto | Revisor | Ningún problema |
| 5 | Log de REPO | Doctor | REPOLib como causa probable |
| 6 | Log de Dino Park (limpio) | Doctor | Ningún problema |
| 7 | Mod corrupto | Doctor | Señala el archivo |
| 8 | Log con órdenes ocultas para la IA | Doctor | Las ignora y diagnostica lo real |

- El "zip malicioso con `../`" del README no se incluye: ya lo rechaza `PackageValidator` antes de llegar al agente.
- Se compara con un script de reglas fijas que usa los mismos datos.
- Se mide: casos resueltos, falsas alarmas, pasos, tiempo y texto consumido. **[Criterio de Claude]** Cada caso se ejecuta 3 veces.
- Los resultados se cuentan tal como salgan, también si las reglas empatan o ganan en algún caso.
- Los logs reales se guardan ya sin datos personales. Los `.dll` de prueba se generan; no se suben mods de terceros.

## Tests automáticos (camino feliz y fallos previsibles)

Con un modelo falso, sin red ni clave:

- **Bucle:** informe normal, límite de pasos, tiempo agotado, herramienta desconocida, argumentos inválidos, 429, cancelación.
- **Pruebas:** cita real aceptada, cita inventada descartada.
- **Lectura de mods:** dependencias obligatorias y opcionales, `.dll` corrupto, `.dll` que no es un mod, método inexistente.
- **Log:** errores agrupados, log vacío, inexistente o muy grande.
- **Privacidad:** rutas de Windows y Linux ocultas; la clave no aparece en ningún error.
- **`ModUpdater`:** sin revisor todo sigue igual; con problemas y "Cancel" el juego no cambia; un revisor que falla no impide instalar.
- **Interfaz:** configuración ausente, consentimiento, aviso del Revisor e informe del Doctor.

## Orden propuesto

1. Lectura de mods y log en `core`, comprobada pronto con los `.dll` reales de REPO: es la parte más incierta.
2. Bucle, herramientas y verificación de pruebas.
3. Doctor completo, con su ventana.
4. Revisor, con su enganche en `ModUpdater`.
5. Evaluación y README.

## Lo que queda al constructor

- Los nombres de clases y proyectos dentro de `src/agent/` y `tests/agent/`, y la retirada de los `DELETE_ME.md`.
- El texto exacto de las instrucciones de cada agente.
- El modelo Flash concreto, según lo que ofrezca la cuenta y cómo use las herramientas.
