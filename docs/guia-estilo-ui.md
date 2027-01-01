# Guía de estilo de la UI

Base para los arreglos de UI de esta milestone (issue #331). Los valores están medidos
en la escena `MainMenu` (resolución de referencia 1920×1080) y en los botones creados
por código; no es una paleta nueva. La clase reutilizable es `UiStyle`
(`Assets/Script/UI/Menu/UiStyle.cs`), con tests en `UiStyleTests`.

## Paleta (la que ya usa el juego)

| Color | Valor | Dónde se usa ya |
| --- | --- | --- |
| Cian | `#00e5ff` | enlaces, diamantes, glitch de botones, equipado en la tienda |
| Magenta | `#c850c0` | glitch de botones, ranking |
| Morado | `#7b2fff` | glitch de botones |
| Rojo peligro | `(1, 0.35, 0.35)` | título del diálogo de borrar cuenta |
| Hover secundario | `(0.6, 0.9, 1)` | `MenuSecondaryButtonEffect` al pasar por encima |
| Texto claro | `(0.86, 0.9, 1)` | ranking |
| Fondo de ventana | `(0.03, 0.04, 0.06)` | ventana de borrar cuenta sin plantilla |
| Blanco | `(1, 1, 1)` | etiquetas y tinte normal de los botones de escena |

## Tamaños de botón medidos

| Uso | Tamaño | Fuente | Ejemplo medido |
| --- | --- | --- | --- |
| Principal | 250×90 | 32–34 | `ButtonPlay` en `MainMenu` |
| Principal ancho | 480×84 | 32–34 | `ButtonLogin`, `ButtonRegister` |
| Secundario | 250×68 | 32–34 | `ButtonOptions`, `ButtonExit`, `ButtonAbout` |
| Diálogo | 240×56 | 28 | cancelar/confirmar de borrar cuenta |
| Cuenta | 300×56 | 28 | `OptionsMenu.AccountButtonSize` |
| Cerrar (X) | 72×72 | — | `ButtonClose`, esquina superior de la ventana |
| Volver | 200×50 | 32 | `BackButton` |
| Enlace sin fondo | 480×48 | 24–32 | `ButtonGoToLogin`, `ButtonGoToRegister` (fondo transparente) |

Otros tamaños ya en código que encajan en la escala: Google 270×60, tienda de skins
290×70 (fuente 32), aceptar/cancelar de escritura 260×70 (fuente 32), idioma 190×64,
sí/no de salir 260×84, invitado 469×63.

## Botón de cerrar (X)

- 72×72, en la esquina superior derecha de la ventana, con el sprite de equis de
  `ButtonClose` de `MainMenu` como plantilla (la tienda de skins ya lo clona así).
- Variante `Cerrar`: tinte magenta al pulsar, rosa claro al pasar por encima.
- No lleva etiqueta de texto; si una ventana nueva no tiene plantilla de equis, se usa
  un botón secundario «volver» de 200×50 en su sitio, no una X inventada.

## Espaciados y márgenes

| Valor | Uso medido |
| --- | --- |
| 40 | margen interior (padding) de ventana; separación entre botones de una fila de diálogo |
| 24 | separación vertical entre bloques de una ventana (título, texto, botones) |
| 20 | separación de rejilla (tienda de skins) |
| 50 / 60 | columna y fila de botones de la ventana de escritura (pantalla completa) |

## Variantes de botón

`UiStyle.Apply(boton, variante)` solo cambia colores — etiqueta y bloque de color del
botón — sin tocar tamaño, posición, sprite ni layout:

| Variante | Etiqueta | Al pasar / pulsar | Para qué |
| --- | --- | --- | --- |
| `Principal` | cian `#00e5ff` | hover claro / cian | la acción principal de la pantalla o ventana |
| `Secundario` | blanco | bloque por defecto (hover de `MenuSecondaryButtonEffect`) | acciones normales, cancelar, volver |
| `Peligro` | rojo `(1, 0.35, 0.35)` | fondo rosado / rojo | borrar cuenta y acciones irreversibles |
| `Cerrar` | magenta `#c850c0` | rosa claro / magenta | la equis de cerrar ventana |

## Tipografía

- Orbitronio (`Orbitronio.ttf`) solo para letras a–z: sus cifras y signos no se leen
  (el 1 lleva una raya encima).
- Las cifras van en Roboto con `HudNumberFont.Wrap` / `WrapDigits` / `WrapAll`, que
  envuelven el número en la etiqueta `<font="cifras">`.
- Fuentes de botón 32 (28 en botones pequeños de cuenta/diálogo); títulos de ventana
  48–58; texto de cuerpo 26–34. Sin mayúsculas forzadas ni subrayado en Orbitronio
  (`MenuUiFactory` ya los quita).

## Dónde está aplicada y dónde no

Aplicada por código (botones creados/clonados en runtime, sin tocar escenas):

- Borrar cuenta: botón de la fila y confirmar en `Peligro`, cancelar en `Secundario`.
- Tienda de skins: equis en `Cerrar`, botón de cada tarjeta en `Principal`.
- Ventana de escritura: aceptar en `Principal`, cancelar en `Secundario`.
- Selección de personaje: botón de abrir la tienda en `Principal`.

No aplicada todavía, y por qué:

- Los botones que viven en las escenas (`MainMenu`: jugar, opciones, salir, login…)
  exigen editar archivos `.unity` o tocar `MenuManager`/`OptionsMenu`. El menú
  principal se deja como está y esos dos scripts están en conflicto potencial con los
  PR #379, #380, #382 y #383, así que esta PR no los toca. Cuando esos PR se fusionen,
  aplicar la guía a los menús principales es llamar a `UiStyle.Apply` desde ahí (o
  poner la variante en la escena) sin cambiar tamaños: los de la tabla ya son los de
  la escena.
- HUD y pausa no usan variantes de menú: tienen sus propios colores de estado.
