# Robustez numérica y de ejecución

La campaña guarda cada evaluación completa, soporta cancelación y reanudación, acota workers y reutiliza configuraciones idénticas. Los errores de dominio y resultados no convergidos se conservan como exclusiones con diagnóstico; no se interpolan para hacerlos factibles. El checkpoint contiene estudio, evaluaciones completas y huella del plan. Las instantáneas emitidas durante la búsqueda se marcan reanudables; al terminar se persiste una última instantánea que refleja `Cancelled` real del runner, para no mostrar una búsqueda acabada como cancelada.

La revalidación del candidato seleccionado usa `TwoStrokeStudy.Verify`: curvas de candidato y referencia A a escalas 1×, 2× y 4×, con malla espacial refinada, paso angular menor, tolerancia periódica ajustada hasta el mínimo soportado y comparación de veredicto. Los balances de masa/energía, composición, periodicidad y diagnóstico de solver ya se validan en los resultados 2T y el cargador de estudios. No se inventa una perturbación probabilística de condiciones: la UI actual no ofrece propagación Monte Carlo ni intervalos de incertidumbre del modelo.

Sensibilidad a parámetros se explora mediante candidatos vecinos de la grilla y debe interpretarse como sensibilidad muestreada, no derivada continua. La variación por discretización y el estado convergente se muestran por separado.
