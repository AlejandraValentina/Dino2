# Regresión integral de Dino2 2.0

## Identidad

- Rama: `feature/dino2-2.0-two-stroke-physics`
- Commit de producto probado: `06a7043699545644710da0a585fca9cbf94aadea`
- Configuración: Release, Windows x64, .NET 10
- Verificador: `scripts/verify.ps1` (sin modificar)
- Resultado global final: **PASS, exit code 0**

## Incidencia del controlador PowerShell

La primera ejecución de `scripts/verify.ps1` terminó con error del controlador al llegar a `CLI.2T`. El comando emitió a stderr el aviso de alcance histórico:

```text
LEGACY / NO PREDICTIVO · contorno ausente en el archivo histórico.
```

PowerShell 5.1 con `$ErrorActionPreference = 'Stop'` convirtió stderr nativo en `NativeCommandError` durante `& dotnet run`; el flujo terminó antes de que el script comprobara `$LASTEXITCODE`. La salida detallada muestra que `CLI.2T` alcanzó su línea de cierre de etapa. Esta ejecución se conserva como fallo del harness, código 1, en `REGRESION.log` y `REGRESION.stderr.log`.

Se reprodujo el comando final aisladamente con stdout y stderr redirigidos por `Start-Process`, sin cambiar parámetros:

```powershell
dotnet run --project src/Dino2.Cli -c Release --no-build -- --2t `
  examples/2t-125cc.json `
  artifacts/verification/2t-125cc-isolated.csv `
  artifacts/verification/2t-angle-isolated.csv
```

Resultado nativo: **0**. Se escribieron ambos CSV y el aviso permaneció en stderr. Evidencia: `CLI-2T-aislado.stdout.log`, `CLI-2T-aislado.stderr.log` y `CLI-2T-aislado.exitcode.txt`.

Una segunda invocación directa con `$PSNativeCommandUseErrorActionPreference = $false` reprodujo el mismo error del controlador, aunque volvió a completar la etapa CLI.2T. Está documentada por separado en `REGRESION-controlador.*`.

La corrida final completa usó `run-full-verify-captured.ps1`: un proxy para `dotnet` captura en paralelo ambos streams y espera al proceso dotnet raíz, propaga su exit code y deja `scripts/verify.ps1` intacto. El proxy conserva los streams sin descartar ni reescribir avisos. La suite terminó con **código 0**, registrado en `REGRESION-proxy.exitcode.txt`; `REGRESION-proxy.stdout.log` contiene todos los tiempos de etapa y `REGRESION-proxy.stderr.log` el stream de error de PowerShell. El aviso de CLI.2T quedó confirmado en la reproducción aislada anterior.

## Etapas de la corrida global aprobada

Los tiempos se copiaron de la salida del verificador (segundos, coma decimal por cultura de Windows):

| Etapa | Tiempo |
|---|---:|
| Build Release | 2,44 |
| Consistencia de versión | 0,10 |
| Desktop turbo | 80,55 |
| Dino2.Tests, incluida campaña de calibración | 1633,00 |
| 4T sobrealimentado | 3,63 |
| 4T físico/numerical | 11,90 |
| Reactivo | 120,19 |
| Estudios | 10,47 |
| 2T principal | 47,79 |
| 2T sobrealimentado | 47,84 |
| Turbo 2T | 48,83 |
| Multicilíndrico 2T | 45,39 |
| Multicilíndrico base | 26,97 |
| Red turbo | 76,92 |
| Turbo mapeado | 66,35 |
| Turbo agrupado | 99,04 |
| Sensibilidad turbo L4 | 65,37 |
| Sensibilidad turbo V8 | 133,19 |
| Red física | 19,69 |
| Matriz física | 82,69 |
| Cárter compartido | 26,65 |
| Componentes de sobrealimentación | 0,98 |
| Motores sobrealimentados | 48,55 |
| Desktop | 169,77 |
| Desktop multicilíndrico generalizado | 51,54 |
| Desktop sobrealimentado | 39,31 |
| CLI Otto | 2,53 |
| CLI 4T | 1,36 |
| CLI 2T | 9,44 |

Las salidas detalladas de las dos corridas completas con el controlador directo, que pasaron todos los bancos y se detuvieron únicamente al evaluar stderr de `CLI.2T`, se conservan en `REGRESION.log` y `REGRESION-controlador.stdout.log`. La corrida proxy aprobada confirmó todos los mismos grupos y la salida final 0.

## Evidencia numérica

- Build Release sin advertencias ni errores; versión de ensamblado y Desktop `2.0.0.0`.
- `Dino2.Tests`, 4T/reactivo, estudios, 2T, sobrealimentación, turbo, redes físicas, sensibilidad y Desktop completaron sus grupos con PASS.
- La malla/tiempo multicilíndrica incluyó el refinamiento espacial 8→16→32 y temporal 0,4°→0,2°→0,1°. El cambio final de trabajo 0,2°→0,1° fue 0,0006405 J en el caso de matriz indicado por el test.
- Las salidas 2T informan periodicidad y balances de masa/energía del orden de sus tolerancias de solver; el caso base 125 cc conserva el resultado sintético que usa el banco de regresión. No se presentan esos balances como evidencia experimental.

## Verificación numérica y experimental

Los tests de esta ejecución prueban fórmulas, dominios, convergencia, periodicidad, cierre de masa/energía, resolución, regresión, persistencia e integración con UI/CLI. Son **verificaciones numéricas y de software**.

No se realizó una campaña nueva de validación experimental independiente para Dino2 2.0. La correlación publicada de Galindo y colaboradores reporta su propia validación en dos motores SI 2T pequeños; esos R² pertenecen a sus datos y método, no al ejecutable Dino2. El caso que compara Wiebe con Galindo en este repositorio es sintético y no constituye validación predictiva. Ver `VALIDACION-EXPERIMENTAL.md`, `FUNDAMENTOS-FISICOS.md` y `COMPARACION-1.9-VS-2.0.md`.

## Reproducción

Desde `C:\dino2`, con PowerShell 5.1 y el SDK .NET instalado:

```powershell
.\evidence\dino2-2.0\run-full-verify-captured.ps1
```

El script de captura es evidencia local de instrumentación. No modifica el verificador, la física, las tolerancias ni la configuración de los tests.
