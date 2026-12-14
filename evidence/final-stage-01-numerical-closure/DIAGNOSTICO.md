# Diagnóstico numérico

Fecha de ejecución: 2026-12-14. Rama de trabajo: `research/2t-scavenging-physical-model`, base `8d65b7a`.

## Selección de paso

El paso angular candidato es el mínimo entre el límite mecánico, `MaximumStepDeg`, y el CFL local de admisión, expansión y transfers, multiplicado por `0.98`. El solver rechaza intentos que no pasan las evaluaciones RK o el dominio. Por tanto, fijar Courant mientras se cambia el número de celdas cambia también el paso de tiempo efectivo: esa rama mide sensibilidad conjunta malla/CFL y no un orden espacial con `dt` constante.

La auditoría añadida registra pasos aceptados y rechazados del último ciclo, `dt` efectivo, Courant advectivo/acústico máximo por conducto, periodicidad, tiempos, memoria máxima y lecturas negativas de zonas. La suma de masas negativas es acumulada sobre evaluaciones RK, no un déficit físico integrado. La proyección zonal aceptada se registra aparte; no duplica inventarios, no altera energía ni el inventario conservativo del cilindro.

## Hallazgos de estabilidad

El caso base 12 celdas llegó a periodicidad en 42 ciclos, error `3.82e-5`, 47.571 pasos aceptados y cero rechazos. En el ciclo final: paso medio `0.3144°`, máximo `0.3331°`, Courant acústico máximo `0.4288`, cero proyecciones zonales aceptadas y cambio de energía por proyección cero. Se observaron 132 lecturas negativas transitorias de zonas, con suma acumulada `1.57e-10 kg` y máximo por lectura `6.96e-12 kg`; son tolerancias RK intermedias, no masa negativa aceptada.

## Aislamiento de sensibilidad

El banco previo de paso temporal fijo a malla base informa cambios menores que 0.03 % en potencia, masa atrapada y presión pico al reducir a la mitad y a la cuarta parte la cota temporal. La rama 12/24/48 con CFL constante modifica varios resultados porcentualmente y no muestra orden asintótico; la convergencia física queda limitada por resolución espacial/CFL, no por el error temporal medido en la malla base. Las mallas 12/24/48 se repiten con auditoría por paso y se comparan en `CONVERGENCIA.csv`.

La comparación a paso real común refuerza el aislamiento: la media es 3.284 µs para 12 celdas a Courant .11 y 3.334 µs para 24 celdas a Courant .22 (1.5 % de diferencia en `dt`); potencia, masa y presión pico siguen cambiando aproximadamente 4.1 %, 2.66 % y 2.10 %. Al comparar ondas con interpolación temporal y espacial, el RMS de presión por ducto es 0.02–1.20 % relativo de 24 a 48 celdas y <0.90 % de 48 a 96. Las trazas 48/96 dan RMS ~0.98 % en presión de cilindro, ~7.6/8.3 % en caudal A/B, ~0.43 % en SR y ~1.10 % en masa de desplazamiento. La fase del pico de presión al centro de cada conducto no se desplaza a la resolución angular registrada. Las métricas completas están en `CONVERGENCIA_ONDAS.csv`.

Los tiempos medidos para 12/24/48/96 son 33.9/110.5/417.7/1884.8 s, para 42/43/46/56 ciclos y 47.571/96.294/207.661/513.095 pasos aceptados totales. Esto equivale a ~0.81/2.57/9.08/33.66 s por ciclo. La auditoría encendida aumenta el coste del caso 12 en 1.5 % de CPU respecto al mismo caso con captura visual idéntica y auditoría apagada. Con el integrador Heun y cero rechazos, la instrumentación exacta confirmó dos evaluaciones RHS por paso y 11 evaluaciones de eventos por ciclo; `EVALUACIONES.csv` registra el total reproducible de cada régimen. El contador auditado del último ciclo de malla 12 es 2.301 llamadas, igual a `2 × 1.145 + 11`.

La diferencia de potencia baja de 4.27 % en 24→48 a 2.23 % en 48→96; masa fresca baja a 1.53 % y presión máxima a 1.04 %. Las diferencias de potencia 12→24 y 24→48 no decrecen monótonamente, por lo que los cuatro niveles no sustentan un orden formal de convergencia fiable. No se ejecutó 192.

## Atribución por subsistema a 48 celdas

En el mismo caso sintético, se refinó un grupo de conductos por vez y se mantuvieron las otras mallas en 12 celdas (expansión 32). Refinar solo los transfers a 48 produce +8.70 % de potencia, +5.83 % de masa fresca y +4.21 % de presión pico respecto de 12; refinarlos todos produce +8.52 %, +5.63 % y +4.33 %. Refinar solo admisión/expansión (48/128) cambia esos indicadores −0.75 %, −0.59 % y −0.18 %. Esto señala la resolución espacial de los runners y su acoplamiento por cara como fuente dominante de la sensibilidad; el banco no apoya atribuirla a la discretización principal de admisión/escape. Valores y control de mallas en `ATRIBUCION.csv`.

## Corrección aplicada

La inspección identificó un vacío de observabilidad: los resultados no exponían el paso aceptado real, rechazo por ciclo, CFL realizado por conducto ni magnitud de las proyecciones zonales. Se agregó instrumentación de diagnóstico optativa a los resultados 2T y al banco reproducible. No se alteraron el integrador, las leyes de flujo, las tolerancias ni el modelo físico. Verificación posterior: compilación completa y regresión registrada en `REGRESION.md`.
