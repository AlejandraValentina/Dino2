# Verificación de topologías 4T

El proyecto `L4-physical-network.d4m` contiene un plenum de admisión alimentado por dos tramos consecutivos y escape 4‑2‑1 con secundarios desiguales. La corrida a 4000 RPM convergió en 18 ciclos, con trabajo de 1107,2157 J y potencia de eje de 27,5097 kW. El residuo de masa fue 1,64e-18 kg y el de energía −6,05e-12 J. Los residuos máximos de interfaz quedaron en 3,04e-18 kg y 6,94e-12 J. Las permutaciones de nodos, conexiones y ramales reprodujeron métricas y balances idénticos.

Un secundario de ese escape pasó de −0,04194 a +0,000231 kg/s en el eje del ducto. Esta inversión coexistió con energía y especies conservadas. El caso repartió cuatro primarios entre dos uniones de volumen finito y reunió ambos secundarios en un colector. Las uniones también reciben o devuelven gas a cualquiera de sus ramas durante el mismo paso.

| Comparación | Resultado |
|---|---|
| L4 4‑1 por grupos frente a expansión física equivalente | 18 ciclos, 26063 pasos aceptados y 1204,17294 J en ambos. Los residuos cambian por el orden de suma. |
| Conducto de 16 celdas frente a dos tramos de 8 celdas con igual longitud de celda y diámetro de interfaz | 1197,46155 frente a 1197,46154 J y 26063 pasos en ambos. |
| L6 6‑1 | 14 ciclos, 1683,15468 J. |
| V8 por bancada | 18 ciclos, 2408,34553 J. |
| V12 por bancada | 14 ciclos, 3366,30875 J. |
| W12 por fila | 21 ciclos, 3738,69396 J. |
| W16 con admisión por bancada, escape por fila y un cilindro reasignado | 12 ciclos, 4388,27828 J. |
| L4 con encendidos 2+2 | 17 ciclos, 1175,66132 J. |

El contraste espacial de 8, 16, 32 y 64 celdas registró 1204,17294, 1205,04865, 1206,04259 y 1206,71322 J. Los incrementos fueron 0,876, 0,994 y 0,671 J. El cambio entre las dos mallas más finas fue 0,056 %. El contraste demuestra baja sensibilidad del trabajo en este caso y una disminución del incremento al pasar a la malla más fina, con un tramo grueso no monótono. No permite estimar un orden asintótico. El paso angular y los balances quedan en el log de la matriz. El cálculo de 64 celdas se reproduce con `dotnet run -c Release --file evidence/dino2-1.4-multicylinder/run-network-refinement.cs` y está en `runs/network-refinement-fine.log`.

Con pasos máximos de 0,4°, 0,2° y 0,1° el trabajo fue 1204,17385, 1204,17768 y 1204,17832 J. Los incrementos disminuyeron de 0,00383 a 0,00064 J. Los pasos aceptados se duplicaron en cada refinamiento y los tres puntos cerraron balances y periodicidad.

El arnés guarda y reabre el proyecto v3 con trazas. También intenta borrar una conexión y verifica el rechazo de la configuración desconectada. Los comandos `--physical-network` y `--physical-network-matrix` están en `scripts/verify.ps1`. Salidas en `runs/physical-network.log` y `runs/verify-1.4-final.log`.

El [benchmark complementario](BENCHMARK-COMPLEMENTARIO.csv) alternó representación por grupos y física en procesos separados, con tres repeticiones de cada par y los mismos 4000 RPM, mallas y geometrías. Conservó ciclos, pasos, evaluaciones de celda y trabajo dentro del redondeo. Las medias de tiempo del solver fueron 4,48→4,65 s (L4), 9,00→9,14 s (V8), 10,28→10,24 s (W12) y 11,23→11,17 s (W16). El pico de RAM subió aproximadamente 0,5–1,9 MiB. Hubo carga de la suite histórica durante la medición emparejada, por lo que las diferencias de tiempo pequeñas no establecen una ganancia de rendimiento.
