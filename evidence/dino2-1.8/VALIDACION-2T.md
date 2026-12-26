# Validación 2T

## Estado de evidencia

**Predicción experimental independiente: no validada.** El X30 es una curva de potencia digitalizada de la Fig. 10 de Ortenzi/Bossaglia y ya participó en el desarrollo; el Greeves tiene prestaciones en tablas, pero topología distinta y curvas de presión aún no digitalizadas. Esto permite diagnosticar, no certificar predicción.

## X30 reproducido

- Senior: 19 regímenes, 6500–15500 rpm, RMSE 7,061821580558404 kW, MAE 6,504637253678654 kW, sesgo −6,504637253678654 kW.
- Junior: 15 puntos comunes dentro de dominio, RMSE 7,021757458341652 kW, MAE 6,704170051967864 kW, sesgo −6,704170051967864 kW. Cuatro puntos superiores (14.000–15.500 rpm) son `OutsideDomain` por residual 0,30057–0,32401 vs límite UV 0,30.
- Curva Senior: máximo calculado anterior 12,748 kW a 11.000 rpm vs digitalización 21,345 kW a 11.500 rpm.
- El diagnóstico anterior ensayó transferencias 1D/mezcla y bajó el RMSE agregado a costa de errores de forma y régimen. Como se seleccionó la hipótesis mirando la misma curva, esa sensibilidad no es validación ni se adopta como corrección física.

## Greeves

Las tablas locales contienen 41 observaciones de tres variantes Mk I–III. La tesis describe presión en cámara, cerca del escape, entrada, transfer y tubos, pero no se han digitalizado las trazas ni reconstruido las geometrías/topología para una comparación reproducible. Mk I/II/III cambian múltiples rasgos simultáneos; no constituyen un experimento de una variable. Sus puntos de potencia no se usan para calibrar Dino2 ni para reclamar validación.

## Comprobaciones numéricas versus experimento

Las pruebas de periodicidad, balance de masa/energía, identidad de potencia, pérdidas y barridos de refinamiento verifican el cálculo bajo las condiciones suministradas. No verifican que esas condiciones describan un motor real. La presión angular T09 que falla periodicidad en resolución intermedia permanece rechazada; el sistema no la convierte en dato aceptable con bandas o interpolación.

## Próximo experimento mínimo discriminante

Congelar antes de medir: configuración completa, mapa Cd y dominio. Obtener en la misma sesión y fase: presión de cilindro y escape, geometría interna de ductos, masa de combustible/aire o un indicador de atrapamiento/cortocircuito, rpm y carga, temperatura/presión de plenum, alzada y repetición. Publicar incertidumbre por canal y repetir los puntos de régimen. Mantener una sesión completa sin ajuste para evaluación independiente.
