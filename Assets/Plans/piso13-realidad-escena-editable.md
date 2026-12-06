# Project Overview
- **Game Title:** Piso 13; escena objeto de esta migración: `Piso13 Realidad`.
- **High-Level Concept:** Experiencia de terror en primera persona donde un guardia explora el edificio, observa cámaras CCTV, interactúa con objetos y reporta anomalías mientras una amenaza lo persigue. Esta tarea convierte la configuración espacial del nivel en contenido persistente del editor sin rediseñar el juego.
- **Players:** Un jugador, enemigo controlado por IA según el código revisado.
- **Inspiration / Reference Games:** No especificadas; no se necesitan nuevas referencias para conservar la experiencia existente.
- **Tone / Art Direction:** Terror nocturno, oficinas, lluvia y anomalías; conservar modelos y materiales actuales.
- **Target Platform:** Standalone Windows 64, según contexto proporcionado.
- **Screen Orientation / Resolution:** Experiencia de escritorio; conservar resolución y comportamiento de ventana actuales, por verificar en Project Settings.
- **Render Pipeline:** URP según shaders utilizados por el proyecto; activo reportado `PC_RPAsset`. Confirmar su tipo antes de implementar.
- **Unity:** 6000.5.5f1 según contexto proporcionado.
- **Alcance propuesto, pendiente de aprobación:** Mapa, utilería, configuración de jugador/enemigo, cámaras CCTV, habitaciones, obstáculos y puntos de aparición editables. El código continúa gestionando el comportamiento. No convertir la UI ni sustituir la navegación por NavMesh.

## Alternativas consideradas
1. **Escena editable completa — recomendada:** Referencias persistentes, configuración espacial en componentes y generación solo como herramienta inicial. Mayor esfuerzo de migración, pero una sola fuente de verdad espacial y menor riesgo al modificar el nivel. Desde MDA, cambia la autoría de las mecánicas sin cambiar las dinámicas de vigilancia y persecución ni la sensación de tensión.
2. **Solo entorno visual:** Más rápida, pero conservaría obstáculos y posiciones lógicas independientes, por lo que mover paredes, muebles o cámaras seguiría requiriendo cambios adicionales.
3. **Generador en el editor sin migración de runtime:** Permite previsualizar la base, pero el arranque actual seguiría borrando o reconstruyendo objetos; exige un modo explícito para respetar lo editado.

El selector de preferencias falló técnicamente. La opción 1 se presenta como propuesta, no como elección confirmada. La aprobación de este documento confirmará el alcance; si se prefiere otra alternativa, revisar este mismo archivo antes de implementar.

# Game Mechanics
## Core Gameplay Loop
Conservar exploración, observación CCTV, consumo y autorrellenado del café, reportes correctos/incorrectos, llamada del teléfono, aparición del reloj y máscara, advertencia, persecución y final de la demo. Mantener temporizadores, penalizaciones y orden de eventos.

Separar:
- **Autoría persistente:** Transform, material, collider de interacción, punto de cámara, región, spawn y configuración inicial.
- **Estado de sesión:** Energía, sueño, visibilidad de anomalías, puerta abierta/cerrada, alertas, animaciones, sonidos y progresión.

Los objetos futuros pueden quedar inactivos o con visuales ocultos en la escena guardada; el editor debe permitir seleccionarlos y previsualizarlos sin adelantarlos en gameplay.

## Controls and Input Methods
Conservar teclado y ratón y los controles existentes, incluyendo E para interacción y R para reporte. El contexto indica New Input System; verificar `activeInputHandler` antes de cualquier modificación de controles. No migrar ni añadir controles en esta tarea. Si fuese imprescindible añadir una acción, usar InputAction/PlayerInput y el backend activo, sin ampliar sondeos de entrada.

# UI
Sin rediseño ni conversión de HUD o menús. Mantener `P13RealidadUI` y `P13RealidadMenus`.

Interfaz de autoría propuesta:
```text
Piso 13 / Realidad
  Convertir escena actual a editable… [confirmación, solo primera conversión]
  Validar escena editable

Inspector: P13RealidadSceneBindings
  Mundo y puerta
  Jugador y spawn
  Enemigo y spawn
  Objetos interactivos y anomalías
  CCTV / Habitaciones / Obstáculos / Puntos de patrulla
  Validación de referencias
```
Gizmos con colores diferenciados para obstáculos, regiones, CCTV, patrullas, spawn y alcance de interacción. Mostrar detalles al seleccionar para evitar saturar Scene View. Si se incluye previsualización de objetos ocultos, debe ser reversible y no modificar su estado inicial guardado accidentalmente.

# Key Asset & Context
## Hallazgos verificados por lectura
- `Assets/Piso13/Scenes/Piso13 Realidad.unity`: contiene `Piso13Bootstrap`, componentes `P13RealidadGame`, `P13RealidadUI`, `P13RealidadAudio`, un `EnemySpawn` y objetos de audio; no contiene la geometría principal del mundo en la jerarquía YAML revisada.
- `P13RealidadGame.Awake()` añade audio/UI/menús y llama a `StartGameSession()`. La escena ya contiene algunos de esos componentes: evitar duplicados.
- `StartGameSession()` ejecuta `CleanupSceneObjects()`, `BuildWorld()`, `SetupPlayer()`, `SetupEnemy()` y `SetupAnomalies()`.
- `CleanupSceneObjects()` destruye cámara, mundo, enemigo y objetos por referencias y nombres. Sus bucles `while(GameObject.Find(...))` junto a destrucción diferida en Play pueden ser inseguros; reemplazar ese patrón en la escena migrada.
- `BuildWorld()` vuelve a leer `Resources/Data/World.json` y sobrescribe `Data`, por lo que editar solo el campo serializado de la escena no resuelve la autoría.
- `P13RealidadWorld.Build()` instancia diez modelos del entorno, puerta de oficina, luces y lluvia. `Model()` aplica conversión mediante `P13_AXIS_O/X/Y/Z`, y elimina colliders. Preservar esa conversión y la desactivación de habitaciones duplicadas dentro de `Piso13_CAM01`.
- `UpdateLights()` sobrescribe intensidad y posición de puerta con constantes: adaptar a valores base y extremos editables.
- Movimiento y visibilidad utilizan `WorldData`/`Obstacle`, no directamente los colliders del escenario. La navegación usa una rejilla propia y `Revision`.
- `P13RealidadRules.Room()`, `CanStand()`, selección de piso y destinos del enemigo incluyen coordenadas fijas. Hay que desacoplar las relevantes para que mover la geometría no deje la lógica atrás.
- `P13CCTVStation.SetupCollider()` sobrescribe Transform desde `DeskCoordinates`.
- `P13CoffeeCup.Awake()` crea líquido y material; persistir referencias para no duplicar el líquido convertido.
- `P13HumanMaskAnomaly.Awake()` inicializa puntos por defecto; una lista de menos de nueve puntos puede ser reemplazada. Respetar puntos configurados explícitamente.
- `P13RealidadEnemy.Awake()` construye visual y aplica spawn; reutilizar visual y referencias persistentes.
- `SpawnClockPentagramAnomaly()` tiene ruta de creación tardía y ruta de reactivación. Garantizar que el reloj persistente tenga todos sus componentes antes de usar la segunda.
- `P13RealidadAudio.Setup()` genera fuentes aunque existen fuentes guardadas: inicialización idempotente y reutilización explícita, sin rediseño de audio.

## Archivos a modificar
En `Assets/Piso13/Scripts/Realidad/`:
- `P13RealidadGame.cs`: arranque por referencias, reset de sesión, eventos, cámara CCTV, activación del reloj y eliminación de reconstrucción destructiva en modo editable.
- `P13RealidadWorld.cs`: constructor/enlace del mundo existente, geometría lógica desde componentes, bases de iluminación y movimiento de puerta; conservar navegación propia.
- `P13RealidadEnemy.cs`, `P13EnemyNavigator.cs`, `P13EnemyPerception.cs`: analizar consumidores y adaptar solo los que dependan de destinos o geometría fijos.
- `P13RealidadData.cs`: consulta de habitación/piso basada en configuración espacial para Realidad, preservando otras escenas.
- `P13CCTVStation.cs`: Transform como fuente espacial y configuración de collider sin reposicionar silenciosamente.
- `P13RealidadInteractables.cs`, `P13Anomaly.cs`, `P13HumanMaskAnomaly.cs`, `P13VintagePhone.cs`: reutilizar contenido, separar configuración de reset y revisar eventos/visibilidad.
- `P13RealidadAudio.cs`: reutilizar fuentes y evitar setup duplicado.

Crear, nombres definitivos a confirmar durante implementación:
- `P13RealidadSceneBindings.cs`: referencias serializadas y validación del contenido persistente.
- `P13RealidadSpatialAuthoring.cs`: componentes para obstáculos, límites/regiones, nodos de patrulla y vistas CCTV; dividir en archivos por componente si Unity lo requiere para adjuntarlos correctamente.
- `Assets/Piso13/Editor/P13RealidadSceneConverter.cs`: conversión explícita y no destructiva, Undo y validación.
- `Assets/Piso13/Editor/P13RealidadSceneBindingsEditor.cs`: inspector y gizmos de autoría.
- Pruebas bajo `Assets/Piso13/Tests/Editor/`, respetando assemblies y paquetes de pruebas existentes.
- Materiales persistentes adicionales en `Assets/Piso13/Materials/Realidad/` para lluvia/líquido si no existen equivalentes.
- Prefabs de utilería/configuración en `Assets/Piso13/Prefabs/Realidad/` cuando aporten reutilización; instancias de modelos FBX vinculadas, no duplicación de mallas.

## Recursos reutilizados, sin modificar originales
- `Assets/Piso13/Resources/Data/World.json`: semilla de importación y fuente de datos no espaciales; no sobrescribir ni cambiar su contrato compartido.
- Modelos bajo `Assets/Piso13/Resources/Models/`: `Piso13_CAM01`, `CAM02_Recepcion` a `CAM09_Almacen`, `Piso12_Administrativo`, `CAM01_Puerta`, `Piso13_HandFlashlight`, `MonsterGuard`, teléfono, cafetera, taza, cama, persona, máscara y reloj.
- Materiales y clips existentes, conversión de ejes y configuración de importación en `Assets/Piso13/Editor/P13Project.cs`.
- `Assets/Piso13/Scripts/P13Data.cs`: contrato compartido; preferir adaptación aislada en Realidad antes de modificarlo.

## Jerarquía objetivo
```text
Piso13Bootstrap [Game + UI + Menus + Audio + SceneBindings]
Piso13_Realidad_World
  Geometria [modelos vinculados; posiciones actuales]
  PuertaOficina [visual + puntos abierto/cerrado]
  Iluminacion [luces + parámetros base]
  Lluvia [ventanas + gotas]
  Interactuables [teléfono, taza, cafetera, cama, estación CCTV]
  Anomalias [persona, máscara, reloj]
  ConfiguracionEspacial
    Obstaculos [paredes/muebles/piso12]
    Regiones [IDs conservados y límites]
    CCTV [posición + objetivo]
    Patrulla [nodos + conexiones]
    Spawns [jugador, enemigo, máscara, secuencia final]
PlayerCamera [AudioListener + Linterna + mano]
RealidadEnemy [visual y componentes; inactivo al inicio]
```
No imponer nombres de hijos de los FBX ni mover arbitrariamente el nivel. Configuración espacial y visual deben tener parent/relación explícita: mover un contenedor de pared mueve también su proxy de colisión. Decoración no bloqueante no crea obstáculos automáticamente. El convertidor no puede inferir con fiabilidad la colisión funcional de todas las mallas.

# Implementation Steps
1. **Completar inventario y dependencias.** Confirmar escena activa, cambios sin guardar, URP, input, fuentes de audio, tests y jerarquía real. Consultar dependencias/dependientes de escena, scripts y recursos antes de editarlos, con herramientas de dependencia disponibles; contrastar con búsqueda de consumidores y `AssetDatabase.GetDependencies`. Inspeccionar también secuencia final, navegador, percepción y todos los usos de `Data`, ventanas, puerta y regiones. Guardar baseline de posiciones, estado inicial y gameplay. **Dependencias:** ninguna. La inspección en vivo anterior no respondió, por lo que queda obligatoria antes de implementación.
2. **Añadir contrato persistente y autoría espacial.** Crear bindings y componentes con referencias directas, IDs estables y gizmos. Importar obstáculos actuales como volúmenes editables; obtener `Obstacle` desde sus bounds en espacio mundial. Como la navegación usa AABB, avisar/restringir rotaciones de obstáculos que amplíen de forma significativa esos bounds; no prometer colisión exacta de formas arbitrarias. Importar regiones, límites, nodos y vistas CCTV con las coordenadas actuales. **Dependencias:** paso 1.
3. **Preparar inicialización idempotente.** Separar construir/configurar/resetear. En modo editable, usar bindings obligatorios y no reconstruir silenciosamente ante referencias ausentes: dar error de validación. Reutilizar componentes existentes; no ejecutar gameplay desde el convertidor ni añadir `ExecuteAlways` al controlador. Conservar generación antigua solo si se necesita para compatibilidad, tras modo explícito. **Archivos:** Game, World, Enemy, interactuables, máscara, teléfono, audio. **Dependencias:** pasos 1–2.
4. **Implementar conversión de editor.** Menú limitado a esta escena, guardar cambios pendientes con consentimiento y respaldar la versión inicial mediante control de versiones o copia acordada. Resolver modelos existentes y crear el contenido mediante APIs editoriales, instancias vinculadas y Undo. Reproducir transformaciones `P13_AXIS`, materiales, luces, colisiones de interacción y estados iniciales. Convertir líquido y gotas a recursos/referencias persistentes; no reutilizar directamente helpers que llaman `Destroy` como si fuesen seguros en Edit Mode. No generar mediante Play ni mediante llamada a `Awake`/`StartGameSession`. Crear reloj completamente configurado pero oculto hasta el evento. **Dependencias:** pasos 2–3.
5. **Convertir la escena y conectar referencias.** Ejecutar una vez, revisar correspondencia espacial y asignar cada binding. Auditar `EnemySpawn` existente antes de crear otro. Reutilizar o retirar únicamente fuentes obsoletas identificadas. Segunda ejecución del convertidor debe detectar la migración y no sobrescribir ediciones; cualquier reconstrucción futura será separada, explícita y confirmada. **Archivo:** escena objetivo y nuevos prefabs/materiales. **Dependencias:** paso 4.
6. **Consumir la configuración editable durante gameplay.** Generar la representación lógica a partir de obstáculos/regiones al iniciar, sin reemplazarla por JSON. Adaptar selección de habitación/piso y rutas; conservar IDs y grafo actual, pero posiciones y conexiones editables. CCTV usa Transform de punto y objetivo. Puerta usa extremos editables y bloqueo lógico coherente. Intensidades parten de bases editadas; conservar multiplicadores y presupuesto actuales. Invalidar navegación por `Revision` cuando cambie un obstáculo dinámico. No migrar a NavMesh ni a CharacterController en este alcance. **Dependencias:** pasos 2–5.
7. **Reset de sesión sin borrar autoría.** Al reintentar, resetear estados, corutinas, audio, puerta, café, eventos y visuales. Reactivar anomalías reportadas conservando Transform/configuración inicial. Suscripciones deben añadirse una sola vez y desuscribirse apropiadamente. Para efectos realmente temporales, usar una raíz runtime explícita y destrucción acotada, nunca búsquedas destructivas globales por nombre. Revisar Guardia durmiendo y anclajes de secuencia final para que respeten la autoría sin cambiar la cinematografía. **Dependencias:** pasos 3 y 6.
8. **Validación y guía de uso.** Añadir validación de referencias, IDs, destinos transitables, regiones ambiguas, recursos ausentes y objetos duplicados. Documentar cómo mover una pared con su proxy, cambiar una cámara, editar spawn, previsualizar anomalías y conservar modificaciones. Ejecutar pruebas y comprobar regresiones de otras escenas. **Dependencias:** pasos 5–7.

# Verification & Testing
## Editor y persistencia
- Abrir `Piso13 Realidad` sin Play: geometría, utilería, luces y configuración presentes y seleccionables.
- Guardar, cerrar y reabrir: conservar posiciones, materiales y referencias, sin materiales temporales perdidos.
- Mover teléfono, taza y CCTV: Play utiliza su Transform editado; `SetupCollider` no revierte posiciones.
- Cambiar spawn de jugador/enemigo: se respeta al iniciar y reiniciar.
- Mover una pared mediante su contenedor: el proxy y la lógica de colisión se actualizan coherentemente; mover solo el visual debe producir aviso o instrucción clara.
- Edición de punto CCTV y objetivo se refleja en la vista. IDs/cámaras sin duplicados.
- Convertidor con Undo, escena equivocada, modelos faltantes y segunda ejecución: no borrar contenido ni duplicar objetos; fallos deben ser diagnosticables.

## Gameplay y reinicios
- Una sola cámara principal activa, un AudioListener activo, un Game, UI, Menus y Audio; ausencia de fuentes o visuales duplicados tras iniciar/reiniciar.
- Sin desaparición del mundo al pulsar Play, sin bucles de limpieza que bloqueen el editor y sin reconstrucción de autoría.
- Café: beber, vaciar, autorrellenar y reportar; penalización de cafetera conservada.
- Teléfono: rangos, audio, congelación de movimiento y aparición del reloj al finalizar la llamada.
- Reloj oculto inicialmente; reporte habilita correctamente progresión de máscara.
- Persona visible en condiciones originales; máscara usa puntos editados incluso si son menos de nueve y conserva reglas de aparición/desaparición.
- Enemigo inactivo inicialmente, aparición tras advertencia y espera de 10 segundos antes de moverse, según implementación actual.
- Colisión y visión coherentes; enemigo no cruza paredes, puerta cerrada bloquea, apertura permite paso, navegación recalcula tras cambios dinámicos.
- Regiones conservan IDs de habitación y separación de pisos. Verificar puntos en límites y regiones superpuestas.
- Reintentar al menos tres veces después de reportar anomalías y durante una llamada: mismos objetos persistentes, estado restaurado, sin callbacks multiplicados ni audio residual.
- Pausa, captura y final de demo conservados; efectos temporales se limpian sin tocar autoría.

## Automatización y compilación
- EditMode: conversión de coordenadas/obstáculos, extracción de bindings, IDs, consultas de región, nodos inválidos e idempotencia del convertidor.
- PlayMode cuando la infraestructura existente lo permita: arranque, activación tardía y múltiples resets sin duplicados.
- Consola sin nuevos errores, Missing Scripts ni referencias faltantes.
- Compilar Windows usando el perfil/listado real del proyecto: incluir la escena objetivo y mantener todas las escenas existentes, sin reemplazar Build Settings globalmente. Revisar `DemoMenuBuild` antes de elegir comando de build.
- Prueba de humo en `Piso13.unity` y flujo hacia Realidad para garantizar que JSON, recursos compartidos e importadores siguen funcionando.

## Criterio de aceptación
El nivel y su configuración espacial se editan sin entrar en Play ni cambiar constantes. Esas modificaciones se conservan y son usadas por el juego; el runtime únicamente administra estado/comportamiento y efectos temporales. Mantener las reglas, el aspecto inicial y las otras escenas, sin cambios de paquetes ni fuentes externas.

---

# Revisión actual: guardia que inicia patrullando
**Alcance de la siguiente aprobación:** únicamente esta revisión del comportamiento del guardia. Las secciones anteriores conservan el contexto histórico de la migración; NO autorizan repetir la conversión ni reconstruir el nivel. La escena actual ya tiene bindings, geometría persistente y NavMesh. Esta revisión sustituye las restricciones históricas de «no NavMesh» y los valores antiguos de espera únicamente donde contradicen el estado verificado actual.

# Project Overview
- **Game Title:** Piso 13.
- **High-Level Concept:** Terror en primera persona con vigilancia CCTV, anomalías y un guardia enemigo. Mejorar la legibilidad de su IA: empieza recorriendo su patrulla y solo cambia de objetivo por una causa reconocible, no por conocer gratuitamente la posición del protagonista.
- **Players:** Un jugador contra IA.
- **Inspiration / Reference Games:** No especificadas; conservar el diseño existente.
- **Tone / Art Direction:** Terror nocturno; sin cambios de modelos, materiales o iluminación.
- **Target Platform:** Windows 64.
- **Screen Orientation / Resolution:** Mantener configuración de escritorio actual; esta tarea no cambia resolución.
- **Render Pipeline:** URP, confirmado por tipo del asset activo `PC_RPAsset`.
- **Versiones verificadas:** Unity 6000.5.5f1, AI Navigation 2.0.14, Test Framework 1.7.0.

## Alternativas y decisión pendiente
1. **Patrulla y detección natural — propuesta recomendada:** Patrol → Investigating por estímulos → Hunting por visión confirmada → búsqueda de última posición → Patrol. Los reportes provocan investigación, no seguimiento exacto continuo. Mayor ajuste de IA, pero dinámicas de sigilo legibles y tensión justa (MDA).
2. **Patrulla inicial protegida:** Ventana configurable que obliga a completar parte del recorrido antes de perseguir. Favorece aprendizaje y autonomía (SDT), pero resulta artificial si ignora a un jugador visible.
3. **Corrección mínima:** Reparar temporizadores, referencias y resets conservando caza por reportes. Menor riesgo de cambiar dificultad, pero conserva fuentes de persecución que parecen omniscientes.

El selector de preferencias falló técnicamente; no se ha recibido elección. Se somete la opción 1 a aprobación mediante este documento. No imponer una vuelta completa de inmunidad ni cambiar silenciosamente las reglas sobrenaturales de Sueño bajo.

# Game Mechanics
## Core Gameplay Loop
- Mantener aparición tras cerrar la advertencia y pausa inicial configurada actualmente en 1,5 s, pero hacerla efectiva.
- Durante la pausa: sin desplazamiento, sin captura ni adquisición de objetivos. Al terminar, seleccionar un punto de patrulla válido. No introducir una inmunidad adicional una vez iniciado el recorrido.
- Patrulla secuencial por puntos explícitos, con esperas reales de 0,6–1,2 s al llegar y sin dependencia de la ubicación del jugador.
- Visión: confirmar alcance, cono, oclusión y confianza antes de perseguir. Mantener respuesta cercana peligrosa una vez habilitada la IA; no basta con tener asignada `PlayerCamera`.
- Ruidos/reportes: investigar una posición instantánea conocida, no actualizarla desde el jugador oculto o fuera de vista. Conservar ralentización por reporte correcto y aceleración por falso reporte.
- Pérdida de visión: ir a última posición conocida, buscar durante tiempo acotado y retomar patrulla. Un escondite no debe revelar automáticamente una entrada que el guardia nunca observó.
- Conservar la excepción existente: Sueño >= 50 sin percepción extrasensorial; Sueño entre 0 y 50 con estimaciones progresivas; Sueño 0 con caza exacta. Verificar que esos modos no aparezcan por estado residual al iniciar/reintentar.
- Conservar puerta, captura, teléfono y retirada pacífica final, adaptando sus pausas al backend de movimiento real.

## Controls and Input Methods
Sin cambios de controles. Backend reportado: New Input System; confirmar en Project Settings antes de cualquier cambio de entrada, si llegase a necesitarse. No añadir controles para depuración.

# UI
Sin cambios en HUD, menús ni textos del jugador. Depuración mediante Inspector y gizmos de Scene View existentes, con registros opcionales y sin spam por frame:
```text
Guardia / diagnóstico
  Estado: Patrolling
  Motivo de transición: Inicio / Visión / Ruido / Reporte / Sueño
  Objetivo actual: Punto2
  Inicio restante: 0 s | Espera en punto: 0,8 s
  Navegación: NavMesh | Ruta: Completa
```
No crear una pantalla nueva; exponer solo datos útiles para verificar el arreglo.

# Key Asset & Context
## Hallazgos actuales verificados
- Escena activa `Assets/Piso13/Scenes/Piso13 Realidad.unity`, sin cambios pendientes al inspeccionarla; revisión estática/editorial, no reproducción de la sesión reportada.
- `P13RealidadSceneBindings` enlaza Game, enemigo, cámara, spawns y nodos de patrulla. `RealidadEnemy` está inactivo inicialmente, como corresponde al flujo de advertencia.
- Campo `Agent` serializado vacío, pero existe `NavMeshAgent` en `MonsterGuard_Root`; el código lo resuelve en `SetupCharacter`. No tratar el campo vacío como prueba de ausencia de agente.
- Un NavMeshSurface activo en `NavMeshManager`, tipo 0, RenderMeshes, Collect All, todas las capas; datos `Assets/Piso13/Scenes/Piso13 Realidad/NavMesh-NavMeshManager.asset`, 154 triángulos al inspeccionar. Un agente tipo 0, radio 0,35 y altura 2,1; bake Humanoid radio 0,5 y altura 2. Una discrepancia que debe evaluarse, no cambiar globalmente sin necesidad.
- Un NavMeshObstacle activo con carving en `Cube (3)`; no se detectaron links ni modifiers en el inventario. No añadirlos por defecto.
- `PatrolWaypoints` vacío en Inspector. `AutoDetectPatrolPoints()` toma hijos de `Zona_Almacen_Patrol` incluso si ya hay puntos asignados: puede sobrescribir configuración explícita.
- Spawn enemigo `(6.8, 0.8, 6.2)`. Puntos actuales: Punto1 `(-0.05, 0.72, 6.19)`, Punto2 `(4.69, 0.25, 5.84)`, Punto3 `(5.50, 0.72, 0.48)`. El primer tramo es largo; los tres se proyectan al NavMesh en editor, pero eso NO prueba conectividad ni que pertenezcan a la zona prevista.
- `SpawnEnemy()` llama a `StartHunting(1.5f)`, que pone State=Patrolling e IsHunting=true y asigna ruta inmediatamente. `decisionTimer` solo se descuenta al llegar; no bloquea movimiento ni percepción durante esos 1,5 s. Las esperas posteriores tampoco detienen explícitamente el agente antes del cálculo de velocidad.
- `OnAnomalyReported()` y `OnFalseReport()` llaman a `TriggerHuntOnReport()` con la posición del jugador; este fuerza Hunting sin exigir visión ni comprobar activación inicial.
- `Tick()` evalúa captura antes de descartar Dormant; con NavMesh actualiza Position/Yaw después de percepción. Debe comprobarse la sincronización y la diferencia entre altura de pies del agente y posición lógica del jugador.
- `Pause()` pausa animación/audio pero no detiene NavMeshAgent. Durante la llamada Game deja de ejecutar Tick, lo cual por sí solo no detiene un agente nativo.
- Reset no restaura de forma completa índice de waypoint, esperas, caché de visión, throttling de ruta e `isStopped`. Puede producir comportamiento distinto tras reintentos.
- `P13EnemyPerception` no entrega posiciones con Sueño >= 50; no hay evidencia de que la cámara como referencia sea por sí sola la causa.
- Dependencias de escena y escenas consumidoras consultadas con AssetDatabase; la escena Realidad consume el script enemigo. Completar consumidores de scripts/prefabs y rutas por búsqueda antes de editar. No se afirma una causa única sin instrumentar las transiciones reales.

## Archivos a modificar o verificar
- `Assets/Piso13/Scripts/Realidad/P13RealidadEnemy.cs`: inicio, estados, reset, espera, objetivos de investigación, visión y sincronización de navegación.
- `Assets/Piso13/Scripts/Realidad/P13RealidadGame.cs`: spawn, llamada, pausa/reintento, reportes y activación.
- `Assets/Piso13/Scenes/Piso13 Realidad.unity`: referencias explícitas de Agent y puntos de patrulla; mantener geometría y spawns editados.
- `P13EnemyPerception.cs`: añadir reset explícito solo si su reutilización deja timers/estimaciones residuales; mantener umbrales de Sueño.
- `P13EnemyNavigator.cs` y `P13RealidadNavigation.cs`: revisar contrato de ruta/reached/clear para el backend legado; modificar solo si las pruebas requieren corregir pausa o llegada.
- `P13RealidadSceneBindings.cs` y `P13RealidadSpatialAuthoring.cs`: reutilizar nodos existentes; cambios solo si hace falta validación de fuente de patrulla.
- Tests en `Assets/Piso13/Tests/Editor/` y PlayMode según assemblies reales; nombres definitivos durante implementación.
- NavMesh asset existente: solo rebake si las pruebas de conectividad evidencian datos desactualizados. Sin editar paquetes, clips ni modelos originales.

# Implementation Steps
1. **Reproducir y registrar causa.** Consultar dependencias de cada asset afectado, consumidores y consola; observar desde advertencia hasta primer cambio de objetivo, registrando estado, motivo, Sueño, visión, ruido, reporte, objetivo y backend. Comprobar rutas completas desde spawn a cada waypoint, obstáculos, alturas y spawns. **Dependencias:** ninguna. No cambiar sensibilidades sin identificar el disparador.
2. **Normalizar inicialización/reset.** En Enemy, preparar inicio de patrulla explícito; conservar wrapper de `StartHunting` si hay consumidores y actualizar los dos usos conocidos en Game. Separar habilitación de IA de estado Hunting sin cambiar a ciegas `IsHunting`, usado como interruptor global. Resetear memoria, eventos, confianza, timers, cachés, índice de punto y navegación; distinguir preparación inactiva de colocación en NavMesh al aparecer. Comprobar resultado de Warp con filtro del tipo/áreas y radios acotados; no mover a otra sala silenciosamente. **Dependencias:** paso 1.
3. **Resolver patrulla determinista.** En Enemy y escena, dar prioridad a referencias explícitas; búsqueda por nombre solo como compatibilidad cuando falten. No generar puntos de respaldo duplicados en cada sesión. Configurar orden inicial desde un punto cercano válido; conservar posiciones salvo que sean inválidas o el recorrido no corresponda a la zona y se revise explícitamente. No confundir índices de los tres waypoints con IDs del grafo de diez nodos. **Dependencias:** pasos 1–2.
4. **Hacer efectivas las pausas.** Temporizador de inicio independiente, control `isStopped` de NavMesh y bloqueo de movimiento legado. Espera al llegar antes de elegir/enviar siguiente destino. Detener agente durante modal, llamada, pausa, Dormant y captura según su flujo, y reanudar solo cuando corresponda; evitar que un reset lo deje parado permanentemente. **Dependencias:** pasos 2–3.
5. **Centralizar transiciones y percepción.** Sincronizar Position/Yaw desde el Transform del agente antes de evaluar distancia/visión; resolver altura de ojos sin mezclar pies y torso. Guardar motivo de transición y origen del objetivo. Gates de activación antes de visión/captura/eventos. Reportes generan Investigating hacia un snapshot; Hunting por visión confirmada o excepción sobrenatural explícita. Mantener memoria sin leer posición actual fuera de visión, incluidos escondites. Ajustar confianza solo si el diagnóstico lo justifica. **Dependencias:** pasos 1–4.
6. **Cerrar búsqueda y fallos de ruta.** Validar pathPending, pathStatus, distancia finita y objetivo alcanzado realmente; ruta parcial/inválida no equivale a llegada. Tras búsqueda acotada, limpiar memoria y volver a patrulla. Ante waypoint inválido, saltarlo con aviso acotado; si no existe ninguno válido, idle seguro y diagnóstico, nunca usar jugador como destino de respaldo. Acotar reintentos/repath. Preservar AtDoor, Retreating y retirada pacífica con `RouteTo` del backend activo. **Dependencias:** pasos 3–5.
7. **Integrar y verificar regresiones.** Game aplica mismo arranque al aparecer, tras llamada y al reintentar, respetando advertencia. Añadir tests, conectar Inspector y documentar los puntos de patrulla. Rebake únicamente si se demuestra necesario, sin alterar geometría ni agentes globales por defecto. **Dependencias:** pasos 2–6.

# Verification & Testing
- Con Sueño 100, protagonista quieto y fuera de visión, sin reportes ni ruidos: cerrar advertencia, esperar exactamente la pausa inicial sin desplazamiento/captura y comprobar al menos dos tramos de patrulla sin destino derivado de PlayerCamera/PlayerPosition.
- Misma configuración inicial y distinto lugar del jugador oculto: mismo primer waypoint. No garantiza ignorar al jugador realmente visible después de la pausa.
- Llegada a cada punto: detención real durante 0,6–1,2 s; animación idle coherente; índice avanza una sola vez.
- Visión detrás de pared, puerta cerrada, fuera de cono y casillero: no Hunting por visión. A la vista y en rango: persecución tras confirmación. Captura solo durante gameplay habilitado, con oclusión/proximidad correctas.
- Ruido aislado: investigar snapshot; mover jugador fuera de vista no desplaza objetivo. Reporte correcto/incorrecto: investigar y conservar respectivos multiplicadores, sin caza instantánea gratuita.
- Perder visión y ocultarse sin ser observado: no revelar nueva ubicación ni entrada desconocida; finalizar búsqueda y retomar patrulla.
- Sueño 50, 49 y 0: conservar respectivamente ausencia de pings, estimaciones y seguimiento sobrenatural. Reintento restaura Sueño y percepción sin cachés anteriores.
- Agent nativo parado durante pausa, modal, llamada y captura; no basta con que Tick se omita. Al reanudar vuelve a moverse sin duplicar arranque.
- Tres reintentos desde persecución/captura: mismos spawn, primer punto y espera; sin rutas residuales ni fuentes/puntos duplicados.
- Waypoints nulos, array vacío, índice fuera de rango, punto fuera de NavMesh, isla desconectada, ruta parcial y todos los puntos inválidos: sin excepción ni búsqueda del jugador como fallback.
- Tests EditMode de transiciones/reset/selección de objetivos y PlayMode de pausa/agente/arranque según infraestructura. Cubrir backend legado si otras rutas todavía lo usan, sin reemplazarlo innecesariamente.
- Revisar altura visual y captura cara a cara; puerta bloquea navegación/visión coherentemente; retirada final pacífica alcanza objetivo usando el backend activo.
- Consola sin nuevos errores y prueba de humo del flujo hacia Realidad. Build Windows con perfil real solo después de tests, sin cambiar listado global de escenas.

## Criterio de aceptación de esta revisión
El guardia aparece en su spawn configurado, respeta la pausa inicial y comienza su patrullaje. Cambia hacia el protagonista solo por visión confirmada, investiga posiciones puntuales por estímulos y recupera patrulla al perder el rastro, salvo las excepciones sobrenaturales de Sueño ya existentes. Las referencias, esperas, pausas y reinicios son reproducibles. No reconstruir la escena ni ejecutar cambios hasta aprobar esta revisión.

---

# Revisión actual: puzzle de luces de emergencia y puerta falsa
**Alcance de la siguiente aprobación:** exclusivamente el puzzle, su iluminación y la apertura de PuertaFalsa descritos a continuación. Las revisiones anteriores son contexto histórico: no repetir la conversión del nivel, modificar la IA del guardia ni reconstruir la escena. No se han editado assets de juego durante esta planificación.

# Project Overview
- **Game Title:** Piso 13.
- **High-Level Concept:** Añadir un puzzle ambiental de cuatro botones de colores. Cada color representa un número editable; el jugador debe activar los números del 1 al 4 para habilitar un botón final que abre una puerta falsa con sonido.
- **Players:** Un jugador; conservar la IA existente sin rediseñarla.
- **Inspiration / Reference Games:** No especificadas; integrar en la experiencia actual.
- **Tone / Art Direction:** Terror en primera persona; luces de emergencia de colores reconocibles, brillo localizado y sin iluminar excesivamente el pasillo.
- **Target Platform:** Windows 64.
- **Screen Orientation / Resolution:** Escritorio horizontal; valores predeterminados verificados 1152 × 720 y resolución nativa habilitada. No cambiar ajustes de pantalla.
- **Render Pipeline:** URP 17.5.0, asset activo `Assets/Settings/PC_RPAsset.asset`, HDR habilitado; renderer `Assets/Settings/PC_Renderer.asset` en Deferred y PostProcessData asignado.
- **Unity:** 6000.5.5f1.

## Decisiones confirmadas por el usuario
- Secuencia obligatoria y siempre numérica: **1 → 2 → 3 → 4**.
- Editable en Inspector: **qué color representa cada número**, no el orden numérico.
- Correspondencias iniciales: **Azul=1, Rojo=2, Amarillo=3, Verde=4**. Por tanto, inicialmente se pulsan Azul → Rojo → Amarillo → Verde.
- Color incorrecto: reiniciar los cuatro pasos y apagar las luces e indicadores asociados.
- `Cinco`: indicador de puzzle completo, no un quinto paso.
- `PuertaFalsa`: apertura mediante giro alrededor de una bisagra.

## Alternativas valoradas
1. Activación independiente en cualquier orden: menor dificultad y respuesta inmediata, pero no cumple la secuencia solicitada.
2. Secuencia fija numérica con tabla color–número editable: **seleccionada**. Desde MDA, la correspondencia es la mecánica, descubrirla y ordenar pulsaciones es la dinámica y completar el panel aporta claridad y tensión. Reiniciar sin penalización adicional mantiene un reto de competencia (SDT) sin introducir castigos ajenos al pedido.
3. Arquitectura: controlador específico con referencias persistentes y adaptador pequeño al sistema de interacción existente, en lugar de reemplazar todo por un framework de puzzles. Menor impacto en teléfono, café, casilleros y puerta de oficina; exige pruebas de prioridad y consumo de interacción.

# Game Mechanics
## Core Gameplay Loop
1. Mirar un botón de color cercano y utilizar la interacción existente.
2. Resolver su número mediante la tabla serializada. Si coincide con el próximo paso, activar en conjunto:
   - Emisión del elemento luminoso de la lámpara de emergencia correspondiente.
   - Fuentes de luz reales en sus GameObjects de anclaje, del mismo color.
   - Brillo y luz pequeña del botón de color pulsado.
   - Emisión y luz pequeña del indicador numérico correspondiente en `PanelLucesPasillo`.
3. Mantener activadas las señales de los pasos aceptados. Estado inicial: luces del puzzle e indicadores apagados, conservando texturas/materiales visibles.
4. Si se pulsa un color cuyo número no es el siguiente, incluido un color ya aceptado durante la secuencia incompleta: apagar los cuatro grupos, apagar Cinco y volver a esperar el número 1. No reinterpretar automáticamente esa pulsación como comienzo de una nueva secuencia.
5. Al aceptar el número 4, mantener encendidos los cuatro grupos y activar `Cinco` como señal de completado. Color inicial propuesto de Cinco: verde, editable y no dependiente de la tabla.
6. No abrir automáticamente la puerta. El jugador debe mirar y pulsar `PanelLucesPasillo/BotonRojo_mesh`, utilizando el hijo GameObject preparado como anclaje.
7. Antes de completar el puzzle, el botón final no mueve la puerta ni reproduce sonido de apertura; ofrecer mensaje de bloqueo mediante el HUD actual. Pulsarlo prematuramente no reinicia los avances, porque no es un botón de color.
8. Después de completar el puzzle, las pulsaciones de color no reinician ni alteran el resultado. El botón final inicia una única apertura; pulsaciones adicionales durante/después de abrir no duplican sonido ni animación. La puerta queda abierta hasta reiniciar la sesión.

Estado propuesto: `NextRequiredNumber` (1–4), `IsComplete`, `DoorOpening`, `DoorOpened`. Separar configuración serializada de estado de sesión. Funciones orientativas: `PressColor(PuzzleColor color)`, `TryOpenDoor()`, `ResetSession()`, `ValidateConfiguration()`.

## Controls and Input Methods
- Backend confirmado en PlayerSettings: `activeInputHandler=1`, New Input System.
- Acción existente: `Turno0313.GameInput.Interact`, bindings E y botón sur del mando, con soporte de bindings personalizados.
- No añadir otra tecla ni un segundo lector de pulsaciones en cada botón. Reutilizar la acción y el despacho central del juego. Si se incorpora recepción nueva de input, usar `InputAction.performed`, suscripción/desuscripción simétrica y entrega al despachador; no duplicar el procesamiento existente por frame ni migrar todos los controles.
- Apuntar con la cámara, comprobar distancia editable y oclusión. Alcance inicial coherente con interacciones actuales, alrededor de 1,8–2 m, usando el mismo criterio para prompt y pulsación.
- Una pulsación solo activa un objeto. El puzzle consume la interacción aunque el color sea incorrecto o el botón final esté bloqueado, evitando que se ejecute como fallback `InteractDoor()` de la puerta de oficina.
- Bloquear interacción en CCTV, pausa, modal, llamada, captura, transición de casillero o jugador congelado; conservar prioridades especiales de teléfono/casillero existentes.

# UI
No crear Canvas, menús ni HUD nuevos. Reutilizar `CurrentInteractionPrompt` y `ShowNotification` de `P13RealidadGame`.

```text
Panel físico: conservar disposición espacial actual de Uno/Dos/Tres/Cuatro/Cinco.
Uno–Cuatro: color correspondiente al número cuando el paso se acepta.
Cinco: señal de completado.
BotonRojo_mesh: confirma apertura después del cuarto paso.

HUD existente al apuntar:
[E] Pulsar botón azul
[E] Abrir puerta falsa             (completo)
Completa las cuatro luces primero  (botón final bloqueado)

Inspector: P13EmergencyLightPuzzle
  Tabla de correspondencias
    Azul      Número: 1   Botón / Lámpara
    Rojo      Número: 2   Botón / Lámpara
    Amarillo  Número: 3   Botón / Lámpara
    Verde     Número: 4   Botón / Lámpara
  Indicadores: Uno / Dos / Tres / Cuatro
  Indicador completo: Cinco / Color / Intensidad
  Botón final / Puerta / Pivote bisagra
  Ángulo abierto / Duración / Clip de apertura
  Parámetros de luz y emisión por grupo
  Estado runtime (solo lectura)
  Validar configuración
```
Para cambiar la combinación se intercambian los números asignados a colores, manteniendo una permutación de 1 a 4. Rechazar números repetidos, fuera de rango o ausentes con diagnóstico claro; no corregirlos silenciosamente. Mostrar gizmos de alcance luminoso e interacción al seleccionar.

# Key Asset & Context
## Hallazgos verificados en la escena actual
- Escena activa y guardada: `Assets/Piso13/Scenes/Piso13 Realidad.unity`, sin cambios pendientes al inspeccionarla.
- Existen `luz_emergencia_amarilla`, `luz_emergencia_azul`, `luz_emergencia_roja`, `luz_emergencia_verde`. Todas son instancias de `Luz_Emergencia.fbx` con visual `group19_pSphere12` y dos GameObjects vacíos de anclaje por lámpara, algunos bajo el visual y otros directamente bajo la raíz.
- Las raíces de esas lámparas están lejos del visual por offsets del modelo. **Utilizar las posiciones de los anclajes preparados**, no colocar luces en el origen de la raíz ni normalizar transforms del FBX.
- Existen `boton_amarilla`, `boton_azul`, `boton_roja`, `boton_verde`, con hijo GameObject preparado. Los botones no tienen collider de interacción propio en el inventario revisado.
- Existe otro `Boton_Puerta_Falsa` exactamente superpuesto con `boton_amarilla`. No conectarlo como quinto botón ni borrarlo automáticamente: diagnosticar su estado y evitar collider/visual duplicado al implementar, conservando el original salvo ajuste explícito necesario y revisado.
- `PanelLucesPasillo` contiene `Base_mesh`, `BotonRojo_mesh`, `Uno`, `Dos`, `Tres`, `Cuatro`, `Cinco`. Tiene escala mundial no uniforme aproximada `(4.84, 4, 4)`.
- `Tres/Sphere` es referencia de tamaño, con renderer y SphereCollider. Radio local del collider 0,5; escala mundial aproximada `(0.0484, 0.04, 0.04)`: referencia de radio máximo mundial aproximado **0,0242 m**, no 0,5 m. La esfera es ligeramente elipsoidal por la escala heredada.
- No hay fuentes de luz del puzzle todavía. Iluminación existente: **23 Lights**, todas Realtime: 21 Point de habitaciones (9 activas con intensidad 0,38/range 8 y 12 inactivas con intensidad 0,32/range 7), una Point `LuzPuertaOficina` activa (0,65/range 8,5), una Spot `Linterna` activa (12/range 22, sombras Soft). Los Point no tienen sombras. Ninguna Directional detectada. Ambiente Flat, intensidad 1; no hay LightingSettings asignado. No se necesita bake para las luces conmutables solicitadas.
- `PlayerCamera`: HDR habilitado, `renderPostProcessing=false`, volume mask Default. No Volume encontrado en la escena. Existe perfil predeterminado de pipeline, pero no modificarlo: se han visto entradas ajenas/test en ese asset.
- Materiales del puzzle: URP/Lit, emisión negra y compartidos por instancias. Lámpara y botón son una sola malla/material; el panel comparte material entre base e indicadores. Evitar encender todo el objeto, toda la base o todas las instancias del mismo color accidentalmente.
- `PuertaFalsa`: MeshRenderer y BoxCollider, instancia de FBX, posición aproximada `(-5.24, 1.62, 2.75)`, tamaño de bounds `(2.08, 4.30, 0.52)`, escala `(1,2,2)`. No se observó controlador ni bisagra; el pivote de giro deberá prepararse preservando su pose cerrada.
- Clip real confirmado: `Assets/Piso13/Resources/Audio/P13_Door_Open.wav`, duración aproximada 1,15 s. `P13RealidadAudio.Spatial(string file, Vector3 pos, float gain=1, float pitch=1)` ya proporciona sonido 3D y ruteo a Effects.
- `P13RealidadGame` usa interacción central y fallback de puerta de oficina. El movimiento actual del jugador resuelve colliders físicos; la IA usa NavMesh según la revisión anterior. No confundir PuertaFalsa con `World.OfficeDoor`/`DoorClosed`.
- El reset llama a StopAllCoroutines de MonoBehaviours bajo WorldRoot y restaura snapshots de transforms. Integrar reset explícito del puzzle después de restauración y configurar pivote persistente antes de capturar snapshots.
- `P13RealidadWorld` controla solo luces de `SceneBindings.Lights`. Mantener las luces nuevas fuera de esa lista para evitar sobrescrituras o presupuesto que las apague.

## Dependencias e impacto
Dependencias y dependientes consultados con `AssetDatabase.GetDependencies` y búsqueda de consumidores, porque no hay herramienta dedicada de dependencias expuesta en esta sesión.
- Los materiales originales LuzEmergencia y Boton_Puerta_Falsa también se usan en `EscenarioPasillo.unity`: crear variantes del puzzle, no modificar originales.
- El audio de apertura también se utiliza en `Turno_Piso13.unity` y `Greybox_Base.unity`: reutilizar sin editar clip/importación.
- Game y SceneBindings son consumidos por Realidad y una escena `_Recovery`; cambios de integración deben ser opcionales cuando no exista puzzle. No editar la copia de recuperación.
- Antes de editar cada asset existente, actualizar análisis de impacto y consumidores. No modificar paquetes, FBX, texturas originales, perfiles globales ni ajustes de otras escenas.

## Archivos propuestos
Crear bajo `Assets/Piso13/Scripts/Realidad/`:
- `P13EmergencyLightPuzzle.cs`: tabla color–número, validación, secuencia, completado, reset y referencias a grupos/puerta.
- `P13PuzzleButton.cs`: identidad de botón de color o final, collider/anclaje y entrada al controlador; sin input independiente.
- `P13PuzzleLightGroup.cs`: renderers, fuentes Light, colores e intensidades de estados apagado/encendido; reutilizar para lámparas, botones e indicadores.
- `P13FalseDoor.cs`: bisagra, pose cerrada, ángulo/duración editables, apertura única, pausa y reset.
Crear bajo `Assets/Piso13/Editor/`:
- `P13EmergencyLightPuzzleEditor.cs`: Inspector, validación y gizmos; herramienta de configuración explícita e idempotente con Undo si facilita conectar los objetos.
- Pruebas de lógica/escena bajo carpeta Editor o Tests según infraestructura real, sin introducir assemblies que rompan referencias a Assembly-CSharp. Ya hay smoke tests de editor; no se verificó un assembly específico de NUnit para Piso13.
Modificar mínimamente:
- `P13RealidadGame.cs`: despacho/prioridad, prompts, pausa y reset del puzzle.
- `P13RealidadSceneBindings.cs`: referencia opcional al puzzle y validación local cuando esté asignado.
- `Piso13 Realidad.unity`: componentes, luces sobre anclajes existentes, colliders de interacción, referencias, pivote, Volume y postprocesado de cámara.
Crear recursos locales:
- `Assets/Piso13/Materials/Realidad/PuzzleLuces/`: variantes URP/Lit, conservando texturas y habilitando _EMISSION.
- Máscaras de emisión locales cuando el visual incluya carcasa y difusor en una única malla, para limitar el brillo al elemento luminoso; inspeccionar UV/albedo antes de autoría. No emitir toda la carcasa por conveniencia.
- `Assets/Piso13/Settings/P13EmergencyLightsVolumeProfile.asset`: perfil exclusivo con Bloom sutil; no duplicar el perfil global completo.
- Pivote persistente `PuertaFalsa_Pivot`; nuevos anclajes solo donde no existan (por ejemplo Cinco), conservando posiciones mundiales.

# Implementation Steps
1. **Baseline y validación antes de editar.** Actualizar dependencias, cambios pendientes, consola, jerarquía completa, capas/colliders y referencias. Revisar acceso físico al botón final y hueco de puerta, paredes/bloqueos superpuestos y datos NavMesh. Capturar aspecto inicial y poses actuales. Determinar collider del duplicado amarillo y conservarlo fuera del puzzle. **Dependencias:** ninguna; aprobación de esta revisión obligatoria.
2. **Implementar estado puro y configuración.** En P13EmergencyLightPuzzle y P13PuzzleButton, separar enum de color e índice numérico; validar permutación completa 1–4. Inicializar tabla Azul1/Rojo2/Amarillo3/Verde4. Implementar aceptación de paso, reinicio por error, completado y botón final; después de completar, ignorar botones de color. Añadir tests de lógica antes de conectar visuales. **Dependencias:** paso 1.
3. **Preparar emisión y luces por grupo.** Crear variantes persistentes con keyword _EMISSION habilitada, conservar textura/color base y controlar _EmissionColor por renderer/grupo sin alterar sharedMaterials originales. Usar MaterialPropertyBlock compatible con el shader y preservar valores ajenos, o instancias runtime cacheadas y liberadas si fuera necesario; no llamar renderer.material repetidamente. Añadir Point Realtime en los dos anclajes de cada lámpara y uno por botón/indicador donde corresponda. Colores HDR editables y rangos/intensidades separados entre lámparas, botones e indicadores. Sin sombras por defecto para fuentes pequeñas; no tocar linterna/luces originales. **Dependencias:** pasos 1–2.
4. **Aplicar referencia de tamaño e iluminación.** Respetar Tres/Sphere como referencia mundial, no copiar su escala local a otro parent. Registrar radio inicial aproximado 0,0242 m para gizmo de referencia y alcance inicial de indicadores; exponer Light.range en metros independientemente del tamaño del difusor. Un radio tan pequeño apenas iluminará superficies fuera del indicador: verificar visualmente y permitir ajuste manual, sin prometer que tamaño de esfera equivale a extensión de Bloom. Reutilizar los vacíos existentes de Uno/Dos/Cuatro y anclaje final; crear el de Cinco si falta. Excluir Sphere de iluminación del puzzle y de raycasts/colisión funcional mediante deshabilitar sus componentes de prueba conservando el GameObject de referencia, con Undo. **Dependencias:** paso 3.
5. **Configurar Bloom local a la escena.** Crear Volume global en Default y perfil exclusivo con Bloom, tint blanco para preservar cada color; intensidad moderada, threshold inicial alrededor de 1 y scatter alrededor de 0,5–0,6 como puntos de partida. Habilitar overrides, guardar componentes como subassets reales y verificar persistencia. Habilitar postprocesado en PlayerCamera y confirmar volume mask/PostProcessData/HDR. No cambiar PC_RPAsset, PC_Renderer ni DefaultVolumeProfile por defecto; evaluar efecto sobre linterna y otros elementos brillantes. **Dependencias:** pasos 1 y 3–4.
6. **Integrar interacción con el juego.** Añadir referencia opcional en SceneBindings y conexión en Game. Preparar colliders pequeños en zonas pulsables/anclajes, que no bloqueen el caminar, y capas compatibles con raycasts. Usar primer impacto visible y evitar SphereCast que alcance botón a través de paredes u otro botón. Conservar teléfono/casillero, aplicar gates y consumo único antes del fallback de oficina. Resolver prompts con mismo objetivo/distancia. Si se añade callback de acción, encolar/consumir una sola solicitud en el despachador y desuscribir al deshabilitar; no disparar a la vez desde callback y WasPressedThisFrame. **Dependencias:** pasos 2–4.
7. **Implementar bisagra y apertura sonora.** Crear pivote persistente junto al borde de PuertaFalsa, conservar posición/rotación/escala mundial al reparentar y respetar instancia FBX. Exponer eje local de bisagra, ángulo firmado (propuesta inicial 90° hacia espacio libre) y duración (aproximadamente 1,15 s inicial, editable). Animar con tiempo de gameplay y pausar cuando la sesión se congele, no solo al cambiar timeScale. Reproducir P13_Door_Open una sola vez desde la posición de puerta utilizando P13RealidadAudio.Spatial y volumen Effects. Collider acompaña la hoja giratoria; comprobar hueco libre. No usar InteractDoor ni cambiar DoorClosed de oficina. **Dependencias:** pasos 1–2 y 6.
8. **Coherencia de navegación y reset.** Integrar ResetSession después de restaurar transforms y detener corutinas. Restaurar pose cerrada, progreso, emisión, fuentes, Cinco y flags; evitar reinicio parcial con puerta a medio abrir. Mantener separación de luces respecto de SceneBindings.Lights. Si NavMesh incluye la puerta como obstáculo estático, ajustar únicamente su representación dinámica: carve/obstáculo apropiado y, si se demuestra necesario, rebake de la escena con el hueco base transitable y puerta dinámica. Un BoxCollider giratorio por sí solo no actualiza NavMesh. No retirar paredes del hueco ni alterar rutas globales sin necesidad verificada. **Dependencias:** pasos 3–7.
9. **Pruebas y documentación de Inspector.** Ejecutar verificaciones, comparar visuales y corregir intensidad/rango sin lavar colores. Documentar cambio de correspondencia mediante intercambio de números, parámetros de cada grupo, referencia de Sphere y configuración de bisagra. Guardar/reabrir la escena y comprobar recursos. **Dependencias:** pasos 1–8.

# Verification & Testing
## Lógica y configuración
- Inicialmente: todas las luces del puzzle apagadas, Cinco apagado, puerta cerrada.
- Azul → Rojo → Amarillo → Verde: aceptar 1 → 2 → 3 → 4; cada paso enciende exactamente su lámpara, botón e indicador, conservando los anteriores.
- Cambiar, por ejemplo, Azul=3 y Amarillo=1: exigir Amarillo → Rojo → Azul → Verde sin editar código; Uno muestra amarillo y Tres azul.
- Color incorrecto en pasos 1, 2, 3 y 4: apagar todos los grupos, Cinco y volver al primer paso; no encender el incorrecto ni autoaceptarlo al reiniciar.
- Repetir un color antes de completar: mismo reinicio. Pulsaciones de color después de completar: resultado preservado.
- Tabla con números duplicados, 0/5, color duplicado, referencias nulas: diagnóstico útil, controlador seguro y sin abrir puerta.
- Botón final antes de completar: no apertura/sonido ni pérdida de progreso. Al completar: Cinco enciende, pero puerta espera confirmación.
- Botón final varias veces o mantenido: una apertura y un sonido, sin doble evento.

## Interacción y visuales
- E y mando/binding personalizado producen una sola acción; UI y acción coinciden en objetivo y alcance.
- No interactuar atravesando paredes, desde CCTV, pausa, llamada, captura o casillero. Pulsar puzzle no cambia puerta de oficina.
- Dos botones superpuestos junto al amarillo no producen doble render/hit ni quinto paso accidental; no se borran objetos sin revisión.
- Cada lámpara ilumina desde sus anclajes, no desde la raíz desplazada. Colores independientes aunque los originales compartan material.
- Solo difusores/botones/indicadores previstos brillan; carcasa/base no emiten por completo. No cambia EscenarioPasillo.
- Indicadores pequeños no mezclan colores por rangos excesivos. Verificar radio mundial no uniforme de Sphere y que su collider de prueba no intercepta interacción.
- Todos los grupos simultáneos permanecen iluminados y no son apagados por UpdateLights. Revisar coste de las luces adicionales superpuestas en Deferred; evitar sombras extra innecesarias.
- Bloom visible en Game View, sin desaturación fuerte ni sobreexposición de linterna. Perfil persiste al salir de Play y reiniciar editor; cada override existe como subasset.

## Puerta, pausa y reinicio
- La puerta gira alrededor de un borde real, no su centro, sin saltar de posición ni deformarse por escala no uniforme.
- Apertura con sonido 3D P13_Door_Open; verificar volumen Effects y mute existente.
- Cerrada bloquea jugador; abierta permite paso real sin pared/bloqueo invisible. Collider de hoja acompaña el giro. IA respeta puerta dinámica si puede acceder a esa zona.
- Pausar y llamada durante apertura: movimiento detenido; al reanudar continúa sin disparar segundo sonido. Reinicio durante apertura deja puerta cerrada y luces apagadas.
- Reiniciar tres veces desde progreso parcial, completado y puerta abierta: misma configuración, sin fuentes/materiales/colliders duplicados ni suscripciones residuales.
- Guardar, cerrar y reabrir: tabla, materiales, referencias, Lights, Volume y pivote conservados; Play no reconstruye el puzzle.
- Consola sin nuevos errores/Missing Scripts. Probar café, teléfono, casilleros, reportes, puerta de oficina y transición de escena existentes.
- Tests automatizados según infraestructura disponible: estado/permutaciones/reset en editor y pruebas de humo de interacción, luz y puerta en Play. Build Windows con perfil real solo tras pruebas, sin cambiar listado global de escenas ni instalar paquetes.

## Criterio de aceptación de esta revisión
La secuencia siempre sigue los números 1–4, con correspondencias de color editables en Inspector. Las lámparas, botones e indicadores brillan y producen luz del color correcto desde los anclajes preparados; un error reinicia los cuatro grupos. Cinco comunica completado. Solo entonces BotonRojo_mesh abre PuertaFalsa mediante bisagra y reproduce P13_Door_Open una vez. Persistencia, colisión, pausa y reset funcionan sin alterar otras escenas ni reconstruir el nivel. Implementación pendiente de aprobación.