# Comparación comercial de UX — EngMod2T/4T, GT-POWER y Ricardo WAVE

**Regla de evidencia aplicada:** solo documentación pública oficial leída en esta auditoría. Nada de lo siguiente proviene de haber ejecutado los productos comerciales (no hay trial público verificable: ver §5), y no se afirma ningún tiempo, clic ni precio salvo los expresamente publicados y citados. Cada bloque indica URL. Las recomendaciones para Dino2 son inferencias de patrón, no afirmaciones sobre los comerciales. No se copia ningún diseño, nombre ni icono propietario.

## 1. EngMod2T / EngMod4T (Vannik Developments) — referencia directa 2T

Fuentes: https://vannik.co.za/EngMod2T.htm · /EngMod2TDetails.htm · /EngMod4T.htm · /EngMod4TDetails.htm · /EngMod2T%20-%20Outputs.htm · /OutputsDegree.htm · /OutputsRPM.htm · /Contact.htm

- **Flujo en tres programas separados:** Dat2T (construcción del modelo), EngMod2T (simulación) y Post2T (resultados), más Batch2T (lotes secuenciales), DigiComp/DigiTurb (digitalización de mapas) y Movie2T (animación de ondas). EngMod4T espeja la estructura con Dat4T/Cams4T/FMEP auxiliares.
- **Construcción por clases de motor:** 1–8 cilindros (2T) / 1–16 (4T); línea, V, bóxer, pistón opuesto, radial, uniflow; admisión por láminas (cárter/cilindro/+piston port), pistón, disco rotativo (eje/tambor) o válvula poppet; escape con ventana principal ± auxiliares, perfil definido por el usuario, válvula poppet por leva y **powervalve** mecánica/neumática sobre principal y opcionalmente auxiliares —es decir, el catálogo 2T de competición existe como conceptos de primera clase en su documentación.
- **Utilidades de diseño previas a simular (el patrón más relevante para Dino2):** generador de escapes afinados (Blair, FOS/Overmars, «Modern», «High Performance»), verificación de ventana de lumbrera, verificación de STA (área-tiempo específica), verificación de conductos y **actualización de la distribución subiendo/bajando el cilindro completo**, calculadoras de cámara, relación de compresión de cárter y BMEP objetivo, y wall temperature por conducto/cilindro/cárter.
- **Resultados (Post2T):** cinco familias —por grado de cigüeñal, por RPM, por tiempo, diagrama P-V y mapas— con selector de trazas «Thermo- and Gasdynamic» (presión, Mach, temperatura, onda izquierda/derecha por separado, pureza, combustión, caudal…) registrables en cualquier conducto/puerto/plenum/cilindro, e importación de curvas medidas (traza y potencia) para comparar. El concepto «Power Range» compara motores por banda útil de RPM, no solo por un pico.
- **No verificable en público:** que Dat2T ofrezca asistente, plantillas, canvas con iconos o editor de perfiles — la documentación oficial describe capacidades y utilidades, no la interacción. Tampoco hay en la página oficial actual oferta de trial/evaluación (precio publicado: US$400 suite, licencia nodo/perpetua —único precio afirmado porque la propia página lo declara).

## 2. GT-POWER (Gamma Technologies)

Fuentes: https://www.gtisoft.com/products/gt-power · /products/gt-suite · /products/gt-automation · /products/gt-play · /downloads/general-downloads · /products/gt-suite-v2027-new-features

- **Marco por componentes reutilizables** en GT-SUITE (GT-ISE construye/corre, GT-POST reporta; GEM3D para CAD). La ayuda completa es de pago/login: los manuales y tutoriales no son públicos, así que la organización de paneles/lienzo no es verificable desde fuera.
- **Engine Model Builder (v2027):** flujo guiado que construye un motor completo desde pocos inputs (alcance publicado: línea, turbo, gasolina/diésel), con personalización posterior. Es el ejemplo comercial verificado de «arranque guiado» frente al arranque directo de Dino2.
- **Estudios:** optimizador multiobjetivo/Pareto con visualización de coordenadas paralelas y cómputo distribuido; Case Setup con «Super Parameters» que pueden añadir/quitar subsistemas por caso; GT-Automation con Python para sustituir trabajo repetitivo.
- **GT-Play:** publicar un modelo exponiendo solo parámetros/salidas elegidos y acotados para usuarios no expertos que barren y post-procesan desde el navegador —análogo, como patrón, a un «Modo básico» acotado de Dino2.
- Sin trial público declarado en las páginas leídas.

## 3. Ricardo WAVE (hoy Realis Simulation)

Fuentes: https://realis-simulation.com/products/wave · /products/wave/rapid-model-construction-and-tuning · /products/wave/efficient-workflows-across-applications · /support/software-updates/realis-simulation-2025-1 · /support/training/

- **Cadena WaveBuild → R-Desk → R-Post:** construcción rápida con importación CAD y mallado 1D automatizado, bases de datos de combustible/material, librerías de usuario e importación masiva desde Excel; R-Desk como entorno de ajuste («model tuner» con extracción automática de parámetros variables), comparación entre sesiones y optimizador por superficies de respuesta para calibrar con datos de banco.
- **Capas de usuario:** base de modelos de ejemplocompleta, diagnósticos avanzados declarados como capacidad, vídeos de formación vía portal de cliente. La interacción concreta del canvas (paneles por elemento) solo consta en subidas no oficiales: **no se afirma**.
- Sin trial público declarado en las páginas leídas.

## 4. Comparación frente a Dino2 1.3 (solo con lo verificado arriba)

| Dimensión | EngMod2T (docs) | GT-POWER / WAVE (docs) | Dino2 1.3 (ejecutado) |
|---|---|---|---|
| Arranque | Construcción separada en Dat2T (interacción no pública) | Guided Builder (GT, alcance v2027) / construcción rápida (WAVE) | Sin guía: abre 4T MUSCL con plantilla; «Nuevo proyecto» carga plantilla sin explicar procedencia |
| Chequeos previos | **STA, lumbreras, conductos, escape generado** como utilidades explícitas | Diagnósticos declarados (alcance genérico) | **No existe** un paso «Verificar» previo: el primer chequeo es simular 25–45 s y leer la columna 38 (U-03) |
| Diseño 2T | Catálogo completo (auxiliares, powervalves, perfiles) y generador de escapes | Sin UI 2T-específica documentada públicamente | Herramientas existentes (lumbreras, áreas-tiempo, cámaras, disco/láminas dinámicas, aux/boost/PV) pero **fuera del editor principal** y con enums como texto (U-09/U-10) |
| Resultados | Selector de trazas por ubicación + medida superpuesta; Power Range por banda | Post-proceso y comparación entre casos/sesiones declarados | A/B maduro y honesto, curvas con tooltip, P-V y ciclo por RPM; peor en: tabla de 38 columnas, indicada/cigüeñal mismo color (U-13/U-14) |
| Estudios | Batch secuencial (Batch2T) | DOE/optimización y Case Setup con Super Parameters | Preview de costo + candidatos ordenados + verificar malla (destacado positivo); sin optimizador automático (U-24, opcional) |
| Aprendizaje | Web oficial extensa con ejemplos trabajados | Tutoriales en instalador (login) / portal | Manual fuera de la app; ejemplos en el portable sin galería en la UI (U-18) |
| Honestidad de dominio | No consta en lo público leído | No consta | **Mejor que la referencia pública:** banners de validación pendiente, fuera-de-dominio explícito, procedencia por punto —aunque mal presentado (U-03) |

## 5. Qué adaptar y qué evitar

**Adaptar como patrones genéricos (sin copiar):** (1) utilidades de verificación previas a simular —STA, eventos de lumbrera, áreas efectivas, suma de longitudes del escape— con estado pasa/avisa y salto al campo; (2) arranque guiado que genera un modelo Dino2 editable (nunca caja negra); (3) selector de trazas por ubicación y por pregunta (rendimiento / ciclo / ondas / diagnóstico) en vez de tablas monolíticas; (4) superposición de medida con procedencia guardada como dato; (5) casos agrupados con tabla de qué varía por caso y ejecución secuencial con progreso (Dino2 ya tiene la base); (6) modo acotado para no expertos (patrón GT-Play) implementado como Básico/Avanzado propio; (7) ejemplos ejecutables dentro de la app.

**Evitar:** programas separados con traspasos de archivo (fricción y desincronización), documentación solo tras login, lienzos genéricos de propósito general que exijan decenas de componentes antes del primer resultado, e importar nombres/iconos ajenos.

**No verificable y no afirmado:** tiempos de aprendizaje, clics, precios más allá del publicado por Vannik, existencia de asistentes en Dat2T/WaveBuild, y cualquier puntuación comparativa cuantitativa. Dino2 no fue «peor/peor» en ningún número: lo fue en descubribilidad y en chequeo previo guiado, que son hechos de esta ejecución frente a documentación ajena.
