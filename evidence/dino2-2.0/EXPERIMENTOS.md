# Experimentos de Dino2 2.0

## `galindo-focused`

El test `--2t-galindo` ejecuta:

1. Una referencia de la fórmula publicada con estado sintético fijo.
2. Tendencias respecto a densidad y fracción residual; singularidad rechazada.
3. Un motor sintético derivado de la geometría Cartwright. Se cambiaron admisión, transferencia y volumen mínimo de cárter para crear un estado calculado dentro del dominio (`x_r=0,0711`). No es una reproducción experimental de Cartwright.
4. La configuración equivalente con Wiebe prescrito 1.9 y con Galindo 2011 2.0.
5. Refinamiento del paso angular de 0,5° a 0,25°.
6. Cierres de ciclo de masa y energía y persistencia JSON de selección.
7. Un caso sintético de alto residuo que debe informar `OutsideDomain`.

Comando:

```powershell
dotnet run --project tests/Dino2.TwoStroke.Tests/Dino2.TwoStroke.Tests.csproj -- --2t-galindo
```

Los ficheros `.stdout.log`, `.stderr.log` y `.exitcode.txt` conservan la salida de la ejecución, con ambos flujos separados.

## Resultados e interpretación

El cambio de potencia 1.9→2.0 en el caso sintético solo muestra sensibilidad del solver a la nueva ley. No es una mejora predictiva observada porque el caso no tiene medición. El refinamiento temporal mide consistencia numérica de ese punto; no cubre convergencia espacial ni incertidumbre paramétrica.
