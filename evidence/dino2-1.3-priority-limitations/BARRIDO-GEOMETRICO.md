# Barrido dependiente de la geometría (B1, L02/L09)

## Qué se implementó (experimental, no predeterminado; SCRE sigue siendo la referencia)

1. **Acceso por chorro multicara en el solver** (`TwoStrokeSimulator.Evaluate`):
   con transfers 1D + `BlairExtraction.JetReach`, el acceso a las zonas ya no
   es agregado: cada runner usa su `TransferJetSample` (velocidad, momento,
   azimuth) y su trayectoria entrada→escape sobre la camisa
   (`GeometricScavenging2T.JetPathLengthM`), con la ley de penetración de
   Blair ya presente (`u·t/2` campo cercano, `C·t^½·(ṁ·u/ρ)^¼` campo lejano,
   C declarado en el propio `BlairJetReach`). Ventana de validación nueva:
   JetReach multicara exige `TransferJet` identificado por runner (antes
   estaba prohibido sin caracterizar).
2. **Curva SEv(SR) geométrica** (`GeometricScavenging2T`): por chorro,
   acceso (penetración + factor axial) ponderado por área ⇒ acceso de
   desplazamiento `a` y cortocircuito directo `s=a·⟨cos⟩` acotado por `a`.
   Con ambos constantes por tramos se integra el mismo banco isotermo de
   Blair (donante de mezcla, desplazamiento, bypass) y se emite un
   `TwoStrokeBlairProfile` personalizado (`ScavengingEvidence.Derived`,
   incertidumbre declarada, sin coeficientes ajustados a potencia).

## Resultados

Curva (`scavenging-curve.csv`, jets declarados ±50°/120°, acceso=0,258,
directo=0,043): SEv geométrica por debajo de SCRE y Yamaha6 en todo el rango
(SR=1: 0,711 vs 0,764 y 0,707; SR=1,8: 0,905 vs 0,934 y 0,906) — coherente con
un acceso parcial declarado, no una ventaja buscada.

Realización en el solver (`scavenging-solver.csv`, `x30-comparative.csv`):
**falla**. Tanto en el caso sintético como en el X30 Senior (perfil geométrico
con jets declarados ±55°), la corrida colapsa el paso
(`NumericalStateException: Paso 2T insuficiente`, ciclo 2–4, ~190–266°) antes
de periodicidad. Causa identificable: la realización protegida de una curva
con `Route=(desplazamiento=1, bypass=1−dSE/dSR)` lleva el bypass hacia 1 en
cuanto la curva se aplana (SR moderado con acceso parcial), y el reparto
cilindro/escape deja de cerrar el paso. Es exactamente la patología ya
documentada de la extracción protegida (L02): la curva del banco isotermo es
válida como caracterización, pero su realización 1D necesita la regla de
extracción parcial calibrada contra rig — que no existe para estos cilindros.

El camino JetReach multicara (punto 1) sí corre y conserva
(banco nuevo en `Stage13Checks`: periódica, balances ~1e-12, cortocircuito
presente con Yamaha6), pero modifica solo la partición jet/bulk de la
extracción zonal: **no** cambia el perfil SEv(SR) del cilindro, así que no
resuelve L02.

## Estado

**MODELO EXPERIMENTAL IMPLEMENTADO** (acceso multicara operativo; curva
geométrica generada y contrastada contra SCRE/Yamaha6 en el banco) con
**REQUIERE DATOS EXPERIMENTALES** para cerrar L02/L09: SEv(SR) de rig o CFD
validado del cilindro objetivo y regla de extracción identificada. No se
introduce ningún coeficiente geométrico nuevo más allá del C de penetración
ya presente y declarado (sensibilidad: C∈[1,5;6] mueve el acceso dentro de
la banda que la curva declara como incertidumbre).
