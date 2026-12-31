# Clave de subida y generación del AAB

Pasos para firmar y generar el paquete que se sube a Google Play. La clave la crea Alberto en
su equipo; **ni la clave ni sus contraseñas entran nunca en el repo** (`.gitignore` ya ignora
`*.keystore` y `*.jks`, pero la clave se guarda además fuera de la carpeta del proyecto).

Google Play usa *Firma de aplicaciones de Play*: Google guarda la clave con la que se firma la
app final y nosotros solo tenemos la **clave de subida**. Si la clave de subida se pierde,
Google permite cambiarla desde la Play Console. Aun así, conviene no perderla.

## 1. Crear la clave de subida (una sola vez)

En PowerShell, con el `keytool` que trae Unity:

```powershell
New-Item -ItemType Directory -Force "$env:USERPROFILE\ClavesAndroid"

& "C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" `
  -genkeypair -v `
  -keystore "$env:USERPROFILE\ClavesAndroid\neonstrike2d-subida.keystore" `
  -storetype PKCS12 `
  -alias subida `
  -keyalg RSA -keysize 2048 `
  -validity 10000
```

- Pide una contraseña (la del almacén) y después tu nombre, organización, ciudad, provincia y
  país (`ES`). Con `PKCS12` la contraseña de la clave es la misma que la del almacén.
- La clave queda en `C:\Users\<usuario>\ClavesAndroid\neonstrike2d-subida.keystore`, fuera del
  proyecto.
- Haz una copia de ese archivo en otro sitio seguro (un USB o una nube cifrada) y guarda la
  contraseña en un gestor de contraseñas.

## 2. Generar la versión firmada

1. En `ProjectSettings`, **Version** y **Bundle Version Code** tienen que ser nuevos en cada subida.
   La 1.0.4 lleva el código 5.
2. Con la plataforma en Android, abre el menú **NeonStrike2D → Build Android (AAB)**.
3. La ventana busca sola la clave en `ClavesAndroid`. Si no la encuentra, pulsa **Buscar la clave**.
4. Escribe la contraseña y pulsa **Generar versión firmada**. La contraseña se usa para esa build y se
   borra: no se guarda en el proyecto. Los ajustes de firma vuelven a como estaban.
5. Al terminar se abre la carpeta con `Builds/Android/NeonStrike2D-<versión>.aab`.

El menú pone IL2CPP, solo ARM64 y formato App Bundle, y mete todas las escenas activas.

## 3. Subirla

1. Play Console → **Prueba cerrada** → **Crear versión**, y sube el `.aab`. Las notas están en
   [novedades-1.0.4.md](novedades-1.0.4.md).
2. Crea el producto `version_completa` a 2,99 €
   ([datos](publico-objetivo-anuncios-y-compras.md#compras-y-precio)). La consola lo deja crear cuando
   ya hay una versión con cobros subida.
3. Haz una compra de prueba en un móvil y una partida cooperativa.
4. Si todo va bien, pasa la misma versión a producción.
