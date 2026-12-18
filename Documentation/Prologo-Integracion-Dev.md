# Prólogo y cajetín integrados sobre Dev

Base del prólogo original en Dev · `74a9a2a759f07d91a81951a730e6633ca3dfad12`.
Unity: **6000.5.5f1**. Cinemachine: **3.1.8**.

## Escenas y recorrido

La primera escena de Build Settings es `Assets/Turno0313/Prologue/Prologo.unity`.
Su menú inicia el prólogo: cinemática, teléfono y voz del contratista, recogida de
llaves/libreta/linterna, apagón, puerta de reuniones, silla, registro en la libreta
durante la partida y salida. Gabriel conserva texto, sin doblaje.

Al abrir la salida con **E**, el prólogo carga automáticamente `Turno_Piso13`.
La primera anotación de la silla pasa a la libreta de la partida. El turno
conserva la secuencia de Sueño y cámaras que conduce a `Piso13 Realidad`.

## Noche 3 y planta administrativa

La ampliación parte de `Dev` en `605335ed`. Para probar directamente el ascensor,
abre `Assets/Piso13/Scenes/Piso13 Realidad.unity` en Play Mode, recoge la linterna
y ve al ascensor de CAM 03. Mira las puertas y pulsa **E**. Al llegar al piso 12,
gira hacia el pasillo. **E** abre y cierra cada una de las doce salas y permite
regresar desde el mismo ascensor.

Los objetos se generan al cargar la partida. En la jerarquía de Realidad están
en `Piso13_Realidad_World/Noche 3/Utilería de oficina`. Para ajustar posiciones
edita `P13OfficeDressing.cs`. El prólogo tiene su propia distribución. Sueño y
Realidad comparten las posiciones del piso 13. Los modelos de `EscenarioPasillo`
se cargan desde `Resources/Models/masElementos`, sin importar otra cámara ni
otra iluminación de escena. Las impresoras se ensamblan en `P13NightGeometry.cs`
con los acabados de la caseta. Las botellas, latas y papeles dejan libre el paso.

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

Desde la raíz del proyecto, con el editor cerrado, ejecuta el binario de Unity
con los argumentos siguientes para validar la conexión de escenas y los pisos.

```sh
-batchmode -projectPath "$PWD" -executeMethod Piso13.Editor.NightAccessChecks.Run -logFile "$PWD/Unity-Noche3.log"
```

La prueba comienza en el último objetivo del prólogo, salta a cámaras y activa
la secuencia final. En Realidad usa la tecla E simulada para el ascensor y la
lógica de interacción y colisiones para las puertas. El informe y las capturas
se guardan en `BuildChecks/Noche3/`. Las pruebas de menú se ejecutan por separado.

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

## Resultados históricos del prólogo original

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
