# Dino2 Desktop

**Dino2 1.7.0** (versión de producto en `Directory.Build.props`, `VersionPrefix 1.7.0`; la consolidación anterior documentada es 1.3). La aceptación experimental sigue abierta: verificación numérica completa en los casos ensayados, capacidad comparativa condicionada y predicción absoluta no validada (etapa 3: 13 FAILED / 177 NOT VALIDATED / 0 VALIDATED, conservados). [Dictamen de entrainment 1.7](evidence/dino2-1.7-entrainment/DICTAMEN-FINAL.md) · [Matriz de limitaciones 1.7](evidence/dino2-1.7-entrainment/MATRIZ-LIMITACIONES.csv) · [Regresión 1.7](evidence/dino2-1.7-entrainment/REGRESION.md) · [Inventario científico actualizado](docs/autonomy/reports/SCI-01-research.md) · [Informe general de la consolidación 1.3](evidence/dino2-1.3-final-consolidation/INFORME-GENERAL.md) · [Inventario funcional 1.3](evidence/dino2-1.3-final-consolidation/INVENTARIO-FUNCIONAL.md) · [Matriz de limitaciones 1.3](evidence/dino2-1.3-final-consolidation/MATRIZ-LIMITACIONES-DEFINITIVA.csv)

Dino2 calcula curvas de rendimiento para motores 4T y 2T monocilíndricos y multicilíndricos (en línea, V y bóxer en alcance cinemático). En 2T representa admisión por láminas (estáticas/dinámicas), pistón o disco rotativo, cárteres separados, transfers independientes, **escapes auxiliares con colector común, boost ports y powervalves**, barrido zonal Blair con variantes geométricas experimentales y JetReach multicara. Incluye un **indicador experimental de detonación** (Livengood–Wu/Douaud–Eyzat, diagnóstico: no declara seguridad), **combustión entrainment de dos zonas** (1.7, opt-in y experimental con identificadores propios; la ley predeterminada sigue siendo Wiebe y el banco cuasidemensional queda **bloqueado para simulación normal**), **sobrealimentación** (1.5) y **turbocompresores con wastegate e intercooler** (1.6), cuyo dominio con entrainment no está verificado. Permite gestionar variantes, estudios paramétricos y comparación A/B. Incluye el ciclo Otto ideal como referencia independiente. El detalle por capacidad (predeterminada/alternativa/experimental/bloqueada/no implementada) está en el inventario científico actualizado y en el inventario funcional 1.3 enlazados arriba.

## Empezar en Windows

Extraé todo el ZIP Windows x64 y abrí **Dino2.Desktop.exe**. El portable incluye el runtime de .NET 10. Al iniciar se carga un caso sintético 4T. Desde esa ventana se puede abrir **Motor 2T**, **Multicilíndrico 2T**, **Multicilíndrico 4T** u **Otto de referencia**.

- [Dictamen de Dino2 1.7: maduración física de entrainment y límites de alcance](evidence/dino2-1.7-entrainment/DICTAMEN-FINAL.md)
- [Consolidación definitiva 1.3: versiones, comparación comercial, limitaciones y capacidades V4](evidence/dino2-1.3-final-consolidation/DICTAMEN-FINAL.md)
- [Manual de Desktop](docs/manual-desktop.md)
- [Biblioteca de validación y configuraciones reproducibles](docs/biblioteca-validacion.md)
- [Referencia científica y convenciones](docs/referencia-cientifica.md)
- [Guía para desarrolladores y publicación](docs/desarrollo.md)
- [Historial científico y documentación](docs/indice.md)
- [Modelo multicilíndrico 4T y alcance](docs/modelo-multicilindrico-4t.md)
- [Integración y verificación de etapa 9](docs/etapa9.md)
- [Modelo multicilíndrico 2T](docs/modelo-multicilindrico-2t.md)
- [Integración y verificación de etapa 10](docs/etapa10.md)
- [Recuperación científica de etapa 11 y dominio verificado](docs/etapa11.md)
- [Acoplamiento 0D–1D, resultados y dominio de etapa 12](docs/etapa12.md)
- [Descarga por aberturas parciales y dominio de etapa 13](docs/etapa13.md)
- [Coherencia termoquímica y resolución numérica de etapa 14B](docs/etapa14b.md)
- [Admisibilidad y verificación de interfaces 0D–1D en etapa 14C](docs/etapa14c.md)
- [Calibración y alcance técnico de etapa 16](docs/etapa16-calibracion.md)
- [Consolidación de etapa 16 en main](docs/consolidacion-etapa16-main.md)

## Compilar y comprobar

En Windows con SDK .NET 10:

~~~powershell
dotnet build Dino2.slnx -c Release
dotnet run --project src/Dino2.Desktop -c Release
.\scripts\verify.ps1
.\scripts\verify-two-zone.ps1
.\scripts\verify-stage16.ps1
.\scripts\publish.ps1 -Destination artifacts/stage16-consolidated-win-x64 -Archive artifacts/Dino2-stage16-consolidated-win-x64.zip
~~~

Los scripts detectan un SDK local en **.tools/dotnet** si existe. Las pruebas usan ejecutores de consola. **verify.ps1** devuelve un error si falla una comprobación. **verify-two-zone.ps1** ejecuta la suite reactiva enfocada en entrainment (`--two-zone-thermo-only`) y registra la traza en `evidence/dino2-1.7-entrainment/two-zone-focused.log`. Los binarios y resultados generados quedan en **artifacts**.

La evidencia disponible es de verificación numérica. Los modelos para motor real conservan parámetros estimados y la validación experimental sigue pendiente (predicción absoluta no validada). [Evidencia 4T](docs/validacion-experimental.md) · [Evidencia 2T](docs/datos-experimentales-2t.md) · [Limitaciones 1.7](evidence/dino2-1.7-entrainment/MATRIZ-LIMITACIONES.csv) · [Limitaciones definitivas 1.3](evidence/dino2-1.3-final-consolidation/MATRIZ-LIMITACIONES-DEFINITIVA.csv)
