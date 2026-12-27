# Búsqueda Pareto de diseño 2T

La CLI permite barrer uno o dos parámetros publicados por `TwoStrokeParameters` y comparar de dos a seis objetivos en la misma corrida por geometría. El buscador no altera el proyecto; la configuración base se abre y la salida se escribe en un JSON aparte.

## Solicitud

```json
{
  "project": "../examples/2t-125cc.json",
  "workers": 2,
  "axes": [
    { "parameter": "StingerLength", "minimum": 120, "maximum": 140, "step": 20 }
  ],
  "objectives": [
    { "kind": "PeakPower", "rpmStart": 4000, "rpmEnd": 6000 },
    { "kind": "FreshShortCircuitMass", "rpmStart": 4000, "rpmEnd": 6000 }
  ]
}
```

Las unidades de cada parámetro son las que publica `TwoStrokeParameters.Get(...)`; por ejemplo `StingerLength` usa mm. Las bandas deben coincidir con RPM de la grilla del proyecto. Objetivos: `PeakPower`, `PeakTorque`, `MeanPower`, `MeanTorque`, `TrappingEfficiency`, `ScavengingEfficiency` y `FreshShortCircuitMass`. Se maximizan los primeros seis y se minimiza la masa fresca neta expulsada. Los casos no convergidos u objetivos no finitos quedan fuera del frente con su motivo en la salida.

## Ejecución

```powershell
dotnet run --project src/Dino2.Cli -c Release -- --design-2t-pareto solicitud.json resultado.json
```

El resultado JSON incluye los vectores, scores, elegibilidad, exclusiones, frente y tiempo. Ctrl+C cancela. Es una grilla exhaustiva con máximo actual de 96 variantes y dos ejes, no un optimizador adaptativo. Para mantener la comparación reproducible, archivar solicitud, proyecto, versión/commit y advertencias de dominio.
