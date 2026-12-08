# Dino2 · campaña experimental 13

Rama `feat/experimental-validation-13`, basada en `3cab714`. Campaña separada de la etapa homónima sobre aberturas parciales. El [informe.html](informe.html) integra las curvas, métricas, inventario, veredictos e incertidumbre. Los resultados de motor son **NOT VALIDATED**. El contraste TCC-III es sin ajuste y el X30 reproduce curvas previamente investigadas.

## Evidencia y decisiones

- [Protocolo fijado](protocolo.md) y [casos y limitaciones](casos.md).
- [Inventario](inventario.csv) y [matriz de calidad](calidad.csv). Son 27 referencias de la biblioteca anterior y cuatro referencias complementarias. A exige datos para una comparación independiente, B admite calibración parcial, C sostiene un contraste específico y D indica documentación insuficiente. Las fichas de catálogo provisionales conservan sus límites.
- [TCC-III](tcc-iii/fuente.md). Configuración `tcc-iii/engine.json` y archivo de presión congelado con hash. Comparación de 1440 puntos, pico, fase, trabajo y bombeo. Refinamiento y escenarios térmicos y de Cd sin ajuste.
- [X30](../real-engines/REPRODUCIR.md). Configuraciones de Fig. 9, potencia digitalizada Fig. 10, restricción Senior−Junior y estados faltantes por régimen. Se usa el plano de banco publicado. La campaña actual no ajusta parámetros.
- [Greeves 380](greeves/fuente.md). 41 filas de prestaciones de tablas originales y geometría básica por variante. Candidato 2T para ondas y contrastes reservados.
- [Capacidad predictiva](capacidad.csv), [presupuesto de incertidumbre](incertidumbre.csv), [métricas y revisión del solver](resultados.json). Los CSV de comparación contienen medidas, predicción y residuo punto por punto.
- [Continuación focalizada 13B](continuacion-focalizada.md) registra el diagnóstico por fase, identificabilidad, partición de Greeves, fuentes de componentes y el estado T09 sin reinterpretar los veredictos.
- Los CSV derivados de sensibilidad por fase y contraste Greeves se regeneran con `python evidence/experimental-validation-13/analisis-focalizado.py`.
- `calibracion-eindhoven.json` reproduce una calibración de reflexión de boca en banco digitizado. `calibracion-f69-sintetica.json` conserva el control de recuperación sintético.

## Reproducir desde el repositorio

Desde la raíz, con .NET 10, Python 3, NumPy y Matplotlib:

```powershell
New-Item -ItemType Directory -Force artifacts/etapa13-resultados | Out-Null
dotnet build Dino2.slnx -c Release
dotnet run --project src/Dino2.Cli -c Release --no-build -- --experimental tcc-iii . artifacts/etapa13-resultados/tcc.json
dotnet run --project src/Dino2.Cli -c Release --no-build -- --experimental x30 . artifacts/etapa13-resultados/x30.json
dotnet run --project src/Dino2.Cli -c Release --no-build -- --calibrate-acoustic examples/acoustic-eindhoven-digitized.csv artifacts/etapa13-resultados/eindhoven.json
dotnet run --project src/Dino2.Cli -c Release --no-build -- --calibrate-physical examples/physical-4t-friction-campaign.json artifacts/etapa13-resultados/f69.json
python evidence/experimental-validation-13/inventario.py
python evidence/experimental-validation-13/informe.py --tcc artifacts/etapa13-resultados/tcc.json --x30 artifacts/etapa13-resultados/x30.json --calibration artifacts/etapa13-resultados/eindhoven.json --synthetic artifacts/etapa13-resultados/f69.json --out artifacts/etapa13-resultados
pwsh -File scripts/verify.ps1
dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --shell-smoke artifacts/etapa13-shell
python evidence/experimental-validation-13/analisis-focalizado.py
```

En Desktop, abrir **Validación**, elegir el caso y seleccionar **Ejecutar comparación**. El barrido 2T puede tardar varios minutos. El gráfico conserva los puntos observados cuando el solver devuelve una condición fuera de su dominio y el JSON exportado incluye el motivo y la revisión de cálculo.

## Portable

Extraer el ZIP en una carpeta local. Abrir `Dino2.Desktop.exe` o ejecutar desde la raíz extraída:

```powershell
& ./Cli/Dino2.Cli.exe --experimental tcc-iii . tcc.json
& ./Cli/Dino2.Cli.exe --experimental x30 . x30.json
```

Los dos casos y el informe se incluyen bajo `evidence`. Comparar el hash SHA-256 del ZIP con el archivo compañero. El manifiesto interno `SHA256SUMS.txt` lista las huellas de los archivos empaquetados.
