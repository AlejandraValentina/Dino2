# Blair 1990 — banco incremental de barrido

Fecha: 9 diciembre 2026 · Rama `research/2t-scavenging-physical-model` · Base `49e9482`.

## Conclusión

Prog. 3.2 se reprodujo como una biblioteca independiente de `Dino2.Core`. En el banco ideal de volumen, presión y temperatura constantes, el estado inicial es gas residual puro, los inventarios permanecen positivos, el volumen y el trazador fresco cierran, y las variables son continuas al avanzar SR. Los coeficientes M/C calculados coinciden con los valores teóricos impresos en las Figuras 3.17–3.18. El error de integración baja al refinar el incremento.

Esto hace de Blair 1990 una alternativa consistente para el **banco volumétrico idealizado** desde carga residual pura. No certifica todavía su integración en el solver: el listado no especifica cómo adaptar la partición por volumen a densidades, temperaturas, entalpías, volumen cambiante, inversión del flujo y retorno del escape del motor encendido. Se recomienda mantenerlo como candidato de investigación, sin selector ni conexión al solver hasta definir y verificar esos cierres.

## Fuente y algoritmo reproducido

Fuente primaria: G. P. Blair, *The Basic Design of Two-Stroke Engines* (1990), §3.3.2, pp. impresas 138–143, Figs. 3.15–3.19; Prog. 3.2, pp. 466–469; §5.1.5, pp. 217–220. Se inspeccionó el PDF local; páginas del PDF 77–81, 243–245 y 118–120. Tabla publicada usada sin ajustar a Dino: SCRE (`SRM=.74, SRPD=0, SCPD=0, SCAT1=0, YMAX=1`) y Yamaha 6 (`.68, 0, .17, 0, 1`).

Por incremento `dSR`, con cilindro de volumen unitario y entrada fresca pura:

1. `dSC = S·dSR`, `dVrem = dSR−dSC`.
2. `dVdisp = Y·dVrem`, `dVmix = (1−Y)·dVrem`.
3. La zona desplazada recibe carga fresca y desplaza igual volumen residual. A la zona mezclada entra `dVmix`; de ella sale `dVrem` con la pureza fresca de su estado **anterior**. El bypass sale directamente.
4. `Vmix ← Vmix−dVdisp`; `Vdisp ← Vdisp+dVdisp`; `Vfresh,mix ← Vfresh,mix+dVmix−Πmix·dVrem`.
5. `SE=(Vfresh,mix+Vdisp)/V`, `TE=SE/SR` y la pureza instantánea que sale es `(Πmix·dVrem+dSC)/dSR`.

El avance explícito usa el donante anterior, tal como el orden del listado. `Y=YMAX` hasta SRPD y luego decrece linealmente a cero en SRM. `S=SCPD` hasta SRPD y luego interpola linealmente a SCAT1 en SR=1. El listado limita S por abajo a cero, sin límite superior; se respetó ese límite inferior. Los parámetros de referencia permanecen en el rango físico y no requirieron un recorte superior.

### Regularización original y diferencia conservativa

Prog. 3.2 sustituye `SRPD=0` por `0.0001`, y sustituye `SRM≤SRPD` por `SRPD+0.0001`. Se reproducen esos dos pasos en el modo predeterminado. Con los valores publicados del banco solo actúa el primero. La implementación conservativa ofrece además `reproduceBasicRegularization=false`: conserva SRPD=0 y evalúa la pendiente desde ese límite, sin epsilon artificial. En SCRE/YAM6 la primera entrada no cambia porque en SR=0 se aplica YMAX y, con SRPD=0, SCPD; la diferencia posterior por la regularización es diminuta respecto al error de discretización mostrado. El BASIC calcula `MP=SC/SRPD`, pero esa variable no vuelve a leerse; parece una línea vestigial, y no se usa como ley de bypass.

El paso finito hace que el primer estado publicado corresponda a SR=0.001, no SR=0. En ambos perfiles `SE` parte de cero y aumenta desde el primer aporte. Para SCRE la pureza fresca inicial del escape es cero. Yamaha 6 tiene cortocircuito directo de 0.17 desde el inicio, por lo que la pureza saliente del primer paso es positiva. No se extrapola el modelo a SR negativo ni se reporta pureza para caudal nulo.

## Resultados del banco

La prueba focalizada de C# ejecuta 1400 pasos con `dSR=.001` hasta SR=1.4 y verifica positividad, límites de eficiencia/pureza, volumen mixto más volumen desplazado igual a uno y balance `fresh inventory + fresh exhaust = supplied fresh volume`. El banco Python repite los balances y compara incrementos.

| Caso (SR=1.4) | SE | TE | Pureza fresca instantánea del escape |
|---|---:|---:|---:|
| Blair 1990 SCRE | 0.871578 | 0.622556 | 0.795653 |
| Blair 1990 Yamaha 6 | 0.830066 | 0.592904 | 0.758357 |

Regresión de `log(1−SE)` sobre SR para los puntos de SR 0.3–1.4, como en el listado: SCRE `M=−1.56444, C=0.14566` frente a teoría impresa `−1.5644, 0.1457`; Yamaha 6 `M=−1.36097, C=0.14919` frente a `−1.3610, 0.1492`. Son ajustes de curvas **teóricas** y no constituyen comparación con mediciones por sí solos.

La comparación separa modelos y evidencia en `curve-comparison.csv` y `model-comparison.csv`: mezcla perfecta, desplazamiento perfecto, cierre zonal histórico de Dino idealizado, SCRE y Yamaha 6 de Blair 1990, y ajustes Blair 1996 SCRE/Yamaha 6. El zonal histórico usa el banco previo con acceso jet al escape cero, `τ=0.4 ms`, volumen/estado fijos, igual temperatura y constantes de gas; es una referencia virtual, no una corrida de motor. Pureza, SE y TE son volumétricas y comparten el volumen unitario inicial. La columna `evidence` distingue referencias analíticas, curvas teóricas derivadas y modelo zonal.

Los marcadores TEST de las Figuras 3.17–3.18 se digitalizaron por separado en `fig317-318-test-points.csv` y aparecen como cruces en la figura. Lectura manual aproximada: incertidumbre de digitalización estimada ±0.02 en eficiencia. No se confundieron con los símbolos/cálculos THEORY del autor ni se usaron para ajustar parámetros. El archivo no contiene mediciones crudas del banco ni incertidumbre instrumental. El listado imprime 1400 pasos (SR=1.4); para cubrir el eje hasta SR=2 de la Fig. 3.17, el mismo integrador se avanzó después hasta SR=2 sin cambiar parámetros. Los coeficientes M/C siguen calculándose únicamente en el rango que define Prog. 3.2, SR=.3–1.4.

### Sensibilidad y estado inicial de Blair 1996

Al refinar `dSR` desde .01 hasta .00025, el error absoluto de SE a SR=1.4 frente al cálculo con .0001 cae de `3.14e−3` a `4.75e−5` en SCRE y de `2.80e−3` a `4.24e−5` en Yamaha 6. La convergencia es aproximadamente de primer orden, como corresponde al paso explícito. La diferencia de la regularización SRPD=.0001 frente al límite directo SRPD=0 es pequeña pero no idéntica: a `dSR=.001`, la diferencia final de SE es `1.73e−5` para SCRE y `1.23e−5` para Yamaha 6 (`regularization-comparison.csv`).

Corrección explícita al informe anterior del banco Blair 1996: Yamaha 12 **no** tiene pureza inicial negativa. Evaluando su ajuste publicado se obtiene `SEv(0)=+0.01446` y pureza `Πe(0)=+0.16934`. Su carga fresca inicial sigue siendo incompatible con el estado inicial de cilindro completamente residual, aunque sus dos valores sean positivos. Los otros ajustes evaluados sí muestran pureza inicial negativa. El banco Blair 1996 y sus CSV se conservan; la referencia previa es `INFORME.md`.

## Posible integración futura, sin conectar ahora

Puede reutilizarse de Dino el inventario extensivo por especie, energía interna y trazador fresco (`ScavengingZoneState`), la temperatura, densidad y constante de gas calculables por composición, el cierre de presión/volumen (`ScavengingZoneClosure`) y los flujos firmados de entrada/salida del cilindro. Las zonas jet y bulk ya conservan masa, energía y etiqueta fresca y el solver calcula sus donantes para intercambio y escape.

Haría falta incorporar estado de progreso de barrido y volumen de entrada equivalente (`SRv` acumulado y referencia elegida); inventarios explícitos de la zona de desplazamiento y de mezcla; conversión masa–volumen en cada paso a partir del estado instantáneo de cilindro y de cada donante; composición y entalpía de cada corriente; regla conservativa para inversión/retorno que permita devolver al cilindro la mezcla real del escape; y límites por disponibilidad del inventario de cada donante, manteniendo cierre de especies, marcador y energía. El `V` constante del libro no incluye la compresión/expansión del pistón. La corrección aproximada de §5.1.5 con razón de presiones o densidades puede informar una propuesta, pero no sustituye un balance de volúmenes, masa y entalpía probado. El supuesto original de agotamiento del oxígeno residual tampoco debe convertirse directamente en marcador de aire fresco.

**Dictamen:** coherente y reproducible como modelo de banco volumétrico desde SR=0; base prometedora pero incompleta para solver con flujo no estacionario, composición y termodinámica variable. No se modificó el solver ni se ejecutaron simulaciones X30, V4, Cartwright, modelo 4T o portable.

## Artefactos y reproducción

- `src/Dino2.Core/TwoStroke/Blair1990Scavenging.cs` — algoritmo independiente.
- `dotnet run --project tests/Dino2.TwoStroke.Tests -- --blair-scavenging-bank` — pruebas focalizadas.
- `python evidence/blair1990-scavenging-model/run_blair1990_bank.py` — CSV y curvas reproducibles.
- `curvas-comparativas.svg` / `.png`, `blair1990-curves.csv`, `curve-comparison.csv`, `model-comparison.csv`, `increment-sensitivity.csv`, `regularization-comparison.csv`, `fig317-318-test-points.csv`.
