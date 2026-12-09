# Fricción 2T y sensibilidad del cierre de barrido X30

Estado: evaluación focalizada; X30 continúa `NOT VALIDATED`. Rama `research/2t-friction-scavenging-validation`, creada desde `main` en `6d892073ebbdc8e8c55004c9856f82786a6c9767`. Se reutilizaron los expedientes previos del 9 de diciembre; no se repitieron campañas ni se ajustó ninguna pérdida a la potencia de banco.

## Modelo de fricción Blair seleccionable

Se añadió `TwoStrokeFrictionModel.Blair1996` al proyecto 2T. `LegacyCoefficients` es el valor predeterminado y conserva exactamente la ley anterior. La opción Blair se serializa como `"frictionModel": "Blair1996"`, queda identificada en la revisión/procedencia, y se aplica tanto a motor 2T como a cilindros de redes multicilíndricas 2T. El modelo 4T no cambió.

La ecuación reportada por Blair para motocicletas de encendido por chispa con rodamientos de elementos rodantes es FMEP = 105 × carrera[m] × RPM. Es equivalente a 3150 × velocidad media del pistón[m/s]. La implementación sustituye la fricción global una sola vez, después del trabajo indicado del cilindro y cárter. El bombeo permanece en el trabajo indicado y no se descuenta de nuevo. Los términos de fricción exportados reflejan el término lineal equivalente; no se presentan como pérdidas físicas independientes medidas.

No se implementó reparto de fricción por segmentos, falda, bulón, cabeza/pie de biela, rodamientos, retenes o auxiliares. No hay arrastre en caliente, cargas, geometrías internas, viscosidad/temperatura de película ni mediciones de desmontaje que justifiquen esos términos o sus coeficientes. Blair es una correlación global empírica, no una base para inventar componentes.

## Comparación en regímenes focalizados

La tabla se deriva de las curvas archivadas y solo cambia el postproceso de fricción. Por eso potencia indicada, masa atrapada, eficiencia de barrido y periodicidad no varían entre Legacy y Blair. Se realizó una nueva simulación Blair de Senior zonal a 11 500 rpm para comprobar la selección recién implementada; coincide con el CSV Blair anterior en potencia indicada, potencia efectiva, masa atrapada y eficiencia de barrido dentro de 1e-10 relativo.

| Caso | RPM | Pi kW | Efectiva Legacy kW | Efectiva Blair kW | Banco kW | Error Blair kW | Fresca atrapada mg | Eficiencia barrido |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Senior original | 11 500 | 17,491 | 13,146 | 15,945 | 21,345 | −5,400 | 84,752 | 0,8112 |
| Senior transfer 1D + zonas | 8 500 | 11,787 | 9,212 | 10,942 | 12,957 | −2,015 | 79,313 | 0,9300 |
| Senior transfer 1D + zonas | 11 500 | 22,260 | 17,829 | 20,715 | 21,345 | −0,630 | 106,885 | 0,9311 |
| Senior transfer 1D + zonas | 12 500 | 25,643 | 20,468 | 23,817 | 20,757 | +3,060 | 113,536 | 0,9089 |
| Senior transfer 1D + zonas | 13 500 | 33,293 | 27,228 | 31,163 | 18,211 | +12,952 | 133,639 | 0,9172 |
| Junior original | 11 500 | 11,738 | 7,556 | 10,192 | 15,470 | −5,278 | 59,013 | 0,7154 |

Blair reduce el error a 11 500 rpm, pero empeora el Senior zonal a 12 500 y 13 500 rpm y sigue muy por debajo del banco en el Junior. No mejora de forma consistente la curva completa; se ofrece como alternativa documentada, no se elige como reemplazo predeterminado ni se proclama validado.

## Barrido jet/bulk: diagnóstico y límite de corrección

El cierre actual intercambia masa, especies, trazador y entalpía entre jet y masa mediante una relajación de primer orden con `JetMixingTimeS`. La fracción de descarga desde el jet se define por `ExhaustJetAccess × Mjet / (Mbulk + ExhaustJetAccess × Mjet)`. En X30 se fijaron 0,4 ms y acceso 0 sin medición específica. Los ensayos anteriores ya cuantificaron:

- A 13 500 rpm, acceso 0,5 cambia la potencia indicada de 33,293 a 17,942 kW, la efectiva de 27,228 a 12,373 kW y la masa fresca atrapada de 133,639 a 74,880 mg. Acceso 1 baja la efectiva a 10,521 kW y la masa a 67,890 mg.
- El cambio ya ensayado a mezcla escalada angularmente (0,3407 ms a 13 500 rpm) solo reduce la efectiva a 26,802 kW y la masa a 131,605 mg. A 8 500 rpm, el caso angular (0,5412 ms) sube la efectiva de 9,212 a 9,762 kW y la masa de 79,313 a 82,675 mg.

El acceso al escape domina la sensibilidad y produce un cambio grande de estado; la variación de tiempo de mezcla evaluada tiene un efecto mucho menor. Ninguna variante corresponde a una magnitud medida en el X30, y escogerlas para igualar la curva confundiria calibración con física. Se conservaron masa, especies y energía y no se alteró el cierre del solver.

Una alternativa física plausible es transportar energía cinética de flujo medio y turbulento (K, k, ε), calcular la escala integral de turbulencia y relacionar una tasa de mezcla con `τ = lT/u′`, en vez de fijar un tiempo global y una fracción de acceso. [Ortenzi y Bossaglia describen ese tipo de modelo para el X30](https://doi.org/10.3390/en16134947), incluyendo energía de entrada calculada desde caudal, velocidad, presión, área y momento, y advierten que los coeficientes requieren mejor calibración experimental/CFD. Dino2 no contiene velocidades de chorro espaciales, tumble, energía turbulenta ni una fracción de sección de escape ocupada por el jet. El banco X30 disponible no mide presión/velocidad sincronizada, masa atrapada o composición cortocircuitada. Por ello no hay datos para cerrar esas ecuaciones en Dino2 sin coeficientes inventados; no se implementa un “modelo alternativo” con valores supuestos. El expediente especifica esos observables como requisito de una mejora futura.

Las corridas de acceso y tiempo, sus configuraciones y CSV originales se copiaron bajo `reference/`; el `selected-comparison.csv` y `scavenging-sensitivity.csv` se reproducen con `analyze_x30.py`. El único cálculo nuevo se reproduce con `run_blair.ps1`. La entrada, traza y curva nuevas quedan en `source/`, `configs/` y `results/`.

## Pruebas

- Release CLI con .NET SDK 10.0.404: compilación limpia, 0 advertencias y 0 errores.
- `tests/Dino2.TwoStroke.Tests`: pasó geometría, malla, reed, conservación, barrido, periodicidad, determinismo, variantes, persistencia, CSV y las comprobaciones nuevas de Blair (ley, compatibilidad, revisión y round-trip JSON).
- `tests/Dino2.Multicylinder.Tests`: pasó conservación, periodicidad y redes de 2–4 cilindros, incluyendo la ruta multicilíndrica 2T.
- La corrida nueva de Senior zonal a 11 500 rpm fue periódica en 23 ciclos; masa residual `7,90e−19 kg`, energía residual `1,48e−12 J`; la identidad de Blair reprodujo el resultado archivado.

No se ejecutó la regresión 4T porque el cambio está limitado al selector 2T y las regresiones relacionadas 2T mono/multicilíndrica pasaron. `git diff --check` se registra al cierre. No se modificaron hipótesis de mezcla/barrido, otros subsistemas, ni la interfaz de usuario.
