# Verificación matemática — agotamiento zonal y campañas de precisión

## Ejecutada

Comando reproducible:

```powershell
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --scavenging-reference-closures
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --blair-scavenging-bank
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --blair-thermodynamic-bank
```

Resultados observados:

- `SCAVENGING_REFERENCE_CLOSURES=PASS`; SE analítica, límites físicos y routing de selector.
- Mezcla perfecta en ciclo a 4000 rpm: `Balance.EnergyJ=−4.690e−13 J`, tracer `1.626e−19 kg`; potencia y fresco atrapado coinciden con la ruta base dentro de las tolerancias de A/B.
- Regresión 2T existente: `PASS`; replay Blair `PASS` en 8500/11500/13500 rpm, SCRE/YAM6 y refinamientos 1x/2x/4x.
- Banco Blair 1990: SCRE `SE=0.871578`, `TE=0.622556`, pureza de escape `0.795653` a `SR=1.4`; refinamiento y pendientes impresas pasan.
- Banco termodinámico Blair: masa/especies/tracer conservados en compresión, expansión, intercambio, bypass, reversión, nacimiento y agotamiento; el residual energético del banco de agotamiento fue `2.015e−8` relativo.

## Diagnóstico original, antes de la corrección

La ejecución exploratoria inicial de `PerfectDisplacement` y `DisplacementThenMixing` falló cerca de 216° y 256° al aproximarse la masa bulk a cero. El paso Heun descendió a alrededor de `1e−10°`. La implementación posterior `36a2342` incorporó la transición conservativa documentada abajo y habilitó ambos cierres en el solver.

La verificación del agotamiento no debe confundirse con convergencia global de todos los motores. X30, Cartwright y el Pareto tienen dictámenes separados en [CAMPANAS.md](CAMPANAS.md). La regresión Release integral pasó; la validación del ZIP final sigue pendiente. Las comparaciones numéricas X30 tampoco son validación experimental.

## Resolución de agotamiento zonal y acoplamiento 2T (2026-12-28)

Se eliminó el rechazo de configuración que mantenía los cierres de referencia fuera del solver. Al aceptar un estado, si la masa bulk llega a `1e-14 kg`, se fusionan sus especies, energía interna y tracer en el inventario jet usando las variables extensivas ya conservadas del cilindro. No se descarta masa ni energía. En el estado de una sola zona el solver conserva las fuentes totales de especies, energía y tracer en ese inventario y no evalúa propiedades específicas del bulk vacío.

El paso de agotamiento se limita con el tiempo característico de la tasa relativa de salida (`1 / |m_dot / m_zone|`). La prueba de referencia que anteriormente entraba en el bloqueo ahora completa el ciclo; una repetición con el manejador de una zona retirado falla en el predictor Heun al encontrar el bulk vacío, lo cual reproduce la frontera que el evento debe resolver.

Diagnóstico de la ejecución exploratoria anterior, antes de habilitar la transición: a 4000 rpm, perfect displacement, ciclo 2, el solver llegó a `215.5171°`; masa bulk `4.636781017244261e-16 kg`, `U=-8.857128364070377e-10 J`, `V=7.399408776670446e-16 m³`, `T=557.701388865346 K`, tracer `9.88069752122535e-17 kg`. Paso propuesto `1.7058278971315353e-10°`, etapa Heun `9.841314900844279e-11°`, límite inicial `1.7406407113587095e-10°`; el restrictor fue la tasa de agotamiento de la zona. SR `1.411691464605136`, `D=1`, bypass pedido `1`. En esa muestra el escape salía a `0.0652269 kg/s`, el transfer entraba a `0.0370968 kg/s`, de modo que `0.0281301 kg/s` drenaba el bulk. La composición del bulk (kg por especie, orden del vector del solver) era `[6.841948336116014e-18,3.184272134436773e-17,3.351150330540079e-16,6.153870840786180e-17,2.833961889483117e-17,6.897372872418130e-23,2.713512788582308e-24]`. La zona jet tenía `m=1.280097606623268e-4 kg`, `U=-21.900552015234876 J`, `V=1.283097196728272e-4 m³`, `T=365.314660828514 K`, tracer `1.265596585166645e-4 kg`. Cilindro: `100.2 kPa`, `557.7 K`; cárter: `108.73 kPa`, `368.85 K`. Es agotamiento finito de inventario con fallo de acoplamiento/representación al aproximarse a la frontera; la temperatura del bulk seguía dentro del dominio termodinámico.

Captura de la transición conservativa a `1e-14 kg`, mismo caso y ángulo: aceptada en `215.51709651295906°`, paso `2.065215758501399e-9°`; masa bulk `8.578701148289158e-15 kg`, `U=-1.6271567204739767e-8 J`, `T=573.418221268161 K`, composición `[1.2660588227720226e-16,5.8915699577584e-16,6.2000528985221934e-15,1.1385584803199647e-15,5.243255650723547e-16,1.2761175412050173e-21,5.0204060760175335e-23] kg`. Jet: `m=1.280097606623268e-4 kg`, `U=-21.900552014254064 J`, `T=365.3146608380724 K`, tracer `1.265596585166645e-4 kg`, especies `[7.893481927880424e-6,2.775908067334275e-5,9.209549283536451e-5,1.791867520011448e-7,8.251847363305484e-8,1.0095173810153893e-16,3.971567688567488e-18] kg`. Flujos: transfer `+0.03709675823154304 kg/s`, escape `+0.06457518846563631 kg/s`; bypass pedido `1`, por lo que el transfer no repone bulk y el drenaje neto es `0.02747843023409327 kg/s`. La fusión solo cambia la etiqueta zonal y conserva las extensivas del cilindro.

Verificación de referencia 2T a 4000 rpm, paso nominal y mitad de paso, para PerfectDisplacement y DisplacementThenMixing: ambas pasan ciclo completo, balance energético (`|residual| < 1e-7 J`), balance de tracer (`|residual| < 1e-13 kg`), positividad y cotas de eficiencia. Resultados nominales:

| Cierre | SE | TE | CE | fresco atrapado (kg) | residual (kg) | balance energía (J) |
|---|---:|---:|---:|---:|---:|---:|
| PerfectDisplacement | 0.95857059 | 0.40236950 | 0.57762956 | 8.2002559e-5 | 3.5441495e-6 | -7.105e-13 |
| DisplacementThenMixing | 0.93510185 | 0.44943122 | 0.53724976 | 7.6270084e-5 | 5.2933132e-6 | 1.705e-13 |

El refinamiento a la mitad del paso cambia fresco atrapado y residual menos de `2e-8 kg`; los balances siguen pasando. Una corrida con el umbral de fusión `1e-12 kg` también pasa y reporta los mismos valores a las cifras impresas, frente a `1e-14 kg` activo. Es verificación numérica, no validación experimental. El cierre de mezcla perfecta conserva el control base: `SE=0.85923311`, `TE=0.34810871`, `CE=0.44708092`.

Comandos ejecutados: `--scavenging-reference-closures` (incluye refinamiento y aserción de flujo inverso post-agotamiento en PerfectDisplacement), suite `Dino2.TwoStroke.Tests` (`PASS`, también dentro de la Release integral), `--blair-thermodynamic-bank` (`PASS`, incluye evolución progresiva, agotamiento y nacimiento de zona aislados) y `--blair-thermodynamic-reversals` (`PASS`). La reaparición integrada al motor no está cubierta. La convergencia de Cartwright E y la sensibilidad temporal MUSCL Benson–Brandham a 5000 rpm siguen abiertas; consulte el dictamen actualizado de campañas.

