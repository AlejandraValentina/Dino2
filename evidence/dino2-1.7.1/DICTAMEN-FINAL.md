# Auditoría y dictamen Dino2 1.7.1

## Alcance y estado

Auditoría de la rama `feature/dino2-1.7.1-hardening`, derivada de `b84d9df7084f901eca54fa96bcb1685475cc8e87`. No se modificó `main` ni se publicó al remoto. El trabajo cubre endurecimiento de rutas/checkpoints, objetivos y estudios, Wizard/Desktop, modelos de motor, publicación portable y evidencia científica.

**Regresión integral: PASS con código 0.** `scripts/verify.ps1`, ejecutado en un PowerShell independiente con stdout y stderr capturados por separado, completó todas sus etapas, incluido Desktop 2T Roots+intercooler y CLI.2T. El aviso histórico permaneció en stderr (359 bytes); la CLI 2T terminó con código 0 y produjo sus salidas. El mismo script bajo redirección global `*>` produjo `NativeCommandError` y dejó `$LASTEXITCODE=-1` antes de que el CLI terminara o escribiera el CSV. La falla pertenece a la combinación controlador/redirección de Windows PowerShell 5.1, no a una salida no cero del programa. No se alteró `scripts/verify.ps1`.

## Informe ejecutivo

Se corrigieron dos defectos de alcance concreto: las identidades de rutas que llegan al mismo archivo físico podían colisionar a pesar de alias y concurrencia entre procesos; y `HighTorqueLimitedLowLoss` podía dejar entrar candidatos fuera de la restricción al Pareto. Las escrituras de resultados/checkpoints conservan orden seguro y el contrato de reanudación. Los estudios clasifican una mejora sensible a refinamiento como `DiscretizationSensitive`, un diagnóstico científico de resolución, no una falla de programación.

Las suites focalizadas documentadas cubren 2T, 4T, estudios, optimización, Wizard, multicilindro, sobrealimentación y flujos de escritorio. Las verificaciones de masa/especies y varios balances energéticos cerrados son numéricas; no constituyen validación experimental predictiva del producto. La prueba de rutas confirmó hard links, junctions y leases entre procesos. Windows no permitió crear symlinks en este entorno, por lo que estos siguen pendientes.

## Hallazgos

### P0

Ninguno identificado en el alcance auditado.

### P1

1. **No hay validación experimental independiente del motor completo.** Las referencias analíticas, balances y bancos de componentes sustentan verificación numérica, no precisión predictiva frente a un motor medido. La propia revisión de datos documenta diferencias de combustible, geometría, mediciones y condiciones que impiden un error predictivo defendible. Referencias: [protocolo científico](../../docs/validacion-experimental.md:3) y [limitaciones de 2T](../../docs/datos-experimentales-2t.md).

### P2

1. **Symlinks sin cobertura ejecutable en el host actual.** Hard links, junctions y leases simultáneos intra/interproceso pasaron; creación de enlaces simbólicos de archivo y directorio no disponible por permisos/configuración de Windows. No se concede PASS a esos dos casos. Código de resolución física: `src/Dino2.Core/OutputPathGuard.cs:41-160`; fixture `tests/Dino2.Tests/OutputPathGuardChecks.cs`.
2. **El controlador no debe convertir stderr en error fatal.** La invocación con `*>` reprodujo `NativeCommandError` en el primer aviso histórico, con `LASTEXITCODE=-1` y sin CSV. El lanzamiento equivalente con stdout/stderr separados dio código 0 y conservó el aviso. `scripts/verify.ps1` no se modificó; los controladores de CI deben capturar ambos streams por separado o conservar el comportamiento nativo sin convertir stderr en excepción.
3. **Sensibilidad observada del smoke Desktop.** Una ejecución integral anterior falló una vez en `SuperchargingDesktopSmoke.cs:430`; el smoke fresco aislado pasó y la integral final pasó la misma aserción. El test conserva diagnóstico condicionado. No se cambió física ni se relajaron tolerancias.
4. **Harness portable 11 RPM con literal mal decodificado.** `scripts/smoke-publish.ps1` bajo Windows PowerShell 5.1 busca `monocilÃ­ndrico`, mientras la automatización accesible de la app publicada informa `monocilíndrico`. El smoke MUSCL 5 RPM pasa. El caso por defecto 11 RPM fue comprobado por UI Automation con la etiqueta correcta y pasó, cargando además el runtime incluido. No se cambió el script.
5. **Costo de multicilindro/turbo.** La matriz integral ejercitó arquitecturas hasta V16/W16 y redes turbo; un caso W12 asignó aproximadamente 1.115 GB gestionados durante el cálculo aunque el working set máximo observado fue aproximadamente 66.8 MB. Es una oportunidad concreta de reducir asignaciones y pausas de GC, no una pérdida de conservación ni un error de convergencia demostrado.

### P3

1. **Contornos históricos/idealizados comunicados al usuario.** El CLI 2T emite un aviso de contorno histórico no especificado y la pantalla 2T indica que los depósitos de presión son idealizados y carecen de impedancia radiativa de boca validada. El aviso se conservó con código de salida cero. Se confirmó que el wrapper con redirección global `*>` puede capturarlo como error antes de recibir el código de salida; por sí mismo no es un fallo del CLI.
2. **Verificación visual acotada.** Las pruebas WPF automáticas verifican controles, proyectos, curvas y exportación; no equivalen a una revisión manual completa de tamaños, DPI, accesibilidad y uso prolongado.

## Matriz de funcionalidades

| Área | Estado | Evidencia / límite |
|---|---|---|
| 2T monocilíndrico: geometría, malla, admisión, barrido, periodicidad, persistencia | Verificado en suites focalizadas | Suite `Dino2.TwoStroke.Tests`; no extrapolar fuera de dominios declarados |
| 4T termodinámica, combustión, ductos y MUSCL | Verificado numéricamente en casos cubiertos | Suite `Dino2.FourStroke.Tests` y smoke portable; no validación predictiva global |
| Conservación de masa/especies/energía | Verificada en balances y casos cerrados ensayados | Residuos numéricos específicos en informes de etapa; no equivalen a datos experimentales |
| Multicilindro y topologías | Verificado para configuraciones declaradas, incluida V/W hasta 16 cilindros | Tests Core/Desktop; coste de asignaciones alto en red turbo W12 |
| Roots, centrífugo y turbo | Verificado en escenarios focalizados 2T/4T y Desktop, también en regresión integral final | Reapertura, balances visibles, exportación; una ejecución previa tuvo una falla transitoria en el smoke Desktop |
| Optimización `HighTorqueLimitedLowLoss` | Corrección y caso CLI verificados | Candidatos que violan la pérdida baja quedan `Infeasible`; revalidación científica distingue `DiscretizationSensitive` |
| Wizard 2T/4T, validación, procedencia, guardado/reanudación | Verificado en 21/21 grupos focalizados | No declara validez experimental de datos estimados |
| Rutas: colisiones, hard links, junctions, lease simultáneo, checkpoint | Verificado | Symlinks no disponibles en este Windows; checkpoint pausa/error/reanudación conserva SHA-256 antes de reanudar |
| Portable y reproducibilidad | PASS: 518 archivos, clean extraction, dos ZIP idénticos y dos modelos smoke | En commit `46eecbe6d80872320b0454ee7fac815a98b0d5f3`; SHA-256 `E184687DCB21695397A5E7DD5C5E179271ADB1E488AE741351B737CC249B857C`. 5 RPM MUSCL guardó/reabrió/exportó; 11 RPM Pseudoaire se simuló por UI Automation. El segundo smoke script trae una etiqueta UTF-8 mal decodificada. |
| Validación experimental independiente | Pendiente | No hay conjunto trazable y compatible que determine error predictivo total de Dino2 |
| Regresión integral | PASS, exit 0 | `artifacts/dino2-1.7.1/integral-delivery-controller-safe/`; stdout/stderr separados; aviso 2T conservado |

## Procedimientos reproducibles relevantes

```powershell
dotnet build Dino2.slnx -c Release --no-restore /m:1 /nodeReuse:false
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --output-paths
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --design-core
dotnet tests/Dino2.Studies.Tests/bin/Release/net10.0/Dino2.Studies.Tests.dll
dotnet tests/Dino2.FourStroke.Tests/bin/Release/net10.0/Dino2.FourStroke.Tests.dll
dotnet tests/Dino2.TwoStroke.Tests/bin/Release/net10.0/Dino2.TwoStroke.Tests.dll
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --wizard
dotnet build tests/Dino2.Desktop.Tests -c Release --no-restore
dotnet tests/Dino2.Desktop.Tests/bin/Release/net10.0-windows/Dino2.Desktop.Tests.dll --supercharging-desktop artifacts/dino2-1.7.1/repro-supercharging-desktop-built
```

La reproducción de checkpoints pausó la campaña tras 2/6 evaluaciones (exit 3), intentó publicar contra un directorio no válido (exit 1), verificó que el SHA-256 del checkpoint no cambiara y reanudó a 6/6 (exit 0). Los logs detallados están en `artifacts/dino2-1.7.1/`, ignorados por Git; los logs MSI mencionados por el encargo no se consideraron presentes en GitHub.

## Reproducción del controlador PowerShell

En Windows PowerShell 5.1, la CLI aislada `dotnet run ... --2t ...` emite el aviso histórico por stderr y termina con `LASTEXITCODE=0` cuando los destinos existen. Al ejecutar el bloque bajo redirección global `*>`, el primer aviso se convierte en `NativeCommandError`; el catch observa `LASTEXITCODE=-1` y no existe CSV. Con `Start-Process -Wait -RedirectStandardOutput ... -RedirectStandardError ...`, la misma llamada termina `ExitCode=0`, deja el aviso en `stderr.log` y crea el CSV. La regresión integral final se ejecutó con el script intacto dentro de un PowerShell hijo, capturando sus streams por separado; terminó exit 0. Logs: `artifacts/dino2-1.7.1/repro-cli-controller/` y `artifacts/dino2-1.7.1/integral-delivery-controller-safe/`.

## Portable verificado

Publicaciones independientes del mismo commit `46eecbe6d80872320b0454ee7fac815a98b0d5f3` produjeron dos ZIP con SHA-256 idéntico: `E184687DCB21695397A5E7DD5C5E179271ADB1E488AE741351B737CC249B857C`. `verify-portable-1.7.ps1` confirmó versión `1.7.1.0`, commit, manifest, extracción sin rutas duplicadas o fuera de destino y 518 archivos verificados. El smoke del ZIP real abrió el runtime empaquetado, calculó 5/5 RPM con conductos MUSCL, guardó/reabrió proyecto y exportó curvas/trazas. Una automatización UI enfocada adicional calculó 11/11 RPM Pseudoaire v1 desde el mismo ZIP. El literal UTF-8 defectuoso de `smoke-publish.ps1` impidió usar ese script en el segundo modelo, no la simulación.

## Preparación comercial

La rama puede calificarse como candidata de ingeniería con un alcance de funciones amplio, verificaciones numéricas, regresión integral verde y portable Windows reproducible por versión. **No está lista para lanzamiento comercial como simulador predictivo de motores**: falta validación experimental independiente. Los resultados deben presentarse como predicciones del modelo condicionadas por parámetros, resolución y dominio, no como potencia o seguridad de un motor real garantizadas.

## Plan priorizado

1. Mantener en CI captura separada de stdout y stderr para que warnings del CLI no se conviertan en excepciones antes del código de salida.
2. Repetir los casos de rutas en host que permita symlinks y registrar versión/permisos, manteniendo hard links/junctions como cobertura separada.
3. Corregir el literal/codificación del harness del segundo smoke portable y repetirlo desde un ZIP; la aplicación 11 RPM ya pasó la automatización UI independiente.
4. Reducir asignaciones del solver multicilindro/turbo con benchmark A/B reproducible y conservación/convergencia equivalentes.
5. Adquirir o preparar un protocolo con datos experimentales trazables compatibles (geometría, combustible, presión/caudal, condiciones y dispersión) antes de declarar validación predictiva; si no hay datos compatibles, conservar el estado pendiente.

## Dictamen

**RECHAZADO para entrega comercial predictiva en el estado auditado.** No por `DiscretizationSensitive`: ese es un resultado científico válido de incertidumbre numérica. La regresión integral terminó PASS con captura correcta de streams; el rechazo comercial se fundamenta en que no hay validación experimental independiente que determine el error predictivo del producto.
