# Orquestador autónomo Dino2 v0.1

Runner local Node 24, conectado a OpenCode ACP de Qwen4 Local 0.4.13 y Basalt (127.0.0.1:8082). Usa una sola inferencia y almacenamiento separado. No altera la configuración global del plugin.

En PowerShell, desde C:\dino2:

    node tools/autonomy/controller.cjs probe
    node tools/autonomy/controller.cjs run
    node tools/autonomy/controller.cjs status
    node tools/autonomy/controller.cjs stop

Misión: docs/autonomy/MISSION.md. Inventario y plan generados por el director: docs/autonomy. El estado y logs persistentes están en .git/dino2-autonomy (no se suben). Se guarda cada etapa y los intentos bloqueados se conservan en ramas locales autónomas. Una tarea exitosa se integra por fast-forward solo tras revisión y compilación/tests seleccionados. Al finalizar todas, se ejecuta scripts/verify.ps1; un pendiente bloqueado deja el proyecto INCOMPLETO. Se puede reanudar un proceso interrumpido con run; no arranca automáticamente después de reiniciar Windows. STOP solicita cancelación sin borrar trabajo. No ejecutar otro agente que modifique el mismo checkout mientras el runner trabaja.

La revisión usa otra sesión del mismo modelo, no una validación por un modelo independiente. Las restricciones en solicitudes de permisos ACP no son aislamiento del sistema operativo; ejecutar solo con código de confianza y dentro de la copia específica. El acceso web del modelo depende de herramientas de OpenCode disponibles: fuentes ausentes deben registrarse como bloqueos, no inventarse. La verificación automática no acredita validación científica ni reemplaza revisión de interfaz/instalación. Verificar manualmente los resultados antes de distribuir comercialmente. No hacer push.
## Report-only regression routing

If a task has an accepted audit and exclusively changes its own regular report files, a concrete failing numerical suite creates a mandatory independent integration repair. The report remains pending at verification on its retained branch; no test is skipped. After repair and full integration verification, the report resumes verification without a repeated audit. A further failure escalates to the consultation mailbox. Code changes, build failures and unclear failures keep the normal verification path. Final verification is unchanged.


## Recuperacion de recursos y dependencias

Cuando ACP detiene una fase por RAM critica, se conserva la fase, rama, evidencia y ronda. El controlador espera sin inferencia: mantiene el piso del motor y exige tres muestras de memoria estable separadas por 10 segundos, con margen inicial de 1024 MiB sobre el piso y margen creciente ante recaidas. Si persiste dos minutos o se repite tres veces, escribe una consulta informativa Q-RESOURCE sin impedir recuperacion automatica. Las consultas Q-BLOCK siguen siendo obligatorias para bloqueos tecnicos reales. Las dependencias no aprobadas permanecen pendientes; el proyecto espera consultas o intervencion humana sin declararse incompleto por falta de tareas ejecutables. No se alteran pruebas, permisos ni criterios cientificos.


## Diagnostico del investigador

El investigador puede reproducir fallos de las siete suites de verificacion conocidas con comandos dotnet build/run estrictamente delimitados desde la raiz. Los dos selectores de entrainment existentes de Reactive son solo diagnosticos. No se autorizan otros proyectos, comandos compuestos, propiedades arbitrarias de MSBuild, ni escrituras de producto, ni busquedas fuera del repositorio. Las suites completas del verificador y auditoria independiente siguen siendo obligatorias. Los logs del verificador citados en el objetivo se leen directamente desde .git/dino2-autonomy/.


## Permisos: consulta antes de bloquear

El agente debe solicitar por Q-PERM-* el permiso minimo que considera indispensable, con motivo, alcance, alternativa segura y evidencia. Si ACP cancela una fase por denegacion, el controlador retiene la rama y escribe inmediatamente Q-BLOCK con el diagnostico y alternativas, sin gastar una ronda tecnica ni repetir la operacion. Una consulta sin respuesta deja la tarea pendiente (step consultation, status waiting en la consulta); las dependencias siguen pendientes y las tareas independientes pueden avanzar. RETRY reanuda la fase retenida dentro de los permisos vigentes. HUMAN_REQUIRED, respuesta invalida o presupuesto de consultas agotado producen un bloqueo humano real. Ninguna respuesta ampl?a permisos automaticamente.

Las consultas de permisos cuentan por causa concreta: hasta dos reintentos externos para la misma fase y causa, y hasta seis consultas con RETRY por tarea. Los antecedentes de RAM u otros bloqueos no consumen ese presupuesto especifico. El siguiente rechazo exige evaluacion humana, sin cambiar criterios de prueba.


## Decision humana explicita

HUMAN_REQUIRED, respuesta invalida o agotamiento del presupuesto de consultas ahora dejan la tarea pendiente de decision humana (step human-approval), sin ejecutarla ni cerrar sus dependencias. Solo una negativa expresa del propietario se convierte en status blocked. El operador puede registrar su decision con node tools/autonomy/controller.cjs decide ID APPROVE|DENY MOTIVO, exclusivamente tras confirmacion humana. El controlador aplica la decision a la consulta correspondiente al siguiente limite de fase; APPROVE solo permite reanudar con controles vigentes, no ampl?a permisos ni cambia pruebas. Las decisiones se guardan sin sobrescritura bajo .git/dino2-autonomy/human-decisions y no se aceptan desde respuestas del buzon.

## Reutilizacion de diagnosticos y continuidad

Los informes que detectan la misma suite y firma exacta de fallo sobre el mismo arbol de entradas cientificas comparten una reparacion pendiente; ambos conservan su revision y vuelven a verificar. Solo se excluyen archivos de entrega/licencia y controles/informes autonomos conocidos al identificar regresiones; la cache de verificacion independiente sigue siendo mas estricta. Al reanudar se archivan las investigaciones duplicadas pendientes en supersededRepairs, sin eliminar ramas, informes ni logs.

Cada fase guarda evidencia acotada de herramientas completadas y diagnósticos en .git/dino2-autonomy/*-phase-memory.json. Una repeticion exacta de dotnet run en una suite conocida se rechaza si ya hay un proceso equivalente activo o si se conserva salida de prueba con exit confirmado y mismas entradas de trabajo y binarios. Un comando pasado a background no se considera aprobado; si el exit no puede verificarse se permite volver a diagnosticar una vez finalizado. La cache de diagnostico no se usa para aprobar pruebas de integracion. Los selectores de Reactive incluidos en el programa son solo diagnosticos. No se amplian permisos: un rechazo de lectura simple o un fallo por falta de progreso puede reanudar la fase desde checkpoint local hasta dos veces, sin consumir ronda, antes de escalar. El presupuesto de fase tiene un límite adicional de 20 minutos sin herramientas activas; no corta una prueba cientifica en curso. La verificacion final y criterios de la mision no cambian.
