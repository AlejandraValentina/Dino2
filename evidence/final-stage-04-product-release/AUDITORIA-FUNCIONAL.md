# Auditoría inicial de Desktop

Base de revisión **5d2a08d**. Se siguieron los puntos de entrada de WPF y las rutas de persistencia y exportación antes de modificar la interfaz.

| Componente revisado | Estado en la base | Acción de producto |
| --- | --- | --- |
| ShellWindow y EngineDocument | Navegación alojada, atajos, variantes y autoguardado por módulo. | Mantener la arquitectura y comprobar edición, vistas, reapertura y arranque autocontenido. |
| TwoStrokeWindow y TwoStrokeEditor | Barrido asíncrono con progreso, CSV, referencias y ciclo. Plantilla histórica, aviso genérico, curvas parciales y una TE ambigua en la tabla. | Usar MotorcycleTemplate solo para proyectos nuevos, etiquetar los niveles y presentar denominadores, diagnóstico y procedencia. |
| TransferFaceEditorWindow | Edición por cara, geometría y mapas Cd. Con Blair activo, las ramas creadas sin un identificador eran rechazadas. | Asignar identidad reproducible en las ramas nuevas y mantener las orientaciones y los identificadores existentes. |
| MultiTwoStrokeWindow | Simulación y estudio acoplados, fases, colectores y exportación. Se reconstruía el objeto durante la edición con riesgo de perder perfiles por cilindro. | Conservar las propiedades no expuestas durante la edición y aplicar los modelos de la plantilla a documentos nuevos. |
| FourStrokeWindow y MulticylinderWindow | Creación, configuración termoquímica y 1D, cálculo, cambios de unidad, gráficas, comparaciones, estudios y archivos históricos. | Mantener las rutas y ampliar la lectura del diferencial multicilíndrico y avisos de discretización. |
| ScientificOptionsWindow | Editor JSON SI para opciones de investigación. Barrido Blair personalizado, Cda, Wiebe explícita, correlación térmica y fricción 2T se podían declarar fuera de la interfaz editando proyectos o usando utilidades de CLI. | Incorporar estas selecciones al editor existente y dejar el flujo básico en controles gráficos. |
| CampaignWizard y StudyPanel | Asistente y estudios versionados con objetivos, restricciones, exclusión de inválidos, ranking y exportación. | Verificar las rutas existentes sin agregar algoritmos ni campañas experimentales. |
| ResultPresentation, gráficos y ExperimentalValidationWindow | Curvas, tablas y PNG; reproducciones de referencia TCC-III/X30. Faltaban el dictamen de etapa 3 y el contexto del prior nuevo. | Incorporar el dictamen y distinguir las reproducciones de referencia de la campaña congelada. |
| Almacenamiento y EVO | Guardado con SHA-256 y autoguardado; continuación EVO disponible en CLI. Las listas de perfiles deserializadas por separado podían impedir reabrir un resultado que correspondía al proyecto. | Comparar el contenido persistido si las instancias difieren y exponer la continuación EVO donde el solver entrega un estado. |

Las opciones experimentales avanzadas conservan el editor científico en JSON. La interfaz identifica el contrato activo y aplica su validación existente. Los esquemas gráficos técnicos y la arquitectura WPF se reutilizaron.
