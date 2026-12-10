# 06 — Viabilidad CFD auxiliar para caracterizar barrido

## 1. Estado de recursos (verificado 2026-12-10)
- OpenFOAM, Gmsh, SU2: **no instalados** en esta máquina (sin resultados que los
  localicen). No se instala nada pesado en esta investigación (consigna §10):
  primero protocolo y banco de chorro reducido reproducible en papel/código.
- Python (numpy/scipy/matplotlib) disponible; CPU de escritorio; sin GPU.

## 2. Qué CFD se necesita y qué no
No se necesita CFD de motor completo para caracterizar barrido: se necesita
(a) **banco de chorro confinado** (tubo/caja con chorro transitorio desde lumbrera
simplificada, trazador pasivo) para calibrar Lj(t), entrainment y transición
campo-cercano/lejano en presencia de pared y flujo cruzado al escape;
(b) **cilindro simplificado 2D axisimétrico o 3D sectorial** con pistón móvil
impuesto (ley slider-crank analítica) y fronteras de presión de Dino (traza p_carter(θ),
p_escape(θ) del run 1D) para extraer SEv(SR) y Lj/H(θ) del cilindro objetivo.
El acoplamiento completo 0D/1D↔3D (Rothbauer 2006-32-0059) es posterior y solo si
(a)+(b) validan contra rig/PIV.

## 3. Herramientas evaluadas
| Herramienta | Papel | Ventaja | Coste/riesgo |
|---|---|---|---|
| OpenFOAM (rhoReactingFoam / rhoPimpleFoam + scalarTransport) | motor CFD | abierto, malla móvil (overset/dynamicMesh), trazador nativo | curva de aprendizaje alta; en Windows vía WSL2/Linux |
| Gmsh | malla | scripts Python, regeneración automática por geometría | otro binario a instalar |
| SU2 | alternativa | malla móvil limitada, especies | menos maduro para este caso concreto |
| STAR-CCM+/Fluent/KIVA (pasado) | referencia (Mattarelli/Fleck) | validado en literatura | licencia/coste; no disponible |

Recomendación: OpenFOAM + Gmsh en un entorno Linux/WSL2 dedicado, **fuera** de esta
investigación. Primera campaña acotada: banco de chorro (sin pistón) — malla
estructurada ~200k celdas, RANS k–ω SST, compresible ideal, pulso de 1 ms,
3 diámetros de lumbrera × 3 velocidades. Horas de CPU por caso, no días.
Segunda: sector 3D del cilindro (60–120°) con pistón impuesto y trazador.

## 4. Sensibilidad y validación exigibles
- Estudio de malla: 3 niveles, GCI sobre SEv(SR) y Lj(t) (<5 % entre finos).
- Turbulencia: RANS suficiente para SEv integral (Xu 2020: RSM ≈ PIV a 5–10 %);
  LES solo si se busca estructura vorticosa detallada (coste ×20–100, no en fase 1).
- Validación: contra (i) correlación Hill–Ouellette en chorro libre, (ii) PIV de
  Krishna/Xu en patrones cualitativos, (iii) SEv de rig cuando exista.
- Incertidumbre CFD: reportar banda por malla+modelo; un campo CFD sin banda
  es una ilustración, no una medición.
## 5. Veredicto
Viable y recomendable como caracterizador, tras el banco de chorro. No viable
como sustituto del solver 1D (coste por punto de diseño incompatible con
optimización). La cadena correcta es CFD→curva SEv→perfil Dino (ver §11 del encargo
en `07-arquitectura.md`).
