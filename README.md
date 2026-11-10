# El truco de Zelda nació de un cheat de los desarrolladores

> El Ascenso de Tears of the Kingdom empezó como una herramienta de depuración para subir rápido por las cuevas.

![Demo](Docs/demo.gif)

## Qué muestra este proyecto
Recreación del Ascenso: el personaje atraviesa el techo que tiene encima y aparece sobre él. Se compara con un
noclip de depuración "a lo bruto" (desactivar colisiones) para enseñar qué validaciones necesita la versión jugable:
grosor del techo, sitio libre arriba y casos en los que no se puede subir.

## Cómo probarlo
1. Clona el repositorio.
2. Ábrelo con Unity 6000.6.4f1.
3. Abre la escena `Assets/_Project/Scenes/00_Dungeon` y pulsa Play.

## Controles
- **WASD / flechas**: moverse. **Mayús**: correr. **Espacio**: saltar.
- **Ratón**: girar la cámara. **Esc**: soltar el cursor. **Clic**: volver a capturarlo.
- **E**: Ascenso (o noclip, según el modo). **N**: cambiar de modo.
- **C**: vista de corte. **R**: volver al punto de inicio.
- **1-4**: capas de gizmos (haz, grosor, cápsula fantasma, veredicto). **G**: todas a la vez.

## Estructura
- `Assets/_Project/Scripts` — código del sistema
- `Assets/_Project/Scenes` — escenas de demostración
- `Docs` — imágenes y GIFs del README

## Licencia
MIT — consulta [LICENSE](LICENSE).
