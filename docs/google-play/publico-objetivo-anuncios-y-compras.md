# Público objetivo, anuncios y compras

Respuestas para los apartados de **Contenido de la aplicación** de la Play Console que no son ni
la clasificación ni la seguridad de los datos.

## Público objetivo y contenido

| Pregunta | Respuesta |
|---|---|
| Franjas de edad del público objetivo | **13-15, 16-17 y 18 o más**. No marcar ninguna franja de menores de 13 |
| ¿La aplicación podría atraer de forma no intencionada a niños? | **No**: estilo neón de ciencia ficción, sin personajes infantiles, con cuentas y juego online |
| ¿Forma parte del programa Familias? | **No** |

Por qué estas franjas:

- La política de privacidad y los términos fijan **14 años** para crear cuenta, o menos con
  permiso de padres o tutores. Marcar 13-15 es coherente con eso.
- Si se marca cualquier franja de menores de 13, Google aplica la política de Familias:
  revisión adicional, requisitos de anuncios y de datos más estrictos, y la cuenta con email
  dejaría de valer tal como está.
- Es una recomendación: si Alberto prefiere un público más adulto, basta con marcar solo
  16-17 y 18 o más. En ese caso conviene subir también la edad mínima de la política y de los
  términos a 16.

## Anuncios

| Pregunta | Respuesta |
|---|---|
| ¿Tu aplicación contiene anuncios? | **No, mi aplicación no contiene anuncios** |

No hay ningún SDK de anuncios en `Packages/manifest.json` (tampoco Unity Ads) y los servicios
de Unity están apagados.

## Compras y precio

| Apartado | Respuesta |
|---|---|
| Precio de la aplicación | **Gratuita** (en Google Play, una app gratuita no puede pasar después a ser de pago) |
| Compras en la aplicación | **Sí**: una compra única, `version_completa`, a 2,99 € (#342), con Unity IAP y Google Play Billing |
| Pagos fuera de Google Play | **No** |

Producto que hay que crear en la Play Console, en Monetizar → Productos → Productos de compra única:

- ID: `version_completa` (tiene que ser exactamente ese y no se puede cambiar después).
- Precio: 2,99 €.
- Nombre: «Versión completa» / «Full version».
- Descripción: «Desbloquea a Cyrus, Atlas y Nyx para siempre.» / «Unlocks Cyrus, Atlas and Nyx forever.»
- Hace falta un perfil de pagos de comerciante, y haber subido una versión con la librería de cobro.
- Para probar sin pagar, añadir las cuentas en Configuración → Prueba de licencias.

Lo dicen también la descripción larga de `docs/ficha-google-play.md`, los términos de uso, la
política de privacidad y la clasificación de contenido. Si cambia lo que se vende, hay que tocar
todos esos sitios.

## Otros apartados que pide la consola

| Apartado | Respuesta |
|---|---|
| Aplicación de noticias | No |
| Aplicación de rastreo de contactos o estado de salud (COVID-19) | No |
| Aplicación gubernamental | No |
| Funciones financieras | No |
| Salud | No |
| Acceso a la aplicación | Todo se puede probar como invitado; si Google lo pide, darle una cuenta de prueba |
