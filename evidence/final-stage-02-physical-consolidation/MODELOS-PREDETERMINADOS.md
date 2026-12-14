# Modelos predeterminados congelados (Dino2 2T)

Configuración que debe escribir una plantilla **nueva**. Los archivos existentes
sin estos campos conservan su comportamiento histórico (compatibilidad); ningún
campo ausente se reinterpreta. «Predeterminado» significa «elección por defecto
declarada», no «validado».

| Subsistema | Predeterminado congelado | Cómo se expresa en la configuración actual |
|---|---|---|
| Barrido (arquitectura) | Zonas Blair 1990 incremental termodinámicas, SR-estado, bypass contra outflow concurrente | `blair1990Scavenging: Scre` o `customBlairProfile` presente; `freshExtractionRatio: 1` |
| Barrido (perfil) | Medido del cilindro si existe; si no, prior genérico `Scre` etiquetado | `CustomBlairProfile` (`ScavengingEvidence.Measured`) > `Blair1990Scavenging.Scre` |
| Extracción en salida | Protegida (la de Blair) | Omitir `blairExtraction` |
| Combustión | Wiebe prescrita explícita `a, m, SOC, duración, Cburn`, sin renormalizar si `Normalize=false` | `combustion.wiebe: {a, normalize:false}` + `advanceDeg/delayS/durationDeg\|\|durationS/burnFraction/wiebeExponent` |
| Térmica cilindro | Hohenberg, multiplicador declarado, reparto zonal por volumen con signo | `thermal.hohenbergMultiplier` declarado + `cylinderHeatTransfer.splitByZoneVolume: true`, `annandCoefficient` ausente |
| Fricción | Blair 1996 motocicleta (prior, ±50 %) | `frictionModel: Blair1996` |
| Cd lumbreras | Escalar por puerto/sentido `Estimated` si no hay mapa; mapa medido con `Throw` si lo hay | `transfer.cd`/`exhaust.cd` escalares, o `DischargeMap`/`BlairCdaMap` (escape) con metadatos compatibles |
| Boca exterior | Depósito de presión (limitación declarada) | `numerics.exterior: PressureReservoir`, sin `radiatingExhaust` ni bocas radiales |
| Admisión | Lámina estática (sin `DynamicLeaf`) | `reed.*` cuasiestático; disco solo si el motor es de disco |
| Transfers | Agregado si no hay geometría por runner; independientes si la hay | `independentTransfers` ausente/presente |
| Numérica habitual | 24 celdas/runner, admisión 24, expansión 64, paso ≤0,65°, Courant 0,44, Heun | `numerics` según `CONFIGURACION-NUMERICA.md` |

Valores que **no** tienen predeterminado predictivo (obligatorio declararlos o
reportar banda): perfil SEv(SR) del motor, `a/m/SOC/duración/Cburn`, temperaturas
de pared (o `ChamberWalls`), Cd/mapas, geometría de runners, parámetros de lámina
dinámica. Un predeterminado numérico de plantilla (p. ej. `m=2`) es punto de
partida editorial, no evidencia.

Alternativas conservadas (no predeterminadas): Yamaha6/Yamaha14 derivado,
extracción por volumen (cota diagnóstica) y `JetReach` (experimental),
Wiebe histórica A=6,908 (legacy), Annand (experimental), fricción legacy
(compatibilidad/FMEP medida), plateau Cda (exploratorio señalizado), lámina
dinámica, disco, boca radiativa/radial, multicilíndrico con perfil por cilindro.
Detalle y clasificación de cada modelo: `MATRIZ-MODELOS.csv`.
