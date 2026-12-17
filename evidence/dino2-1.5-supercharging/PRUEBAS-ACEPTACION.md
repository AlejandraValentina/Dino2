# Pruebas de aceptación — Dino2 1.5

## Ejecución de regresión

`scripts/verify.ps1` terminó con código cero en la rama `feature/dino2-1.5-supercharging`.
El registro completo está en `verify-full.log`. El script ahora integra explícitamente la
prueba focalizada de sobrealimentación Desktop y ejecuta el bloque extendido W12/W16.

| Grupo | Resultado observado |
|---|---:|
| Build Release | 0 errores, 0 advertencias |
| Dino2.Tests | 61/61 grupos, 372.56 s |
| 4T | 25/25 grupos, 17.05 s; la prueba focalizada de boost también pasó |
| Reactivo | 17/17 grupos, 109.74 s |
| Estudios | 7/7 grupos, 12.56 s |
| 2T general | regresión completa, 67.64 s |
| 2T sobrealimentado | Roots+intercooler, centrífugo dentro del mapa y multicilíndrico común; 77.37 s |
| 2T redes compartidas | pasó, 73.70 s |
| Multicilíndrico 4T general | passed; incluye física histórica y red física equivalente |
| Matriz física 4T | L4, L6, V8, V12, W12, W16 y refinamientos; 133.55 s |
| Cárter compartido 2T | flujos simultáneos opuestos y reinicio; pasó, 40.84 s |
| Componentes de boost | Roots, tornillo, centrífugo, cooler, bypass y transmisión; pasó |
| Motores con boost | L4, V8 común/por bancada, W12 por fila y W16 por bancada; pasó, 79.28 s |
| Desktop existente | 51/51 verificaciones 4T; el smoke general completo pasó |
| Desktop multicilíndrico | V12, W12, W12 split-pin, V16, W16, L2 y V4 2T; pasó, 84.83 s |
| Desktop sobrealimentación | V8 Roots+cooler y centrífugo, 2T Roots+cooler, persistencia, gráficas y exportación; pasó, 56.84 s |
| CLI | Otto ideal, barrido 4T y barrido 2T; pasó |

Los datos numéricos crudos y tiempos por etapa están en `verify-full.log`. Los tests usan
generadores analíticos declarados; no representan medidas de fabricante ni una calibración
experimental.

## Casos explícitos

- 4T monocilíndrico: atmosférico, Roots+intercooler y centrífugo sintético. El punto
  centrífugo aceptado cerró el acoplamiento y quedó dentro del mapa.
- L4: atmosférico, Roots, Roots+intercooler, tornillo+intercooler+bypass y centrífugo.
- V8: Roots común y un Roots por bancada; la suma de trabajos por enlace coincide con el
  trabajo total restado del freno.
- W12: un Roots por fila; W16: un Roots por bancada.
- 2T monocilíndrico: Roots+intercooler y centrífugo; 2T multicilíndrico: Roots común.
- Fuera de mapa: el ensayo multicilíndrico retiene el diagnóstico para inspección, marca
  `OutsideDomain` y añade “no se acepta como punto físico”.
- Desktop 4T: V8 Roots desde editor, simulación, potencia absorbida, exportación ZIP CSV,
  guardado/reapertura y gráficas de potencia/boost.
- Desktop centrífugo: importa/genera mapa sintético, muestra mapa y estado, y persiste
  procedencia.
- Desktop 2T: selecciona Roots y efectividad de intercooler desde el editor ordinario;
  simula, conserva trabajo/temperatura, guarda, reabre y exporta CSV.

## Artefactos reproducibles

- `proyectos/supercharging-v8-roots.d4m`: V8 por bancada con Roots, intercooler y resultados.
- `proyectos/supercharging-2t-roots-intercooler.d2t`: 2T Roots+intercooler y resultado.
- `capturas/`: editor, V8, punto de mapa y 2T a 1366×768; V8 también a 1920×1080.
- `examples/supercharging-v8-roots.d4m` y `examples/supercharging-2t-roots-intercooler.d2t`
  contienen los proyectos completos para abrirlos en Desktop.
