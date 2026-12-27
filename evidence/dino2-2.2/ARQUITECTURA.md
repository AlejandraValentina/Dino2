# Arquitectura

`TwoStrokeStudy` conserva construcción de variantes, validación de configuración, emparejamiento de espaciamiento de ductos, caché de configuraciones iguales, paralelismo y solver. `TwoStrokeParetoDesign` agrega objetivos, filtros de factibilidad y dominancia; cada configuración única se simula una vez. La UI sigue en `TwoStrokeStudyPanel`, comparte las gráficas, diagnóstico, verificación, guardado y aplicación A/B.

`TwoStrokeStudy.Run` acepta resultados terminados de un checkpoint compatible y emite snapshots. `TwoStrokeParetoDesign.Fingerprint` incluye base, ejes, objetivos y restricciones; Storage rechaza checkpoints con huella diferente y escribe por archivo temporal y reemplazo. Cancelar no invalida los candidatos terminados. Al reanudar, solo se calculan configuraciones faltantes.

La CLI y Desktop consumen la misma API Core. No se cambió el solver físico. El paralelismo respeta el máximo existente de `StudyPlan.MaximumWorkers`; el límite de grilla y el presupuesto de trabajo de `TwoStrokeStudy.Create` permanecen activos.
