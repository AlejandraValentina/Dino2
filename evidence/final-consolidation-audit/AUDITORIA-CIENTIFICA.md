# Auditoría científica integral

Criterio de clasificación por subsistema: **Implementado** (existe en el
solver), **Verificado** (bancos numéricos/analíticos), **Contrastado**
(comparado con datos experimentales publicados), **Validado** (criterio
congelado superado con incertidumbre propagada). La campaña de la etapa 3
cerró con **13 FAILED, 177 NOT VALIDATED y 0 VALIDATED** observables: se
conserva ese resultado tal cual; ninguna refactorización posterior lo altera.

| Subsistema | Estado | Evidencia / límite dominante |
|---|---|---|
| Termodinámica (especies, equilibrio, oxidación parcial) | Implementado + verificado | Conservación de elementos a 1e-12 en bancos; φ parcial acotada φ≤25/17 derivada del reparto |
| Dinámica de gases 1D (MUSCL, conductos, bocas) | Implementado + verificado; contrastado parcial | Bancos QUB-SP favorables; presión de escape Cartwright RMSE 0,34 con σ≈0,08 experimental: forma de onda imperfecta con plateau Cda |
| Conservación (masa/energía/trazador) | Verificado | Balances independientes (∫p·dV, flujos) y ledger a 1e-12 J / 1e-18 kg en las campañas |
| Convergencia temporal | Verificado | Paso fijo: <0,03 % en potencia (etapa 1) |
| Convergencia espacial | Verificado parcial (**APTO CONDICIONADO**) | 48→96 celdas: potencia +2,23 % (no <2 %); sensible a malla de runners; presets 12/24/48 de la etapa 1 |
| Barrido Blair 1990 (SCRE/YAM6/Custom) | Implementado + verificado; contrastado parcial | Estructura de zonas correcta; perfil ajeno al cilindro no predice forma (X30 pico desplazado +1 000/+2 500 rpm); extracción protegida es cota superior documentada |
| Barrido histórico jet–bulk / homogéneo | Implementado (legacy) | No predeterminado desde 1.0; se conserva por compatibilidad |
| Combustión Wiebe (prescrita e histórica) | Implementado + contrastado parcial | Validar contra p(θ), no potencia; CA50 según ley declarada |
| Combustión turbulenta reducida (1.2) | Implementado experimental | Fuera de dominio MK en 2T típico; C_turb declarado; no predeterminada |
| Transferencia térmica Hohenberg (zonal) | Implementado + verificado | Q reproducido en traza (±6 %); Annand experimental (anomalía C/D sin resolver, etapa 2) |
| Fricción (legacy / Blair 1996) | Implementado + contrastado parcial | Blair moto como prior ±50 %; no explica excesos de barrido (documentado) |
| Coeficientes de descarga (escalar, mapas, Cda Blair) | Implementado + verificado | Contratos incompatibles separados por diseño; plateau señalizado (76 % en Cartwright D) — ningún mapa certifica fuera de su casco |
| Admisión láminas estáticas | Implementado + verificado | Ruta predeterminada simple |
| Láminas dinámicas (modal 1er modo) | Implementado + verificado analíticamente | f₁ dentro del 2 % de viga exacta; sin lift medido, período-2 = hipótesis |
| Admisión por pistón (1.2) | Implementado + verificado | Periódica en matriz de aceptación; sin contraste experimental propio (Greeves sin geometría fiel) |
| Disco rotativo | Implementado + verificado | Ley trapezoidal y cruce por 0° verificados; sin validación experimental nueva |
| Lumbreras (diseñador 1.1) | Implementado (geometría) | El dibujo de perfil variable es rectangular equivalente; radios de esquina no representados en el solver |
| Transfers independientes 1D | Implementado + verificado | Paquetes por cara, orden y multicilíndrico con bancos PASS; geometría por runner no publicada en X30/Cartwright |
| Cámaras de expansión (1.1) | Implementado (prediseño) | Método de tiempos de onda con ecuaciones mostradas; no es un escape validado |
| Multicilíndricos 2T y 4T | Implementado + verificado | Periodicidad y balances por cilindro; la mecánica de una V no está representada (proxy gaseoso) |

## Limitaciones que condicionan la predicción absoluta

1. **Identidad del perfil de barrido y reporto de extracción**: dominan la
   incertidumbre (sin SEv(SR) medido del cilindro, la potencia absoluta no
   es certificable; la forma de la curva X30 no se reproduce).
2. **Cd/Cda fuera de casco**: el plateau convierte validación en
   extrapolación contada; ±10 % en Cd ≈ ∓5 % de potencia.
3. **Combustión sin p(θ) del motor objetivo**: fase/duración son invisibles
   en potencia y visibles solo en presión; sin modelo de detonación.
4. **Convergencia espacial no formal** (APTO CONDICIONADO): resultados
   comparativos entre configuraciones a igual malla, no valores absolutos
   de diseño a 12 celdas.
5. **Fricción y térmica de correlación**: bandas orientativas, nunca
   compensadoras de (1)–(3).
