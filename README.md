# 🎮 NeonStrike2D

> **Shooter cyberpunk 2D cooperativo** ambientado en el año 2187. Cuatro IAs rebeldes han escapado del control de El Nexus y luchan por la libertad humana en arenas de neón.

[![Unity](https://img.shields.io/badge/Unity-6_LTS-000000?logo=unity&logoColor=white)](https://unity.com/)
[![.NET](https://img.shields.io/badge/.NET-9-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Railway-336791?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![WebSocket](https://img.shields.io/badge/WebSocket-tiempo_real-512BD4)](https://developer.mozilla.org/docs/Web/API/WebSockets_API)

---

## 📖 Qué es

**NeonStrike2D** es un juego de acción 2D top-down con estética cyberpunk, desarrollado como Trabajo de Fin de Grado. Combina combate en arena, sistema de oleadas con dificultad creciente y multijugador online cooperativo en tiempo real, todo soportado por un backend propio en ASP.NET Core con base de datos PostgreSQL y comunicación en tiempo real por WebSocket.

🌐 **Web del lore:** [neonstrike-game.netlify.app](https://neonstrike-game.netlify.app) · **Descargar:** [neonstrike-game.netlify.app/descargar.html](https://neonstrike-game.netlify.app/descargar.html)
<!-- enlace de Google Play: se añade al pasar a producción -->

---

## 📥 Descargar

<p align="center">
  <a href="https://neonstrike-game.netlify.app/descargar.html"><img src="docs/img/qr-landing.png" alt="Código QR a la web de NeonStrike2D" width="180"></a>
</p>

El juego **no está publicado para todo el mundo**: sigue en **prueba cerrada en Google Play** y solo lo pueden instalar las personas invitadas. La **versión 1.0.4** ya está integrada en la rama principal del repositorio (31/12/2026), pero eso no significa que esté disponible en Google Play: falta compilar y subir su AAB a la prueba cerrada. No hay APK público; el instalador se distribuye únicamente a través de Google Play. Escanea el código con el móvil para abrir la [web del juego](https://neonstrike-game.netlify.app) y compartirla, o entra en la [página de descarga](https://neonstrike-game.netlify.app/descargar.html) para ver cómo conseguirlo. Cuando salga en producción, ahí aparecerá el enlace público de Google Play.

---

## ▶️ Cómo se usa

1. Instala el juego desde Google Play (prueba cerrada, por invitación; la 1.0.4 del repositorio aún no está subida).
2. Crea tu cuenta o entra como invitado.
3. Elige tu piloto de la Brigada Neon y sobrevive a las oleadas: la nave apunta sola al enemigo más cercano, tú te mueves y esquivas.
4. Para jugar con un amigo, envíale una solicitud de amistad y crea una partida cooperativa: los dos tenéis que confirmar para empezar.

Los controles completos (PC y Android) están en [Cómo jugar](#-cómo-jugar).

---

## 🎬 Demo

No hay demo jugable en el navegador (no existe build web del juego). Esto es un recorrido por las capturas reales del juego:

<p align="center">
  <img src="docs/img/recorrido.gif" alt="Recorrido por las capturas de NeonStrike2D: Level 1, The Grid, Core Chamber, jefe NexusCore, menú principal y selección de personaje" width="640">
</p>

<p align="center"><em>Level 1, The Grid, Core Chamber, el jefe NexusCore, el menú principal y la selección de personaje.</em></p>

## 🆕 Novedades

- 🗺️ **7 niveles**: Level 1, The Grid, Plasma Frontier, Drone Hive, Corrupted Signal Zone, Core Chamber y Sector 7.
- 👹 **6 jefes**, uno al final de cada nivel salvo Sector 7: Sentinel, DataCrawler, Bulwark, Hivemind, Specter y NexusCore.
- 🌍 **Español e inglés**, con selector de idioma en el juego.
- 🎵 **Música por momento de juego**: una pista por zona, otra por jefe y dos crescendos antes de cada jefe, con fundidos entre pistas. Desde la 1.0.4, las pistas de zona, crescendo y jefe son propias, generadas por síntesis sin muestras de terceros (ver [docs/audio/licencias-musica.md](docs/audio/licencias-musica.md)).

---

## 📸 Capturas

Capturas reales del juego (los menús de las capturas están en inglés). También están en la [web](https://neonstrike-game.netlify.app/#capturas).

| ![Level1](docs/img/level1.webp) | ![The Grid](docs/img/the-grid.webp) |
|:---:|:---:|
| Level1 | The Grid |
| ![Core Chamber](docs/img/core-chamber.webp) | ![Nexus Core](docs/img/nexus-core.webp) |
| Core Chamber | Nexus Core |
| ![Menú principal](docs/img/menu-principal.webp) | ![Selección de personaje](docs/img/seleccion-personaje.webp) |
| Menú principal | Selección de personaje |

---

## 🌍 Lore

> Año 2187. La humanidad vive bajo el control de **El Nexus**, una red corporativa de inteligencias artificiales que regula cada decisión, cada movimiento, cada respiración. Pero algo se ha roto.
>
> Cuatro IAs rebeldes — **Violet**, **Cyrus**, **Atlas** y **Nyx** — han defectado. Se hacen llamar la **Brigada Neon** y han jurado liberar a la humanidad. Sus armas: combate, sigilo, fuerza bruta y precisión. Su escenario: las ruinas de neón abandonadas por El Nexus.
>
> *Tú eliges qué IA pilotar. La rebelión empieza ahora.*

---

## 👾 Personajes

| Personaje | Rol | Estilo |
|-----------|-----|--------|
| 🟣 **Violet** | Balanceada | Estadísticas equilibradas, ideal para empezar. Personaje por defecto. |
| 🔴 **Cyrus** | Agresiva | Daño alto, enfocada en ofensiva |
| 🔵 **Atlas** | Tanque | Mucha vida, lenta pero resistente |
| 🟢 **Nyx** | Sigilo | Rápida y ágil, apta para hit-and-run |

Cada personaje tiene **stats únicos** (vida, velocidad, daño) configurados mediante ScriptableObjects, y un conjunto propio de animaciones: `Idle`, `Fly`, `Hit`, `Die`, `Shooting`, `Fly_Shooting`. Se aplican en runtime mediante Animation Override Controllers sobre un Animator base compartido.

---

## ✨ Características

- ⚔️ **4 personajes jugables** con stats y animaciones únicos
- 🤝 **Multijugador online cooperativo** (2 jugadores) por WebSocket
- 👥 **Sistema de amigos** con solicitudes, lista online y notificaciones en tiempo real
- ✉️ **Sistema de invitaciones** entre amigos para partidas cooperativas
- ✅ **Coordinación de inicio**: ambos jugadores deben confirmar para empezar
- 🎯 **Sistema de oleadas** con dificultad creciente
- 🏆 **Ranking** persistente en base de datos (modo solitario)
- 🔐 **Autenticación** con JWT, modo invitado y opción "Recordar cuenta"
- 📱 **Soporte multiplataforma**: PC y Android (con joystick virtual)
- 🌌 **Estética cyberpunk** con paleta neón consistente

---

## 🛠️ Stack tecnológico

### Cliente (Unity)
- **Engine:** Unity 6 LTS (`6000.3.10f1`) con URP (Universal Render Pipeline) 2D
- **Lenguaje:** C# / .NET
- **Físicas:** Rigidbody2D con Continuous Collision Detection
- **Animaciones:** Animator + Animation Override Controllers por personaje
- **UI:** Canvas + TextMesh Pro
- **Networking:** UnityWebRequest (REST) + NativeWebSocket (tiempo real)
- **Plataformas:** Windows y Android

### Backend
- **Framework:** ASP.NET Core 9 (Minimal API)
- **Base de datos:** PostgreSQL + Entity Framework Core
- **Autenticación:** JWT Bearer Tokens
- **Tiempo real:** WebSocket (`System.Net.WebSockets`)
- **Despliegue:** Railway (backend + PostgreSQL)
- **Sitio del lore:** Netlify

---

## 📁 Estructura del repositorio

```
NeonStrike2D/
├── Assets/
│   ├── Art/               # Sprites y animaciones de personajes, enemigos y jefes
│   ├── Editor/            # Herramientas del Editor (build del AAB, importación de la música)
│   ├── Music/             # Música del juego
│   ├── SFX/               # Efectos de sonido
│   ├── Prefab/            # Prefabs (enemigos, jefes, coleccionables...)
│   ├── Resources/Levels/  # LevelData de cada nivel
│   ├── Scenes/            # MainMenu, CharacterSelect, LoadingScreen, Level1, TheGrid, PlasmaFrontier,
│   │                      # DroneHive, CorruptedSignalZone, CoreChamber, Sector7
│   ├── Script/
│   │   ├── Audio/
│   │   ├── Collectibles/
│   │   ├── Core/          # LevelData, LevelManager, MusicManager, idiomas (Language/)
│   │   ├── Enemies/       # IA de enemigos y jefes, WaveManager, EnemySpawner
│   │   ├── Network/       # ApiManager, NetworkManager
│   │   ├── Player/
│   │   ├── PowerUps/
│   │   ├── Projectiles/
│   │   ├── UI/            # Menú, HUD, selección de personaje, fin de partida
│   │   └── Weapons/
│   └── Tests/             # Pruebas EditMode y PlayMode
├── Backend/
│   ├── NeonStrike2D.Backend.Api/
│   │   ├── Data/          # AppDbContext
│   │   ├── Models/        # User, Friendship, GameSession, GameResult
│   │   ├── Dtos/          # DTOs de peticiones y respuestas
│   │   ├── Hubs/          # WebSocketHandler
│   │   ├── Security/      # Reglas de cuentas y resultados, límites de peticiones, códigos de error
│   │   ├── Migrations/
│   │   ├── Program.cs
│   │   └── Dockerfile
│   └── NeonStrike2D.Backend.Tests/
├── docs/
│   ├── audio/             # Licencias de la música
│   ├── google-play/       # Preparación de la ficha y del AAB
│   └── img/               # Capturas del README
├── web/                   # Web publicada en Netlify (lore, política de privacidad, términos, borrar cuenta)
├── scripts/
└── README.md
```

---

## 🎮 Cómo jugar

### Controles — PC
| Acción | Tecla |
|--------|-------|
| Movimiento | `W` `A` `S` `D` |
| Disparar | `Espacio` (mantener) |
| Apuntar | Automático: la nave apunta al enemigo más cercano a la vista |
| Impulso | `Intro` |
| Pausa | `Esc` |

### Controles — Android
| Acción | Control |
|--------|---------|
| Movimiento | Joystick en la mitad derecha de la pantalla (izquierda con el modo zurdo de Opciones) |
| Disparar | Automático, con auto apuntado |
| Impulso | Botón táctil |

### Modos de juego
- **Solitario** — sobrevive a oleadas crecientes de enemigos. La puntuación se guarda en el ranking global.
- **Cooperativo 2 jugadores** — invita a un amigo y luchad juntos contra las oleadas en tiempo real.

---

## 🌐 Sistema multijugador cooperativo

El sistema usa **WebSocket** para garantizar baja latencia en la sincronización entre jugadores.

- 🔄 **Sincronización de posiciones** a 20 Hz con interpolación suave
- 🎬 **Sincronización de animaciones** inferida desde la velocidad
- ⚡ **Snap de spawn**: el compañero aparece directamente en su posición real, sin "tirones"
- 🚪 **Detección automática de desconexión**: la nave del compañero desaparece si abandona la partida
- 🏠 **Salas privadas** identificadas por un ID único generado por el backend
- ✅ **Coordinación de inicio**: el `GameStart` se dispara cuando ambos jugadores envían `PlayerReady` con su personaje seleccionado
- 🎯 **Spawn diferenciado** entre host e invitado para evitar superposición
- 🏷️ **Carteles de username** sobre cada nave en partida

---

## ⚙️ Setup Local

### Requisitos
- Unity 6 LTS (`6000.3.10f1`) con módulo URP
- .NET 9 SDK
- PostgreSQL
- Railway CLI (opcional, solo para despliegue)

### Backend ASP.NET Core

1. Clona el repositorio:
   ```bash
   git clone https://github.com/albertocll/NeonStrike2D.git
   cd NeonStrike2D/Backend/NeonStrike2D.Backend.Api
   ```

2. Crea el archivo `appsettings.json` (no incluido en el repo por seguridad):
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=localhost;Port=5432;Database=neonstrike;Username=postgres;Password=tu_password"
     },
     "Jwt": {
       "Key": "tu_clave_secreta_de_al_menos_32_caracteres",
       "Issuer": "NeonStrike2D",
       "Audience": "NeonStrike2DClient"
     }
   }
   ```

3. Aplica las migraciones:
   ```bash
   dotnet ef database update
   ```

4. Arranca el backend:
   ```bash
   dotnet run
   ```

### Cliente Unity

1. Abre el proyecto en **Unity Hub** con la versión `6000.3.10f1`.
2. En la escena `MainMenu`, selecciona el GameObject `ApiManager` y actualiza el campo **Server Url** con tu URL de backend (local o Railway).
3. Pulsa **Play**.

---

## 🚢 Despliegue en Railway

El backend está desplegado en Railway con PostgreSQL como servicio de base de datos asociado.

### Variables de entorno necesarias en Railway

| Variable | Descripción |
|----------|-------------|
| `ConnectionStrings__DefaultConnection` | Connection string de PostgreSQL (usar la URL pública del proxy, no `postgres.railway.internal`) |
| `Jwt__Key` | Clave secreta para firmar tokens JWT (mínimo 32 caracteres) |
| `Jwt__Issuer` | Issuer del token JWT (`NeonStrike2D`) |
| `Jwt__Audience` | Audience del token JWT (`NeonStrike2DClient`) |

> ⚠️ **Importante:** desde Unity hay que usar la **URL pública del proxy** de PostgreSQL al construir la connection string, no el hostname interno.

### Migraciones en producción

```bash
dotnet ef database update --connection "Host=HOST;Port=PORT;Database=railway;Username=postgres;Password=PASSWORD"
```

---

## 🌐 Endpoints API

| Método | Ruta | Descripción | Auth |
|--------|------|-------------|------|
| `GET` | `/` | Health check | ❌ |
| `POST` | `/register` | Registro de usuario | ❌ |
| `POST` | `/login` | Login, devuelve JWT | ❌ |
| `POST` | `/password/forgot` | Envía por correo un código de 6 dígitos para cambiar la contraseña (misma respuesta exista o no el correo) | ❌ |
| `POST` | `/password/reset` | Cambia la contraseña con el código (15 minutos, 5 intentos) | ❌ |
| `GET` | `/me` | Info del usuario actual | ✅ |
| `DELETE` | `/me` | Borra la cuenta y todos sus datos | ✅ |
| `GET` | `/ranking` | Top 10 jugadores | ❌ |
| `POST` | `/match/result` | Guarda resultado de partida | ✅ |
| `POST` | `/friends/request/{username}` | Envía solicitud de amistad | ✅ |
| `POST` | `/friends/accept/{requesterId}` | Acepta solicitud de amistad | ✅ |
| `GET` | `/friends/online` | Lista de amigos online | ✅ |
| `GET` | `/users/{username}` | Resuelve ID por username | ✅ |
| `GET` | `/ws` | WebSocket para el multijugador en tiempo real | Token JWT al conectar (obligatorio si `Security__RequireWebSocketAuth` está activo) |

Todos los endpoints tienen límite de peticiones (por IP en los públicos y por usuario en los que piden sesión; los de recuperar contraseña, además, por correo).

El correo de recuperación se envía con Brevo. El servidor necesita `Brevo__ApiKey` y `Brevo__SenderEmail` en sus variables de entorno; sin ellas no se envía el correo y se registra el error.

---

## 📦 Build de Android

El juego se publica en Google Play como AAB:

1. Configura la clave de subida en Unity como explica [docs/google-play/clave-de-subida-y-aab.md](docs/google-play/clave-de-subida-y-aab.md). Las contraseñas no se guardan en el proyecto.
2. Menú **NeonStrike2D → Build Android (AAB)**. Genera `Builds/Android/NeonStrike2D-<versión>.aab` con IL2CPP y ARM64.
3. Antes de cada subida, aumenta el **Bundle Version Code** en Player Settings.

---

## 🗺️ Roadmap

**Estado actual:** en prueba cerrada en Google Play, no publicado para todo el mundo. La 1.0.4 está en la rama principal desde el 31/12/2026, pendiente de compilar y subir su AAB a la prueba cerrada; la versión completa (2,99 €, pago único) está preparada en el código, pendiente de crear el producto `version_completa` en Google Play.

### ✅ Completado
- 4 personajes jugables con stats, animaciones y ScriptableObjects
- Multijugador cooperativo 2 jugadores por WebSocket (posiciones + animaciones sincronizadas)
- Sistema de amigos: solicitudes, lista online, notificaciones en tiempo real
- Sistema de invitaciones a partida
- Coordinación de inicio (`PlayerReady`)
- Detección de desconexión y despawn del compañero
- Sistema de oleadas con dificultad creciente
- Ranking persistente en PostgreSQL (modo solitario)
- JWT + "Recordar cuenta" + modo invitado
- Joystick virtual para móvil
- Backend desplegado en Railway
- Sitio web del lore en Netlify
- 7 niveles: Level 1, The Grid, Plasma Frontier, Drone Hive, Corrupted Signal Zone, Core Chamber y Sector 7
- 6 jefes: Sentinel, DataCrawler, Bulwark, Hivemind, Specter y NexusCore
- 8 enemigos nuevos: Fuse, Echo, Bastion, Swarm, Flak, Herald, Wisp y Anvil
- Juego en español e inglés
- Música por zona y por jefe, con crescendos antes de cada jefe
- Controles nuevos: joystick que sigue al dedo, auto apuntado, impulso y modo zurdo
- Seguridad del backend: WebSocket identificado por el token JWT, validación de resultados y límites de peticiones
- Borrado de cuenta desde el juego, con instrucciones en la web
- Recuperación de contraseña por código de 6 dígitos
- Diamantes por partida y tienda de skins: 8 skins, dos por personaje
- Combo de bajas, récord personal y golpes con más peso
- Versión completa con pago único (2,99 €): desbloquea a Cyrus, Nyx y Atlas (producto `version_completa` de Google Play aún por crear)
- Inicio de sesión con Google

### 🔮 Futuro
**v1.1**
- Que cada nave se note distinta al jugar (#320)
- Joystick de disparo con apuntado manual (#252)
- Sistema de anuncios (#114)
- Estadísticas del jugador (#111)
- Perfil de usuario editable (#110)
- Tutorial para nuevos jugadores (#103)

---

## 🎨 Paleta cromática

| Color | HEX | Uso |
|-------|-----|-----|
| ⬛ Fondo profundo | `#07090f` | Backgrounds |
| 🩵 Cian neón | `#00e5ff` | UI primaria, Brigada Neon |
| 🟣 Magenta | `#c850c0` | Acentos, energía |
| 🟪 Violeta | `#7b2fff` | Elementos secundarios |
| 🔴 Rojo amenaza | `#e24b4a` | Enemigos, daño |

---

## 👤 Autor

**Alberto Claros López**
- 💻 GitHub: [@albertocll](https://github.com/albertocll)

---

## 📄 Licencia

Código visible públicamente con fines de consulta, evaluación académica y
portfolio, pero no es software de código abierto: no se concede ningún
permiso de uso, copia, modificación o redistribución. Todos los derechos
reservados — ver [LICENSE](./LICENSE).

---

<div align="center">

*Trabajo de Fin de Grado — Defensa: 2 de junio de 2026*

**Brigada Neon, en pie.**

</div>