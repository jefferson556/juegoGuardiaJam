# Audio de Esteban en Piso 13

## Créditos

[It’s Time To Run](https://patrickdearteaga.com/en/horror-music/) de
[Patrick de Arteaga](https://patrickdearteaga.com/), del álbum *Malign Chords Music Pack* (2015).
El OGG original indica [Creative Commons Atribución 4.0 Internacional](https://creativecommons.org/licenses/by/4.0/).
Se conserva el [archivo original](https://patrickdearteaga.com/audio/It's%20Time%20To%20Run.ogg).
El juego aplica bucle, cambios de volumen y filtrado en tiempo real.
La música conserva su licencia propia. Mantén el crédito al distribuir el juego.

La muestra de llaves y tres golpes metálicos se sintetizó para Piso 13.
Dura 9,9 segundos y se reproduce una vez al aparecer Esteban en el piso 13.

## Reproducción

En Realidad, las llaves usan el canal de efectos y la canción usa el de música.
Las luces ambientales bajan al aparecer Esteban y con los tres golpes de la muestra.
La linterna y los indicadores del rompecabezas eléctrico conservan sus controles.

La persecución activa inicia la pista. Entrar en un casillero sin que Esteban vea
a Gabriel reduce el volumen al 26 % y aplica un filtro de paso bajo de 850 Hz.
Si Esteban investiga el escondite, la canción continúa amortiguada. Si vuelve a
patrullar se desvanece. La desaparición del guardia, el ascensor, las llamadas,
la captura y el reinicio interrumpen la reproducción.

## Prueba en Unity

Usa Unity 6000.5.5f1 en modo batch con
`-executeMethod Piso13.Editor.EstebanAudioChecks.Run`. La prueba abre la escena
de Realidad, controla los estados de la IA y anima un casillero de la escena.
El informe queda en `BuildChecks/Esteban/PlayMode.txt`.
