# Comparación comercial actualizada (Dino2 1.3)

Fuentes: documentación oficial consultada de Vannik (EngMod2T/4T, páginas de
producto y de detalles — re-consultadas para esta consolidación), Realis
(WAVE/WAVE-RT) y Gamma Technologies (GT-POWER), estas dos últimas a través
de la consulta oficial ya registrada en la auditoría 1.2
(`evidence/final-consolidation-audit/COMPARACION-COMERCIAL.md`) y sin cambios
sustantivos de alcance desde entonces. Solo se afirman prestaciones
confirmadas en esas fuentes. Dino2 **no** se ha comparado ejecutando los
productos comerciales: **no se atribuye superioridad en precisión ni en
rendimiento a ninguno**, y no se usan puntuaciones arbitrarias.

## Tabla (actualizada a 1.3)

| Dimensión | Dino2 1.3 (main) | EngMod2T (referencia directa) | EngMod4T | Ricardo WAVE (Realis) | GT-POWER (Gamma) |
|---|---|---|---|---|---|
| Alcance | 2T y 4T mono/multicilíndricos 0D/1D con conductos, Desktop integrado, portable gratuito/offline | Suite 2T multicilíndrica (Dat2T + simulador + Post2T + Batch2T + DigiComp/DigiTurb + Movie2T); GPB para conductos | Suite 4T equivalente | 1D de planta completa y tiempo real (WAVE-RT), co-simulación | 1D completo (GT-SUITE), cinética, temperaturas FE, co-simulación, tiempo real (xRT) |
| Layouts | En línea, **V y bóxer** (cinemática, pines compartidos/independientes; gaseoso por fases) | 1–8 cilindros: inline, Vee, boxer (cárter común o separado), opuesto, radial, uniflow con poppet, sobrealimentado, reverse-uniflow | Multicilíndrico 4T | Cualquier planta (elementos discretos) | Cualquier motor/vehículo |
| Admisión 2T | Láminas estáticas/dinámicas, pistón, disco rotativo; inlets separados/compartidos por red | Case/cylinder reed (con Boyesen/floor), reed+piston, piston, disco/eje/tambor rotativo, poppet; airboxes, boost bottles, throttles | — | Elementos genéricos | Elementos genéricos; VVT/VVL |
| Lumbreras avanzadas | Escape principal + **auxiliares** (directos o con conducto 1D) a colector común, **boost ports**, perfiles de ancho variables | Ventana única/puenteada con auxiliares, perfil arbitrario, poppet; powervalve en principal y/o auxiliares (control común o separado) | — | Válvulas genéricas según planta | VVT/VVL continua |
| Powervalves | **Sí**: ley por régimen, posiciones intermedias/fijas, RoofShift/HeightScale, también sobre auxiliares si se declara | Servo/neumática/mecánica, principal y/o auxiliares, control común o separado | — | Según planta | VVT/VVL |
| Barrido | Blair zonal (SCRE/Yamaha/custom/CFD) + **geométrico experimental estable** + JetReach multicara experimental | Blair con refinamientos, medido en aparato especial; 2–12 transfers con geometría de ducto | — | 2T por elementos (sin modelo dedicado declarado en lo consultado) | 2T por elementos; combustión predictiva |
| Combustión | Wiebe prescrita (predeterminada); MK turbulenta experimental 1.2; **entrainment bloqueado a banco** (no apto para simulación normal) | Dos modelos dos-zonas: Wiebe prescrita y **entrainment turbulento** operativo | Wiebe/predictiva 4T | Predictiva SI con knock por inducción química; Wiebe simple | SI Turb con entrainment; knock y CCV predictivos; cinética detallada |
| Detonación | Indicador experimental Livengood–Wu/Douaud–Eyzat (ON declarado) | (no destacado en lo consultado) | — | Modelo de knock predictivo por inducción | Knock predictivo, cinética detallada |
| Coeficientes de descarga | Escalar / mapas 0D y ports-v4 / Cda Blair medido, con dominios declarados y biblioteca trazable | (superficies Cd por puerto en Dat2T, según su documentación) | — | Mapas de elementos | Mapas y correlaciones de elementos |
| Escape | Cámara por cilindro/con colector, generador de prediseño, silenciadores por secciones | Tubo único, branch/log manifold; tuned/open/box/silencer, cono trasero perforado, ATAC; 4 generadores de tubo | Tubos/colectores 4T | Sistemas completos con acústica | Sistemas completos con acústica y temperaturas FE |
| Sobrealimentación | No modelada (sin mapas de compresor/turbina de planta) | Supercharger (centrífugo/Roots, con cooler) y turbo con intercooler/wastegate, mapas digitalizables (DigiComp/DigiTurb) | — | Turbos de planta | Turbos de planta |
| Herramientas de diseño | Diseñador de lumbreras (contorno variable), áreas-tiempo, generador de escapes, editores de admisión y de escape avanzado, arquitectura con equilibrado cinemático | Dat2T completo (verificación de ventana con modelo de barrido, STA, ductos, timing por elevación del cilindro), calculadoras de culata/CCR/BMEP, Movie2T (ondas animadas) | Dat4T + FMEP + Cams4T | R-Desk/R-Post, HRA, calibración automática | GEM-3D desde CAD, TPA/CPOA, calibración |
| Estudios paramétricos/optimización | Estudios por planes del usuario + comparación A/B; sin optimizador automático | Batch2T; utilidades de diseño en Dat2T | Batch4T | Calibración automática de modelos | Optimización y calibración integradas |
| Facilidad de uso | Portable único, aprendizaje medio; opciones avanzadas con editores gráficos (mapas Cd aún CLI) | Suite separada pre/post; aprendizaje alto según guías de terceros | Ídem | Licencia industrial, ecosistema Realis | Licencia industrial, ecosistema GT-SUITE |
| Rendimiento computacional | ~segundos por punto a 24 celdas en casos de referencia (sin tiempo real) | Sin tiempo real declarado en lo consultado | Ídem | WAVE-RT en tiempo real | GT-POWER-xRT en tiempo real |
| Validación experimental | **0 VALIDATED** (etapa 3: 13 FAILED/177 NOT VALIDATED); comparativa condicionada | El fabricante declara buen acuerdo dinamométrico «si el motor se modela en detalle» y publica casos de clientes — declaración comercial sin benchmark cruzado | Declaración análoga | «Líder industrial» declarado; sin benchmark cruzado | «Industry standard» declarado; sin benchmark cruzado |

## Diferencias frente a EngMod2T eliminadas entre 1.0 y 1.3

1. **Powervalves y escapes auxiliares simulados** (en 1.0–1.2 solo dibujo):
   Dino2 1.3 los modela con conductos propios, colector común y ley por
   régimen, combinables con Blair. Persisten diferencias de detalle
   (control separado por auxiliar, tipos de válvula del fabricante).
2. **Layouts especiales representados** (V/bóxer con fases y mecánica
   cinemática, pines compartidos): en 1.2 eran proxy gaseoso. No cubre
   opuestos, radial, uniflow con poppet ni sobrealimentados de EngMod2T.
3. **Boost ports y colectores ramificados por cilindro** en el solver.
4. **Barrido dependiente de la geometría** (experimental estable) y
   **JetReach multicara**: ausentes en 1.2; experimental, sin mejora
   predictiva global demostrada.

## Diferencias que persisten (sin atribuir superioridad a nadie)

- **Combustión entrainment operativa**: EngMod2T la ofrece en simulación
  normal; en Dino2 1.3 está bloqueada a banco de investigación (L05).
- **Knock predictivo**: WAVE/GT-POWER modelan inducción química; Dino2
  solo expone un indicador experimental con ON declarado (L04).
- **Validación publicada/precisión**: el fabricante de EngMod2T declara
  concordancia dinamométrica y casos de clientes; Dino2 cerró su campaña
  con 0 VALIDATED. Sin benchmark cruzado ejecutado no se atribuye ventaja.
- **Admisión completa y sobrealimentación**: airboxes/boost bottles
  combinados, poppet y turbo/sobrealimentación con mapas
  (DigiComp/DigiTurb) de EngMod2T no tienen equivalente en Dino2.
- **Animación de ondas** (Movie2T), **CAD→modelo** (GEM-3D) y
  **optimización automática**: no implementados en Dino2 (L13).
- **Tiempo real/co-simulación** (WAVE-RT, xRT): fuera del alcance (L14).

El nicho verificable de Dino2 sigue siendo otro: simulador 1D 2T/4T
gratuito y portable, con trazabilidad de evidencia por observable,
herramientas de prediseño integradas y verificación numérica completa.
