# Regresión Dino2 1.3

Comandos (SDK local `.tools/dotnet`, según `scripts/verify.ps1`):

- `dotnet build Dino2.slnx -c Release` — **0 errores, 0 advertencias**
  (incluye Core, Storage, Cli, Desktop y los 7 proyectos de tests).
- `scripts/verify.ps1` — **EXIT=0**: build + Dino2.Tests (**61/61 grupos**,
  51 históricos + 9 nuevos 1.3 y el JetReach multicara) + FourStroke (25/25)
  + Reactive (17/17) + Studies (7/7) + TwoStroke (incl. `--stage10`
  multicilíndrico) + Multicylinder + Desktop.Tests + smokes CLI
  (otto/4t/2t: `2T reference 2067.52102 W` reproduce el valor 1.2).
- `tests/Dino2.Desktop.Tests --design-tools-1.1 artifacts/verification` —
  humo de la ventana de diseño con la pestaña 1.3: captura
  `herramientas-avanzado-1.3.png`, powervalve y escape avanzado aplicados
  al proyecto abierto a través de botones reales (PASS).

 invariantes 1.2 verificados tras la integración:

- Configuraciones sin opciones nuevas reproducen los resultados 1.2
  (layout de estado idéntico con `AdvancedExhaust=null`; la referencia 2T
  de 5000 rpm conserva 2067,52102 W).
- Proyectos históricos (v1/v2) cargan igual: los campos nuevos son
  opcionales con `WhenWritingNull` y no se serializan si son nulos.
- `Revision` de configuración solo cambia si se declara alguna opción 1.3
  (sufijos `-powervalve-v1`, `-advanced-exhaust-v1`, `-boost-ports-v1`,
  `-knock-livengoodwu-v1-experimental`, `-entrainment-burn-v1-experimental`).

Evidencia generada (reproducible con
`dotnet run --project tests/Dino2.Tests -c Release -- --stage13-evidence evidence/dino2-1.3-priority-limitations`):
`powervalve.csv`, `advanced-exhaust.csv`, `boost.csv`, `knock.csv`,
`combustion.csv`, `scavenging-curve.csv`, `scavenging-solver.csv`,
`cd-domain.csv`, `mesh.csv`, `highspeed-periodicity.csv`, `architecture.csv`,
`x30-comparative.csv` y configuraciones JSON de cada variante.
