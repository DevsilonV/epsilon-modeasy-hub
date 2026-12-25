# Agentes v1 (Revisor y Doctor): progreso de la implementación (backlog)

Fecha: 2026-12-25
Estado: **T1 hecha, pendiente de revisión y commit.** Siguiente: T2.

Plan seguido: `agents-implementation1.md`. Diseño: `agents-version1.md`.

> Convención: **[Hecho]** implementado y con tests en verde. **[Decisión de Claude]** detalle que el plan no fijaba; conviene revisarlo. **[Pendiente]** por decidir o por hacer.

## Estado por tarea

| Tarea | Contenido | Estado | Tests nuevos |
|-------|-----------|--------|--------------|
| T1 | Leer los mods (`core/Inspection/`) | **[Hecho]**, pendiente de revisión y commit | 27 |
| T2 a T7 | Ver el plan | Pendiente | - |

Última verificación: `dotnet test` → **533 de 533 correctos** (375 de `core` y 158 de la interfaz); compilación completa sin advertencias.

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
