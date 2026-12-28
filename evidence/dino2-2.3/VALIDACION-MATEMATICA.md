# Verificación matemática — corte inicial

## Ejecutada

Comando reproducible:

```powershell
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --scavenging-reference-closures
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --blair-scavenging-bank
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --blair-thermodynamic-bank
```

Resultados observados:

- `SCAVENGING_REFERENCE_CLOSURES=PASS`; SE analítica, límites físicos y routing de selector.
- Mezcla perfecta en ciclo a 4000 rpm: `Balance.EnergyJ=−4.690e−13 J`, tracer `1.626e−19 kg`; potencia y fresco atrapado coinciden con la ruta base dentro de las tolerancias de A/B.
- Regresión 2T existente: `PASS`; replay Blair `PASS` en 8500/11500/13500 rpm, SCRE/YAM6 y refinamientos 1x/2x/4x.
- Banco Blair 1990: SCRE `SE=0.871578`, `TE=0.622556`, pureza de escape `0.795653` a `SR=1.4`; refinamiento y pendientes impresas pasan.
- Banco termodinámico Blair: masa/especies/tracer conservados en compresión, expansión, intercambio, bypass, reversión, nacimiento y agotamiento; el residual energético del banco de agotamiento fue `2.015e−8` relativo.

## Fallo que permanece abierto

La ejecución exploratoria de los modos `PerfectDisplacement` y `DisplacementThenMixing` falló cerca de 216° y 256° respectivamente al aproximarse la masa de la zona bulk a cero. El paso Heun descendió a alrededor de `1e−10°`. Ahora la prueba confirma que `Validate()` bloquea esas configuraciones con diagnóstico explícito. Hace falta un evento de agotamiento/cambio de representación con conservación de energía, masa, especies y tracer y una prueba de periodicidad después del evento.

No se afirma convergencia de malla/tiempo para un modo que no completa el ciclo. Tampoco se ejecutó Release integral, campaña X30 ni portable.

