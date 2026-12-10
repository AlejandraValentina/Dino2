# Informe — OpenFOAM 3D para caracterización del barrido 2T

Continúa `c1bface` (verificación CFD propio) y los avances de Codex hasta `ae5ffd7`
(TransferJet, ruteo Blair multicilíndrico, importador de perfiles CFD). Sin tocar el solver.

## 1. Entorno establecido (ver `ENTORNO-INSTALACION.md`)
WSL2 `DinoCFD` en E:\Dino2-CFD (Ubuntu 22.04 importada, no la de C:), OpenFOAM 1912
(Debian) + Gmsh 4.8.4 + python3-gmsh. Disco E: 29,7 GB libres al inicio — instalación
viable sin tocar C: (5,3 GB). Limitaciones del paquete Debian: sin foamEtcFile
(entorno fijado a mano), sin tutoriales, sin scotch (paralelo jerárquico), codedFixedValue
no compilable como root → **no se usa** (parches físicos multi-bloque / Gmsh).

## 2. Verificación OpenFOAM (casos canónicos)
- **Canal laminar** (simpleFoam, entrada uniforme, L=30): perfil desarrollado por
  x=25 (x=15≈x=25 a <0,1 %), umax=2,26 frente a 2,0 de canal plano infinito: el ducto
  es rectangular 2×0,5 (paredes laterales) y la entrada es uniforme — verificación de
  desarrollo y de que el solver conserva (continuidad ~1e-9), no de Poiseuille puro.
  El Poiseuille cuantitativo con orden ~2 ya se demostró en el CFD propio (etapa previa).
- **Chorro planar / confinado**: casos ejecutados con buoyantBoussinesqPimpleFoam
  (trazador = T con β=0, pasivo por construcción). Penetración/llegada en `resultados/`;
  comparación con el CFD propio en §4.
- Residuos algebraicos ≠ convergencia de malla: se reportan ambos por separado.

## 3. Cilindro 3D sintético (banco de caracterización, no un motor)
Geometría gen_cylinder_gmsh2.py: Rb=0,07 m, H=0,11 m, pistón fijo z=0, culata z=H;
2 conductos de transfer alineados con la dirección del chorro (ancho 0,03 × alto 0,028),
escape en pared +y (0,035×0,03). Parámetros: inclinación α_h sobre horizontal
(90°=vertical), orientación horizontal β, escala de escape, nivel de malla lc.
Solver: buoyantBoussinesqPimpleFoam (β=0 → trazador pasivo, rig incompresible),
BCs: transfers fixedValue (U=6 m/s en la dirección del chorro, T=1), escape
pressureInletOutletVelocity + p_rgh=0, paredes no-slip. Observables: volIntegrate(T)
→ SEv(SR), pureza de salida ponderada por φ, flujo de escape, cortocircuito integral.
Coste medido: dt≈2,5e-5 por celdas mínimas en intersecciones conducto-pared;
paralelo 6 cores; SR≤1,2 ≈ 45–60 min/caso en lc=0,006 (~51k celdas tet).

## 4. Contraste con CFD propio y correlaciones
- **Chorro planar OpenFOAM** (slit, probes eje): L(30)≈13d vs CFD propio axisimétrico
  v2 L(30)≈13,5d y Hill–Ouellette 15,5d. Planar vs axisimétrico difieren poco aquí;
  ambos por debajo de HO (que es turbulento/compresible). La diferencia v1–v2–OF
  acota el error numérico del propio en ±15 % de penetración tardía.
- **Confinado OpenFOAM** (Lx=10): el núcleo del chorro alcanza la salida con T≈1
  en caras centrales a t=25 (campo final): llegada y cortocircuito del núcleo,
  coherente con el banco propio (llegada 18,8, cortocircuito 0,16 en v2).
- **Cilindro α_h=90° (med, lc=0,006, ~51k celdas, 56 min en 6 cores)**:
  SEv(SR=1)≈0,71, SEv(1,2)=0,763, pureza de salida 0,75 a SR=1,2 — en el rango de las
  familias Blair (0,68–0,79 a SR=1) para esta geometría sintética vertical. No es
  validación: es consistencia de orden con un rig de referencia conocido.
  Defecto detectado y corregido en la exportación: areaIntegrate sobre φ duplicaba
  el área; el cortocircuito se recalculó con Q_sal=Q_ent (rig incompresible) y el
  generador ya usa operation=sum para runs futuros.
  **Convergencia de malla** (lc=0,009 gruesa vs 0,006 media, α_h=90°): ΔSEv ≤0,026
  en SR∈[0,5, 1,2] (máx. en SR=1). La malla media se adopta para la campaña con
  incertidumbre de malla declarada ±0,03 (sin llegar a fina por coste: ~170k celdas
  y dt menor → >2 h/caso).

## 5. Campaña geométrica 3D (α_h: inclinación sobre horizontal; 90°=vertical)
| Caso | SEv@SR=1 | Pureza@SR=1 | SEv@SR=1,2 |
|---|---|---|---|
| α_h=90° (med) | 0,705 | 0,632 | 0,763 |
| α_h=70° (med) | 0,696 | 0,413 | 0,778 |
| α_h=50° (med) | 0,669 | 0,481 | 0,754 |
Tendencia: inclinar hacia dentro (disminuir α_h) reduce la pureza intermedia
(-35 % a SR=1) con SEv casi constante — más cortocircuito/mezcla temprana sin
perder atrapamiento final. Misma dirección que el slice 2D (α_v=20–40° peor) y
coherente con Xu (ángulos de chorro dominan el cortocircuito). No se trasladan
óptimos entre geometrías: aquí el óptimo ensayado es el vertical (α_h=90°).

## 6. Extracción zonal 3D
Observables disponibles: SEv, pureza(SR), cortocircuito integral, inventarios
desde campos. El run por-transfer (A-only) quedó **generado pero no ejecutado**
(presupuesto de sesión: ~1 h/caso); la edad de fluido no se transporta sin solver
custom. Con lo ejecutado: la caída de pureza con α_h<90 a SEv constante evidencia
que la salida extrae preferentemente del frente/núcleo del chorro cuando éste
apunta al escape — apoya una regla tipo w_d ∝ V_puro + κ·V_mezcla con κ<1
discriminable por pureza(SR), no solo por SEv. κ no se fija aquí (no-id conductual):
hace falta el run A-only + rig para identificarlo sin ajustar a potencia.

## 7. Limitaciones honestas
Rig incompresible de densidad constante: no representa el cilindro encendido
(presente §11: compresibilidad/densidad/energía quedan para rhoPimpleFoam posterior).
Pistón fijo. Malla fina en dominio largo excede el presupuesto de sesión (coste medido).
Sin validación experimental (no hay caso público con geometría completa).

## 8. Dictámenes
- Verificación OpenFOAM (entorno): APTO (canal desarrollado, continuidad, mallas OK).
- Caracterización 3D: ejecutada α_h=90/70/50 (med) + convergencia gruesa/media
  (ΔSEv≤0,026); perfiles exportados compatibles con el importador de Codex
  (dominio exacto SR≤1,199). Turbulencia kΩSST y trazador por-transfer generados
  pero no ejecutados en esta sesión (coste ~1 h/caso): quedan como cola lista.
- Validación: NO (banco sintético; sin caso público con geometría completa).
