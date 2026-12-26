# Verificación del objetivo HighTorqueLimitedLowLoss

## Ejecución reproducible

Solicitud: `high-torque-objective-request.json`. Desde la raíz del repositorio:

```powershell
dotnet run --project src/Dino2.Cli -c Release -- --design-4t `
  evidence/dino2-1.8/high-torque-objective-request.json `
  artifacts/dino2-1.8/high-torque-objective/checkpoint.json `
  artifacts/dino2-1.8/high-torque-objective/result.json
```

Resultado observado: exit code 0; algoritmo `opt-02-design-v3`; 3 evaluaciones contabilizadas (2 simulaciones únicas por deduplicación); 2/3 del presupuesto; Pareto `[0,2]`. Las tres filas fueron `Completed` y `Feasible`. Puntajes medios de torque en 3000–5000 rpm: 28,0382 Nm para la base (20°) y 26,6997 Nm para 10°. El segundo candidato aleatorio repitió la base. Como la base fue el mejor candidato, el CLI omitió comparación A/B y lo informó expresamente.

La prueba unitaria `Dino2.Studies.Tests` verifica además la definición matemática del objetivo: promedia torque en la banda alta, compara la banda baja contra la referencia y acepta exactamente la pérdida permitida; rechaza una pérdida que la excede. Resultado: 7/7 grupos PASS.

## Alcance de la evidencia

Esto verifica integración numérica del objetivo con curvas simuladas 4T y la clasificación del optimizador. No es validación experimental, no establece que una calibración de avance o torque sea predictiva y no demuestra una mejora física del motor real. El resultado JSON local es ignorado por Git; los parámetros y el resumen reproducible quedan versionados aquí.
