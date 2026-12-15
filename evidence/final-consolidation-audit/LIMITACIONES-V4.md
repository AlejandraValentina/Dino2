# Limitaciones que afectan al proyecto V4 500 cc

Fuente: dictamen y riesgos de la etapa 5 (`E:\V4-2T-viabilidad\etapa-05-diseno-final\`),
sin modificar el diseño del V4 en esta consolidación.

| Limitación de Dino2 | Impacto en el V4 | Qué lo resuelve (no Dino2) |
|---|---|---|
| Barrido: perfil Scre genérico y extracción protegida (sin SEv(SR) medido ni orientación de chorros) | La potencia unitaria simulada (33,8 kW a 15 000 rpm) puede desviarse ±10–20 %; la forma de curva no es fiable | Rig de barrido / CFD validado del monocilíndrico de prototipo |
| Escapes auxiliares y boost: solo geometría en el diseñador, sin simulación como puertos | Si el cilindro final los adopta, Dino2 no los evalúa; el diseño actual no los necesita (escape principal único modelado) | Extensión del solver (fuera de alcance) o ensayos del monocilíndrico |
| Combustión: Wiebe prescrita sin datos del motor; turbulenta experimental fuera de dominio a ~900 K | Avance/duración/Cburn son supuestos; la presión pico simulada (97 bar) no acota la real | p(θ) medida en prototipo; ajuste de avance con control de detonación |
| Detonación con Súper 95: sin modelo de knock | La CR 15,5 simulada (+3,5 %) no es declarable segura; la selección quedó en CR geométrica 14 | Ensayos de detonación en el monocilíndrico (Fase 0 del plan) |
| Régimen 15 000 rpm: 27,3 m/s de velocidad media de pistón y ≈8 555 g en PMS fuera de bancos de validación del solver (máx. documentado ≈13 500–15 000 en casos de concurso sin validar) | La zona de pico simulada es extrapolación mecánica: rodamientos, bielas y lubricación mandan | Predimensionamiento + ensayos de durabilidad por fases; régimen sostenido inicial 14 000 |
| Arquitectura V4: el multicilíndrico es proxy gaseoso (fases genéricas), sin mecánica de pin compartido ni equilibrado | ×4 de la potencia unitaria es orientativo; cargas de pin, apoyos y sellado entre cárteres no salen del solver | Cinemática independiente (ya hecha) + prototipo V4 de banco con medición de apoyos |
| Cargas térmicas/mecánicas: pared uniforme a 440 K, sin FEA ni temperaturas por bancada | El puente de escape y la bancada trasera pueden ser puntos calientes no vistos; ~90–150 kW a disipar sin redimensionar en Dino2 | Instrumentación térmica del prototipo y cálculo estructural específico |
| Precisión de potencia: dictamen 13F/177NV/0V de la etapa 3 | 180 CV es objetivo de diseño condicionado, no resultado: la banda honesta se solapa con ≈150–185 CV | Medición en dinamómetro del monocilíndrico y traslado al V4 con pérdidas compartidas medidas |

Lo que Dino2 sí resuelve razonablemente para el V4: comparación de
geometrías de escape/transfers entre sí, tendencias de régimen, áreas-tiempo
de prediseño y selección de la familia de cámara — siempre a igual
configuración de modelo y con las bandas declaradas.
