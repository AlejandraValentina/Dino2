# Rendimiento

El motor de búsqueda reutiliza cada `TwoStrokeSweep` entre todos los objetivos, evitando resolver el mismo diseño una vez por métrica. `TwoStrokeStudy.Run` ya paraleliza grupos con máximo de workers declarado y cancellation token; el nuevo API pasa ambas opciones. La ejecución focalizada de tres diseños a un régimen tomó 3.876 s transcurridos para la búsqueda, en el host disponible. No extrapolar ese número a grillas grandes: costo varía con RPM, ductos, paso angular, ciclos de convergencia y boost.

No se implantó caché persistente, checkpoints ni reanudación del optimizador Pareto. El límite de variantes 96 y dos parámetros es el del estudio actual; se conserva por costo/revisión y no se oculta. No se modificaron tolerancias ni se redujo resolución para mejorar el tiempo. No se presenta una medición de RAM comparativa porque no se instrumentó una campaña 2.0/2.1 equivalente.
