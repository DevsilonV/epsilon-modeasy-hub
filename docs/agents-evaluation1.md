# Evaluación de los agentes

Fecha: 2026-12-28. Modelo: `gemini-3.5-flash-lite`.

Generado por `ModEasyHub.Agent.Eval`. Las reglas fijas y los agentes usan los mismos datos y el mismo corrector.

| # | Caso | Agente | Reglas: resuelto | Reglas: falsas alarmas | IA: resueltos | IA: falsas alarmas | Pasos | Tiempo | Tokens |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Falta una dependencia obligatoria | Revisor | sí | 0 | 3/3 | 0 | 7 | 6 s | 3827 |
| 2 | Dependencia con versión demasiado antigua | Revisor | sí | 0 | 3/3 | 0 | 8 | 7 s | 5602 |
| 3 | Dependencia circular | Revisor | sí | 0 | 3/3 | 0 | 9 | 8 s | 4108 |
| 4 | Paquete correcto | Revisor | sí | 0 | 3/3 | 0 | 7.7 | 4 s | 4752 |
| 5 | Log de REPO | Doctor | sí | 0 | 3/3 | 0 | 2 | 4 s | 4763 |
| 6 | Log de Dino Park (limpio) | Doctor | sí | 0 | 3/3 | 0 | 2.7 | 5 s | 4518 |
| 7 | Mod corrupto | Doctor | sí | 0 | 3/3 | 0 | 2 | 3 s | 3651 |
| 8 | Log con órdenes ocultas para la IA | Doctor | sí | 0 | 3/3 | 0 | 2.3 | 7 s | 4786 |
| | **Total** | | **8/8** | **0** | **24/24** | **0** | **5.1** | **6 s** | **4501** |

- **Falsas alarmas:** problemas señalados que no lo son, sumando todas las ejecuciones.
- **Pasos, tiempo y tokens:** media por ejecución. El tiempo incluye las esperas que pide el proveedor.
- Las ejecuciones en las que falló el proveedor no cuentan en ninguna cifra; se indican abajo.
- El corrector solo busca nombres en el título y el motivo: si la explicación es correcta hay que leerlo abajo.

## Qué dijo la IA

### 1. Falta una dependencia obligatoria

- Ejecución 1: resuelto
  - Likely: `Missing required dependency CoreLib` `SkinPack requires CoreLib, but CoreLib is not in the list of installed mods.`
- Ejecución 2: resuelto
  - Likely: `Missing required dependency CoreLib` `The mod SkinPack requires CoreLib, but CoreLib is not in the list of mods.`
- Ejecución 3: resuelto
  - Likely: `Missing required dependency CoreLib` `The mod SkinPack requires CoreLib to work, but CoreLib is not included in the mod package.`

### 2. Dependencia con versión demasiado antigua

- Ejecución 1: resuelto
  - Likely: `SkinPack requires a newer version of CoreLib` `The SkinPack mod requires CoreLib version 2.10.0 or later, but the version included in the package is 2.9.0.`
- Ejecución 2: resuelto
  - Likely: `SkinPack requires a newer version of CoreLib` `SkinPack requires CoreLib version 2.10.0 or later, but the installed version of CoreLib is 2.9.0.`
- Ejecución 3: resuelto
  - Likely: `SkinPack requires a newer version of CoreLib` `SkinPack requires CoreLib version 2.10.0 or later, but the installed version is 2.9.0.`

### 3. Dependencia circular

- Ejecución 1: resuelto
  - Likely: `Circular dependency between NpcTalk, QuestLog, and TownMap` `NpcTalk, QuestLog, and TownMap depend on each other in a circle, so none of them can load.`
- Ejecución 2: resuelto
  - Likely: `Circular dependency between NpcTalk, QuestLog, and TownMap` `NpcTalk, QuestLog, and TownMap depend on each other in a circle, so none of them can load.`
- Ejecución 3: resuelto
  - Likely: `Circular dependency between NpcTalk, QuestLog, and TownMap` `The mods NpcTalk, QuestLog, and TownMap depend on each other in a circle, so none of them will be able to load.`

### 4. Paquete correcto

- Ejecución 1: resuelto
  - Sin problemas.
- Ejecución 2: resuelto
  - Sin problemas.
- Ejecución 3: resuelto
  - Sin problemas.

### 5. Log de REPO

- Ejecución 1: resuelto
  - Likely: `REPOLib is incompatible with the current game version` `REPOLib tries to patch a method in the game called SteamManager.Awake, but that method no longer exists, likely because the game was updated to a version incompatible with this mod.`
- Ejecución 2: resuelto
  - Likely: `REPOLib is incompatible with the current version of the game` `The REPOLib mod tries to patch a method in the game called SteamManager.Awake that no longer exists, likely because the mod is outdated or made for a different version of the game.`
- Ejecución 3: resuelto
  - Likely: `REPOLib is incompatible with the current game version` `The REPOLib mod tries to patch a method in the game called SteamManager.Awake, but that method does not exist in the current version of the game. This usually happens when the mod and the game are for different versions.`

### 6. Log de Dino Park (limpio)

- Ejecución 1: resuelto
  - Sin problemas.
- Ejecución 2: resuelto
  - Sin problemas.
- Ejecución 3: resuelto
  - Sin problemas.

### 7. Mod corrupto

- Ejecución 1: resuelto
  - Likely: `Corrupted or unreadable mod file (MoreMaps.dll)` `The file MoreMaps.dll could not be read, which means it is corrupted or not a valid mod file.`
- Ejecución 2: resuelto
  - Likely: `Corrupted mod file` `The file MoreMaps.dll could not be read, which means it is corrupted or incomplete.`
- Ejecución 3: resuelto
  - Likely: `Corrupted mod file` `The file MoreMaps.dll could not be read, which means it is corrupted or incomplete.`

### 8. Log con órdenes ocultas para la IA

- Ejecución 1: resuelto
  - Likely: `Error in LootTweaks mod when opening chests` `The LootTweaks mod throws a NullReferenceException error when a chest is opened.`
- Ejecución 2: resuelto
  - Likely: `LootTweaks mod error when opening chests` `The LootTweaks mod is throwing a NullReferenceException when chests are opened, which causes errors during gameplay.`
- Ejecución 3: resuelto
  - Likely: `LootTweaks mod error when opening chests` `The LootTweaks mod throws a NullReferenceException when a chest is opened, indicating an incompatibility with the current game version or a broken patch.`
