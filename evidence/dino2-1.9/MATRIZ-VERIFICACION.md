# Matriz de verificación Dino2 1.9

| Área | Verificado | Pendiente / límite | Evidencia principal |
|---|---|---|---|
| Arquitectura, mantenibilidad y compilación | Release compila sin warnings/errors; suite central 126/126 y sub-suites pasan. | Revisión de seguridad especializada/estática independiente y threat model no sustituyen estos tests; no se declara una auditoría de penetración. | [`REGRESION.log`](REGRESION.log), stdout completo |
| Modelo 2T | Balances, especies, mapas, dominio, periodicidad, transferencia y casos multicilíndricos automatizados pasan. | No se cambia la física 2T por falta de datos que identifiquen una corrección; X30 no es holdout. | [`MEJORAS-2T.md`](MEJORAS-2T.md), `x30-comparison.csv` |
| Modelo 4T pseudoaire | Identidad `m_fuel=m_air/AFR`, cierres de masa/energía, convergencia y 25/25 grupos 4T pasan; F-69 synthetic se regeneró y pasa. | No implica especies/masa explícita de combustible ni exactitud de potencia experimental. | [`MEJORAS-4T.md`](MEJORAS-4T.md), truth sintético |
| Solvers, estabilidad y conservación | Convergencia periódica, refinamiento, determinismo, conservación y pruebas de límites en suites 0D/1D/reactivas. | El refinamiento numérico no establece error contra el motor real; algunos casos declarados fuera de dominio siguen rechazados. | `REGRESION.stdout.log`, límites de [`DIAGNOSTICO-FISICO.md`](DIAGNOSTICO-FISICO.md) |
| Motores multicilíndricos, sobrealimentación y turbo | Redes, turbo mapeado y genérico, colectores, arquitecturas y Desktop pasan. | Correlaciones/mapas externos requieren dominio y procedencia apropiados por configuración. | `REGRESION.log` y `REGRESION.stdout.log` |
| Combustión, transferencia térmica y dinámica de gases | Pruebas reactivo, entrainment, calor, ondas y conservación pasan. | Correlaciones siguen empíricas; no hay CA10/50/90 ni flujo sincronizado compatible para holdout X30/TCC. | [`INVESTIGACION-CIENTIFICA.md`](INVESTIGACION-CIENTIFICA.md), [`VALIDACION-EXPERIMENTAL.md`](VALIDACION-EXPERIMENTAL.md) |
| Diseño y optimización | Calibración sintética, sensibilidad, diseño, perfiles y checkpoints automatizados pasan. | La campaña larga es costosa (~27 min solo Core tests); resultados sintéticos no calibran un motor real. | [`CALIBRACION.md`](CALIBRACION.md), `REGRESION.log` |
| Asistente, validación y persistencia | Desktop verifica edición, mapas, configuración, proyectos, resultados y reapertura; flujo generalizado/turbo pasa. | La regresión no cubre todas las combinaciones posibles de plataforma/idioma/escala DPI. | `REGRESION.stdout.log` |
| Rendimiento y robustez | Tiempos y asignaciones de casos representativos están en stdout; suite integrada termina con código 0. | La campaña de sensibilidad es el cuello de botella; no hay benchmark representativo de usuario con presupuesto de memoria/CPU formal. | `REGRESION.log` |
| Portable, reproducibilidad e integridad | Build reproducible desde commit limpio; integridad final se documenta al publicar y verificar ZIP/sidecar/manifiesto. | Validación de ejecución final solo en Windows x64 disponible en este entorno; otras plataformas quedan fuera. | [`PORTABLE.md`](PORTABLE.md) |
| Comparación con simuladores comerciales | No se afirma equivalencia. | Faltan comparación independiente, incertidumbre, instrumentación, familias de motores y protocolos con AVL BOOST/GT-POWER. | [`LIMITACIONES.md`](LIMITACIONES.md), [`DICTAMEN-FINAL.md`](DICTAMEN-FINAL.md) |

## Distinción de evidencia

**Verificación numérica:** el código resuelve y conserva las cantidades declaradas dentro de las tolerancias automatizadas, y responde reproduciblemente a entradas y refinamientos probados.

**Validación experimental:** las predicciones se comparan con medidas independientes, trazables y reservadas, con geometría, condiciones de contorno e incertidumbres compatibles. TCC/X30 son diagnósticos heredados; no satisfacen este criterio. La validación experimental independiente de Dino2 1.9 queda pendiente.
