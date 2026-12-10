# Informe — Verificación avanzada CFD y caracterización del barrido

Continúa `4c8b61d`. Referencia de contrato: `evidence/2t-predictive-solver-development/CONTRATO-CFD.md`.

## 1. Auditoría matemática (v1) y diagnóstico de divergencia
La malla fina axisimétrica divergía con umax creciendo **sobre el eje r=0** (×4 la entrada,
diagnóstico factorial: planar estable, axisimétrico no; Cs/ν no determinan). Causas:
1. Términos axisimétricos inconsistentes: advección y difusión radial planares en modo
   axisimétrico (sin pesos r_f/r_c) → error O(1) cerca del eje, amplificado al refinar.
2. Ausencia del término viscoso −νv/r² en momento radial.
3. **No-deslizamiento no impuesto** en paredes planares (ghost con gradiente cero):
   detectado en Poiseuille (velocidad junto a pared 0,66 vs 0,099 exacta; sesgo constante
   9,5 % sin converger). Afectaba a todos los bancos con paredes (confinado, slice).
4. Clip de trazador [0,1,2] silencioso: destruía conservación sin registro.
5. Poisson/proyección: gradiente y divergencia discretos sí son compatibles (verificado
   en Poiseuille: div ~1e-12); la incompatibilidad era de BCs de pared, no del Poisson.

## 2. Correcciones (solver v2, `bancos/jet_cfd2.py`)
Flujos conservativos axisimétricos (r_f/r_c) en advección y difusión; −νv/r²; ghost
antisimétrico en paredes planares y simétrico en eje; trazador con ledger por caras y
clip contabilizado (`clip_mass`); difusión escalar física (ν_eff + Dmol); segundo
trazador (edad) con fuente; fuerza volumétrica para bancos canónicos.

## 3. Bancos canónicos (3 resoluciones, `bancos/canonical.py`)
| Banco | Resultado | Orden observado |
|---|---|---|
| Advección gaussiana (flujo uniforme) | centroide exacto a <0,3 %; D_num documentada | ~1,0 (blend MUSCL 0,15 ≈ upwind) |
| Difusión gaussiana D=0,01 | pico 0,858/0,861/0,862 vs 0,862 exacto | ~2,0 / 1,6 |
| Poiseuille (f, ν=0,01) | err L2 0,08 % / 0,02 % / 0,01 % | 2,00 / 1,93 |
Balance de trazador: residual ~1e-12 en bancos desde cero (en advección el residual
−1,6 es exactamente la masa inicial del blob, no contabilizada en el ledger: documentado).

## 4. Chorro libre re-verificado (v2)
Estable en dx=0,0333 (antes divergía). L(t): exponente tardío →0,89 (t≥20), L(30)≈13,5d
vs Hill–Ouellette 15,5d (**−13 %**; v1 daba +28 % por el error axisimétrico). Convergencia
de malla en campo cercano: L(t=9) 3,62 (dx=0,05) vs 3,48 (dx=0,0333): 4 %. El régimen
lejano √t (L≳20d, Re turbulento pleno, compresibilidad de HO) sigue sin alcanzarse:
la comparación con HO es de orden, no de validación; error numérico y diferencia
física quedan separados en la tabla de `resultados/freejet_v2_*.csv`.

## 5. Confinado y slice con extracción zonal
Confinado v2 (paredes reales): llegada 8,6 (Lx=5) / 18,8 (Lx=10), cortocircuito 0,36/0,16
— Lj libre deja de valer con Lx/d≳10. Slice rig: SE(SR≈1)=0,738 (α=0) vs 0,615 (α=20);
inventario puro s>0,9: 57 % (α=0) vs 35 % (α=20); la inclinación destruye el núcleo de
desplazamiento. Edad del trazador saliente: 28 % con edad<1 (caminos rápidos) — observable
cualitativo (la difusión del campo de edad mezcla bins; no es el S de Blair).
Flaw honesto: residual extraído >1 en α=20 por usar solo flujo positivo en el diagnóstico
de salida (debe usarse flujo firmado en la exportación definitiva).

## 6. Banco 3D y ruta de solver establecido
No se ejecuta 3D propio en esta etapa: la verificación 2D/axisimétrica consumió el
presupuesto de sesión y un MAC 3D nuevo sin verificar sería acumulación de aproximaciones
(consigna). Ruta concreta: **OpenFOAM en WSL2** (o Gmsh+OpenFOAM) cuando haya ≥15 GB
libres en el disco anfitrión (hoy C: 5,4 GB, E: 4,8 GB — insuficiente y en descenso; no se
instala nada). Requisitos: 15 GB disco, 8 GB RAM WSL, 6 cores (presentes); casos:
chorro confinado 3D sectorial (60–120°) con pistón impuesto y trazador, reutilizando
diagnósticos de este banco. Mientras tanto el slice 2D v2 verificado es la herramienta.

## 7. Dictámenes separados
- **Verificación numérica: APTO CONDICIONADO (2D/axisimétrico).** Órdenes observados,
  balance cerrado, malla fina estable. Condicionado: advección orden ~1 (difusión
  numérica alta en chorros), fina en dominio largo > timeout de sesión (coste medido).
- **Validación física: NO VALIDADO.** Sin caso público con geometría completa +
  observable de barrido; banco sintético. Conservar masa ≠ validar.
- **Capacidad para Codex:** perfil `curve` exportado en formato del contrato +
  observables zonales como evidencia (§11/contrato actualizado). Regla reducida
  propuesta: extracción ponderada por inventario puro+mezclado observable (no por
  volumen a secas): w_d ∝ V_puro + κ·V_mezcla con κ∈[0,1] a calibrar contra rig —
  el CFD muestra que el núcleo puro sí participa en la salida (edad<1 saliente),
  luego la protección total de Blair90 tiene fundamento parcial, no total.
