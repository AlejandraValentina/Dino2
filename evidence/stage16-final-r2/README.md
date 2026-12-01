# Evidencia reproducible · etapa 16 final-r2

Rama `stage16/calibration`; commits de implementación `e535edf` y `6309122`, documentación/aceptación `c4b1adf`, sobre la base indicada `834916a`. El código y la regresión se verificaron en worktree limpio en `6309122`.

## Dictamen

La revisión integra mapas Cd a las rutas reales 2T 0D y ports-v4. La aceptación genera el mapa desde el calibrador, lo instala con transformación de apertura explícita en la configuración efectiva, ejecuta el solver y ajusta un nodo Cd a través de la campaña física. Cobertura, procedencia, incertidumbre y correlaciones nodales se guardan con el mapa; los resultados de inferencia exponen diagnóstico del nodo calibrado.

La información de Fisher incluye derivadas de covarianza dependiente de parámetros. La regresión limpia y portable pasan. **La misión técnica integral sigue parcial**: no se cerró la propagación de incertidumbre geométrica hacia los observables/residuos físicos; faltan algunos operadores integrados L/T/A/J/C/F, proyección explícita para covarianzas singulares, refinamiento automático por observable y continuación verdadera del optimizador. El banco térmico es analítico; acústica reproduce un dataset digitizado; Cd y recuperación de solver son sintéticos. No se afirma identificación experimental de componentes ni calibración de un motor.

## Aceptación y clasificación

| Bloque | Implementado | Integrado | Verificado con solver/campaña | Identificado experimentalmente | Pendiente sólo de datos externos |
|---|---|---|---|---|---|
| Cd por nodo, cara, dirección, cobertura/covarianza | Sí | Sí: 0D agregado y ports-v4 por cara | Sí: recuperación sintética en ambos contratos; CLI portable ajusta/instala el mapa | No | Mediciones independientes de Cd/área de ventana |
| Geometría medida incierta | Propagador lineal/Monte Carlo existente | No hacia configuración, observables y likelihood físicos | No | No | No; pendiente de software |
| Covarianza dependiente del vector | Derivada de Fisher y log-determinante ya existen | Sí en likelihood gaussiano | Sí, suite Core | No | No |
| Proyección de covarianza singular | No | No | No | No | No; pendiente de software |
| L/T/A/J/C/F | Bancos/operadores parciales | Parcial; no se integra cada canal con todos sus contratos físicos en la campaña | Parcial, ver README r1 y regresión | Eindhoven sólo banco digitizado; térmica analítica; no motor | Parte experimental depende de datos; integración restante es software |
| Refinamientos espaciales/temporales/periódicos/conjuntos por observable | Comparador disponible | No orquestado desde campaña | No aceptación integrada | No | No; pendiente de software |
| Continuación interna exacta (RNG/caché/propuestas/reservas) | No; exact-replay y reinicio aproximado disponibles | No | Exact-replay sí; continuación real no | No | No; pendiente de software |
| Desktop/CLI | Campañas físicas, instalación CLI, cancelación Desktop | Parcial, no hay wizard Desktop calibrar-instalar Cd ni continuación real | Sí: Desktop carga/cancela/persiste campañas y CLI ejecuta mapa/campaña/replay/cancelación | No | A0/A1/A4/A5 abiertas |

## Regresión limpia

`stage16-r2-clean-regression.log` termina en `STAGE16_REGRESSION=PASS`. Se ejecutó desde worktree detached del commit `6309122`, con build Release, Core, 4T, Reactivo, estudios, 2T, multicilindro, Desktop y campañas físicas sintéticas para 2T, 4T, multi-2T y multi-4T. F-69 4T y multi-4T terminan en 69 evaluaciones. Las pruebas Desktop comprueban cancelación con checkpoint, apertura de campaña, diagnósticos y persistencia. Las campañas sintéticas no son evidencia de calibración experimental.

La primera ejecución limpia detectó incompatibilidad SHA de un fixture histórico: metadata Cd añadida como `null` cambiaba su digest. El commit `6309122` omite esos campos cuando están vacíos. `stage16-r2-2t-recheck.log` y la nueva regresión completa acreditan el arreglo y la lectura histórica.

## Portable r2 y extracción limpia

Portable: `artifacts/Dino2-stage16-final-r2-win-x64.zip`  
SHA-256 ZIP: `2E2B44610284939A54B61C4FB51A069B6451BA1E6D087D284C1D53411703E78C`  
Manifiesto interior: 697 archivos. La extracción nueva `E:\dino2-stage16-r2-portable-final` validó todos los hashes.

Desde la extracción se ejecutó la CLI autocontenida para:

- ajustar el mapa Cd 16 nodos, cobertura 100 %, e instalar forward/reverse al transfer agregado 0D;
- generar y ejecutar una campaña 4T de fricción sintética, recuperar la referencia en 69 evaluaciones y guardar configuración/checkpoint;
- reabrir el checkpoint con `exact-replay`; evaluaciones y objetivo coinciden con el primer resultado;
- cancelar otra campaña con Ctrl+Break; el CLI devuelve 130 y persiste checkpoint;
- ejecutar el audit de Desktop extraído: arranque 822 ms, curva 4T 4931 ms, 2T 10473 ms; capturas 4T, 2T y Otto.

Ver logs `cli-map-*`, `campaign-*`, `cli-recovery.log`, `portable-desktop-audit.log` y JSON de campaña/resultados. La cancelación de Desktop también pasa en la regresión limpia; la prueba portable de Ctrl+Break es del CLI.

## Etapa 15 y puertas científicas

No se modificaron los límites de guardia certificados de etapa 15, ni el expediente independiente ni los ZIP anteriores; los cambios sólo instalan mapas conforme a los contratos existentes y agregan metadatos omitibles al serializar cuando nulos. No hubo push, merge a `main` ni inicio de etapa 17.

A0 (protocolo firmado), A1 (datos crudos de motor y metrología), A4 (residuos de campaña física) y A5 (reserva/custodio independiente) siguen abiertas por falta real de esos elementos. A2/A3 siguen parciales por pendientes de software descritos arriba. Por tanto, el resultado es una **entrega r2 parcial**, no el cierre técnico integral solicitado.

`SHA256SUMS.txt` contiene hashes de cada archivo de esta carpeta salvo el propio manifiesto.
