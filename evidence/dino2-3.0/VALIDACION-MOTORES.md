# Validación de motores de referencia

## Estado de datos

TCC-III, LJ465Q, X30 Senior/Junior, Cartwright 125 y los bancos adicionales tienen trazabilidad en `evidence/experimental-validation-13/`, `evidence/real-engines/` y `evidence/blair-engine-gas-dynamics-validation/`. Se conservaron procedencias, digitalizaciones, incertidumbres y decisiones de dominio de esas campañas. Los resultados generados durante desarrollo/históricos no son validación independiente nueva.

## Métricas

Las métricas se obtuvieron de CSV históricos versionados con régimen compartido y salida convergida. No son replays nuevos del candidato 3.0. No se rellenan números faltantes con estimaciones ni se eliminan puntos malos sin registro.

| Banco | Datos históricos | RMSE | MAE | Sesgo sim−banco | Cobertura / exclusión | Clase de evidencia |
|---|---|---:|---:|---:|---|---|
| TCC-III, presión de cilindro (`tcc-iii-comparacion.csv`, “Presión”) | 1440 puntos; 800 rpm / 95 kPa | 0,2485 bar | 0,1020 bar | +0,0931 bar | Curva completa; variante “Refinado” 1440 puntos RMSE 0,2486 bar. Identificador de sesión original pendiente. | Tutorial/OpenFOAM con procedencia publicada; NOT VALIDATED |
| LJ465Q | Caso proxy 5200 rpm | No se presenta como curva | — | — | 40,43 kW en proxy; no equiparar con medición bajo condición reconstruida | Histórico/documentado; NOT VALIDATED |
| X30 Senior, `x30-comparacion.csv` | 19 regímenes comunes, 6500–15500 rpm | 7,0618 kW | 6,5046 kW | −6,5046 kW | 19/19 resolvieron | Fig. 10 digitalizada y usada en desarrollo; no independiente |
| X30 Junior, `x30-comparacion.csv` | 15 observaciones válidas | 7,0218 kW | 6,7042 kW | −6,7042 kW | 15 válidas; conservar códigos y puntos `OutsideDomain` originales aparte | Fig. 10 digitalizada y usada en desarrollo; no independiente |
| X30 Senior, variante figura 9 (`x30-root-cause/INFORME.md`) | 19 RPM comunes | 7,1526 kW | 6,5772 kW | −6,5772 kW | 19/19 periódicos | Diagnóstico elegido frente a la misma Fig. 10, no validación |
| X30 Junior, variante figura 9 | 19 RPM comparados | 6,9537 kW | 6,6178 kW | −6,6178 kW | 14 periódicos; 5 `OutsideDomain` excluidos del RMSE y mantenidos registrados | Diagnóstico histórico, no validación |
| Cartwright 125 | Punto 11740 rpm | No se afirma RMSE de una curva | — | −8,18 kW (−31,4%) | Predicción histórica 17,82 kW frente a banco ≈26,0 kW; periodicidad base | Fuente académica; faltan parámetros/observables y dominio |
| Otros (Greeves, Blair, QUB) | Por expediente | No agregados | — | — | Métricas por expediente; conservar plano de medición y puntos no convergidos | Publicación/dataset según procedencia |

No se declara validación experimental general ni aptitud comercial predictiva. La comparación homogénea candidata 2.6/3.0 y el replay de todos los expedientes quedan pendientes; los valores anteriores no se atribuyen al binario final. Las pruebas Stage16 sintéticas no suministran independencia experimental.
