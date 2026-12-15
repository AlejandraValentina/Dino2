# Lumbreras avanzadas — escapes auxiliares y boost ports (A1, L07)

## Modelo implementado

- **Tipos** (`src/Dino2.Core/TwoStroke/AdvancedPorts.cs`):
  `AuxiliaryExhaustPort(Id, PistonPort, BranchDuct?)` — geometría, garganta,
  Cd y mapas propios por ventana (los mapas ports-v4 por cara exigen
  `BranchDuct`; la descarga directa usa el contrato 0D de `PistonPort.Area`);
  `AdvancedExhaust(JunctionVolumeM3, Auxiliary, MainBranchDuct?)` — colector
  común bien mezclado antes de la cámara; `BoostPortDefinition(Id, PistonPort)`.
- **Ramas 1D** (`ExhaustBranches.cs`): cada rama con conducto es una malla
  Euler (MUSCL/boundedPassiveTag como los transfers 1D) entre la lumbrera del
  cilindro y el colector. La masa sale del cilindro por la cara izquierda
  (composición del donante del cilindro) y entra al colector por la derecha
  (composición del colector); la diferencia queda en el inventario de la rama.
- **Colector**: volumen 0D (especies, energía, trazador) con volumen declarado.
  Recibe las ramas y las descargas directas, y alimenta la cámara de expansión
  a través de la frontera existente con su estado como donante. El momento no
  se integra en el colector 0D (las paredes cierran el balance de cantidad de
  movimiento); masa, especies, energía y trazador se conservan exactamente.
- **Descarga directa** (principal sin `MainBranchDuct` y auxiliares sin
  conducto): cara 0D isentrópica cilindro↔colector con el área efectiva de su
  `PistonPort` (Cd o mapa 0D), paquetes de especies/energía/trazador desde el
  donante que corresponda según el sentido.
- **Boost ports**: cara 0D cárter→cilindro en paralelo a los transfers (agregado
  o 1D), con su área efectiva sumada por puerto. El trazador fresco del boost
  entra en `Delivered` y en el acumulador propio `BoostFreshMassKg`.
- **Disposición de estados**: ramas y colector se insertan entre los transfers
  y la lámina; con la opción nula el layout es idéntico a 1.2 (la regresión
  histórica reproduce 2067,52102 W en el caso de referencia). Los resultados
  exponen por rama: `ExhaustBranchMassKg` (ciclo) y muestras
  `ExhaustBranches` (Id, kg/s, área efectiva) + `ExhaustJunctionPressurePa`.
- **Diseñador gráfico 1.1 ↔ solver**: los tipos ya existían en `PortDesign`
  (EscapeAuxiliar, Boost); el nuevo editor Desktop «Escape avanzado 1.3»
  trabaja sobre el proyecto abierto sin pasar por JSON y conserva el radio de
  esquina como dato geométrico no transferido (aviso explícito, como en 1.1).
- **Restricciones 1.3** (validación, con mensaje): ports-v4 obligatorio; sin
  barrido zonal Blair/jet-bulk ni escape radiativo en esta combinación; sin
  mapas Cda de Blair en el escape principal cuando hay colector (la cara al
  colector es de lumbrera); mapas ports-v4 solo con conducto propio.

## Verificación (`advanced-exhaust.csv`, `boost.csv`; runner `--stage13-evidence`)

Caso sintético de referencia `RecoveryExample` (presets: escape 24 celdas),
auxiliar `roof .034 / h .016 / w .020 / throat 3e-4 / Cd .72`, colector 1,2 L:

| Variante | 5000 rpm | 7000 rpm | balance masa | balance energía |
|---|---:|---:|---:|---:|
| base (1.2) | 5090,9 W | 5018,5 W | ~1e-19 kg | ~1e-13 J |
| auxiliar directo | 3603,7 W (principal 95,0 mg + aux 32,1 mg) | 4665,6 W (93,7 + 32,7 mg) | ~1e-18 kg | ~1e-12 J |
| auxiliar rama 1D (120 mm, 12 celdas) | 3621,0 W (74,0 + 53,5 mg) | 4742,9 W (77,6 + 48,9 mg) | ~1e-18 kg | ~1e-12 J |
| principal con rama + auxiliar 1D | 3870,4 W (99,2 + 28,3 mg) | 4586,2 W (95,5 + 32,2 mg) | ~1e-18 kg | ~1e-12 J |

Presión máxima del colector ≈ 110–113 kPa en todos los casos avanzados.
El auxiliar añadido **reduce** la potencia de este caso de referencia (abre a
34 mm, antes que el transfer a 43 mm: más soplado en el caso sin ajustar) —
el resultado se reporta tal cual; no se ajusta geometría a un objetivo.

Boost (roof 48 mm, h 4 mm, w 30 mm, garganta 2e-4, Cd 0,70):
5000 rpm 5090,9 → 5112,4 W con 23,3 mg frescos de boost (14 % de lo entregado);
7000 rpm 5018,5 → 5550,8 W con 20,8 mg; balances ~1e-13 J / masa cerrada;
eficiencia de barrido 0,871→0,873 (5000) y 0,853→0,863 (7000).

## Estado

Representación implementada y verificada numéricamente (conservación,
periodicidad, regresión 1.2 intacta). Contraste experimental: ninguno propio
(sin motor con auxiliares/boost caracterizado en la biblioteca) →
**RESUELTA PARCIALMENTE** (ver DICTAMEN-FINAL).
