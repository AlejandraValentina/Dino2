# Rendimiento del cierre zonal 2T

## Cambio

`TwoStrokeSimulator` ahora reutiliza, por instancia, los arreglos temporales de especies de `ReadScavengingState` y de las tasas de cierre zonal. La fuente vacía del estado de una zona se comparte como arreglo estático de solo lectura. Ningún arreglo de trabajo se usa para guardar el estado conservado; los cierres y las tasas los consumen de forma síncrona en cada evaluación.

## Medición

Se midió el mismo punto de 5000 rpm, cuatro corridas consecutivas antes y cuatro después, con SDK .NET 10.0.404 y Release. La referencia no zonal y `PerfectDisplacement` usan el mismo `ports-v4`, configuración física y perfil. La tabla completa está en [RENDIMIENTO.csv](RENDIMIENTO.csv).

| Modelo | Asignación mediana antes | Asignación mediana después | Cambio | Conteo de pasos | Potencia de eje |
|---|---:|---:|---:|---:|---:|
| Sin zonas | 5.403 MB | 5.403 MB | +0.01% | 24 777 | 5064.687113674632 W |
| PerfectDisplacement | 46.459 MB | 27.276 MB | −41.3% | 30 631 | 6223.9693630608235 W |

Las cuatro repeticiones de cada caso devolvieron los mismos ciclos, pasos, evaluaciones y potencia antes/después. El tiempo de pared zonal no bajó en esta medición; no se afirma una aceleración. Los resultados sintéticos sirven como verificación de equivalencia y rendimiento, no validación experimental.

Comando de reproducción:

```powershell
.\.tools\dotnet\dotnet.exe run --project tests/Dino2.TwoStroke.Tests -c Release -- --stage7-profile
```

La ejecución completa de `Dino2.TwoStroke.Tests` llega a este banco de perfil y terminó con exit 0 tras el cambio. También pasó tres veces el banco focal `--scavenging-reference-closures`; sus balances y salidas constan en [DIAGNOSTICO-SOLVER-1D.md](DIAGNOSTICO-SOLVER-1D.md).
