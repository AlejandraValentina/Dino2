# Diagnóstico de combustión lenta

## Alcance y reproducción

Se reprodujeron los casos congelados `CONFIG-4T-1500RPM.json` y `CONFIG-2T-3000RPM.json`. Los CSV de entraintment ahora guardan inventario, velocidades, escala, tiempo, tasas, energía química estimada y dominio de correlación por paso aceptado. Se preservan los dos casos incompletos como referencias; los cambios de modelo se identifican con una formulación y correlación distintas.

La conversión de ángulo a tiempo del integrador es `dt = dCA/(6·RPM)` porque el cigüeñal gira a `6·RPM` grados por segundo. En 1500 RPM, 1° son 111,111 μs. En 3000 RPM, 1° son 55,556 μs. Las ventanas observadas fueron 106,592° (11,844 ms) para 4T y 106,543° (5,919 ms) para 2T. Los relojes no explican la combustión lenta.

## Referencias incompletas

| Caso | SOC–EVO | S_L en la traza | u_T en la traza | l_T | τ=l_T/S_L al EVO | pendiente Me−Mb al EVO | combustible consumido |
|---|---:|---:|---:|---:|---:|---:|---:|
| 4T, 1500 RPM, EVO 450° | 343,408–450° | 0,657–0,920 m/s | 1,20 m/s | 4,00 mm | 6,085 ms | 0,19587 g de 0,36062 g entrained | 9,956 mg de 28,619 mg (34,79%) |
| 2T, 3000 RPM | 344,133–450,677° | 0,732–1,074 m/s | 1,635 m/s | 2,70 mm | 3,687 ms | 33,023 mg de 55,900 mg entrained | 1,338 mg de 5,061 mg (26,43%) |

Los tiempos de burn-up ocupan una fracción grande de cada ventana. El modelo base utiliza `dMe/dt = ρu Af (S_L + u_T)` y `dMb/dt = (Me−Mb)/τ`, con `τ=l_T/S_L`. Así, el avance de `Me` puede ser rápido mientras el primer orden deja una cola importante de mezcla pendiente. La velocidad laminar desciende durante la expansión; como `τ` es inversamente proporcional a `S_L`, esa cola se consume aún más despacio.

El kernel explica parte del retardo inicial: el frente empieza con un radio geométrico finito de 0,03·B y sin energía de ignición añadida. El radio y el área crecen, tocan paredes y la combustión sigue después del contacto; la geometría no se detiene al tocar una pared. El caso de referencia 4T alcanza CA10 en 411,866° absolutos (51,866° ATDC), 7,607 ms después del SOC. El 2T alcanza CA10 a 75,102° ATDC, 5,054 ms después del SOC.

En 4T, la apertura a 450° (90° ATDC) limita artificialmente la ventana del caso de referencia y no es la distribución adoptada para la prueba representativa. La prueba con EVO 500° (140° ATDC) alcanza CA10/50/90, pero conserva una turbulencia proxy declarada, no medida. No se trata como predicción ni calibración.

## Dominio y termodinámica

Los dos casos de referencia permanecen dentro del casco práctico de Metghalchi–Keck 1982. Se verificó explícitamente `dCA/(6·RPM)` y sus ventanas. En las trazas, la densidad no quemada, temperatura no quemada, presión y velocidades son finitas; no se observa una conversión errónea de unidad que explique las masas pendientes.

La entalpía química NASA permanece en el estado de especies; el calor químico que se exporta en la traza es la tasa de consumo de combustible multiplicada por el PCI NASA y se interpreta como diagnóstico, no como fuente de energía añadida. La conservación de energía no depende de ese diagnóstico. En ambos motores queda suficiente oxígeno global para la fracción de combustible pendiente; el limitante dominante es la tasa de avance/reacción y la ventana, no el agotamiento estequiométrico. No se identifica agotamiento geométrico del volumen total: al EVO queda volumen de mezcla sin incorporar en 4T y mezcla pendiente dentro del frente.

La región entrained comparte una única energía/temperatura termodinámica entre la mezcla pendiente y los productos. El vector `PendingFreshSpeciesKg` conserva por separado la composición de mezcla sin quemar, pero no una energía independiente; `T_entrained_K` es la temperatura de la zona mezclada, no una temperatura medida de la submasa pendiente. Esta limitación impide atribuir un `T_pending` independiente sin extender el cierre termodinámico.

## Causa prioritaria

La causa dominante comprobable es la combinación de la ley de burn-up de primer orden, un `τ` de varios milisegundos y las ventanas SOC–EVO. También contribuyen el kernel inicial y parámetros de turbulencia/escala declarados como asumidos. La pérdida Hohenberg, el residuo no quemado y la geometría de frente no están aislados suficientemente para asignarles una fracción causal. No se aumentó turbulencia para mejorar trabajo; las sensibilidades y rechazos fuera de dominio están en `SENSIBILIDAD-TURBULENCIA.csv`.

Fuentes: [Blizard–Keck, SAE 740191](https://saemobilus.sae.org/papers/experimental-theoretical-investigation-turbulent-burning-model-internal-combustion-engines-740191), [Tabaczynski–Ferguson–Radhakrishnan, SAE 770647](https://saemobilus.sae.org/papers/a-turbulent-entrainment-model-spark-ignition-engine-combustion-770647), [Keck, ecuaciones de burning 4.1–4.11 (1982)](https://james-keck-memorial-collection.unibs.it/JCKeck-papers/Keck-IntlSympCombustionInst-19-1451-1982.pdf).
