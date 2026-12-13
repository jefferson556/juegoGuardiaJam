# Puzzle de luces — Piso13 Realidad

## Jugar
1. Acércate al botón de color (alcance máximo 2 metros), apunta a la zona pulsable y pulsa **E**. Acercarse por sí solo NO enciende nada.
2. Secuencia inicial: **Azul → Rojo → Amarillo → Verde** (números **1 → 2 → 3 → 4**).
3. Un color equivocado, incluso repetir uno antes de completar, apaga los cuatro grupos y reinicia.
4. Cuando se enciende **Cinco**, pulsa E cerca de **BotonRojo_mesh**, en PanelLucesPasillo. PuertaFalsa gira y reproduce P13_Door_Open una vez.

## Cambiar qué color representa cada número
Selecciona **PanelLucesPasillo → P13EmergencyLightPuzzle → Colors**.
Cambia **Number** entre las cuatro entradas. Deben aparecer 1, 2, 3 y 4, una sola vez cada uno.
Ejemplo: Azul=3, Rojo=2, Amarillo=1, Verde=4 exige Amarillo → Rojo → Azul → Verde.
No cambies la lista de **Indicators**: permanece Uno, Dos, Tres, Cuatro.
El botón **Validar puzzle** informa referencias faltantes o números duplicados.
Edita la configuración fuera de Play y guarda la escena.

## Ajustar brillo y alcance
En el componente **P13PuzzleLightGroup** de cada lámpara, botón o indicador:
- **Emission Intensity**: brillo visible del difusor.
- **Light Intensity**: iluminación real que afecta al entorno.
- **Range**: alcance real en metros.
- **Reference Radius**: referencia de la esfera de Tres, aproximadamente 0,0242 m; no controla Bloom.
Los GameObjects preparados contienen las fuentes Light. El controlador conserva el color desde la tabla.
El halo se ajusta en **PuzzleLuces_Bloom** y su perfil exclusivo.
No añadir las luces del puzzle a la lista Lights de SceneBindings: el presupuesto del mundo las sobrescribiría.

## Materiales emisivos
Las variantes están en Assets/Piso13/Materials/Realidad/PuzzleLuces.
La variante URP debe conservar **_EMISSION**, color de emisión base no negro y flag **BakedEmissive**. URP 17.5 exige un flag AnyEmissive para conservar la variante.
Esto NO requiere hornear: el grupo apaga/enciende la emisión real mediante MaterialPropertyBlock y usa luces Realtime para iluminar el entorno. No poner negro en la variante compartida para apagarla.
La esfera de referencia y el visual/collider del duplicado amarillo se conservan deshabilitados; no borrados.

## Puerta
Selecciona **PuertaFalsa → P13FalseDoor**: ángulo firmado, eje y duración editables.
El pivote es **PuertaFalsa_Pivot**; no modificar la pose cerrada desde Play.
NavMesh usa el recurso independiente NavMesh-PuzzleDynamic.asset; el recurso anterior compartido con Recovery no fue sobrescrito.

## Reacción del guardia ante errores, progresión de patrulla y Realidad en cero
- **Progresión de las 4 anomalías y 5.ª anomalía**: al reportar las 4 anomalías actuales aparece `"Se puede acceder a un nuevo lugar"` (la llamada final de Elena queda reservada para `ReportFifthAnomaly()` en la siguiente iteración). Si pulsas `BotonRojo_mesh` en `PanelLucesPasillo` antes de resolver las 4 luces aparece `"Debes resolver el puzzle para entrar"`.
- **Patrullaje condicional del guardia**:
  - Inicio (`< 4` anomalías y `Realidad >= 50 %`): `Zona_Almacen_Patrol` (`Punto1 ↔ Punto2 ↔ Punto3`, ida y vuelta).
  - `Realidad < 50 %` (con `< 4` anomalías): grafo `Patrulla_0..8` (sin `Patrulla_7` mientras `PuertaFalsa` esté cerrada).
  - Al completar las 4 anomalías: zonas `Patrulla_1..9` (sin `Patrulla_7` mientras `PuertaFalsa` esté cerrada).
  - Al abrirse `PuertaFalsa`: se desbloquea `Patrulla_7` (sala Abandonada) y el guardia redirige su patrulla hacia `Patrulla_7`.
- **Reloj Pentagrama v2**: `Clock_Pentagram` usa `Assets/Piso13/Resources/Models/Clock_Pentagram_v2.fbx` con materiales URP y manecillas giratorias compatibles en `P13ClockHandsRotator`.
- **Error de color en el puzzle (`ErrorLuces`)**: equivocarse de botón de color durante la partida (no al acertar, ni al pulsar prematuramente `BotonRojo_mesh`, ni al reiniciar sesión) reinicia las luces y alerta al guardia con un **+10 % de velocidad durante 5 segundos** (`PuzzleErrorBoostMultiplier = 1.10`, sin apilarse si vuelves a fallar ni cancelar la ralentización de reportes válidos).
- **Prioridad de persecución**: si el guardia no te está viendo, corre en modo cacería (`Hunting`) hacia la posición exacta donde cometiste el fallo (snapshot puntual, sin rastrear hacia dónde huyas o te escondas después). Si ya te estaba viendo directamente, mantiene la persecución visual activa con el +10 %.
- **Visión frontal y oído cercano**: el guardia solo detecta visualmente dentro de su cono frontal con línea de visión 3D despejada (nunca de espaldas ni a través de paredes o puertas cerradas), y su radio para escuchar pisadas o puertas es un **30 % más cercano** (`hearingRadiusMultiplier = 0.70`, con atenuación `× 0.50` tras paredes sólidas y sin bajar el volumen de su audio).
- **Barra de Realidad en 0 %**: llegar a `0` ya no provoca derrota instantánea; activa la persecución sobrenatural continua (`× 1.50` de velocidad y ubicación exacta permanente, ignorando desvíos o boosts adicionales del puzzle) hasta que logres escapar o te atrape por contacto físico.

## Verificación realizada
- Editor: 396 comprobaciones de permutaciones, errores, referencias de `SceneBindings` y parámetros de percepción/boost del guardia.
- Play Mode: 482 comprobaciones del puzzle completo + batería `ValidateGuardAndPuzzleAIRuntime` verificando espera inicial efectiva de 1,5 s, cono frontal estricto sin detección trasera a `< 1,8 m`, oclusión física 3D multi-impacto (`PuertaFalsa` cerrada/abierta), umbrales auditivos `× 0,70` (caminar `4,41 m`, correr `9,45 m`, puerta `7,56 m`), cacería hacia snapshot + boost `+10 %` de 5 s sin apilamiento por error de luces, ausencia de fuga de escondites no observados, persecución jugable con `Realidad == 0`, congelación en pausa y tres reinicios consecutivos limpios.
- Puerta abierta: ruta NavMesh PathComplete y hueco físico libre.
- Raycast a 0,8 m aceptado, a 3 m rechazado.
- Sin errores de compilación/Consola al terminar. No se realizó build Windows ni prueba exhaustiva de otras escenas.
