# Informe científico — CFD de barrido 2T: bancos ejecutados y límites

Continúa `5536420` (geometría→barrido) y la investigación avanzada commiteada en `4621b68`.
Sin tocar solver/4T/V4. Todo lo CFD aquí es **banco sintético verificado contra correlaciones**,
no medición ni validación experimental de motor (no existe caso público con geometría de
transfers completa + SEv(SR) medida que permita otra cosa; Cartwright/X30 carecen de ángulos).

## 1. Qué se ejecutó (de verdad, con tiempos)
Solver FV/MAC propio (`bancos/jet_cfd.py`): staggered, proyección con Poisson factorizado
(splu), Smagorinsky LES-lite, advección MUSCL-minmod blend 0,15 (momento y trazador),
trazador pasivo, axisimétrico y planar, fronteras por parches (entrada impuesta /
salida presión), guardia de no-finitud.

1. **Chorro libre axisimétrico** (`free_jet.py`, `free_jet_long.py`): dx=0,1/0,05/0,0333;
   la fina diverge (documentado, guardia honesta). L(t): campo cercano ~0,5–0,7·U·t
   (consistente con Cossali/Chen); exponente tardío decreciente 1,13→0,83 (t=30),
   coef. 1,19 vs Hill–Ouellette 2,82√t: **transición lejana incompleta** a resolución
   asequible; penetración +28 % sobre HO a t=30. Entrainment: volumen de trazador
   medido vs inyectado en CSV (mezcla por difusión numérica incluida: no se afirma).
2. **Chorro confinado planar** (`confined_cylinder.py`): llegada a salida t=8,5 (Lx=5),
   18,9 (Lx=10), >30 (Lx=20); cortocircuito final 0,40/0,18/0,00. La referencia de chorro
   libre deja de representar al sistema cuando Lx/d ≳ 10 (decaimiento 2D + recirculación).
3. **Cilindro slice rig 2D** (5,6×5, 2 transfers, escape superior, pistón fijo):
   SEv(SR≈1) = 0,749 (α=0°), 0,643 (20°), 0,635 (40°) — inclinación hacia dentro peor
   por colisión de chorros → escape (pureza también cae). α=0 coincide con la media de
   familias Blair (0,743): coincidencia de orden, no validación.
4. **Reducción/exportación** (`export_profile.py`): ajuste B90 a la curva CFD α=0 →
   SRM=0,45, SCPD=0, RMSE_SE=0,082 (pobre: la familia SRPD=0 no representa la curva del
   slice; se recomienda tabla SEv(SR) o B96 para perfiles CFD). JSON con procedencia en
   `configuraciones/perfil_cilindro_slice.json`; contrato Dino↔CFD en `dino_cfd_interface.json`.

## 2. Sensibilidad y convergencia (honesto)
- Malla: dx 0,1→0,05 cambia L(t) ~10–20 % en chorro libre; dx=0,033 diverge con perfil
  suavizado — **convergencia no demostrada en fina**; se reportan gruesa/media.
- Temporal: CFL 0,15 usado tras inestabilidades con MUSCL completo; blend documentado.
- Re: ν=1e-3 (Re_d≈1000) en bancos cortos, 1e-3 también en largo (5000 no estable).
  El régimen turbulento pleno con este solver a dx≤0,05 no está demostrado.

## 3. Respuestas por objetivo
- §3 Chorro libre: verificado en campo cercano; lejos, transición incompleta (+28 % vs HO).
- §4 Confinado: Lj libre válido solo hasta Lx/d≈10; después manda recirculación/salida.
- §5 Cilindro: SEv/TE/cortocircuito/pureza calculados en rig slice; sin pistón móvil aún.
- §6 Orientación: en este slice, α=0 > 20° > 40° (sentido opuesto a Xu porque la
  geometría slice con chorros frontales no es el swirl-loop de Xu: no trasladar ángulos).
- §7 Acoplamiento: formato JSON con impuestas vs emergentes explícitas (sin caudal+presión
  simultáneos). §8 Reducción: tabla > B90 para curvas CFD (RMSE 0,082).
- §9 Caso experimental: **no existe** con geometría completa pública → banco sintético
  declarado, sin validación experimental. §10 Escalabilidad: ≈1–7 min/caso; ~10 casos/día.

## 4. Qué falta para crear perfiles de cilindros nuevos con CFD
OpenFOAM (o este solver llevado a 3D sectorial) + disco libre, pistón móvil impuesto,
trazador con densidad, validación contra rig SEv(SR) de un cilindro con geometría
publicada completa, y estudio de malla convergente. Hasta entonces, los perfiles CFD
de este banco sirven para **tendencias y reducción**, no para diseñar un motor.
