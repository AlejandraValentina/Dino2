# Cigüeñales, muñequillas y encendidos — estado de auditoría

## Contratos mecánicos

La fase de muñequilla fija el movimiento geométrico; la fase termodinámica selecciona el PMS de combustión en ciclo 2T (360°) o 4T (720°). Son datos relacionados por cinemática, pero no intercambiables. Los eventos duplicados en fase se agrupan como simultáneos; la lista de intervalos admite cero. Un orden de encendido lineal pierde información en big-bang simultáneo y por eso la fuente canónica son eventos por cilindro.

Para una muñequilla compartida, los dos extremos grandes de biela deben tener el mismo ángulo de pin, aunque sus ejes de bancada hagan que los PMS propios difieran. Para un split-pin, cada muñequilla angularmente desplazada debe tener un vector/fase propio asociado al mismo throw nominal; se debe validar desplazamiento con signo y convención explícitos. El campo `SplitPinOffsetDeg` no puede quedar como metadato sin efecto.

## Estado en código al inicio

La estructura `GeneralizedArchitecture` contiene `PinMode` (`Independent`, `Shared`, `SplitPin`), `PinGroupId`, `CrankPhaseDeg`, `CyclePhaseDeg` y una lista de eventos repetidos válida. En `Shared` el validador comprueba igualdad de fase de muñequilla por grupo. En `SplitPin`, el helper comparte ID de grupo y guarda un `SplitPinOffsetDeg` global, pero no valida la diferencia real entre fases. Además, `FinishBanked` deriva los ángulos por slot de encendido y no aplica el offset como restricción de geometría. Esto no demuestra todavía los contratos de pin split.

El `MultiSimulator` 4T se está modificando para eventos simultáneos. El camino 2T multicilíndrico está también modificado localmente, con reinicio coordinado de estados. La aceptación requiere confirmar el V4 2T de pines compartidos del caso histórico, encendido simultáneo real, conservation ledger y resultados invariantes al permutar la lista física.

## Casos analíticos independientes requeridos

1. Slider-crank un cilindro: extremos, velocidad cero en PMS/PMI y aceleración exacta contra derivación simbólica y diferencias finitas convergidas.
2. Suma de componentes primarias y secundarias con masas idénticas y geometría idealizada larga; comparar polígono vectorial con suma por cilindro.
3. Inline 4/6: fuerza y rocking moment usando offsets axiales y fases explícitas.
4. V4: dos patrones independientes, normalizaciones históricas `√2` y `2` veces la referencia monocilíndrica, respectivamente.
5. Boxer: parejas opuestas de cilindros con muñequillas independientes a 180° y comparación con V180 de pin compartido.
6. W12 cuatro filas y W16: calcular cada eje, fase, posición axial y sumatoria en script separado.
7. Torque: integrar curva indicada frente a torque conjugado por cilindro y comparar trabajo por ciclo.

No se registra resultado de aceptación analítica mientras no haya scripts, salidas crudas y tolerancia definida en la evidencia.
