# Auditoría y dictamen Dino2 1.7.1

## Alcance y estado

Auditoría de la rama `feature/dino2-1.7.1-hardening`, derivada de `b84d9df7084f901eca54fa96bcb1685475cc8e87`. No se modificó `main` ni se publicó al remoto. El trabajo cubre endurecimiento de rutas/checkpoints, objetivos y estudios, Wizard/Desktop, modelos de motor, publicación portable y evidencia científica.

**Estado global de pruebas: sin PASS integral registrado.** La última ejecución de `scripts/verify.ps1` terminó con código no cero en el smoke Desktop 2T Roots+intercooler. El mismo smoke aislado, compilado desde el código fuente actual, pasó íntegramente después. Esto reduce la sospecha de un defecto determinista, pero no autoriza a presentar el pipeline integral como aprobado.

## Informe ejecutivo

Se corrigieron dos defectos de alcance concreto: las identidades de rutas que llegan al mismo archivo físico podían colisionar a pesar de alias y concurrencia entre procesos; y `HighTorqueLimitedLowLoss` podía dejar entrar candidatos fuera de la restricción al Pareto. Las escrituras de resultados/checkpoints conservan orden seguro y el contrato de reanudación. Los estudios clasifican una mejora sensible a refinamiento como `DiscretizationSensitive`, un diagnóstico científico de resolución, no una falla de programación.

Las suites focalizadas documentadas cubren 2T, 4T, estudios, optimización, Wizard, multicilindro, sobrealimentación y flujos de escritorio. Las verificaciones de masa/especies y varios balances energéticos cerrados son numéricas; no constituyen validación experimental predictiva del producto. La prueba de rutas confirmó hard links, junctions y leases entre procesos. Windows no permitió crear symlinks en este entorno, por lo que estos siguen pendientes.

## Hallazgos

### P0

Ninguno identificado en el alcance auditado.

### P1

1. **No hay validación experimental independiente del motor completo.** Las referencias analíticas, balances y bancos de componentes sustentan verificación numérica, no precisión predictiva frente a un motor medido. La propia revisión de datos documenta diferencias de combustible, geometría, mediciones y condiciones que impiden un error predictivo defendible. Referencias: [protocolo científico](../../docs/validacion-experimental.md:3) y [limitaciones de 2T](../../docs/datos-experimentales-2t.md).
2. **Cierre integral no aprobado.** La ejecución final disponible de `scripts/verify.ps1` alcanzó 126/126 checks de `Dino2.Tests`, más etapas focalizadas de 4T, 2T, estudios, multicilindro y Desktop. Falló después en `Dino2.Desktop.Tests.supercharging`, aserción Roots+intercooler 2T (`tests/Dino2.Desktop.Tests/SuperchargingDesktopSmoke.cs:430`). La reproducción aislada posterior desde build fresco pasó con 1/1 régimen periódico, acoplamiento convergido, potencia de eje positiva y extracción térmica positiva. Hace falta un cierre integral limpio para retirar el bloqueo de release.

### P2

1. **Symlinks sin cobertura ejecutable en el host actual.** Hard links, junctions y leases simultáneos intra/interproceso pasaron; creación de enlaces simbólicos de archivo y directorio no disponible por permisos/configuración de Windows. No se concede PASS a esos dos casos. Código de resolución física: `src/Dino2.Core/OutputPathGuard.cs:41-160`; fixture `tests/Dino2.Tests/OutputPathGuardChecks.cs`.
2. **Sensibilidad del smoke de sobrealimentación Desktop.** Una ejecución integral falló en la aserción indicada; el smoke fresco aislado pasó y ahora informa diagnóstico solo ante fallo. Mantener como flakiness no resuelta hasta que un cierre integral completo pase, sin modificar la física ni relajar tolerancias.
3. **Costo de multicilindro/turbo.** Evidencia de Desktop generalizada ejercitó arquitecturas hasta V16/W16 y redes turbo; un caso W12 asignó aproximadamente 1.115 GB gestionados durante el cálculo aunque el working set máximo observado fue aproximadamente 66.8 MB. Es una oportunidad concreta de reducir asignaciones y pausas de GC, no una pérdida de conservación ni un error de convergencia demostrado.

### P3

1. **Contornos históricos/idealizados comunicados al usuario.** El CLI 2T puede emitir un aviso de contorno histórico no especificado y la pantalla 2T indica que los depósitos de presión son idealizados y carecen de impedancia radiativa de boca validada. El aviso CLI se reprodujo con código de salida cero; debe conservarse y no confundirse con fallo. La hipótesis de que stderr por sí solo aborta PowerShell no se confirmó en la reproducción aislada con PowerShell 5.1 y `$ErrorActionPreference='Stop'`.
2. **Verificación visual acotada.** Las pruebas WPF automáticas verifican controles, proyectos, curvas y exportación; no equivalen a una revisión manual completa de tamaños, DPI, accesibilidad y uso prolongado.

## Matriz de funcionalidades

| Área | Estado | Evidencia / límite |
|---|---|---|
| 2T monocilíndrico: geometría, malla, admisión, barrido, periodicidad, persistencia | Verificado en suites focalizadas | Suite `Dino2.TwoStroke.Tests`; no extrapolar fuera de dominios declarados |
| 4T termodinámica, combustión, ductos y MUSCL | Verificado numéricamente en casos cubiertos | Suite `Dino2.FourStroke.Tests` y smoke portable; no validación predictiva global |
| Conservación de masa/especies/energía | Verificada en balances y casos cerrados ensayados | Residuos numéricos específicos en informes de etapa; no equivalen a datos experimentales |
| Multicilindro y topologías | Verificado para configuraciones declaradas, incluida V/W hasta 16 cilindros | Tests Core/Desktop; coste de asignaciones alto en red turbo W12 |
| Roots, centrífugo y turbo | Verificado en escenarios focalizados 2T/4T y desktop | Reapertura, balances visibles, exportación; el smoke Desktop tuvo una falla integral intermitente |
| Optimización `HighTorqueLimitedLowLoss` | Corrección y caso CLI verificados | Candidatos que violan la pérdida baja quedan `Infeasible`; revalidación científica distingue `DiscretizationSensitive` |
| Wizard 2T/4T, validación, procedencia, guardado/reanudación | Verificado en 21/21 grupos focalizados | No declara validez experimental de datos estimados |
| Rutas: colisiones, hard links, junctions, lease simultáneo, checkpoint | Verificado | Symlinks no disponibles en este Windows; checkpoint pausa/error/reanudación conserva SHA-256 antes de reanudar |
| Portable y reproducibilidad | Verificación histórica de 518 archivos; regeneración final pendiente del cierre | Todo artefacto debe identificarse por commit y SHA-256 propios; el conteo anterior no se atribuye a HEAD posterior |
| Validación experimental independiente | Pendiente | No hay conjunto trazable y compatible que determine error predictivo total de Dino2 |
| Regresión integral | Pendiente de PASS | La última ejecución integral falló en una aserción Desktop; la etapa aislada posterior pasó |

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

## Preparación comercial

La rama puede calificarse como candidata de ingeniería con un alcance de funciones amplio, verificaciones numéricas y portable Windows reproducible por versión. **No está lista para lanzamiento comercial como simulador predictivo de motores**: falta validación experimental independiente y todavía no hay una regresión integral verde registrada para este HEAD. Los resultados deben presentarse como predicciones del modelo condicionadas por parámetros, resolución y dominio, no como potencia o seguridad de un motor real garantizadas.

## Plan priorizado

1. Conseguir una ejecución integral completa sin modificar umbrales ni física; si falla de nuevo en Desktop, preservar diagnóstico y aislar la intermitencia con datos de ciclo de vida/UI.
2. Repetir los casos de rutas en host que permita symlinks y registrar versión/permisos, manteniendo hard links/junctions como cobertura separada.
3. Terminar build, publicación portable, manifest/checksum y smoke desde el ZIP del commit final; verificar el conteo actual y guardar identidad de artefacto.
4. Reducir asignaciones del solver multicilindro/turbo con benchmark A/B reproducible y conservación/convergencia equivalentes.
5. Adquirir o preparar un protocolo con datos experimentales trazables compatibles (geometría, combustible, presión/caudal, condiciones y dispersión) antes de declarar validación predictiva; si no hay datos compatibles, conservar el estado pendiente.

## Dictamen

**RECHAZADO para entrega comercial predictiva en el estado auditado.** No por `DiscretizationSensitive`: ese es un resultado científico válido de incertidumbre numérica. El rechazo se fundamenta en la falta de validación experimental independiente y en que la regresión integral final disponible no concluyó con PASS global. La etapa Desktop que falló sí pasó después de forma aislada, pero no reemplaza el cierre integral.
