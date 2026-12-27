# Verificación del subsistema de combustión 2T

## Caso matemático independiente del solver

La función pública `Galindo2011Combustion.Estimate` se verifica con un vector calculado desde la Ec. 14 y pruebas de tendencia: aumentar densidad reduce duración; aumentar residuo aumenta duración y cambia `m`; el polo `x_r = 1/2,06` se rechaza. Para `ρ_ST=1,2 kg/m³`, `c_m=17 m/s`, avance `20°` y `x_r=0,05` el resultado es `Δα=37,059°` y `m=0,2058` (redondeo mostrado).

## Ciclo acoplado y convergencia temporal

Comando reproducible:

```powershell
dotnet run --project tests/Dino2.TwoStroke.Tests/Dino2.TwoStroke.Tests.csproj -- --2t-galindo
```

El banco recorre un caso **sintético** derivado de la geometría Cartwright, con cárter/transfer/admisión alterados para permanecer en el dominio de la correlación. Ejecuta la variante de 1.9 y la alternativa de 2.0, revisa periodicidad y balances de masa/energía, guarda diagnósticos del modelo y compara el paso máximo de 0,5° con 0,25°. Otro caso sintético de residuo alto verifica el rechazo explícito fuera de dominio. Estos resultados son verificación numérica, no validación experimental.

Resultados detallados y separación stdout/stderr: `galindo-focused.stdout.log` y `galindo-focused.stderr.log`.

## Alcance aún no verificado

La prueba no valida presión experimental de cilindro, transferencia térmica, NOx/HC, dispersión ciclo a ciclo ni predicción X30. El paso temporal se refinó en un único punto sintético; falta convergencia espacial y una matriz de velocidades del motor objetivo.
