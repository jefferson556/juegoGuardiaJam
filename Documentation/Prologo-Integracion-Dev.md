# Prólogo y cajetín integrados sobre Dev

Base de integración: `74a9a2a759f07d91a81951a730e6633ca3dfad12`.
Unity: **6000.5.5f1**. Cinemachine: **3.1.8**.

## Escenas y recorrido

La primera escena de Build Settings es `Assets/Turno0313/Prologue/Prologo.unity`.
Su menú inicia el prólogo: cinemática, teléfono y voz del contratista, recogida de
llaves/libreta/linterna, apagón, puerta de reuniones, silla, registro persistente
en la libreta y salida. Gabriel conserva texto, sin doblaje.

Al finalizar, **CONTINUAR AL JUEGO** carga `Turno_Piso13`, la entrada que Dev ya
utilizaba, e inicia la partida con su opción existente `StartOnNextLoad`, sin
mostrar un segundo menú de inicio. Su secuencia original continúa hacia `Piso13 Realidad`. No se sustituyen
los actos, menús ni el final existentes.

El prólogo utiliza su propio perfil gráfico en
`Assets/Turno0313/Resources/PrologueRendering`. Al cambiar de escena se restaura
el perfil del juego base y sus ajustes de calidad. Los perfiles gráficos originales
no se modifican.

## Cajetín y compatibilidad

El cajetín se instancia al iniciar Realidad desde un prefab con modelo FBX,
materiales y animación de puerta. Su posición se calcula usando los volúmenes
actuales de paredes y de la sala de servidores, comprobando también los colliders
de los racks y el espacio libre para el jugador; no se aplica la posición antigua
del otro mapa. No es necesario regenerar ni guardar la escena Realidad.

Tras completar las anomalías se produce el apagón. El jugador abre el cajetín
con E y arrastra sus tres cables hasta las letras/colores correspondientes. Un
error conserva las conexiones correctas. Cerrar/reabrir conserva el progreso.
La última conexión restaura la iluminación y permite continuar la llamada y el
final originales. Reiniciar la partida restablece el circuito.

El puzzle de luces de Dev, su puerta, los casilleros, la navegación y la IA del
guardia se conservan. Las luces e indicadores del puzzle de emergencia quedan
bajo el control de ese puzzle durante el apagón; restaurar la energía no
sobrescribe su estado. Los antiguos armarios y cambios de narrativa del prototipo
no se copian sobre los sistemas nuevos de Dev.

## Comprobaciones reproducibles

- `Turno 03:13 > Pruebas > Prólogo puerta y apagón`: recorrido, interacción con
  E/F, llamada, libreta, puertas y transición al juego completo.
- `Turno 03:13 > Pruebas > Prólogo cámaras cinematográficas`: los cinco planos,
  pausa, tono uniforme del teléfono y devolución de control.
- `Piso 13 > Pruebas > Integración prólogo y cajetín con Dev`: ejecuta las pruebas
  existentes de guardia/puzzle y comprueba el cajetín mediante eventos reales de
  arrastre del ratón, persistencia, restauración y desbloqueo del final.

Los resultados se escriben en `BuildChecks`. Las pruebas no guardan la escena
Realidad. Los estados de reproducción de audio no equivalen a una prueba de
escucha en altavoces.

## Resultado de esta integración

Comprobaciones ejecutadas en Unity 6000.5.5f1:

- Recorrido completo del prólogo y transición a la partida original: PASS.
- Cinco cámaras, pausa, regreso a primera persona y timbre uniforme: PASS.
- Pruebas existentes de visión del guardia: 16 comprobaciones PASS.
- Pruebas existentes del puzzle de luces y su interacción con la IA: 485 comprobaciones PASS.
- Cajetín: tres arrastres de ratón, conexiones erróneas, cierre/reapertura,
  reinicios, coexistencia con las luces y acceso al final: PASS.
- Integridad local Git LFS, referencias de los binarios nuevos y GUIDs: PASS.
- Realidad, IA, casilleros, puzzle de luces y perfiles PC: idénticos a la base Dev.

Informes en `Documentation/Validation/Prologue-Dev/`. Las excepciones del índice
interno `UnityEditor.Search.SearchDatabase` durante la carga del editor se registran
por separado en `BuildChecks`; no se confunden con errores de ejecución del juego.
No se generó un ejecutable independiente ni se certificó la salida de los altavoces.
