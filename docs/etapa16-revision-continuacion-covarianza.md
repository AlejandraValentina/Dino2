# Dino2 Etapa 16, revisión de continuación y covarianzas

La rama local `stage16/calibration-final` parte de `3781be6ffd4db973c5e0fc59a336806c22173f30`. El SHA-256 del ZIP r3 se comprobó contra `8401060DD6AB09BB0E731F8FF12BCBD4D9C762D825C22CB79F919B5BC2AE2E1C`. Los resultados de esta revisión son de desarrollo y verificación de software.

## Continuación

`Dino2.Cli --continue-physical campaña.json resultado.json ejecución.checkpoint.json` restaura el checkpoint de la búsqueda. En Desktop, abra la misma campaña física y pulse **Continuar desde checkpoint…**. La campaña JSON también acepta `resumeMode: "continue"` junto con `resumeFrom`. La continuación exige la misma campaña efectiva, presupuesto, semilla, configuración, runtime y módulos de producción.

El checkpoint v4 registra la propuesta pendiente, el vector local, el cursor, los pasos, el mejor resultado, las reservas y contadores por arranque, los fallos, y las cachés FIFO de evaluaciones y covarianzas. El optimizador consume todos los números aleatorios al construir los arranques. La lista ordenada captura el efecto del generador y la búsqueda restante carece de sorteos. Un fallo de proceso puede dejar sin confirmar la evaluación en curso. Al reabrir se ejecuta desde la propuesta pendiente del último archivo confirmado. El cálculo posterior de diagnósticos y la publicación del resultado se pueden repetir si se interrumpen después de finalizar la búsqueda. `exact-replay` y `approximate-restart` siguen disponibles con sus semánticas anteriores.

## Covarianza de mapas y soporte estadístico

`marginalizedCdMaps` selecciona por ruta mapas nativos instalados, por ejemplo `["transfer.dischargeMap"]`. Se exige cobertura observada completa y coincidencia de origen, coordenadas, orden, dirección y centros de los nodos que se propagan. Para obtener la covarianza en unidades absolutas de Cd, el instalador aplica la transformación de primer orden de log(Cd) mediante el producto de los Cd centrales. Los coeficientes ligados a parámetros, incluido un nodo fijado temporalmente en un perfil, quedan fuera de la propagación del mapa. El servicio rechaza correlaciones declaradas entre nodos propagados y ligados. Un modelo jerárquico de esos casos tendría que representar la distribución conjunta o su condicional, incluyendo la variación de la media condicional. Los bloques de mapas seleccionados se tratan como fuentes independientes. También se pueden declarar directamente coeficientes fijos en `measuredInputs` y proporcionar la covarianza conjunta ordenada en `measuredInputCovariance`, con unidad `1`. Las rutas de una fuente se contabilizan una vez.

Se evalúa el solver activo con las perturbaciones de estos coeficientes y de la geometría declarada. El likelihood utiliza la covarianza instrumental y la contribución de entradas fijas `H' Σ H'ᵀ`. Los priors escalares declarados se siguen evaluando como observaciones independientes de parámetros. La comparación de candidatos usa el término log-determinante cuando la covarianza depende del vector. Las derivadas de la covarianza contribuyen a la información Fisher local. Los proyectos históricos conservan su comportamiento por defecto y el archivo del ajuste conserva la covarianza estimada de los parámetros libres. [Ley de propagación de incertidumbre de NIST](https://www.nist.gov/pml/nist-technical-note-1297/nist-technical-note-1297-appendix-law-propagation-uncertainty)

Los rangos y residuos fuera de soporte se evalúan después de estandarizar por las incertidumbres nominales de los canales. Los diagnósticos guardan las escalas, los autovalores estandarizados y la norma estandarizada fuera del soporte. El umbral relativo de rango es `1e-10`. Una discrepancia fuera del soporte que supera la tolerancia relativa de `1e-9` produce `CovarianceSupportMismatch`. Si una perturbación para Fisher cambia el soporte resoluble se devuelve `CovarianceSupportChanges`.

La integración retirada en r3 reportó un objetivo de aproximadamente `9.21e15` en el mismo coeficiente que la recuperación de referencia. Para un residuo y una covarianza instrumental positiva definidos, añadir una covarianza semidefinida positiva solo puede reducir la contribución cuadrática. El log-determinante debe examinarse por separado. Esto permite auditar la discrepancia comprobando primero el residuo, el centrado y la varianza instrumental efectiva. El expediente conservado no contiene el código retirado ni los términos de aquel objetivo, por lo que la causa exacta queda sin verificar. El operador nuevo limita la propagación a entradas fijas declaradas y conserva el presupuesto instrumental.

## Alcance de observación

- 2T mono. La temperatura axial media de pared sale de los estados del mallado de conductos. Las conductancias hacia ambiente y capacidades de pared por metro se vinculan al modelo térmico que ya integra el solver. El calor de conductos es un balance agregado de intercambio externo según la convención del solver.
- 2T. Los nuevos canales de lámina y barrido usan la diferencia de presión que actúa sobre la lámina, la carga modal, los impulsos de contacto, el marcador fresco y las magnitudes de la zona de chorro cuando existe. Se rechazan campos de lámina dinámica o chorro ausentes.
- 4T mono. El calor liberado y el calor de pared pueden consultarse en el ciclo o a un ángulo explícito. Los trabajos bruto, de bombeo, neto y de fricción salen de sus acumuladores físicos.
- Redes. Los refinamientos aplican los controles espaciales de los colectores en las rutas nativas de la configuración. Se distingue un control en su límite de una dimensión sin control.

## Reproducción

Ejecute `scripts/verify-stage16.ps1` desde un árbol limpio con el SDK requerido por `global.json`. Para la prueba de interrupción abrupta, ejecute `python scripts/verify-stage16-continuation.py <Dino2.Cli.exe> <campaña-F-69.json> <directorio-nuevo>`. Conserve el JSON y sus logs para comparar el prefijo confirmado y la secuencia restante.
