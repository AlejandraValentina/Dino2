# Arquitectura, calidad y seguridad de almacenamiento

## Arquitectura observada

La solución separa `Dino2.Core` (ecuaciones, configuración y solvers sin WPF), `Dino2.Storage` (formatos, trazas/checkpoints y calibración), `Dino2.Cli` (ejecución reproducible) y `Dino2.Desktop` (WPF, wizard y vistas). El proyecto central no recibe formularios; CLI y Desktop llaman al mismo Core. Esta separación permite construir y auditar física fuera del ciclo de interfaz.

El Core contiene subdominios físicos independientes 4T, 2T, termochemistry/gas dynamics, multicilindro, supercharging y optimization. El crecimiento es grande y hace costosa la orientación; los casos y restricciones suelen ser explícitos, aunque algunos archivos 2T/`PhysicalCalibrationService` concentran lógica extensa y derivan métodos genéricos. No se detectó motivo para una reescritura arquitectónica: primero conviene extraer/probar reglas con cobertura de contrato y reducir asignaciones solo con perfil.

## Integridad y rutas

- `OutputPathGuard` resuelve identidad física de archivos existentes con handles Windows y compara serial de volumen/índice; verifica alias de hard links y junctions. Rutas aún inexistentes se resuelven contra el primer padre existente.
- Un lease usa archivos `FileShare.None` con claves de ruta física y orden estable para impedir colisión entre procesos.
- Storage serializa a archivo temporal exclusivo y luego reemplaza por rename/move, dejando el anterior si la publicación falla antes del cambio. Se conserva el patrón en varios formatos.
- Checkpoints guardan huellas de configuración/solver/identidad, cursor, presupuesto y runtime; la suite valida corrupción y cambios de presupuesto antes de continuar.
- La prueba focalizada del host pasó hard link, junction y concurrencia entre procesos. No logró crear symlink de archivo/directorio; pendiente de host con permisos. No se declara PASS de symlink.
- El portable distribuido es self-contained; el hash SHA-256 verifica integridad del ZIP y manifiesto de ficheros, no autenticidad de firma del proveedor. No se encontró firma Authenticode en evidencia de base; requeriría proceso externo de release/firma si es requisito.

## Pruebas/harness

Los proyectos `tests/*` son ejecutables de consola sin framework de test, por decisión histórica documentada. `dotnet test` puede terminar con código 0 sin ejecutar los grupos; CI debe invocar `dotnet run --project …` o DLL directamente y comprobar exit code + resumen. La campaña larga de calibración confirma por qué la telemetría y el timeout/cancelabilidad del harness importan. El test recibió marcas temporales de etapas, pero su verificación queda sujeta al rebuild/regresión.

## Límites de la revisión de seguridad

No se hizo fuzzing, análisis estático externo ni revisión formal de amenaza. No se inspeccionaron datos personales o credenciales. En el alcance leído, rutas y escrituras se tratan como datos no confiables con validación; las ecuaciones se rechazan explícitamente ante NaN/infinito y dominios no soportados. No se afirma ausencia de vulnerabilidades.
