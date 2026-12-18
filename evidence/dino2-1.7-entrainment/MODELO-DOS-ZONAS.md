# Modelo termodinámico de dos zonas

**Estado: núcleo numérico B1 implementado y banco parcial verificado; integración en motor no aceptada.** `TwoZoneState` conserva inventarios por especie y energía interna por zona, además de `Mavailable`, `Me` y `Mb`. `TwoZoneThermodynamics.Resolve` invierte energía NASA para obtener temperaturas independientes y resuelve la presión común y la partición de volumen mediante gas ideal. Las zonas vacías no reciben masas ficticias: su volumen es cero y la temperatura diagnóstica toma la de la zona presente.

`Evaluate` aplica trabajo de presión a cada volumen zonal, entalpía del donante al transferir mezcla fresca, fuente termoquímica mediante razones estequiométricas con entalpía de formación y calor zonal explícito. Al sumar ambas ecuaciones se recupera `dUtotal/dt = Qtotal - p dVtotal/dt`; el avance no añade PCI por separado. `AdvanceRk4` es un paso clásico explícito; errores de positividad/inventario se rechazan por excepción y el llamador aún debe implementar aceptación/rechazo y rollback.

Pruebas independientes: presión y volumen ideales, compresión adiabática comparada con la integral `-p dV`, transferencia sin reacción con cierre de especies/elementos/energía, reacción a volumen constante con energía de formación y aumento de presión, combustión durante expansión contra `-integral(p dV)`, y refinamiento temporal. Salida: `two-zone-focused.log`.

**Límite:** el núcleo no recibe válvulas, barrido, transferencia térmica de pared, reinicio periódico ni estado aceptado de un solver de motor. Tampoco incluye disociación/equilibrio y no es por sí solo un motor 4T/2T aceptado. Referencia de implementación: `src/Dino2.Core/Combustion/TwoZoneThermodynamics.cs`.
