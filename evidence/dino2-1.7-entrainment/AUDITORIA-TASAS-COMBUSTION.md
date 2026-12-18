# Auditoría de tasas de combustión

Los archivos `VALIDACION-4T-1500RPM.csv` y `TRACE-ENTRAINMENT-2T-3000RPM.csv` contienen una fila por paso zonal aceptado. Además de la traza previa, registran `Mavailable`, `Me`, `Mb`, `Mpending`, combustible inicial, combustible consumido, O₂ remanente, `rho_u`, `T_u`, `T_entrained`, `p`, `S_L`, `u_T`, `S_f`, `l_T`, `tau`, `dMe/dt`, `dMb/dt`, tasa de consumo de combustible, tasa de energía química estimada, área, radio, volúmenes y clasificación de contacto/dominio.

| Magnitud | 4T referencia al EVO | 2T referencia al EVO |
|---|---:|---:|
| Mavailable | 0,473552 g | 0,086550 g |
| Me | 0,360616 g | 0,055900 g |
| Mb | 0,164743 g | 0,022877 g |
| Mpending = Me−Mb | 0,195873 g | 0,033023 g |
| combustible consumido | 9,956 mg | 1,338 mg |
| O₂ remanente global | 65,345 mg | 13,037 mg |
| S_L | 0,6573 m/s | 0,7322 m/s |
| u_T proxy | 1,200 m/s | 1,635 m/s |
| l_T | 4,000 mm | 2,700 mm |
| τ | 6,085 ms | 3,687 ms |
| dMe/dt | 35,684 g/s | 11,141 g/s |
| dMb/dt | 31,600 g/s | 8,956 g/s |
| tasa de consumo de combustible | 1,910 g/s | 0,524 g/s |

`T_entrained` describe la región incorporada completa, incluidos reactivos pendientes y productos. No es una temperatura separada para `Mpending`: el modelo no almacena energía para esa submasa. `ChemicalHeatReleaseW` se calcula desde la tasa de consumo de iso-octano por el PCI NASA; sirve para inspección y no se suma a la energía conservada.

El cálculo de fase CA10/50/90 usa masa de combustible realmente consumida frente al inventario reactivo limitante. Cuando el objetivo no se alcanza antes de EVO, CA50/90 queda no disponible. No se interpola una fase a partir de `Me`, ni se confunde mezcla entrained con combustible quemado.
