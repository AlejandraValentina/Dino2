# 01 — Fundamentos físicos: mecanismos del barrido y qué es reducible

| Mecanismo | Física | Efecto en SE/TE/cortocircuito | ¿Reducible 0D/1D? |
|---|---|---|---|
| Desplazamiento | Frente fresco empuja residual (loop Schnürle: chorros se encuentran y giran) | ↑SE sin mezcla; límite superior | Sí: zona disp. (Y) |
| Mezcla turbulenta | Cizalla del chorro, vórtices toroidales, tumble rotura | ↓SE vs desplazamiento; homogeneiza T | Sí: intercambio/entrainment |
| Cortocircuito directo | Chorro llega al escape antes de girar (Ly>Lpath, ángulos malos) | ↓TE, ↑HC/arrastre combustible | Sí: S(Lj,geometría) |
| Penetración | Starting jet: campo cercano lineal, lejano √t (Hill–Ouellette) | Controla Y y S instantáneos | Sí: Lj(t) correlación |
| Recirculación/vórtices | Anillos que atrapan residual en cúpula/esquinas; boost los rompe (Epstein) | Residual atrapado local ≠ media | Parcial: 3ª zona o CFD |
| Interacción entre chorros | Transfers múltiples: chorros se fusionan/deflexionan | No aditivo con nº de puertos | Parcial: momento total + sector |
| Estratificación térmica | Fresco frío (350K) vs residual (900K): ρ ratio ~2,9 | Conversión volumen↔masa; flotación | Sí: zonas termodinámicas |
| Retorno de escape | Onda de compresión devuelve fresco escapado antes de EVC | ↑TE efectivo (medido TE_metered) | Sí: ducto 1D (ya en Dino) |
| Inversión a transfers | p_cil>p_carter tardío: residual vuelve al cárter | ↓entrega neta; SR no retrocede | Sí: flujo firmado |

Distinción clave: todo lo que sea **balance integral** (cuánto fresco queda, cuánto
sale) es reducible a zonas con coeficientes físicos; todo lo que sea **estructura**
(dónde queda el residual atrapado, forma del vórtice) exige 3D o se promedia con
error. Por eso el modelo reducido debe prometer integrales (SE, TE, S) y no campos.

Criterio de Sher: la pureza de salida β(t) es sigmoide con «cresta» por cortocircuito
tardío; sus parámetros b (mezcla) y c (cortocircuito) son propiedades del diseño,
independientes de régimen y carga — evidencia de que la geometría manda sobre el
punto de funcionamiento, coherente con que SEv(SR) de rig sea reutilizable en motor
con las correcciones térmicas de Blair §5.1.5 / §3.3.3-4 (B96).
