# Banco virtual del modelo de barrido Blair 1996

Fecha: 2026-12-09  
Rama: `research/2t-scavenging-physical-model`  
Base heredada: `bd61212`; commits previos conservados.  
Estado: banco independiente completado; acoplamiento al motor bloqueado por el dominio inicial no físico de los ajustes publicados.

## Resultado principal

Se implementó en `Dino2.Core` un evaluador de las correlaciones volumétricas de Blair 1996 para SCRE, Yamaha 6, Yamaha 12 y Yamaha 14, junto con referencias analíticas de mezcla perfecta y desplazamiento perfecto y la conversión de fracción volumétrica a másica. El cierre histórico de Dino permanece sin cambios y sigue siendo el único selector usado por el solver.

El banco reducido confirma las curvas de Blair y su derivada en el intervalo físico de evaluación, verifica la conservación bajo discretización y mide la sensibilidad al tamaño de incremento. A SRv=0, SCRE, Yamaha 6 y Yamaha 14 presentan eficiencia volumétrica negativa y los cuatro ajustes dan pureza fresca instantánea negativa. Corrección: Yamaha 12 da eficiencia inicial positiva (`SEv(0)=+0.01446`) y pureza inicial positiva (`Pi_e(0)=+0.16934`), aunque conserva un inventario fresco incompatible con cilindro inicialmente residual puro. Integrar cualquiera desde ese estado requiere una transición o extensión que las publicaciones no especifican. No se agregó un selector de motor con fallback o clamp inventado; por esta razón la etapa de integración en el solver no es aceptable todavía.

## Ecuaciones y revisión de erratas

La correlación de Blair 1996, §3.3.1–3.3.4, se evalúa como:

`g(SRv) = K0 + K1·SRv + K2·SRv²`  
`SEv = 1 − exp(g)`  
`TEv = SEv/SRv`

Para el banco con volumen, presión y temperatura constantes, un incremento de volumen fresco `dSRv` entra y el mismo volumen sale. El balance de volumen fresco da `dSEv/dSRv = 1 − Πe`, donde `Πe` es la pureza fresca volumétrica instantánea del escape. Al derivar la ecuación de Blair:

`Πe = 1 − dSEv/dSRv = 1 + (K1 + 2·K2·SRv)·exp(g)`

El signo delante del término exponencial es **positivo**. El signo menos impreso para la ecuación 3.3.12 no coincide con la derivada de 3.3.4 ni con el balance de volumen. La implementación lo verifica con diferencia finita central independiente.

La edición 1990 es una referencia diferente: sus curvas son lineales en `log(1−SE)` y el banco usa un algoritmo incremental con factores de desplazamiento, mezcla y bypass; no se mezclaron sus coeficientes o curvas con la familia cuadrática 1996. La tabla 1990 de SCRE/YAM6 queda archivada para una fase independiente si resulta necesaria.

## Banco y comparación

`run_virtual_bank.py` genera `bank-comparison.csv`, `published-fit-curves.csv` e `increment-sensitivity.csv`. Incluye mezcla perfecta (`SE=1−exp(−SRv)`, `Πe=SE`), desplazamiento perfecto (`SE=min(SRv,1)`, pureza 0 antes del desplazamiento completo y 1 después), los cuatro ajustes de Blair y una integración del cierre zonal actual de Dino.

El caso zonal de comparación es una idealización reproducible, no una nueva simulación de motor: inventario total uno, gases frescos y residuales con igual `R` y `T`, presión/volumen/temperatura constantes, acceso directo al escape igual a cero, `τ=0,4 ms`, apertura de 120° a 8500 RPM y suministro uniforme hasta `SRv=2`. Se representa el relajamiento jet→bulk de primer orden y se descarga desde bulk como en el cierre actual. Esta igualdad termodinámica es necesaria para que el balance volumétrico también sea másico en el banco reducido; no representa diferencia térmica real X30.

La entrada fresca se balancea con salida igual en masa. La transferencia jet→bulk es interna y conserva las etiquetas fresca/residual; por paso se verifican masa total, trazador fresco y no negatividad. Las referencias de los coeficientes de Blair en los CSV son **derivadas de ajustes publicados**, no puntos crudos medidos independientemente. `source/curvas-derivadas.csv` conserva asimismo la exportación anterior de la biblioteca, con su metadato de dominio no certificado.

| Ajuste 1996 | Intervalo físico muestreado de SRv (0–4) | SEv(0) | Πe(0) |
|---|---:|---:|---:| 
| SCRE | 0,3314–4,0000 | −0,01631 | −0,18726 |
| Yamaha 6 | 0,1158–4,0000 | −0,03216 | −0,09275 |
| Yamaha 12 | 0,0822–4,0000 | +0,01446 | +0,16934 |
| Yamaha 14 | 0,1618–4,0000 | −0,02963 | −0,08194 |

El límite inferior de esta tabla es el primer punto del barrido matemático que satisface `0≤SEv≤min(SRv,1)`, `0≤TEv≤1` y `0≤Πe≤1`; se encontró por muestreo con paso 0,0001, no es el rango experimental certificado. A SRv=0, los ajustes no cumplen condiciones iniciales comunes. Yamaha 12 evita valores negativos de SEv/Pi en cero, pero comienza con eficiencia y pureza frescas positivas sin carga suministrada, y por tanto también viola el estado inicial del banco.

La prueba de integración incremental inicia en SRv=0,5, donde los cuatro ajustes son admisibles, con inventario fresco igual a la eficiencia del ajuste en ese punto. Al terminar en 2, el error de Euler explícito al integrar `dSE/dSRv=1−Πe` baja en proporción al incremento: para `ΔSRv=0,02` queda entre 0,00564 y 0,00703; para `ΔSRv=0,001`, entre 0,000282 y 0,000348. Ese resultado confirma consistencia diferencial en el intervalo y conservación del incremento; no resuelve la inicialización desde cilindro residual puro.

## Conversión termodinámica volumen–masa

La pureza y eficiencia de Blair están expresadas volumétricamente. A presión común, fracción volumétrica fresca `φv`, constante específica `Rf`, temperatura fresca `Tf`, constante residual `Rr` y temperatura residual `Tr` dan la fracción másica:

`φm = [φv/(Rf·Tf)] / ([φv/(Rf·Tf)] + [(1−φv)/(Rr·Tr)])`

El evaluador incluye esta conversión y una prueba con `Rf≠Rr` y `Tf≠Tr`. Una aplicación de motor encendido debe formar composición y entalpía desde los donantes existentes y permitir que sus flujos firmados transporten especies y energía; no puede sustituir la fracción de inventario por `SEv` ni cambiar masa atrapada después de integrar.

## Decisión de integración al motor

La conversión anterior resuelve la transformación volumétrica/másica, pero no resuelve el inicio de la curva. Los ajustes presentan distintas eficiencias no nulas o negativas en cero y rangos de admisibilidad diferentes. Continuar la curva desde el estado de residual puro requeriría especificar cómo combinarla con el comportamiento previo al primer SR admisible, manteniendo continuidad de pureza, disponibilidad instantánea de cada especie, entalpía y flujos reversos. Blair no proporciona esa transición en las curvas tabuladas ni en los datos archivados.

Un fallback automático al modelo histórico, un recorte a `[0,1]`, desplazar SR para forzar SE(0)=0 o un clamp por composición añadirían una ley nueva no respaldada y podrían violar el balance diferencial. Por ello no se incorpora aún selección Blair al solver. No hay simulaciones nuevas del X30: las cinco corridas archivadas permanecen como referencia, pero no se atribuye a los perfiles SCRE/YAM12/YAM14 una predicción X30 ni se recalcula una potencia con ellos. Las potencias de fricción Legacy/Blair existentes son postprocesos y no cambian.

Para desbloquear la integración hacen falta uno de estos datos primarios: código/listado original que describa la regularización de la fase inicial; los puntos experimentales crudos de Fig. 3.10–3.15 con incertidumbre y rango medido para construir un perfil que pase por el origen; o una regla de transición publicada y validada independientemente. Luego aún habrá que contrastar composición instantánea/temperatura/entalpía y retorno con trazador o pureza de escape medida.

## Pruebas y reproducibilidad

- `dotnet run --project tests/Dino2.TwoStroke.Tests -- --blair-scavenging-bank` — PASS: coeficientes, derivada y signo corregido, límites mezcla/desplazamiento, dominio bajo, conversión volumen–masa y entradas inválidas.
- `dotnet run --project tests/Dino2.TwoStroke.Tests` — PASS: suite 2T completa, incluidas conservación, barrido zonal, transferencias, periodicidad y persistencia.
- `python evidence/blair-scavenging-model/run_virtual_bank.py` — PASS: derivadas por diferencia finita, positividad y balance de la referencia zonal, cuatro ajustes y refinamiento del incremento.
- No se ejecutó regresión 4T, campaña X30, Cartwright ni biblioteca completa.

La suite se ejecutó con SDK .NET 10.0.100 instalado en `%TEMP%` para esta sesión; no se modificó `global.json`. Los CSV de entrada y las fuentes verificadas del archivo QUB se copiaron bajo `source/`.
