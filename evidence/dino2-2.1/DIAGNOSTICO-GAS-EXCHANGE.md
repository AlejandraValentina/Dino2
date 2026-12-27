# Diagnóstico de intercambio de gases — Dino2 2.1

## Reproducción congelada de 2.0

Rama al iniciar: `feature/dino2-2.1-gas-exchange`, base `607e700d4f6916284eaf5d460a3f2e37caeeedd1`. Se usaron perfiles y datos que ya existían en el repositorio; no se reajustó ningún parámetro contra los puntos comparados.

| Banco | Resultado histórico reproducido | Medición / referencia | Diferencia relevante |
|---|---:|---:|---|
| X30 Senior, 20/20 RPM periódicas | RMSE 7,209 kW; MAE 6,658 kW; pico calculado 13,146 kW a 11.500 rpm | pico digitalizado 21,345 kW a 11.500 rpm | déficit de pico 38,4 % |
| X30 Junior, 15/20 periódicas | RMSE 7,022 kW; MAE 6,704 kW; pico calculado 7,556 kW a 11.500 rpm | pico digitalizado 15,503 kW a 11.000 rpm | déficit de pico 51,3 % |
| Cartwright 125, 11.740 rpm | histórico C 13.039,6 W; histórico D 13.038,6 W | aproximadamente 26 kW en la fuente reconstruida | déficit cercano a 50 % para esas entradas históricas |
| Ejemplo 125 cc Dino2, 4/5/6 krpm | 1,226 / 2,068 / 1,629 kW al eje | sin curva experimental declarada | control de ejecución únicamente |

El RMSE Junior excluye cinco puntos no convergidos por dominio, no por un error de ejecución: la fracción residual al encendido crece de 0,308 a 0,332 frente al máximo declarado 0,30 de oxidación parcial. La tabla completa está en `phase1-x30-summary.csv`; los puntos emparejados y balances están en `phase1-x30-matched.csv`.

La cifra de referencia anterior “Senior ≈7,06 kW” corresponde a 19 RPM (6.500–15.500): al excluir el punto Senior de 16.000 rpm, RMSE=7,0618 kW. Al incluir los 20 puntos medidos disponibles (6.500–16.000), RMSE=7,2086 kW. Ambos valores usan el mismo baseline y potencia al eje; la comparación anterior no había dejado explícita esa máscara. Se conservan y publican los dos, sin excluir el residual alto de 16.000 rpm en el resultado principal.

El patrón coincide con los estudios previos: carga fresca atrapada y eficiencia de atrapamiento bajas explican una fracción sustancial del déficit; pérdidas térmicas, fricción y detalles de la boca de escape mostraron efectos mucho menores en los ensayos documentados. La causa exacta no es identificable con las señales disponibles: faltan trazadores de especies y perfiles de presión sincronizados en todas las lumbreras de los motores X30/Cartwright. No atribuimos el error a ondas únicamente ni extrapolamos una mejora de potencia desde la calibración de barrido.

## Canales reproducidos

Los archivos por punto de `artifacts/dino2-2.1-baseline/x30/` contienen JSON, curva y traza angular. Cartwright tiene curva y traza en `artifacts/dino2-2.1-baseline/cartwright/`; `angular.csv` conserva presión y flujo en el muestreo de ciclo. El caso `examples/2t-125cc.json` exportó curva, traza para cada régimen y mapa de presión de escape en `artifacts/dino2-2.1-baseline/125cc/`.

Las trazas contienen presión de cilindro/cárter, flujos integrados y de puertos, inventario fresco, residual, pérdidas y balances según el esquema de exportación del proyecto. Presión por rama 1D solo existe cuando el proyecto define `IndependentTransfers`; no se interpreta un conducto agregado como medición individual. La presión no registrada por la configuración tampoco se reconstruye en el informe.

## Procedimiento

Desde `C:\dino2`:

```powershell
python evidence/dino2-2.1/run-campaign.py x30 --variant Historical --workers 4 --out artifacts/dino2-2.1-baseline/x30
python evidence/dino2-2.1/run-campaign.py cartwright --variant Historical --workers 2 --out artifacts/dino2-2.1-baseline/cartwright
python evidence/dino2-2.1/analyze-baseline.py
dotnet run --project src/Dino2.Cli -c Release -- --2t examples/2t-125cc.json artifacts/dino2-2.1-baseline/125cc/curve.csv artifacts/dino2-2.1-baseline/125cc/trace.csv artifacts/dino2-2.1-baseline/125cc/exhaust-pressure.csv
```

Ejecuciones registradas: `phase1-x30.{stdout,stderr}.log`, `phase1-cartwright.{stdout,stderr}.log`, `phase1-analysis.{stdout,stderr}.log`, y sus `.exitcode.txt`. Las tres terminaron con código 0. Stderr se conserva por separado; un aviso no equivale a fallo si el proceso termina 0. La reproducción puede tomar varios minutos y las trazas se escriben en `artifacts/` (ignorado por Git).

## Separación de evidencia

- **Verificación numérica:** periodicidad y balances que el solver reporta; las campañas congeladas mantienen las condiciones y tolerancias publicadas.
- **Comparación con datos:** X30 usa curva de potencia digitalizada y Cartwright usa los valores/figuras documentados en evidencia previa. La digitalización y la incertidumbre de lectura siguen siendo limitaciones.
- **Validación experimental:** incompleta. No hay una nueva campaña independiente de presión/caudal/especies que permita validar la mejora 2.1.
- **Resultado de esta fase:** reproducción sí; mejora predictiva contra motores instrumentados no demostrada.
