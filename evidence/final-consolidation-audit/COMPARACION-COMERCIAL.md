# Comparación comercial (documentación oficial consultada)

Fuentes: Vannik Developments (EngMod2T/EngMod4T, sitio oficial vannik.co.za,
páginas de producto/detalles/salidas y estado de versiones), Realis
Simulation (WAVE/WAVE-RT, sitio oficial realis-simulation.com y folleto),
Gamma Technologies (GT-POWER, sitio oficial gtisoft.com y folleto 2023).
Solo se afirman prestaciones **confirmadas en esas fuentes**; donde la
fuente es comercial y no verificable (precisión, velocidad), se marca como
declaración del fabricante sin benchmark propio. Dino2 no se ha comparado
ejecutando los productos comerciales: **no se atribuye superioridad en
precisión ni rendimiento a ninguno**.

| Dimensión | Dino2 1.2 (en main) | EngMod2T (referencia directa 2T) | EngMod4T | Ricardo WAVE (Realis) | GT-POWER (Gamma) |
|---|---|---|---|---|---|
| Alcance | 2T y 4T mono/multicilíndricos 0D/1D con conductos, Desktop integrado | Suite 2T multicilíndrica (Dat2T + simulador + Post2T + Batch2T + DigiComp/DigiTurb + Movie2T); GPB para conductos | Suite 4T multicilíndrica equivalente (Dat4T/Post4T/Batch4T/FMEP/Cams4T) | 1D gas dynamics de planta completa (WAVE) y tiempo real (WAVE-RT), co-simulación | 1D Navier–Stokes completo (GT-SUITE), cinética química, FE de temperaturas, co-simulación, tiempo real (xRT) |
| Layouts | Inline/multicilíndrico genérico; **sin mecánica V/boxer/opuesta** | 1–8 cilindros: inline, Vee, boxer (cárter común o separado), opuesto, radial, uniflow con poppet, sobrealimentados | Multicilíndrico 4T (detalle en su sitio) | Cualquier planta (elementos discretos) | Cualquier motor/vehículo |
| Admisión 2T | Láminas estáticas/dinámicas, disco, **pistón (nuevo en 1.2)** | Case/cylinder reed, reed+piston port, piston port, disco/eje/tambor rotativo, poppet | — | Elementos genéricos de admisión | Elementos genéricos; VVT/VVL y desactivación |
| Barrido | Blair 1990 incremental (SCRE/YAM6/custom; medido/derivado/CFD declarado) | Modelo Blair con refinamientos, medición en aparato especial; 2–12 transfers con geometría de ducto al cilindro | — | 2T por elementos (sin modelo de barrido dedicado declarado en lo consultado) | 2T por elementos; combustión predictiva |
| Combustión | Wiebe prescrita (predeterminada) + turbulenta reducida experimental (1.2) | Dos modelos de dos zonas: Wiebe prescrita y entrainment turbulento (con VibeA/M/Durat calculados) | Wiebe/predictiva 4T | Predictiva SI con modelo de knock por inducción química; Wiebe simple de 3 puntos | SI Turb sensible a tumble/swirl con entrainment; DIPulse diésel; CCV y knock predictivos; cinética detallada |
| Escape | Cámara por cilindro con segmentos, restricción, Cda Blair, generador de prediseño (1.1) | Por cilindro, colectores, log manifolds, cajas, silenciadores, conos traseros perforados, restrictores | Tubos/colectores 4T | Sistemas completos con acústica | Sistemas con acústica y temperaturas estructurales FE |
| Herramientas de diseño | Diseñador de lumbreras, áreas-tiempo, generador de escapes (1.1); editores de admisión (1.2) | Dat2T como preprocesador completo; calculadoras de culata, CCR y BMEP objetivo; Movie2T (ondas animadas) | Dat4T + FMEP + Cams4T | R-Desk/R-Post, análisis de presión-gases (HRA), calibración automática de modelos | GEM-3D/GT-SpaceClaim desde CAD; análisis de presión (TPA/CPOA) |
| Powervalves / escapes auxiliares | **No modelados** (solo geometría en el diseñador) | Puertos auxiliares con/de powervalve (mecánica, servo o neumática; control común o separado) | — | Válvulas genéricas según planta | VVT/VVL variable continua |
| Precisión experimental | Declarada NO validada en absoluto (13F/177NV/0V, etapa 3); comparativa condicionada | El fabricante declara buen acuerdo con dinamómetro «si el motor se modela en detalle» y publica casos de clientes (p. ej. V4 de Martin Aircraft, kit RZ350) — declaración comercial, sin benchmark cruzado ejecutado aquí | Declaración análoga del fabricante | «Líder industrial» declarado; sin benchmark cruzado | «Industry standard / unmatched accuracy» declarado; sin benchmark cruzado |
| Rendimiento | ~110 s/punto a 24 celdas en el caso de referencia (etapa 1); sin tiempo real | No consta tiempo real en las fuentes consultadas | Ídem | WAVE-RT en tiempo real | GT-POWER-xRT en tiempo real |
| Uso | Portable gratuito/offline; curva de aprendizaje: media (JSON SI para opciones avanzadas) | Comercial, suite separada pre/post; aprendizaje alta según guías de terceros | Ídem | Licencia industrial, ecosistema Realis | Licencia industrial, ecosistema GT-SUITE |

## Brechas confirmadas de Dino2 frente a EngMod2T (directo)

1. Layouts especiales (V/boxer/opuesto/radial) simulables con mecánica
   propia: EngMod2T los declara; Dino2 solo tiene redes multicilíndricas
   genéricas (sin mecánica de V).
2. Powervalves y puertos de escape auxiliares simulados: EngMod2T sí;
   Dino2 no (solo dibujo).
3. Validación publicada con clientes y concordancia dinamométrica
   declarada por el fabricante: Dino2 cerró su campaña con 0 VALIDATED.
4. Inlet systems completos (airboxes, boost bottles, throttles,
   colectores con todas las combinaciones) y turbo/sobrealimentación 2T
   con mapas de compresor/turbina (DigiComp/DigiTurb): Dino2 cubre
   subconjunto (conductos, restricciones, soplado no modelado).
5. Animación de ondas (Movie2T): Dino2 muestra trazas/presiones de
   conducto, sin película de ondas.

Frente a WAVE/GT-POWER, además: cinética química y knock predictivos,
co-simulación/tiempo real, CAD→modelo, acústica completa, controladores
de planta y ecosistemas de calibración automática. Dino2 no compite en
esos planos y no se le atribuye ventaja alguna sin benchmark equivalente.
Su nicho verificable es otro: simulador 1D 2T/4T con trazabilidad de
evidencia por observable, herramientas de prediseño integradas y
distribución portable autocontenida y gratuita.
