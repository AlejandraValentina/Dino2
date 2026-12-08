# Consolidación integral de Dino2

8 de diciembre de 2026 · Windows x64 · SDK .NET 10.0.404

## Git y selección de ramas

El `main` local inicial era `a21c9bf`, respaldado por `backup/main-before-consolidated-release`. El remoto consultado tenía `main` en `cc6d13c`, antecesor del `main` local. La integración arrancó en `E:/dino2-consolidated` desde `345a33a`. El ancestro común de ciencia y UX fue `1107904`. Se preservaron las ramas originales, las entradas del stash y las modificaciones de los worktrees existentes. El Git remoto se consultó para verificar sus puntas.

| Referencia inicial | Punta | Dependencia y función | Decisión y evidencia |
| --- | --- | --- | --- |
| `main`, `origin/main` | `a21c9bf`, `cc6d13c` | Auditoría científica, configuración del shell | Ambos alcanzables desde `345a33a`. |
| `feat/scientific-corrections-11` | `7684ab2` | Ondas, fase prescrita, admisión y escape independientes, referencias acústicas y termoquímicas | Alcanzable desde la base científica. [Etapa 11](etapa11.md) |
| `feat/predictive-capacity-12` | `fbc4476` | Exterior radial conservativo y oxidación parcial con oxígeno limitado | Alcanzable desde la base científica, con límites declarados. [Etapa 12](etapa12.md) |
| `feat/real-engine-validation` | `345a33a` | Etapas científicas 11 y 12, disco, restricciones, conductos segmentados, balance por superficies y casos reales | Base elegida. [Campaña](../evidence/real-engines/REPRODUCIR.md) |
| `feat/ux-r4-professional` | `cb443bc` | 18 commits desde `1107904`, flujo profesional, variantes, recuperación, navegación e informes | Merge `766163c`. [Evidencia UX](../evidence/ux-phase2/informe.html) |
| `stage4`–`stage9` | `988d2ae`, `a5be73b`, `79c0597`, `a643d7c`, `4cee2f0`, `f813d12` | Cierre del ciclo 4T, estudios, motor 2T y escritorio, redes 4T | Las puntas y su evidencia están en la ascendencia científica. |
| `stage10`–`stage14c` y alias de recuperación | `02c6715`, `d8970e9`, `90c7aad`, `7a080e7`, `90693b2`, `87125f6` | Redes 2T, recuperación, acoplamiento conservativo, garganta, contratos y compatibilidad | Alcanzables. Se probaron proyectos anteriores con resultado y comparación A/B. |
| `stage15/modelos-fisicos`, `stage15b/science` | `af93787`, `82a137f` | Contornos de lumbrera, física 2T, mapas Cd | Alcanzables. [Etapa 15](etapa15.md) · [Integración 15B](consolidacion-stage15b.md) |
| `stage15b/desktop`, `ui/mahapps-shell` | `78df3e0` | Shell MahApps original | La interfaz equivalente y su evolución están en la historia seleccionada. |
| `stage15b/integration` | `6495331` | Nueve commits exclusivos por ascendencia, con parches Cd y documentación | Se verificaron los nueve por contenido. Los adaptadores Cd, importación y visualización modernos están incorporados. |
| `stage16/calibration`, `stage16/calibration-final`, `stage16/desktop-integration` | `3781be6`, `4b8e0cf`, `7b0ad24` | Campañas, ajuste físico, incertidumbre, instalación de mapas y Desktop | Alcanzables. [Cierre de etapa 16](consolidacion-etapa16-main.md) |

El inventario identifica las 50 referencias locales y remotas originales con su SHA completo, ancestro común y commits exclusivos. El segundo archivo lista el estado registrado y la divergencia de cada worktree, incluidos los `HEAD` separados. Dos compilaciones archivadas de UX, `723c6e6` y `8eeba80`, divergen por ascendencia. Sus cambios de validación, diseño compacto, recuperación y topología tienen equivalentes en la UX seleccionada. Se preservaron los archivos sin seguimiento de Desktop, ciencia y UX y las salidas modificadas de verificación de etapa 16. El texto de referencia experimental del worktree UX se incorporó al índice de la biblioteca. [Referencias](../evidence/consolidacion/referencias-git.csv) · [Worktrees](../evidence/consolidacion/worktrees-git.csv) · [Biblioteca](biblioteca-validacion.md)

### Auditoría de `stage15b/integration`

| Commit exclusivo | Contenido revisado | Integración |
| --- | --- | --- |
| `78df3e0` | Shell y accesibilidad de los documentos | Shell histórico integrado y ampliado por las fases UX. |
| `df4b873` | Primer mapa Cd, acoplamiento 4T/2T y evidencias 15B | Equivalencia de parche. El código posterior extiende las comprobaciones por dirección y contrato. |
| `51da42c` | Cd para puertos 2T `ports-v4` | Parche equivalente en `6a91d41`. |
| `d8ca006` | Importación e inspección en Desktop | Equivalente funcional en `0e13edb`, extendido mediante `DischargeMapView`, mapas de lámina y edición por cara. |
| `ad742fb`, `5c0fbad`, `b5d4317` | Historial de consolidación, regresión y protección del checkout | Evidencia y registro de recuperación preservados en la historia 15B. |
| `f261ff5`, `6495331` | Verificación y normalización de la evidencia | Cubiertos por `88a6bfc` y `d7d96bb`. |

## Cambios de integración y persistencia

- `TwoStrokeStudy.cs` era el único conflicto textual. Se combinó `SpeedValues()` de ciencia con la validación UX de ejes por rama para conservar estudios con grilla de investigación. La prueba integrada crea un estudio a 11.500 RPM.
- `TwoStrokeWindow.xaml.cs`, `TwoStrokeFiles.cs` y `MultiTwoStrokeFiles.cs` se combinaron sin conflicto textual. Se revisaron el editor compartido, la restauración, la validación de resultados y las variantes. Se añadieron opciones físicas de investigación a Desktop y una prueba de reapertura con conductos segmentados. La igualdad por contenido de las estaciones interiores permite comparar la configuración y su resultado tras deserializarlos por separado.
- Los editores multicilíndricos y de transfer conservan las propiedades de los conductos al editar geometría visible. La interfaz 4T mantiene sus barras de trabajo y agrupa las opciones nuevas en Avanzada. En 2T se puede volver a heredar el contorno general tras editar un extremo.
- Las versiones históricas conservan su procedencia original. El lector puede verificar el SHA-256 de un proyecto o estudio anterior en la forma que tenía al guardarse, antes de aplicar valores añadidos por el lector actual. Los formatos, esquemas, configuraciones y resultados siguen sujetos a sus validaciones. El guardado usa el formato vigente. La selección de resultados actuales comprueba revisión física, revisión numérica, esquema y layout.
- Los criterios de mapas Cd, campos de presión, campañas físicas y balances se conservaron con sus validadores. Las trazas, campos y balances solo se compararon donde estaban disponibles en el operador de cada caso.

## Regresión científica y paridad

El CLI compilado desde el candidato limpio se comparó con el portable científico `energy-final-extracted` de `5e5e676`, cuyo código científico permanece en `345a33a`. Se compararon todos los campos compartidos de curvas y trazas, salvo tiempos de pared. En la procedencia se cotejaron modelo, revisiones, esquema y formato. Las diferencias de build y fecha se registran como parte de sus sellos originales. Los dos recorridos históricos 4T T01 y T04 también reprodujeron exactamente siete filas de curva y 1.443 muestras angulares por caso frente al portable UX. [Paridad científica](../evidence/consolidacion/paridad-motores.csv) · [Paridad UX](../evidence/consolidacion/paridad-ux.csv) · [Script](../evidence/consolidacion/comparar.py)

| Caso reproducido | RPM | Potencia al eje (kW) | Par (N·m) | Δ potencia (W) | Estado |
| --- | ---: | ---: | ---: | ---: | --- |
| IAME X30 Senior, trazado figura 9 | 11.500 | 13,146 | 10,916 | 0 | Periódico |
| IAME X30 Junior, trazado figura 9 | 11.500 | 7,556 | 6,274 | 0 | Periódico |
| Aprilia RSA125, disco | 13.000 | 15,151 | 11,129 | 0 | Periódico |
| LJ465Q, admisión segmentada | 5.200 | 40,828 | 74,977 | 0 | Convergente |

La presión y los demás campos de traza comparables, el atrapamiento 2T, la transferencia térmica exportada, el balance energético y la periodicidad coincidieron exactamente. Se compararon 2.592 filas del mapa Senior, 2.624 del Junior y 5.120 del RSA125. El LJ465Q aportó 2.916 filas de traza multicilíndrica. Las curvas experimentales siguen clasificadas por procedencia. Las configuraciones reproducidas son reconstrucciones parciales y proxies. [Alcance del diagnóstico energético](diagnostico-energetico-2t.md)

## Regresión Desktop y publicación

La auditoría original tiene 13 tareas y 36 hallazgos. Se comprobó recuperación con cierre forzado, persistencia de tres variantes, ajustes numéricos compartidos, gráficos y mapas, estudio de ramas y exportación HTML. La sesión nativa verificó árbol, búsqueda, navegación y recuperación. La prueba WPF capturó 96 y 144 DPI mediante `RenderTargetBitmap`. La revisión con lector de pantalla y monitor físico a escalas distintas sigue parcial. [Regresión de los 13 flujos](../evidence/consolidacion/flujos-consolidados.csv) · [Revisión de los 36 hallazgos](../evidence/consolidacion/hallazgos-consolidados.csv) · [Auditoría original](../evidence/ux-phase2/flujos.csv)

El caso T09 del escape 4T obtuvo una banda de 0,467058 W. El T09 original 2T volvió a quedar sin banda porque el candidato a 9.000 RPM no alcanzó periodicidad en la malla ×2. Se mantuvieron las observaciones de ×1 y ×4 y el diagnóstico de ×2. [Detalle del T09 2T](../evidence/consolidacion/t09-original.json)

La distribución local usa `Dino2-consolidated-win-x64.zip`, Windows x64 autocontenido, con Desktop, CLI, ejemplos y la biblioteca seleccionada. El archivo externo `.sha256` se calcula sobre el ZIP terminado. La verificación de extracción y los resultados de ejecución quedan junto al paquete en `artifacts/consolidated-verification`.
