# Guardia: diagnóstico de visión

En Play selecciona RealidadEnemy. Sight Eye/Head/Torso muestran las posiciones utilizadas; Head/Torso Clear indican qué parte del cuerpo es visible. Sight Blocker identifica un collider bloqueante. Los gizmos son verdes para muestra visible y rojos para muestra tapada.

Target Source indica el origen de la última posición conocida: Vision, Noise, Report, ErrorLuces, MapEvent, PerceptionPing o RealidadCero. Cuando SeesPlayer es falso, Vision significa memoria visual anterior, no seguimiento visual nuevo. Sin memoria, CurrentTargetSource devuelve None.

EyeHeight es altura mundial conforme a Game.UpdateCamera. PlayerPosition.y no vuelve a sumarse a la cabeza. CCTV no desplaza las muestras al puesto de cámara remota.

La oclusión se consulta fresca. No se recortan 15 cm al final del rayo. Se comprueban los extremos dentro de volúmenes sólidos, impactos propios y caras de MeshCollider en ambos sentidos. Una pared no se ignora por tener tag Player; solo la jerarquía real del jugador/enemigo. La cobertura parcial sigue permitiendo ver cabeza o torso realmente expuestos.

## Verificación realizada
- Compilación limpia y consola final sin errores/advertencias.
- Prueba Play de Punto3 actual `(5.221,0.2206,-1.528)`, proyectado al NavMesh, hacia `(-1.120394,1.65,-4.677587)`: sin visión ni memoria nueva, interpretando Y como cámara o como posición lógica.
- Pruebas de segmento libre, pared en últimos 15 cm, origen/destino dentro de pared, altura lógica distinta y cobertura parcial superadas. La geometría inicial del test de cobertura era demasiado baja; se corrigió el test, no el juego.
- 51 comprobaciones existentes de IA/puzzle superadas: cono, puerta falsa, oído 0.70, error/boost, memoria, Realidad cero y reinicios.
- No se modificó la escena, FBX, NavMesh, velocidades, rangos ni reglas sobrenaturales. Los proxies de pared generan colliders desde Awake, por eso editor y Play difieren.

## Pendiente de observación manual
La prueba de tres recorridos completos no terminó. Último diagnóstico: stage 0, posición `(0.74,0.17,6.19)`, 1890 muestras, delta 0.02, escala 1, gameEnabled true, modal false, inicio restante 0, raíz activa y agente no detenido. Durante una ejecución apareció la advertencia temporizada y se cerró desde UI. No se ha demostrado una causa única del fallo original durante todo el recorrido. No se siguieron ampliando tiempos ni repitiendo la prueba.

Comprobar manualmente el recorrido después de cerrar la advertencia: quieto junto a cafetera y en coordenadas reportadas, Realidad 100 y sin reportes/errores. Si se acerca, registrar SeesPlayer, Target Source y Sight Blocker: ruido, memoria o Realidad pueden provocar investigación legítima sin visión.

Prueba puntual disponible: `Piso 13 > Pruebas > Validar oclusión guardia (Play Mode)`. Úsala en una sesión de pruebas; reinicia la sesión al terminar.
