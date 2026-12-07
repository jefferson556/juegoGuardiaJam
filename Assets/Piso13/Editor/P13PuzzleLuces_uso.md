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

## Verificación realizada
- Editor: 392 comprobaciones de permutaciones, errores y referencias.
- Play Mode: 428 comprobaciones incluyendo E real cercana, fuentes/colores/emisión HDR, intercambio de números, error/reset, completado, audio único, apertura, pausa/modal/congelación y tres reinicios.
- Puerta abierta: ruta NavMesh PathComplete y hueco físico libre.
- Raycast a 0,8 m aceptado, a 3 m rechazado.
- Capturas Game View: indicadores y lámparas visibles iluminando con sus colores.
- Sin errores de compilación/Consola al terminar. No se realizó build Windows ni prueba exhaustiva de todas las anomalías/otras escenas.
