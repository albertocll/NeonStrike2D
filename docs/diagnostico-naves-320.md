# Diagnóstico de naves (#320): hoy las cuatro juegan igual

> **Solo diagnóstico y propuesta, sin tocar valores de juego.** La issue #320 pide que Alberto apruebe los números antes de implementar nada. Este documento deja la tabla real, lo que enseñan las barras de selección y una propuesta antes/después pendiente de su aprobación. No se ha cambiado ningún valor, prefab, escena ni barra.

## Resumen

El tester de la prueba cerrada tenía razón, y no era por jugar poco: **en partida, las cuatro naves tienen exactamente la misma vida, velocidad, daño, cadencia, alcance y tipo de disparo**. Lo único que cambia hoy es lo visual (sprite, animación, sprite de la bala y color de la estela del dash) y el tamaño del collider, porque cada prefab variante tiene su polígono y su escala. Las barras de la selección de personaje, en cambio, enseñan diferencias grandes que no existen.

Hay además una trampa para quien intente arreglarlo tocando solo los ScriptableObjects: el campo `damage` de `CharacterData` **no llega a las balas** (ver «La trampa del daño»).

## Estadísticas reales hoy

Fuentes: `Assets/Script/Core/Data/{Violet,Cyrus,Atlas,Nyx}Data.asset`, `Assets/Prefab/Characters/PlayerBase.prefab` y sus variantes, `Assets/Prefab/Projectiles/BulletPlayer.prefab`, `WeaponController.cs`, `PlayerController.cs`, `PlayerSpawner.cs` y `Bullet.cs`.

| Estadística | Violet | Cyrus | Atlas | Nyx | De dónde sale |
|---|---:|---:|---:|---:|---|
| Vida máxima | 100 | 100 | 100 | 100 | `maxHealth` del `CharacterData`; `PlayerSpawner` lo pasa a `PlayerHealth.Init` |
| Velocidad | 8 u/s | 8 u/s | 8 u/s | 8 u/s | `speed` del `CharacterData`; `PlayerSpawner` lo pasa a `PlayerController.Init` |
| Daño por bala | 25 | 25 | 25 | 25 | `damage: 25` del prefab `BulletPlayer`, común a las cuatro |
| Cadencia | 5 balas/s | 5 balas/s | 5 balas/s | 5 balas/s | `fireRate: 5` de `WeaponController` en `PlayerBase`; ninguna variante lo sobrescribe |
| DPS teórico | 125 | 125 | 125 | 125 | 25 × 5, si impactan todas las balas |
| Tipo de disparo | Simple, autoapuntado | Simple, autoapuntado | Simple, autoapuntado | Simple, autoapuntado | `WeaponController` dispara al objetivo de `PlayerAutoOrientation2D`; sin objetivo válido no dispara |
| Velocidad de bala | 14 u/s | 14 u/s | 14 u/s | 14 u/s | `speed: 14` de `BulletPlayer` |
| Alcance teórico | 16,8 u | 16,8 u | 16,8 u | 16,8 u | 14 u/s × `lifeTime: 1.2` s; una pared (`Wall_*`) corta la bala antes |
| Radio de detección | 20 u | 20 u | 20 u | 20 u | `detectionRadius: 20` de `PlayerAutoOrientation2D` en `PlayerBase` |
| Dash | 24 u/s, 0,2 s, recarga 3 s | Igual | Igual | Igual | `PlayerBase.prefab`; ninguna variante lo sobrescribe |
| Escala de la nave | 1 | 0,5 | 0,8 | 0,8 | `scale` del `CharacterData` (Violet no trae el campo en su asset y queda el `Vector3.one` por defecto de `CharacterData.cs`); `PlayerSpawner` la aplica al instanciar |
| Collider (caja envolvente, ya con la escala) | 1,45 × 0,95 u | 1,32 × 1,18 u | 2,21 × 0,79 u | 1,87 × 0,50 u | `PolygonCollider2D` de `PlayerBase` y de cada variante (8 puntos efectivos en las cuatro), multiplicado por la escala |
| Rasgo propio | Ninguno | Ninguno | Ninguno | Ninguno | No hay código por nave: ni láser que atraviese, ni escudo inicial, ni cadencia extra |

Matices que sí existen hoy, aunque no se noten como «estilo de juego»:

- **Collider**: es la única diferencia mecánica. Atlas es la más ancha (2,21 u) y Nyx la más fina en vertical (0,50 u), así que Atlas recibe impactos que a Nyx le pasan de largo en algunos ángulos. Pero como la nave rota hacia donde se mueve, la ventaja depende de la dirección, y nadie la percibe como identidad de nave.
- **Visual**: sprite, animaciones, sprite de bala (`bulletSprite`, con `bulletScale: 1` en las cuatro) y color de estela del dash por nombre en `PlayerController.GetTrailColorForCharacter`.
- **Subtítulos de rol** en la tarjeta: Violet «balanced ai drone», Cyrus «assault ai drone», Atlas «armored ai drone» y Nyx «stealth ai drone» (`CharacterSelect.unity`). Prometen roles que los números no cumplen.

### La trampa del daño

`CharacterData.damage` vale 1 en las cuatro y `PlayerSpawner` lo pasa a `PlayerController.Init(speed, damage, characterName)`, pero `PlayerController` solo lo guarda en un campo privado que **nadie lee**. El daño real lo pone el prefab de la bala (`BulletPlayer.damage = 25`) y `WeaponController` solo lo modifica con el power-up de arma pesada (`heavyWeaponDamageBonus`). Cambiar `damage` en los assets, sin tocar código, no cambiaría nada en partida. Tampoco hay campo de cadencia, alcance ni rasgo en `CharacterData`: hoy solo lleva nombre, velocidad, vida, daño (sin uso), animador, prefab, escala y sprite/escala de bala.

## Cuánto se nota en las oleadas 1-3

Con los valores de la escena `Level1` y de `Level1Data` (`enemyHealthMultiplier: 1`, sin tope de enemigos):

- Oleada 1: 3 enemigos. Oleada 2: 4. Oleada 3: 5 (`baseEnemiesPerWave: 3`, `enemiesAddedPerWave: 1` en el `WaveManager` de la escena).
- Oleadas 1-2: solo enemigos básicos, Warden (75 de vida) o Fuse (1 de vida), a partes iguales al azar. Desde la oleada 3, un 30 % de probabilidad por enemigo de que salga un Striker (2 de vida) en vez de un básico (`advancedEnemyFromWave: 3`, `advancedEnemyChance: 0.3` en el `EnemySpawner` de la escena).

Con daño 25 y cadencia 5/s, **idénticos en las cuatro naves**:

| Enemigo | Vida | Balas para matarlo | Tiempo del primer al último impacto* |
|---|---:|---:|---:|
| Fuse | 1 | 1 | 0 s |
| Striker | 2 | 1 | 0 s |
| Warden | 75 | 3 | 0,40 s |

\* Sin contar el viaje de la bala ni el autoapuntado: es el mínimo teórico si todo impacta. El DPS sostenido es 125 en las cuatro.

En defensa pasa lo mismo: con 100 de vida, todas aguantan lo mismo ante el disparo del Warden (15 de daño por bala), la explosión del Fuse (20) o el contacto del Striker (1). **Conclusión: en los primeros minutos no hay diferencia de juego que notar, salvo el tamaño del collider.** El feedback del tester es el comportamiento correcto del juego actual.

## Las barras de selección no coinciden con los valores reales

Las cuatro tarjetas (`InfoPanel_Violet/Cyrus/Atlas/Nyx` en `CharacterSelect.unity`) tienen filas `attack`, `defense`, `fire rate` y `speed`, instancias del prefab `StatAttack`. El relleno (`Bar_Fill`, ancho 202 sobre un fondo de 220) se escala en X en la propia escena; esa escala es la fracción de barra que se ve. Violet no sobrescribe la escala en tres filas y queda la del prefab, 0,5.

| Barra | Violet | Cyrus | Atlas | Nyx | Valor real (las cuatro) |
|---|---:|---:|---:|---:|---|
| attack | 0,50 | 0,80 | 0,60 | 0,50 | Daño 25, DPS 125: empate |
| defense | 0,50 | 0,40 | 0,80 | 0,40 | Vida 100: empate |
| fire rate | 0,50 | 0,70 | 0,40 | 0,60 | 5 balas/s: empate |
| speed | 0,50 | 0,60 | 0,40 | 0,80 | 8 u/s: empate |

Discrepancias exactas, barra a barra:

- **Cyrus** parece la de más ataque (0,80) y buena cadencia (0,70), pero pega y dispara igual que Violet (0,50/0,50).
- **Atlas** parece la más resistente (0,80) y la más lenta (0,40); en realidad tiene la misma vida y velocidad que las demás. Su única desventaja real es el collider más ancho, que la barra no enseña.
- **Nyx** parece la más rápida (0,80) y frágil (0,40); ni corre más ni aguanta menos. Su collider fino sí es una ventaja real que la barra no enseña.
- **Violet** está a 0,50 en todo, que como «equilibrada» es coherente, pero las demás deberían estar también a 0,50 si la barra midiera los valores de hoy.

Las barras describen la intención de diseño (la misma que los subtítulos de rol), no el juego. Hasta que se aprueben números nuevos, cualquier arreglo de barras es o dejarlas como promesa o igualarlas todas; este documento no las toca porque la decisión va con la propuesta siguiente.

## Propuesta antes/después (pendiente de aprobación de Alberto)

Idea: que se note en los primeros minutos sin que ninguna nave limpie las oleadas 1-3 claramente más fácil. Para eso el DPS se mantiene cerca del actual (120-140 frente a 125) y lo que cambia de verdad es **cómo** se reparte: cadencia contra daño por bala, vida contra velocidad. Los umbrales importan: contra el Warden de 75, pasar de 25 a 40 de daño baja de 3 a 2 balas; bajar a 20 sube a 4 balas, compensado con más cadencia.

| Estadística | Hoy (las cuatro) | Violet (equilibrada) | Cyrus (asalto) | Atlas (blindada) | Nyx (precisión) |
|---|---:|---:|---:|---:|---:|
| Vida | 100 | 100 | 80 | 150 | 75 |
| Velocidad | 8 | 8 | 8,8 | 6,4 | 9,6 |
| Daño por bala | 25 | 25 | 20 | 35 | 40 |
| Cadencia (balas/s) | 5 | 5 | 7 | 3,5 | 3 |
| DPS teórico | 125 | 125 | 140 | 122,5 | 120 |
| Balas contra un Warden (75) | 3 | 3 | 4 | 3 | 2 |
| Tiempo primer→último impacto vs Warden | 0,40 s | 0,40 s | 0,43 s | 0,57 s | 0,33 s |
| Alcance teórico | 16,8 u | 16,8 u | 16,8 u | 16,8 u | 21,6 u (bala a 18 u/s; el radio de detección de 20 u pasa a ser el límite) |
| Collider | El de cada variante | Sin cambio | Sin cambio | Sin cambio | Sin cambio |
| Rasgo | Ninguno | Ninguno (es la referencia) | Cadencia alta ya es su rasgo | Escudo inicial de 30 que no se regenera, además de la vida | La bala atraviesa enemigos (sin destruirse al primer impacto) |

Qué se notaría en la primera partida: Cyrus dispara «a chorro» y se mueve algo más rápido, pero aguanta una explosión de Fuse menos que Violet; Atlas tarda más en limpiar y en cruzar la arena, pero sobrevive errores que matan a Nyx; Nyx mata al Warden de dos impactos y es la más rápida, pero con 75 de vida dos explosiones de Fuse y un disparo de Warden la dejan a 20.

### Barras propuestas, derivadas de los valores

Si se aprueba la propuesta, las barras deberían calcularse desde los valores reales con referencias fijas, no ponerse a mano: `attack = DPS / 150`, `defense = vida / 160`, `fire rate = cadencia / 7`, `speed = velocidad / 10`. Quedarían así (redondeadas a dos decimales):

| Barra | Violet | Cyrus | Atlas | Nyx |
|---|---:|---:|---:|---:|
| attack | 0,83 | 0,93 | 0,82 | 0,80 |
| defense | 0,63 | 0,50 | 0,94 | 0,47 |
| fire rate | 0,71 | 1,00 | 0,50 | 0,43 |
| speed | 0,80 | 0,88 | 0,64 | 0,96 |

El ataque sale parecido en las cuatro a propósito: es la verdad si el DPS está equilibrado. La diferencia visible está en defensa, cadencia y velocidad. Si Alberto prefiere que «attack» mida daño por bala en vez de DPS, hay que decirlo antes de implementarlo, porque entonces Cyrus saldría baja en ataque pese a ser la de asalto.

### Qué haría falta tocar si se aprueba (no hecho en este cambio)

1. `CharacterData`: añadir cadencia y velocidad de bala (o alcance) y hacer que el daño llegue a la bala; hoy `damage` está muerto y la cadencia vive solo en `WeaponController`/`PlayerBase`. Sin esto, la tabla no se puede aplicar desde los assets.
2. Rasgos: escudo inicial de Atlas y bala que atraviesa de Nyx necesitan código nuevo (el escudo puede apoyarse en la invulnerabilidad de `PlayerHealth`/`PlayerPowerUps`, pero un escudo de 30 puntos no es lo mismo que invulnerabilidad temporal; la bala que atraviesa choca con `destroyOnHit` de `Bullet` y con el escudo frontal del Bastion).
3. Barras: generarlas desde los valores con las referencias de arriba, en vez de escalas puestas a mano en la escena.
4. Cooperativo: la nave remota es una copia visual y el daño real lo cuenta el dueño de cada nave, así que los valores nuevos se aplican en el cliente de cada jugador con su `CharacterData`; hay que probar las combinaciones, como pide la issue.

### Riesgos de equilibrio

- **Umbrales de balas**: el DPS parecido no garantiza la misma dificultad. Nyx mata al Warden en 2 impactos y Cyrus necesita 4; contra enemigos de 1-2 de vida (Fuse, Striker) el daño extra de Nyx/Atlas se desperdicia y manda la cadencia, así que Cyrus limpiaría oleadas de enemigos débiles más rápido. Hay que probar una partida con cada nave en las oleadas 1-3, como pide el criterio de aceptación.
- **Power-ups**: el arma pesada suma daño plano y multiplica la cadencia por 2,5 (`PlayerBase`), así que beneficia más a quien ya dispara rápido (Cyrus); el disparo triple multiplica el DPS de todas por igual en teoría, pero con balas que atraviesan (Nyx) puede dispararse. Los valores de power-up quizá haya que revisarlos después.
- **Vida y curación**: el coleccionable de vida cura una cantidad fija (`healthAmount = 20` en `Collectible.cs`), así que Atlas (150) se beneficia menos en proporción y Nyx (75) más; y el escudo inicial de Atlas no debería regenerarse entre oleadas o se convierte en vida extra permanente. La vida que se arrastra entre niveles (`RunState`) también hay que mirarla al cambiar el máximo.
- **Velocidad y dash**: el dash es común (24 u/s); con velocidad base distinta, Atlas depende más del dash para esquivar y Nyx puede que ni lo necesite. Si se nota demasiado, el siguiente paso sería dash por nave, fuera de esta propuesta.
- **Collider**: Atlas ya es la más ancha; sumarle lentitud la expone más. Si en la prueba se siente injusta, la compensación natural es recortar su collider, no subirle más la vida.
- **Alcance de Nyx**: subir la bala a 18 u/s sin tocar el radio de detección (20 u) deja el alcance efectivo en 20 u; y una bala que atraviesa puede golpear enemigos fuera de la arena o tras un muro si no se respeta la colisión con `Wall_*`.

## Pendiente

- [ ] Alberto aprueba, ajusta o descarta la tabla propuesta (y decide si «attack» es DPS o daño por bala).
- [ ] Implementar solo lo aprobado, con los valores en `CharacterData`/inspector.
- [ ] Barras de selección derivadas de los valores reales.
- [ ] Prueba de una partida con cada nave (oleadas 1-3) y del cooperativo con cualquier combinación.
