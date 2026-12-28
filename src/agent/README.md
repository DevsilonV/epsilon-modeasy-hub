# Agentes

Dos agentes de solo lectura que ayudan con los mods de BepInEx. Diseño y decisiones: `docs/agents-version1.md`. Progreso: `docs/agents-progress1.md`.

| Agente | Cuándo actúa | Qué hace | Límite |
|---|---|---|---|
| **Revisor** (`ReviewerAgent`) | Con el paquete descargado y validado, antes de instalar | Busca dependencias que faltan o son antiguas, círculos, incompatibilidades y mods hechos para otra versión del juego | 60 s |
| **Doctor** (`DoctorAgent`) | Al pulsar "Diagnose problems…" | Lee el log de la última partida y explica qué mod falla, por qué y qué se puede intentar | 120 s |

Ninguno modifica archivos ni decide: el Revisor avisa y el usuario elige; el Doctor solo informa.

## Cómo funciona

1. `AgentRunner` envía al modelo las instrucciones, el objetivo y las herramientas.
2. El modelo pide herramientas; el bucle las ejecuta y le devuelve el resultado, 10 llamadas al modelo como máximo.
3. Termina cuando el modelo entrega su informe con `submit_report`.
4. `EvidenceChecker` descarta los problemas que no citan un texto real de esos resultados.

## Herramientas

| Herramienta | Qué devuelve | Revisor | Doctor |
|---|---|---|---|
| `list_mods` | Id, nombre, versión y archivo de cada mod, y los archivos ilegibles | Del zip | De la carpeta |
| `read_dependencies(mod)` | Dependencias, versión mínima e incompatibilidades | Sí | Sí |
| `check_patches(mod)` | Métodos que el mod modifica y el juego no tiene | Sí | Sí |
| `game_info` | Juego y versiones de Unity y BepInEx | Sí | Sí |
| `log_summary` | Errores y avisos agrupados | No | Sí |
| `read_log_lines(from, to)` | Líneas literales del log | No | Sí |

Los datos salen de `src/core/ModEasyHub.Core/Inspection/`, que no usa IA. Los `.dll` se leen sin cargarlos ni ejecutarlos.

## Seguridad y privacidad

- No hay ninguna herramienta que escriba, ejecute, acepte rutas o acceda a internet. Si el texto de un mod intenta dar órdenes al modelo, lo peor que puede lograr es un informe equivocado.
- `Redactor` oculta el usuario, el SteamID y los identificadores de Unity en todo lo que devuelven las herramientas.
- La clave solo se lee de `MODEASY_AI_KEY`. No aparece en errores ni en informes.
- Se pide permiso antes del primer envío (`ConsentStore`), uno por proveedor.

## Evaluación

`ModEasyHub.Agent.Eval` es una consola de desarrollo que no entra en la app. Ejecuta 8 casos, 3 veces cada uno, con un modelo real, y los compara con un script de reglas fijas (`FixedRules`) que usa los mismos datos.

Con las tres variables definidas, desde la raíz del repo:

```
dotnet run --project src/agent/ModEasyHub.Agent.Eval -- --out docs/agents-evaluation1.md
```

`--rules` ejecuta solo las reglas, sin IA ni variables. `--case 5` ejecuta un solo caso. `--runs` y `--pause` cambian las repeticiones y la pausa entre ellas (20 s, por los límites gratuitos).

Qué tener en cuenta al leer los resultados:

- **Las reglas resuelven los 8 casos**, sin falsas alarmas, así que en esa cifra la IA solo puede empatar. Los casos son problemas conocidos, y las reglas se escribieron conociéndolos.
- Lo que la tabla no mide es la explicación, qué propone el Doctor o qué pasa con errores que ninguna regla prevé.
- El corrector solo busca nombres. Si la explicación es correcta hay que leerlo en "Qué dijo la IA".
- Los mods de prueba son generados. Los logs de REPO y Dino Park son reales, sin datos personales.
