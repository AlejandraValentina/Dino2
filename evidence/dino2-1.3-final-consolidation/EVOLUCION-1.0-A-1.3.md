# Evolución 1.0 → 1.3

| Versión | Commit / etiqueta | Qué incorporó |
|---|---|---|
| 1.0 | `67f5915` / `v1.0.0` (cierre `16c9b83`) | Producto 2T/4T consolidado: solver 1D con especies, admisión por láminas y disco, transfers agregados/independientes, cámaras de expansión, barrido Blair/zonal, estudios y comparación A/B, persistencia con integridad |
| 1.1 | `214b491` / `v1.1.0` (checksum `2d82c42`) | Herramientas de diseño: diseñador gráfico de lumbreras (perfil variable reducido a rectángulo equivalente), áreas-tiempo, generador de cámaras por tiempos de onda |
| 1.2 | `0ca4f7c` / `v1.2.0` (consolidación `dd0c40d`) | Admisión por pistón, láminas dinámicas modales, disco consolidado, fricción Blair 1996, combustión turbulenta MK experimental, mapas Cd con dominios; auditoría final con matriz de 16 limitaciones (13F/177NV/0V de la etapa 3 conservados) |
| 1.3 | `a5217b7` / `v1.3.0` | Lumbreras avanzadas (auxiliares con conducto 1D o directos a colector común, boost ports), powervalves por régimen, compatibilidad Blair+avanzado, barrido geométrico corregido y JetReach multicara, arquitectura en línea/V/bóxer con equilibrado, biblioteca Cd con dominios, indicador de knock experimental; entrainment delimitado a banco (bloqueado en simulación normal) |

## Capacidad frente a la referencia directa (EngMod2T), por época

- **1.0–1.2**: brechas confirmadas — layouts especiales solo proxy gaseoso,
  sin powervalves/auxiliares en el solver, sin barrido dependiente de la
  geometría, sin knock, entrainment solo como duración MK experimental.
- **1.3 cierra**: powervalves+auxiliares+boost en el solver, layouts V/bóxer
  con mecánica cinemática, barrido geométrico experimental estable y
  JetReach multicara, colectores ramificados, indicador de knock.
- **Siguen abiertas** (sin benchmark cruzado, no se atribuye ventaja):
  entrainment operativo en simulación normal, knock predictivo, validación
  experimental publicada, admisión completa (Boyesen/poppet/airboxes),
  sobrealimentación con mapas, animación Movie2T, CAD→modelo, optimización
  automática y tiempo real/co-simulación. Detalle en `COMPARACION-COMERCIAL.md`.

## Hitos científicos conservados en todas las versiones

- Etapa 3: 13 FAILED / 177 NOT VALIDATED / 0 VALIDATED (predicción absoluta
  no validada; comparativa condicionada).
- Correcciones de la auditoría 1.2/1.3: cifras Cartwright por observable
  (+18,9 % C / +9,3 % D; RMSE expansión 7,89/9,01 bar vs escape 0,26–0,47 p/pₐₜₘ)
  y normalización del equilibrado V4 (√2 y 2,000×, no 0,71×/1,00×).
