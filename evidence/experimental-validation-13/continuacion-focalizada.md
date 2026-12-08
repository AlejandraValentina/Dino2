# Continuación focalizada · campaña experimental 13B

Fecha: 8 de diciembre de 2026. Base de datos y comparaciones: commit `dc5340d`; protocolo congelado de 13 preservado. Ningún dato de TCC-III, X30 o Greeves se usó para ajustar parámetros en esta continuación.

## TCC-III: localización del desacuerdo

El archivo de OpenFOAM sigue siendo una curva declarada experimental, pero no se recuperó un identificador que la enlace a una sesión concreta de la tabla A2. La correspondencia de pico y rpm con A2 es una comprobación de plausibilidad, no prueba de identidad de muestra. El archivo contiene 1.440 valores de presión absoluta, de 0 a 719,5° cada 0,5°; se conserva el cero de PMS de escape y no se recentra el pico. El artículo publica estadística de tandas y geometría, no incertidumbre/covarianza para esta traza digital concreta. Por eso no se cambia el veredicto `NOT VALIDATED`.

Con los límites de fase fijados por IVC 240,8°, PMS de compresión 360°, EVO 484,8° y el cierre de ciclo a 720°, los errores por fase son reproducibles con `analisis-focalizado.py`:

| Fase | N | RMSE (bar) | Sesgo (bar) | Error absoluto máximo (bar) |
|---|---:|---:|---:|---:|
| Admisión/intercambio, 0–240,8° | 482 | 0,0186 | +0,0117 | 0,0397 |
| Compresión, 240,8–360° | 238 | 0,3665 | +0,2271 | 1,1054 |
| Expansión, 360–484,8° | 250 | 0,4756 | +0,2996 | 1,1411 |
| Escape, 484,8–720° | 470 | 0,0241 | −0,0010 | 0,0475 |

La diferencia se localiza dentro del cilindro cerrado: admisión y escape concuerdan con depósitos casi constantes, pero compresión y expansión mantienen presión calculada mayor. El exceso del pico de 1,095 bar y su fase de +0,5° son coherentes con este patrón. No es una deficiencia de resolución angular: la sensibilidad al refinamiento archivada es 0,000612 bar. El trabajo indicado difiere en +2,550 J/ciclo; el bombeo en +0,579 J/ciclo. El caudal calculado de 3,607 g/s y los 3,50 g/s de A2 no pertenecen a la misma sesión identificada.

### Causas físicas contrastadas e identificabilidad

| Mecanismo | Evidencia y prueba admisible | Conclusión |
|---|---|---|
| Relación de compresión | CR geométrica documentada 10,0; IVC 240,8°. Cinemática biela-manivela con 92/86/231 mm da CR efectiva geométrica aproximada 8,02 si se toma cierre instantáneo en IVC. | La fase comprimida apunta a masa/estado/transferencia; el CR tabulado no explica por sí solo el exceso. CR efectiva no equivale a presión predicha: hay flujo hasta cierre, paredes y transferencia entre crevices. |
| Masa atrapada y admisión | El caudal simulado excede el valor de tabla A2 en 0,107 g/s (3,1%), pero comparación entre sesiones no emparejadas. No existe aquí medición simultánea de masa atrapada ni curva de caudal de la sesión de presión. | Candidato compatible con sesgo de presión y trabajo. No identificable frente a temperatura, Cd y contorno de admisión. |
| Presión y temperatura de admisión | 95 kPa/318,15 K son condiciones nominales de A2. No se conoce la toma exacta o estado en la sesión del archivo. El escape a 101,5 kPa y 318,15 K representa un depósito equivalente, no el conducto pulsante. | Los errores pequeños durante intercambio no certifican el contorno del cilindro; una curva media en puerto/plenum puede ocultar ondas que afectan masa y estado al cierre. |
| Alzada/cierre y Cd | Eventos de tabla combinados con leyes seno cuadrado aproximadas; perfiles del tutorial tienen otras ventanas. Cd 0,70 es estimado. Los escenarios archivados 0,60 y 0,80 cambian la curva, y pared/Cd tienen correlación de respuesta angular 0,928. | Alzada efectiva, descarga y presión de borde quedan confundidas. Cd no se ajusta contra el pico. |
| Transferencia térmica | Caso base Hohenberg=1; adiabático sube RMSE total a 0,680 bar. La pared externa (310,05 K) reduce RMSE a 0,235 bar desde 0,249 bar, un cambio insuficiente para atribuir causa y sin ser temperatura interna medida. | La transferencia es relevante; la pared sola no identifica el coeficiente ni explica concluyentemente la sobrepresión. |
| Blow-by/crevices | La configuración no resuelve blow-by ni intercambio con volúmenes de intersticio; la geometría de cámara se reduce a holgura equivalente plana. | No hay medida de blow-by ni geometría de crevices asociada con la traza. Efectos indistinguibles de masa atrapada/volumen efectivo con la presión sola. |
| Propiedades del gas | El modelo congelado del caso es pseudoaire ideal con propiedades de aire. El motor está arrastrado y no hay combustión. | Propiedades dependientes de T y humedad son hipótesis secundarias plausibles; faltan composición y temperatura para cuantificarlas. No justifican una edición de modelo con estos datos. |

La matriz local de sensibilidad incluida en `tcc-sensibilidad-fases.csv` muestra que cambios en Cd producen deltas RMS del orden de 0,05 bar en compresión y expansión, frente a 0,37–0,48 bar de error de fase. Cambiar a pared externa solo produce 0,021–0,026 bar RMS en esas fases. Ninguna perturbación existente elimina el sesgo sin ajuste ad hoc. El análisis de sensibilidad no sustituye una matriz de derivadas para masa, temperatura de carga, IVC, fugas, crevices y propiedades: los últimos parámetros no cuentan con observaciones independientes ni barridos ejecutados. La presión de cámara por sí sola no identifica esos grados de libertad.

## Greeves 380: uso admisible de las 41 observaciones

El CSV de origen conserva 13 puntos Mk I y 14 de Mk II y Mk III de las tablas 4.1–4.3, páginas 79–81 de la tesis de Cahoon. `analisis-focalizado.py` genera los contrastes comunes y picos medidos. Pico tabulado: Mk I 37,57 hp a 7.000 rpm; Mk II 41,34 hp a 6.750; Mk III 44,19 hp a 6.750. Mk III−Mk I pasa de +5,49 kW a 6.750 rpm a −0,88 kW a 7.250 rpm, así que el conjunto es informativo sobre desplazamiento de forma y máximo.

Está documentado: diámetro 82 mm, carrera 72 mm, biela 139,7 mm, compresión atrapada 6,57/8,30/7,75 y cárter 1,6; EVO 96/96/89°, IVO 76/78/78° antes del PMS, transfer abre 115/111/111° DPMS; anchos de escape 58 mm e inlet 46/58/58 mm. La tesis describe barrido loop, dos escapes primarios que se juntan a media longitud de difusor, dinamómetro de agua Heenan & Froude DPX1 y transductores en cabeza, cilindro sobre escapes, inlet, transfer y escape. Las curvas 41 corresponden a potencias/cargas corregidas a condiciones estándar; el origen no aporta incertidumbre propagada por fila.

También se describen diferencias entre Mk I y Mk II/III en cámara (Mk I sin squish; II/III 50% squish), ángulos de retorno de transfer, área de carburador, sistema de escape y distribución. Las cotas de expansión publicadas muestran diámetros y longitudes del escape equivalente. Esto permite estudiar la respuesta total a las variantes; no aislar experimentalmente un cambio de distribución o escape. Las direcciones de los transfers y los detalles de la cámara no se han digitalizado como una geometría reproducible completa para Dino2.

La partición honesta por configuración es Mk I como candidato de calibración de geometría/modelo y Mk II/Mk III reservadas como contraste de variantes. Sin embargo, como las variantes añaden múltiples cambios de diseño, ni ellas validan un parámetro aislado ni Mk I puede calibrarse usando Mk II/III. Las curvas de presión de los distintos planos sí existen en la tesis y son la señal valiosa para una fase futura, pero todavía no están digitalizadas; quedan fuera de los 41 datos de prestaciones ya recuperados. El solver actual representa admisión por láminas y un escape, mientras Greeves usa inlet comandado por pistón y dos primarios; sus prestaciones solo admitirían un proxy de forma limitada, no una reconstrucción validada. No se fabricaron configuraciones ejecutables con valores inventados.

La precisión de transductores descrita en la fuente es aproximadamente ±3% de escala completa, no ±3% de lectura; no se transfiere a una cota de potencia ni se propaga sin escalas/certificados de canales. Las potencias de tablas están redondeadas a 0,01 hp. Las incertidumbres de par, sincronización, ambiente, corrección SAE y covarianza entre BMEP/consumo/AFR/eficiencia no están disponibles. La matriz completa permanece `UNQUANTIFIED` para esas contribuciones.

## Ensayos de componentes independientes y cambios físicos

La biblioteca ya contiene un banco acústico Eindhoven y contrastes de reflexión/transmisión, pero es del mismo material que su calibración parcial. No se presenta como validación independiente. Maxter ofrece cuatro repeticiones y bandas del 95% para Cd/Cf, con definiciones de área distintas y caudal fijado; faltan salto de presión y área abierta compatibles para mapear esos datos directamente a Cd bidireccional de puerto. La tesis Greeves aporta presión pulsante por múltiples planos, pero sus curvas aún requieren extracción con referencias de fase y calibración de canal.

Fuentes útiles ya recuperadas: el método de trazador de Schweitzer/DeLuca cuantifica short-circuit y carga fresca (NACA TN 838, exactitud reportada cercana a 1%); Ishigami et al. reporta ±2% en sus condiciones; Foudray/Ghandhi mide composición atrapada en un 2T DI; Hashimoto et al. aborda trapping a 8.000 rpm. Benson investigó Cd de escape con flujo dinámico y encontró coeficientes distintos de flujo estacionario. Esos métodos identifican magnitudes que las curvas X30 no contienen, pero sus resultados no son intercambiables como números universales para este motor.

Referencias: [NACA TN 838](https://ntrs.nasa.gov/citations/19930081598), [medición por trazador de Ishigami et al.](https://doi.org/10.1299/kikai1938.28.1560), [Foudray y Ghandhi](https://doi.org/10.4271/2003-32-0081), [Hashimoto et al.](https://doi.org/10.4271/850182), [Benson, flujo de escape estacionario y no estacionario](https://doi.org/10.1243/pime_proc_1959_173_048_02), [tesis Cahoon](https://pure.qub.ac.uk/en/studentTheses/unsteady-gas-flow-through-a-naturally-aspirated-two-stroke-intern/).

No hay un nuevo contraste de componente cuantitativo ejecutado en esta continuación que permita corregir una ley física del solver con parámetros transferibles. En particular, los barridos de sensibilidad existentes no son calibraciones. No se cambia ningún cierre físico por falta de soporte específico y covarianza; implementar una corrección en estas condiciones podría esconder el desacuerdo de fase comprimida.

## X30 y robustez numérica

Se preservan sin cambios las configuraciones y curvas existentes. Sus Senior/Junior y todos los regímenes de Fig. 10 ya se investigaron; siguen excluidos de validación independiente. Greeves tampoco rescata una comparación de potencia de X30. El veredicto X30 sigue `NOT VALIDATED`, y no se ajusta una combinación nueva de parámetros a la misma curva.

La auditoría posterior de DeepSeek se conserva en [`x30-root-cause/INFORME.md`](x30-root-cause/INFORME.md): transferencias 1D y mezcla por zonas reducen el RMSE agregado, pero desplazan el régimen de potencia máxima y dejan errores de forma importantes. Dado que las hipótesis se eligieron frente a la misma Fig. 10, es sensibilidad diagnóstica; no justifica un cambio físico del solver ni modifica el veredicto.

El caso T09 2T a 9.000 rpm tiene periodicidad en escalas espaciales ×1 y ×4, pero falla en ×2 tras 160 ciclos: cambio 8,079×10⁻⁴, componente dominante momento de escape, celda 1. Un punto que falla intercalado entre dos que pasan no demuestra convergencia espacial; tampoco demuestra automáticamente oscilación multiciclo. La localización en la celda terminal del escape sugiere interacción entre frontera, advección y grilla, pero no se dispone de historia por ciclo ni de un ensayo de dominio extendido para distinguir oscilación multiciclo de limitación de frontera/flujo físico. Veredicto: `NUMERICAL NONPERIODICITY UNRESOLVED`; se conserva el rechazo de banda. No se aumenta tolerancia ni ciclos a posteriori ni se interpola una banda.

El TCC tiene ya una comparación temporal/espacial documentada para su configuración fija. La variación máxima de 0,000612 bar es pequeña frente al error de modelo. No se afirma convergencia de otros estados ni del acoplamiento de contornos. Para T09 se necesita guardar residuo firmado por ciclo y componentes, repetir una serie de pasos temporales en mallas ×1/×2/×4 desde estados equivalentes y revisar el outflow de escape sin cambiar el criterio congelado. Hasta entonces el contraste no se declara validado numéricamente.

## Veredictos y artefactos

| Fenómeno/caso | Veredicto de esta continuación |
|---|---|
| TCC-III, presión en admisión e intercambio con depósitos | Concordancia de curva en esta configuración; identidad de sesión/contorno no verificada |
| TCC-III, compresión/expansión | Discrepancia reproducible, causa no identificada; `NOT VALIDATED` |
| TCC-III, resolución refinada | Sensibilidad del caso fijo pequeña (0,000612 bar); no resuelve error físico |
| Greeves, prestaciones tabuladas | Diferencias de variantes cuantificadas; validación de solver no ejecutable sin digitalizar trazas y reconstruir topología |
| Componentes 2T | Fuentes identifican métodos/observables; no hay parámetros transferibles listos para corregir cierres |
| X30 | Se conserva: diagnóstico previo, no validación independiente |
| T09 2T ×2 | No periódico; incertidumbre de mecanismo numérico/físico abierta |

Reproducir los cuatro CSV derivados:

```powershell
python evidence/experimental-validation-13/analisis-focalizado.py
```

Los archivos fuente de presión, alzada, geometría, 41 puntos Greeves, incertidumbre, inventario, configuraciones X30 y resultados originales permanecen en sus rutas anteriores. No se reemplazaron ni recalibraron. No se generó un portable nuevo porque no hay corrección experimental implementada/aceptada en esta campaña parcial; el portable de la etapa de origen permanece válido solo para el código que identifica su manifiesto.
