# Validación por subsistemas

| Subsistema | Evidencia existente / reproducida | Estado |
|---|---|---|
| Desplazamiento, mezcla y zonas | Contratos de barrido/estado zonal en `Dino2.TwoStroke.Tests`, `Stage15BPhysicalCampaign` | verificado numéricamente en bancos de software; sin cámara óptica del motor objetivo |
| Especies y balances | `ScavengingZones.CloseRates`, balances por ciclo y auditoría zonal | verificado por conservación numérica, no por medición química externa |
| Lumbreras, flujo inverso y sónico | pruebas 2T de puertos, mapas de descarga, transfer faces y reverso | verificado bajo contratos definidos |
| Tubos/ondas/reflexiones | bancos de gas dynamics y etapa 15/16, trazas 2T | verificación numérica; datos experimentales X30 insuficientes para fase por ubicación |
| Periodicidad | X30: Senior 20/20; Junior 15/20 (los 5 restantes son OutsideDomain); Cartwright 2/2 | verificado/limitado por dominio |
| Malla y tiempo | refinamiento de TwoStrokeStudy y pruebas existentes | convergencia examinada en rangos documentados; no universal para cada configuración |
| Multiobjetivo nuevo | `--2t-pareto-design`, tres candidatos completos, frente no vacío | prueba focalizada aprobada |

No se generaron datos sintéticos para presentarlos como mediciones. Soluciones de tobera ideal, conservación de masa/especies/energía y propagación/reflexión son verificaciones de software; no sustituyen bancos de presión, PIV/LDV, caudalímetro ni prueba dinamométrica.
