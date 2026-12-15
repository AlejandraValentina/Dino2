# Powervalves (A2, L07)

## Modelo implementado

`Powervalve(OpensAtRpm, FullyOpenAtRpm, ClosedFraction, Mode, FixedOpenFraction?, AppliesToAuxiliary)`
en `AdvancedPorts.cs`. Como cada corrida del solver es a régimen fijo, la ley
se evalúa una vez por régimen y produce la lumbrera efectiva
(`EffectiveExhaustPort(rpm)`), que alimenta apertura/cierre, eventos, áreas,
mapas y la ventana de combustión — igual que una lumbrera fija a ese régimen.

- **Ley**: `u=0` bajo `OpensAtRpm`, `u=1` sobre `FullyOpenAtRpm`, lineal entre
  ambos (posiciones intermedias). `FixedOpenFraction` permite banco con
  válvula bloqueada (comparación fijo/variable del encargo).
- **Modo `RoofShift`** (rotativa tipo YPVS: desciende sobre el techo):
  `techo_eff = techo + (1−u)·ClosedFraction·H`, `H_eff = H·(1−(1−u)·ClosedFraction)`.
  El borde inferior es invariante; cambian EVO, EPC y la CR atrapada
  (`TrappedCompressionRatioAt(rpm)`).
- **Modo `HeightScale`**: `H_eff = H·(ClosedFraction+(1−ClosedFraction)·u)`,
  techo y CR atrapada invariables; el perfil de ancho se reescala en altura.
- **Auxiliares**: con `AppliesToAuxiliary`, la misma ley actúa sobre cada
  escape auxiliar (control común); el control separado por puerto queda como
  extensión (declarado en MODELOS-SELECCIONADOS).
- Sin validación experimental del mecanismo ni de su ley: es geometría
  declarada por el usuario (el Desktop lo avisa en `ConfigurationNotices`).

Comportamiento en motores documentados: YPVS (SAE 810922) y timing variable
(SAE 850183) confirman el mecanismo — a bajo régimen puerto efectivo menor
(atrapamiento↑), a alto régimen puerto completo. No hay en la biblioteca un
motor con powervalve y geometría/presión completas para contrastar la ley
cuantitativamente (ver DICTAMEN).

## Verificación (`powervalve.csv`)

Ley 4000→8000 rpm, fracción cubierta cerrada 0,45, caso de referencia:

| rpm | fija | ley | fija abierta | fija cerrada | CR atrapada (ley) |
|---:|---:|---:|---:|---:|---:|
| 4000 | 3138,5 W | 3124,3 W | 3138,5 W | 3124,3 W | 8,505 |
| 6000 | 4407,5 W | 5296,0 W | 4407,5 W | 4612,7 W | 7,596 |
| 8000 | 5413,8 W | 5413,8 W | 5413,8 W | 5577,3 W | 6,688 |
| 10000 | 7256,0 W | 7256,0 W | 7256,0 W | 4338,0 W | 6,688 |

- A 8000/10000 rpm la ley reproduce **exactamente** el caso fijo (válvula
  abierta): la identidad es numérica, no aproximada (mismo integrador, mismo
  estado inicial, misma lumbrera efectiva).
- A 4000 rpm la ley coincide con fija-cerrada ✓. La CR atrapada con válvula
  cerrada (8,505) supera a la abierta (6,688) por el cierre temprano (RoofShift).
- A 6000 rpm la posición intermedia da la mayor potencia del conjunto en este
  caso sintético (el escape fijo no está sintonizado a ese régimen); se
  reporta sin ajustar la ley a ese máximo.
- Balances de energía ~1e-12 J en todas las variantes.

## Estado

**RESUELTA PARCIALMENTE**: representación y ley implementadas y verificadas
(identidades de extremos exactas numéricamente); contraste experimental de la
ley en un motor concreto: pendiente.
