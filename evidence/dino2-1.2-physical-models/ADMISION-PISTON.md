# Admisión controlada por pistón (nuevo en 1.2)

Implementación: `PistonIntake` (`src/Dino2.Core/TwoStroke/PistonIntake.cs`) +
integración en `TwoStrokeSimulator` (área, Cd directo/inverso, eventos de
falda) y exclusión de híbridos en `TwoStrokeConfiguration.Validate`.

## Modelo

Ventana en la pared del cilindro controlada por el **borde inferior de la
falda**. Con techo `RoofM` (distancia desde el PMS), altura, anchura
desarrollada (con perfil de anchura opcional integrado desde el borde
inferior, que es el que descubre primero), garganta y longitud de falda
`SkirtLengthM`:

- altura descubierta = `clamp((Roof+Height) − (x(θ)+Skirt), 0, Height)`
- área = `min(garganta, ∫perfil descubierta)`, con Cd directo (`Port.Cd`)
  e inverso (`ReverseCd`) separados en el flujo bidireccional del conducto
  de admisión existente.

La ventana queda centrada en el PMS: abre en la carrera ascendente (p. ej.
~90° antes del PMS con los valores de demostración) y cierra tras el PMS —
la admisión por pistón clásica (Greeves: IVO ≈76° APMS). Es incompatible
con disco rotativo, lámina dinámica y mapas de láminas (la validación lo
rechaza; sin híbridos).

## Verificación

- Cinemática/eventos: área nula en PMI y positiva en PMS en la prueba de
  unidad; eventos de falda añadidos a la lista de cortes del integrador.
- Simulación (matriz de aceptación, 5 000 rpm, `campana_aceptacion.py`):
  periódica en 39 ciclos (error 2,5e-5), 4,76 kW al eje con la lumbrera de
  demostración (28×10 mm, garganta 280 mm² — menor que la de láminas de la
  base, por eso rinde menos: es un dato de geometría, no del modelo).
  La traza muestra flujo directo e inverso (reflujo tras el cierre parcial).
- Conservación y periodicidad: suite 2T verde con el caso nuevo; sin el
  campo `pistonIntake` el comportamiento es idéntico al histórico
  (compatibilidad verificada por la suite preexistente).
- Refinamiento temporal: el paso angular máximo y los cortes de evento de
  falda gobiernan la integración igual que en disco; no se ejecutaron
  mallas de 96/192 (restricción).

## Greeves 380

Con la admisión por pistón ya implementable, el Greeves sigue **sin
representación fiel**: faltan áreas finas y Cd por lumbrera, el escape es
doble (dos primarios que confluyen) y el signo/referencia del IVO en el
ledger está por resolver. No se inventaron dimensiones ni se presenta el
Greeves como validado; queda como geometría documental para cuando existan
esos datos. Clasificación: **ALTERNATIVO** (implementado y verificado
numéricamente; sin contraste experimental propio).
