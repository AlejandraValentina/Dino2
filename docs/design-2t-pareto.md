# Búsqueda Pareto de diseño 2T

La CLI barre uno o dos parámetros publicados por `TwoStrokeParameters` y compara de dos a seis objetivos en una corrida por geometría. El buscador abre la configuración base y escribe resultados en archivos aparte.

## Solicitud

```json
{
  "project": "../examples/2t-125cc.json",
  "workers": 2,
  "checkpoint": "campana.checkpoint.json",
  "axes": [
    { "parameter": "StingerLength", "minimum": 120, "maximum": 140, "step": 20 }
  ],
  "objectives": [
    { "kind": "PeakPower", "rpmStart": 4000, "rpmEnd": 6000 },
    { "kind": "FreshShortCircuitMass", "rpmStart": 4000, "rpmEnd": 6000 }
  ],
  "constraints": [
    { "kind": "MaximumPeakPressurePa", "limit": 9000000 }
  ]
}
```

Las unidades de cada parámetro son las que publica `TwoStrokeParameters.Get(...)`; por ejemplo `StingerLength` usa mm. Las bandas deben coincidir con RPM de la grilla del proyecto. Objetivos: `PeakPower`, `PeakTorque`, `MeanPower`, `MeanTorque`, `UsefulBandwidth`, `MinimumBsfc`, `TrappingEfficiency`, `ScavengingEfficiency`, `FreshShortCircuitMass` y `MaximumPressure`. Se maximizan potencia, par, banda útil y eficiencias; se minimizan BSFC, masa fresca neta al escape y presión máxima. `UsefulBandwidth` requiere banda; `usefulPowerFraction` es opcional y predeterminado a 0.8.

Restricciones: `MaximumPeakPressurePa`, `MinimumTrappingEfficiency` y `MaximumFreshShortCircuitKg`, con límite `limit`. No convergidos, dominio inválido, restricciones incumplidas y objetivos no finitos se excluyen con diagnóstico.

## Ejecución

```powershell
dotnet run --project src/Dino2.Cli -c Release -- --design-2t-pareto solicitud.json resultado.json
```

El resultado JSON incluye vectores, scores, elegibilidad, exclusiones, frente y tiempo. Ctrl+C cancela y conserva candidatos terminados. Al repetir la solicitud con `checkpoint`, la CLI reanuda solo si la huella SHA-256 de base, ejes, objetivos y restricciones coincide. Es una grilla con máximo actual de 96 candidatos y dos ejes, no un optimizador adaptativo. Archivar solicitud, proyecto, versión/commit y advertencias. Los resultados son predicciones del modelo, no validación experimental.
