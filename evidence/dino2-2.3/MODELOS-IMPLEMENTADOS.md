# Modelos de barrido: implementación y alcance

## Cierres de referencia acoplados al solver 2T

`ScavengingReference` implementa curvas `SEv(SRv)` con resolución `ΔSR=0.001`:

- `PerfectMixing`: `SEv = 1 − exp(−(1−SC) SRv)`.
- `PerfectDisplacement`: `SEv = min((1−SC) SRv, 1)`.
- `DisplacementThenMixing`: límite Benson–Brandham, con desplazamiento ideal hasta `SRpd` y mezcla después.

Los cierres de desplazamiento se integran con los inventarios jet/bulk del solver. Al agotarse el bulk, se fusiona el volumen activo con los estados extensivos del cilindro conservados; no se recortan masa, energía ni tracer. La validación numérica a 4000 rpm, paso nominal y medio paso, conserva balances, positividad y cotas. Para Benson–Brandham, el cambio de masa fresca atrapada entre pasos fue menor que `2e−8 kg`.

## Verificación y comparación

En los cierres teóricos, los casos X30 Senior/Junior a 8500, 11500 y 13500 rpm completaron periodicidad. Frente al commit de Dino2 2.2 `cf6ddcaa1f2715373d819f20566f6247cb05c8c7`, los aumentos de potencia de eje quedaron entre `+44.1%` y `+172.3%`; la masa fresca atrapada también aumentó en todos los puntos. La tabla por régimen está en [CAMPANAS.md](CAMPANAS.md), con salidas reproducibles en `campaigns/x30-2.2-baseline/`.

Estos cambios grandes son una respuesta de modelo, no evidencia de más exactitud. Los cierres son límites analíticos isotermos/isobáricos; no están calibrados contra ensayos X30 ni tienen validación experimental independiente. Las predicciones de estos cierres quedan excluidas de recomendaciones de diseño o potencia real.

`PerfectMixing` reproduce el caso agregado 2.2 a 4000 rpm dentro de `1e−14 kg` de masa fresca y `1e−7 W` de potencia; ese control explícito no constituye una nueva mejora predictiva. Los perfiles incrementales Blair 1990, SCRE/Yamaha 6 y perfiles custom/CFD existentes se conservaron.

## Clasificación científica

La verificación numérica demuestra que el cierre y el solver ejecutan de forma conservativa en los casos que alcanzan periodicidad. No demuestra validez experimental ni aptitud comercial predictiva. Cartwright E/F/R0 y las corridas MUSCL Benson–Brandham que no alcanzan periodicidad se identifican y excluyen en [CAMPANAS.md](CAMPANAS.md). Los dominios sin caracterización experimental suficiente tampoco se presentan como observaciones medidas.
