# Optimización multiobjetivo 4T

`FourStrokeCamCampaign` convierte `CamDesignParameters` en el contrato `DesignCampaign`. `FourStrokeDesignEvaluator` valida la geometría/configuración, ejecuta el solver productivo 4T, reutiliza objetivos `StudyObjective`, clasifica inadmisibles/no convergidos/fallos y devuelve frente Pareto. El Core permite variar alzada intake/exhaust, duración, centro y LSA. Checkpoints son `DesignSearchState` JSON y la API existente soporta pausa, reanudación, progreso y revalidación ×1/×2/×4.

El panel de escritorio presenta una campaña de alzada de admisión con objetivos contradictorios potencia pico/torque medio, semilla fija y restricción dura de presión pico. Presenta clasificación, puntuaciones, frente y revalidación; “Aplicar” solo acepta un candidato elegible revalidado y el anfitrión incorpora ese resultado como variante B. El control de cancelar/progreso/reanudar checkpoint y edición UI de banda/restricciones/objetivos todavía está pendiente.

Verificación sintética repetible (seed 251024): 3 evaluaciones completas con 2 puntos RPM, 2 objetivos y frente Pareto `[2]`. La campaña verifica funcionalidad, no mejora experimental.

No se presentan como ya optimizables desde este nuevo panel todos los parámetros pedidos: longitud/sección/plenum/escape, temperatura, compresión, cargas de válvulas, BSFC/VE/bombeo como objetivos y filtros de dominio requieren ampliar la UI/campaña. La infraestructura genérica preexistente ya tiene objetivos y restricciones, pero su exposición 4T no se infiere de que exista en Core.
