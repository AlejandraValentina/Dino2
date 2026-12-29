# Matriz funcional Dino2 2.6

Actualizado 29-12-2026, código candidato `db9505f`. Estado de software separado de validación experimental.

| Área | Estado | Evidencia / límite |
|---|---|---|
| Estudios y Pareto 2T | Completa en regresión automatizada | `verify.ps1` exit 0; 2T/regímenes físicamente fuera de dominio siguen excluidos. |
| Optimizador 4T multiparámetro | Implementado y verificado | Checkpoint con IDs estables, objetivos/constraints, reanudación; 38/38 diseño y 29/29 4T. |
| Dinámica de válvula | Preliminar | Resorte ingresado + estimación; no ensayo ni acoplamiento a ecuaciones de gas. |
| Wizard 2T/4T | Implementado | Guiado/avanzado, smoke 11 PASS y regresión UI completa. |
| Design Tools | Parcial | Se distingue cálculo conceptual de variables de solver; no todo control conceptual acopla. |
| CAD DXF | Parcial | Exportación existe; comprobación dimensional independiente pendiente. Sin STEP. |
| Multicilindro/turbo | Regresión automatizada completa | L4/V8/W12, matrices y Desktop pasaron; no implica validación experimental. |
| Diagnóstico/recomendaciones | Parcial | No se acredita recomendador unificado completo. |
| Rendimiento | Medido parcial | Métricas reales y cuello de calibración documentados; falta before/after y workers. |
| Release integral | PASS | 128/128 Core y etapas `verify.ps1`, exit 0. |
| Portable/Stage16 | Pendiente | Debe generarse desde commit final. |
| Validación experimental general | No demostrada | Evidencia disponible sólo cubre datos/fixtures específicos. |

Ninguna función parcial se considera completa por el solo hecho de compilar.
