# Evidencia final de correcciones de Etapa 15

Código verificado en commit `b6e5563d8c10b62a6cfe937a09f5c0e98db1907f`. Informe y matriz independiente: `E:\dino2-research\stage15-certification`.

El ZIP autocontenido x64 construido desde checkout limpio está en `E:\dino2-science\artifacts\Dino2-stage15-corrections-win-x64.zip`.

SHA-256: `68182AC49293CF0B0E1369AC6A743299B43C40C910BBC060E488A021A478F6B8`. La extracción nueva tiene 481 archivos; el EXE y `coreclr.dll` son AMD64 y el runtime se carga desde esa extracción.

La verificación integral (`verify-final.log`) pasó Core, 4T, reactiva, estudios, 2T, multicilindro, Desktop y CLI. `stage15-local.log` contiene la regresión combinada jet SOC + mapas Cd. Los smokes de portable registran 4T/2T, persistencia, estudios, A/B, redes multicilíndricas, reinicio radiativo y exportación. `portable-core-study-smoke-first-attempt.err` conserva el timeout transitorio de la primera espera del CSV; `portable-two-stroke-study-smoke.log` registra el reintento exitoso con el archivo y estado de exportación confirmados.

Las corridas acústicas nominal y densa están en sus logs; el análisis independiente de muestras, banda y FFT está en el expediente de certificación. Se preservan `df850ec`, los ZIPs anteriores y `--audit-smoke/`. No hubo push ni merge.
