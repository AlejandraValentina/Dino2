# Verificación de transfers independientes y Blair multicilíndrico

Fecha: 2026-12-10. Rama: `research/2t-scavenging-physical-model`. Continuación desde `ae5ffd7`. SDK usado: .NET 10.0.100 ya instalado.

## Estado arquitectónico

- El cierre Blair por cara conserva cada paquete firmado TransferJet con identidad, vector de especies, masa, trazador, entalpía, temperatura y presión. Los paquetes se ordenan por ID antes de agregarse, por lo que permutar runners deja la presión de cilindro y el resultado del ciclo invariantes.
- La ruta de cara distribuye cada paquete entrante entre bypass/cortocircuito, desplazamiento y mezcla. El flujo inverso queda separado y retiene su paquete y donante; el progreso SR suma el suministro por cara normalizado por su temperatura/composición y presión común del cilindro.
- Los inventarios conservativos del cilindro siguen teniendo una sola fuente de verdad. Las zonas Blair son subconjuntos; al aceptar un paso, solo se proyecta a cero una masa zonal negativa de hasta `1e-12 kg`, dejando el total del cilindro intacto. Predictores RK intermedios toleran hasta `1e-8 kg` de exceso negativo por el caso límite de agotamiento, y se recortan al evaluar.
- El estado multicilíndrico mantiene inventario y progreso Blair local por cilindro; admite `BlairProfilesByCylinder`, reinicio y acoplamiento mediante admisión/escape compartidos.
- La guarda de Blair con transfers independientes y la guarda de Blair multicilíndrico se retiraron con sus bancos respectivos. Se mantiene la guarda `BlairJetReach` multicaras porque falta una ley geométrica de acceso a múltiples chorros.

## Evidencia y regresión

| Grupo | Resultado | Evidencia |
|---|---|---|
| Cara única, runners múltiples, orden y paquetes heterogéneos | PASS | `--blair-independent-single`, `--blair-independent-multi-order`, `--blair-heterogeneous-packet-bank` |
| Historia Blair y contratos agregados | PASS | `--blair-scavenging-bank`, `--2t-predictive-contracts` |
| Termodinámica/conservación zonal | PASS | `--blair-thermodynamic-bank`; residuos de masa/especies/trazador en redondeo; energía de agotamiento `1.230076e-6 J` (`2.015196e-8` relativo) |
| Multicilíndricos genéricos de 2, 3 y 4 cilindros | PASS | `--blair-multicylinder-bank`; periodicidad global, balances locales/globales y SR individual |
| Perfiles personalizados y aislamiento vs. monocilíndrico | PASS | `--blair-multicylinder-special`; discrepancia previa observada ≤0,72 W y ≤`1.11e-8 kg` de masa fresca |
| Admisión/escape compartidos, fases distintas e interacción | PASS | `--blair-multicylinder-shared`; 2 cilindros a 120°, presión de unión variable, balance energético/trazador y SR individual |
| Proyecto/checkpoint multicilíndrico y reinicio continuo | PASS | `--blair-multicylinder-restart`; perfiles sobreviven round-trip; potencia, energía y masa atrapada reiniciadas coinciden con ejecución continua |
| Importador CFD y contratos predictivos | PASS | `--2t-predictive-contracts`; fixture/importación y contratos existentes |
| Sensibilidad temporal/espacial de dos runners | PASS, con dictamen espacial no convergido | `bancos/convergencia-2t-independiente.csv` y `bancos/analisis-convergencia.md` |
| Sensibilidad X30 hipotética | PASS, no es validación experimental | `bancos/x30-sensibilidad-sintetica.csv` y `bancos/ejecutar-sensibilidad-x30.ps1` |
| Compilación completa | PASS | `dotnet build Dino2.slnx --no-restore`; 0 advertencias, 0 errores |
| Suite general `Dino2.Tests` | PASS | 43/43 grupos; incluye configuración/proyecto JSON, CSV, checkpoints, campañas 0D/ports-v4, CD y solver físico |
| Termoquímica reactiva | PASS | 17/17 grupos; NASA/mezclas, combustión, equilibrio, conservación, refinamiento temporal/espacial, ductos 1D, MUSCL y no convergencia explícita |
| Modelo 4T | PASS | `Dino2.FourStroke.Tests`: 25/25 grupos, incluye persistencia/exportación, ciclos y refinamiento |

La prueba heterogénea da a cada runner temperatura, mezcla de especies y fracción de trazador diferente, impone caudales asimétricos y entrada/salida simultánea, y comprueba el donante del flujo inverso. El chequeo de ruta cierra cada especie, masa, entalpía y trazador; el bypass recibe aportes de más de un donante. La permutación de paquetes es bit a bit invariante en los vectores enrutados.

## Convergencia numérica

La matriz ejecuta tres ramas de tres niveles: espacio-tiempo conjunto, malla con `MaximumStepDeg` y Courant externos fijos, y paso temporal con malla fija. Con Courant fijo, el límite CFL interno también cambia con el tamaño de celda; por ello la segunda rama mide refinamiento malla/CFL, no error espacial puro a `dt` constante. El cambio temporal entre niveles extremos es pequeño (potencia −0,026 %, masa atrapada −0,026 %, presión pico −0,015 %). El barrido malla/CFL a `MaximumStepDeg=0,65°` cambia potencia +8,52 %, masa atrapada +5,63 %, presión +4,33 % y eficiencia de atrapamiento +6,05 % de 12 a 48 celdas por runner; caudales A/B cambian +11,74/+11,40 %. Persiste una variación de ~4 % por duplicación de malla. La malla no muestra convergencia asintótica bajo este refinamiento.

La traza pública presenta masa de desplazamiento zonal y SR, pero no el vector temporal completo de inventarios de todas las zonas. El informe identifica esa limitación de observabilidad, además de reportar eficiencias y caudales de cada cara.

## Geometría y contraste X30

Se revisaron nuevamente fichas de homologación y archivos Senior/Junior congelados. Las fuentes publican tres conductos de transferencia, ángulos de apertura, desarrollo/anchos máximos de lumbrera y elementos de identificación. No dan longitud interna, secciones hidráulicas, distribución de área, curvatura ni condiciones iniciales de cada runner. El área total `0,0014 m²` de la configuración Dino2 es dato del proyecto con procedencia de medida desconocida; no equivale a medición individual.

La prueba sintética ensaya tres ramas iguales con longitudes hipotéticas 0,08/0,12/0,20 m, diámetro hipotético 30 mm y área igual por rama. Se reportan ambos motores a 8.500, 11.500 y 13.500 RPM. La potencia hipotética cae entre 7,7 % y 43,6 % respecto al agregado, según longitud y condición; la gran amplitud confirma sensibilidad a la geometría asumida. No se calibraron dimensiones a la potencia y estos casos no reconstruyen ni validan un X30 físico. Se mantiene pendiente el contraste físico hasta obtener geometría medida/publicada suficiente.

Clasificación y fuentes reproducibles: `bancos/geometria-x30-fuentes.md`, `bancos/geometria-x30-disponible.csv` y `bancos/verificar-geometria-x30.ps1`.

## Dictamen final de verificación arquitectónica

La arquitectura de transfers independientes con paquetes conservativos por cara y estado Blair local multicilíndrico queda verificada por los bancos descritos. Pasaron paquetes heterogéneos, reversa, cortocircuito múltiple, permutación, perfiles por cilindro, reinicio, balances y periodicidad; también las regresiones general, termoquímica y 4T y la compilación completa. El paso temporal es estable en el caso estudiado. La malla espacial todavía no converge asintóticamente; por tanto, no se declara precisión espacial suficiente para usar la potencia calculada como valor de diseño. La falta de geometría X30 medida/publicada impide validación experimental del modelo de runners; no impide esta verificación numérica de la arquitectura.

No se modificó 4T ni archivos CFD de Muse; no se implementó geometría mecánica del V4, no se generaron portables y no se hizo push.
