# 02 — Geometría, condiciones dinámicas y análisis dimensional

## 1. Variables: predictivas vs descriptivas
**Predictivas** (mecanismo causal identificado):
- Orientación del chorro: inclinación vertical/horizontal y distancia focal
  (Mattarelli: barrido por mapas en 2 ángulos + foco; Xu: ventana óptima estrecha).
- Momento del chorro: ρj·Uj²·Aj (vía Cd·A·Δp de Dino) → Lj y llegada al escape.
- Relación de áreas A_tr/A_ex durante solape EVO–TPO (controla DR realizable).
- Timing: grados EVO→TPO y TPO→EVC (ventana de desplazamiento vs retorno).
- ρj/ρa (estratificación): convierte pureza volumétrica a másica (factor ~T).
- Altura disponible H(θ) y Lpath transfer→escape (sobrepasa→cortocircuito).
**Descriptivas** (correlacionan sin causar): nº de puertos a igualdad de área/orientación;
cilindrada per se; diámetro solo vía grupos adimensionales.
**Ambigua:** S/B entra vía H y Lpath (geometría), no como número mágico.

## 2. Grupos adimensionales (banco `dimensional_bank.py`)
| Grupo | Definición | Cartwright@11740 | X30@11500 | Rol |
|---|---|---|---|---|
| Re_j | Uj·dj/ν | 8,8e4 | 6,5e4 | régimen turbulento (≫1e4: autosimilar) |
| Ma_j | Uj/a_j | 0,12 | 0,11 | compresibilidad del chorro: menor |
| St | f·Lpath/Uj | 0,55 | 0,62 | pulsación vs tránsito (chorros transitorios) |
| ρj/ρa | (p_cj/Tj)/(p_ca/Ta) | 2,93 | 2,93 | estratificación y conversión vol↔masa |
| A_tr/A_ex | áreas efectivas | 0,60 | 0,37 | capacidad de entrega vs escape |
| S/B | carrera/diámetro | 0,90 | 1,00 | geometría de recorrido |
| p_ck/p_c | cárter/cilindro | 1,15 | 1,15 | motor de la entrega |
| Lj/Lpath | penetración lejana | 1,80 | 1,54 | >1: confinamiento, chorro libre inválido |

(Valores representativos declarados en el banco; áreas de lumbrera no publicadas
completas para X30/Cartwright en altura — se declara el supuesto.)

## 3. ¿Modelo generalizable sin parámetros dimensionales de motor?
Sí en la forma: SEv = F(SRv; Lj/Lpath, ρj/ρa, St, A_tr/A_ex, geometría angular).
No en el ajuste: con 10 familias y geometría fina ausente, cualquier F ajustada a
ellas es interpolación categórica. La generalización honesta exige datos nuevos
con geometría completa (§12 del informe general). El rig de Blair ya es adimensional:
por eso SEv(SR) transfiere entre cilindros mucho mejor de lo que sugiere la dispersión
de potencias en motor (que mezcla Cd, combustión y escape).
