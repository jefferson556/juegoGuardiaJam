# Libreta de anomalías por noche

La bitácora del juego base ahora incluye un lector de anotaciones con apariencia de libreta. Solo se crea una entrada cuando se acepta un reporte. Activar, mirar o intentar reportar una anomalía todavía no manifestada no escribe nada.

- **Tab / Select** abre y cierra la libreta.
- **Coma / punto**, **Re Pág / Av Pág** o **cruceta izquierda / derecha** recorren las anotaciones.
- Cada entrada conserva noche, etapa, hora disponible, nombre, descripción y origen del reporte (observación directa o cámara).
- Volver a abrir muestra la última anotación; las anteriores siguen disponibles.
- Un mismo objeto se registra una sola vez por noche y etapa. Si vuelve a reportarse en otra noche, recibe una nueva entrada.
- Las notas sobreviven a reinicios de noche y al cambio de escena a Realidad durante la partida. Empezar una partida nueva las vacía. No se implementa guardado en disco.

Se conservan los dígitos del código vigente y el panel de pistas junto al teclado de alarma. Cambiar el código no borra el historial de anomalías. La libreta se oculta durante pausa, cámaras y transiciones; en Realidad también durante llamadas, avisos, final y puzzle eléctrico. La consulta es una superposición: no pausa la ronda.

## Anomalías cubiertas

Se registran las anomalías aceptadas por AnomalyManager (reloj, taza, retrato, silla, puerta, cartel, ascensor y las demás que se incorporen al sistema), la presencia reportada mediante las cámaras y las cuatro anomalías de Realidad: taza, reloj con pentagrama, persona elegante y máscara Diablo Huma. Los reportes falsos del teléfono y de objetos normales no se anotan como anomalías confirmadas.

La libreta y su animación del prólogo no cambian. No se modifican los archivos de las escenas ni el guardia, los armarios o los puzzles existentes.

## Prueba reproducible

En Unity 6000.5.5f1: **Piso 13 → Pruebas → Libreta de siguientes noches**. Ejecutar fuera de Play Mode y con la escena guardada. El informe se genera en `BuildChecks/NightJournal.txt`, junto con capturas del lector en Sueño y Realidad.
