# Cooperativo de 3-4 jugadores (issue #78)

Estado: implementado en la rama `feat/cooperativo-4-jugadores`, pendiente de prueba manual
con 3-4 dispositivos antes de fusionar. El cooperativo de 2 jugadores mantiene el mismo
flujo y los mismos mensajes (los campos nuevos son adicionales).

## Cómo funciona

- El límite de sala es configurable con la variable de entorno `MAX_PLAYERS_PER_ROOM`
  del backend; por defecto 4 (nunca más: el cliente tiene cuatro puntos de aparición).
- El anfitrión invita a varios jugadores a la misma sala desde la pantalla de amigos.
  En el panel de sala se ven los invitados pendientes y los que ya están dentro.
- El botón de iniciar se activa con al menos 2 jugadores en la sala. Al iniciar se
  cancelan las invitaciones pendientes y la sala se cierra; después cada jugador elige
  personaje y la partida empieza cuando todos están listos (`GameStart` lleva la lista
  completa de jugadores en orden de entrada).
- Si el anfitrión se va antes de empezar, la sala se cancela entera: los pendientes
  reciben la cancelación de la invitación y los que habían aceptado, la de la sala.
  Si se va un invitado, el resto puede seguir e iniciar.
- Cada jugador aparece en su punto según su orden de entrada (0 anfitrión, 1, 2 y 3).
  Los puntos 0 y 1 son los de siempre; el 2 y el 3 prolongan la fila a la misma
  distancia. Se pueden fijar puntos propios en la escena (`spawnPointThird` /
  `spawnPointFourth` de `PlayerSpawner`), si no se calculan.
- Cada cliente ve una copia de cada otro jugador, enrutada por nombre de usuario:
  posición, daño a la copia de cada invitado, muerte/fuera de combate y revive al
  limpiar la oleada funcionan por jugador. La partida termina cuando caen todos.
- Dificultad: con 3 jugadores salen un 50 % más de enemigos por oleada y los jefes
  tienen un 50 % más de vida; con 4, el doble. Con 1-2 no cambia nada.
- Cámara: se mantiene la actual, una por cliente siguiendo a su propia nave en la
  misma arena (sin pantalla partida).

## Prueba manual pendiente (3-4 dispositivos)

No se ha podido probar con dispositivos reales. Antes de fusionar:

1. Backend con esta rama desplegado en un entorno de prueba (no producción) y
   `MAX_PLAYERS_PER_ROOM` sin definir (4) y también probado a 3.
2. Tres cuentas en tres dispositivos (y luego cuatro): invitar a todos, comprobar
   pendientes/aceptados en el panel, iniciar con 2 dejando uno pendiente (debe
   cancelarse), iniciar con 3 y con 4.
3. En partida: cada jugador ve a los demás moverse y mirar en su dirección; los
   enemigos atacan a todas las copias; el daño llega solo al dueño de cada copia.
4. Muerte: cae uno (fuera de combate, revive al limpiar la oleada), caen dos de
   tres, caen todos (fin de partida en todos los clientes).
5. Desconexiones: un invitado se va en la sala y en partida (su nave desaparece y
   el resto sigue); el anfitrión se va en la sala (cancelación a todos).
6. Jefe con 3 y con 4: vida y barra en invitados, recompensas.
7. Latencia real entre redes distintas (no solo LAN) con 4 jugadores.
8. Regresión de 2 jugadores con un cliente anterior a este cambio contra el backend
   nuevo, y cliente nuevo contra backend anterior.

## Limitaciones conocidas

- Si el anfitrión se desconecta en plena partida, los invitados se quedan sin
  simulación de enemigos (él es la autoridad): no hay traspaso de anfitrión.
- Un cliente anterior a este cambio en una sala de 3-4 solo vería a un jugador;
  las salas de más de 2 necesitan el cliente nuevo en todos los dispositivos.
- El balanceo de oleadas y jefes con 3-4 es una primera aproximación sin playtest.
