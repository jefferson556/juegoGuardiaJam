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