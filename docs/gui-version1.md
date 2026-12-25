# GUI: alcance de la versión 1

Fecha: 2026-11-18 (sesión 2)
Estado: alcance acordado y **aprobado por el desarrollador** (2026-11-23). Plan: `gui-implementation1.md`. Nada implementado.

> Convención: **[Decidido]** lo dijo o confirmó el desarrollador. **[Propuesta]** lo propuso Claude y el desarrollador la aceptó durante la sesión de brainstorming. **[Criterio de Claude]** es un detalle menor que se ha resuelto por defecto y conviene revisar.

Documento hermano: `core-version1.md`. Contexto general: `idea_inicial.md`.

## Intención

La versión 1 no cumple todavía la funcionalidad de la aplicación (actualizar mods). Es una versión inicial: se abre la app, se pulsa "Add game", se elige un `.exe` y el juego aparece en la pantalla principal, y sigue ahí al cerrar y volver a abrir la app.

## Pantalla única

**[Decidido]** Una sola pantalla en la v1. Sin segunda pantalla de detalle por juego.

- **[Decidido]** Título "My games" y un botón "+ Add game".
- **[Decidido]** Los juegos se muestran como **tarjetas en cuadrícula** (se eligió la maqueta B frente a una lista de filas).
- **[Decidido]** Cada tarjeta tiene su opción de quitar.
- **[Propuesta]** Cada tarjeta muestra un icono genérico, igual para todos los juegos. Extraer el icono real del `.exe` queda para más adelante.
- **[Propuesta]** La ruta del `.exe` no aparece en la tarjeta, pero sí al pasar el ratón por encima.
- **[Decidido]** Estado vacío (sin juegos): mensaje "No games added yet." y, en el centro de la pantalla, **solo** el botón "+ Add game" (sin el de la cabecera; decisión de la sesión 3).
- **[Decidido]** Un juego cuyo `.exe` ya no existe sigue apareciendo, marcado como **"Not found"**. **Decoración decidida (T7):** icono y nombre atenuados al 50 % y texto "Not found" en rojo suave; el botón "Remove" queda normal.

## Comportamiento

- **Añadir juego** (**[Decidido]**): se abre el selector de archivos, que solo acepta `.exe` en Windows y en Linux. El juego se añade con el nombre deducido del archivo. No se pide nombre ni enlace.
- **Duplicados** (**[Decidido]**): si el `.exe` ya está en la lista, no se añade y se avisa de que ya está añadido.
- **Quitar** (**[Decidido]**): al pulsarlo se pide confirmación ("Remove this game from the list?"). El mensaje deja claro que solo se quita de la lista y que no se borra nada del juego.
- **Persistencia** (**[Decidido]**): lo que aparece viene de la lista que guarda `core` entre ejecuciones.
- **Archivo de configuración corrupto**: el GUI muestra el aviso que le indique `core` (ver `core-version1.md`).
- **Archivo de configuración ilegible** (existe pero no se puede leer; **[Decidido]**, sesión 3): se muestra un mensaje de carga fallida con un botón "Reload" que reintenta la carga. Mientras dure, "+ Add game" y "Remove" no se pueden usar, para no sobrescribir el archivo real. `core` también lo rechaza por sí mismo. Si al recargar el archivo resulta estar corrupto, se muestra el aviso de la copia de seguridad.
- **Todos los textos de la app están en inglés** (**[Decidido]**) y la interfaz queda **preparada para traducirse** más adelante: ningún texto fijo suelto en el código de las pantallas.

## Fuera de la v1
- Segunda pantalla o detalle de juego, editar el nombre, lanzar el juego, actualizar mods, iconos reales de los juegos.
- Nada de IA.

## Anti-objetivos de esta versión
- Que el usuario crea que "quitar" borra el juego del disco.
- Que un fallo al añadir (archivo no válido, duplicado) deje la ventana sin explicación.
- Que la lógica de negocio acabe dentro de la interfaz en vez de en `core`.

## Restricciones
- **[Decidido]** Avalonia UI en `src/gui`, separada de `core` (se descartaron WPF, Uno Platform y MAUI).
- Windows primero y Linux como alcance adicional. Mac queda fuera.
- La interfaz no contiene lógica de negocio: valida y guarda siempre a través de `core`.
- Requisito previo: SDK de .NET 10 (ya instalado en la máquina de desarrollo, versión 10.0.113).

## Enfoques considerados

Cómo organizar el `gui`:

- **A. Biblioteca de clases `core` y `gui` con patrón MVVM (elegida).**
  - La vista solo dibuja. Un componente aparte (ViewModel) tiene la lógica de la pantalla y llama a `core`.
  - La lógica de la pantalla se puede probar sin abrir ventanas.
  - Es el patrón habitual en Avalonia.
  - Cuesta algo más de estructura para una sola pantalla.
- **B. Lógica en la propia ventana (code-behind).**
  - Menos archivos y más rápido para esta pantalla.
  - La lógica queda mezclada con el dibujo y es más difícil de probar. Habría que reescribirlo al añadir pantallas.

**[Decidido]** Se elige A: la v1 es pequeña, pero el proyecto va a crecer (actualizar mods, lanzar el juego) y migrar de B a A después sale más caro.

## Tests
- Lógica del ViewModel (sin ventanas): al añadir un juego válido aparece en la lista, un duplicado muestra el aviso, quitar con confirmación lo elimina, quitar sin confirmar no hace nada, un juego "no encontrado" se marca como tal, el estado vacío se activa cuando no hay juegos, con la carga fallida se muestra "Reload" y se bloquean añadir y quitar, y recargar con éxito lo desbloquea.
- Las pruebas de la vista (ventanas reales) quedan fuera de la v1. **[Criterio de Claude]**

## Lo que queda para quien construya
- Estructura exacta de vistas, ViewModels y recursos de textos.
- Mecanismo concreto de localización de textos (por ejemplo, archivos de recursos).
- Medidas, colores y diseño visual: no están decididos, solo la estructura de la pantalla.
- Cómo se abre el selector de archivos de forma que sea comprobable en los tests del ViewModel. **[Criterio de Claude]**
