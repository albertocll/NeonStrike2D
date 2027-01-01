# Decisiones — NeonStrike2D

Registro de decisiones del proyecto. Cada decisión indica qué se decidió, por qué y cuándo, para que no se reabra sin motivo.

## 2026-12-09 — Licencia: «Todos los derechos reservados» (NO MIT)

**Decisión:** el proyecto mantiene su licencia actual, «Todos los derechos reservados» (ver [LICENSE](../LICENSE)). No se adopta la licencia MIT.

**Motivo:** es una decisión deliberada de Alberto. El código es visible públicamente solo con fines de consulta, evaluación académica (Trabajo de Fin de Grado) y portfolio; no se concede ningún permiso de uso, copia, modificación o redistribución. El supervisor pedía uniformar con MIT como en los otros proyectos, pero en este caso Alberto decidió expresamente lo contrario y esa decisión prevalece sobre la uniformidad entre proyectos.

**Consecuencia:** el README lo dice así («no es software de código abierto») y la web lo recoge en el pie («© 2026 NeonStrike2D — Todos los derechos reservados»).

## 2026-12-09 — Netlify: NO redirigir

**Decisión:** la web de Netlify (neonstrike-game.netlify.app) no redirige a ningún otro sitio. La política de privacidad, los términos de uso y la página de eliminar cuenta siguen publicadas en Netlify, y Google Play remite a ellas.

**Motivo:** Google Play exige que esos documentos estén en una URL pública y estable; redirigir la web rompería esos enlaces y obligaría a actualizar la ficha de Play. La web del lore y los documentos legales viven juntos en el mismo sitio por diseño, no por accidente.

## 2026-12-09 — Descarga y QR: el QR lleva a la landing, no al APK

**Decisión:** el código QR (`docs/img/qr-landing.png` y `web/assets/qr-landing.png`) apunta a la landing, https://neonstrike-game.netlify.app. La página `/descargar` explica cómo conseguir el juego y NO publica el APK.

**Motivo:** no hay build web del juego y no conviene publicar el APK fuera de Google Play (se perdería el control de versiones, las actualizaciones y la prueba cerrada). El juego está en prueba cerrada en Google Play: el acceso es por invitación y el enlace público de Play se añadirá cuando pase a producción. El QR a la landing sirve para compartir el juego (carteles, portfolio, boca a boca) sin distribuir un instalador descontrolado.

**Consecuencia:** cuando el juego salga de la prueba cerrada, la página `/descargar` deberá añadir el enlace público de Google Play y el QR seguirá valiendo, porque seguirá apuntando a la landing.

## 2026-12-09 — Capturas y GIF: se reutilizan las capturas reales que ya hay

**Decisión:** las capturas del README y de la landing son las 6 reales que ya existían en `docs/img/` y `web/assets/capturas/` (Level 1, The Grid, Core Chamber, NexusCore, menú principal y selección de personaje). El GIF (`docs/img/recorrido.gif`, `web/assets/recorrido.gif`) es un pase de esas mismas 6 capturas reales, no una grabación de partida.

**Motivo:** no se puede grabar gameplay nuevo sin el móvil de Alberto, y no se inventan capturas. El GIF se etiqueta como recorrido por las capturas, nunca como vídeo de juego.

**Pendiente:** grabar un GIF o vídeo de gameplay real desde el móvil cuando Alberto pueda, y sustituir el pase de capturas por él.

## 2026-12-09 — README al estilo HotGuyLoading

**Decisión:** el README sigue la estructura modelo de HotGuyLoading: Qué es / Descargar / Cómo se usa / Capturas / Demo, con enlaces a la web y a la página de descarga.

**Motivo:** es el formato que Alberto ya aprobó para sus proyectos: primero qué es y cómo se consigue, luego cómo se usa y qué se ve, sin enterrar lo importante bajo el stack técnico.

## 2026-12-09 — Alcance de este bloque: solo web y docs

**Decisión:** este bloque toca únicamente `README.md`, `web/` y `docs/`. No se toca código del juego, ni la licencia, ni la configuración de Netlify, ni ningún despliegue.

**Motivo:** los puntos de la v1.0.3 (generar el AAB, música por zona, jefes/crescendos con licencias, recuperación de contraseña por código de 6 dígitos y los 8 issues abiertos de UI) son trabajo de desarrollo y quedan fuera. Actualización 01/01/2027: la 1.0.4 ya está en la rama principal, pero el juego sigue en prueba cerrada y no publicado para todo el mundo; falta subir su AAB a la prueba y crear el producto `version_completa` (2,99 €) en Google Play. La PR de este bloque no se fusiona hasta que Alberto la revise y pruebe el juego, como marca la regla del repo.
