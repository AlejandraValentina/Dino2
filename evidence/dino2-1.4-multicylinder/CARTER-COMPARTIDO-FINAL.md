# Aceptación complementaria del cárter compartido

El ensayo conservó el mismo inventario 0D y el mismo integrador. A 5000 RPM, el L2 a 30° alcanzó periodicidad en 76 ciclos con 32 muestras en las que un transfer entregaba gas y el otro lo devolvía. Los dos transfers observaron la misma presión de cárter en cada muestra. El residuo global fue 7,59e-19 kg y −5,05e-13 J. El filtro comprueba simultaneidad en los mismos ángulos globales. El total de cada cara entra una vez en el inventario de etapa y los balances vigilan masa, energía, especies y trazador.

Invertir los cilindros reprodujo 4944,8952 W y 76 ciclos. Un presupuesto de 8000 intentos produjo un checkpoint conjunto. El reinicio con presupuesto normal recuperó el resultado periódico dentro de la tolerancia relativa 1e-10 en potencia. Una segunda configuración con diámetro de un cilindro un 2,5 % mayor, escape auxiliar y boost en ambos cilindros alcanzó periodicidad en 59 ciclos, con 5633,74 W y residuos de masa y energía de −1,28e-18 kg y 3,38e-12 J.

| Desfase | Volumen mín.–máx. [cm³] | Relación | Estado | Residuo | Potencia al eje [W] |
|---:|---:|---:|---|---:|---:|
| 0° | 180,00–429,63 | 2,387 | Periódico | 1,280e-4 | 5177,54 |
| 30° | 183,22–424,34 | 2,316 | Periódico | 1,031e-4 | 4944,90 |
| 60° | 192,84–409,03 | 2,121 | No convergido | 1,224e-3 | |
| 90° | 208,77–385,29 | 1,846 | Periódico | 1,236e-4 | 2816,34 |
| 120° | 230,68–355,49 | 1,541 | Periódico | 8,587e-5 | 1009,93 |
| 150° | 257,87–322,48 | 1,251 | Periódico | 1,477e-4 | −1155,06 |
| 180° | 289,11–304,82 | 1,054 | No convergido | 7,888e-3 | |

Presión, masa neta por transfer, trabajo de bombeo por cuadratura y residuos dominantes constan en `runs/shared-case-phase-sweep.log`. La presión máxima bajó de 217,7 kPa a 109,3 kPa entre 0° y 150°, y la masa neta transferida pasó de 185,8 a 15,7 mg. Los casos a 60° y 180° estuvieron dominados por energía en el escape. Los resultados respaldan una pérdida de bombeo al aumentar el desfase, con interacción de escape y periodicidad sin resolver a esos ángulos. El caso histórico de aumento a 400 ciclos, frontera de presión y Anderson se conserva en `runs/sharedcase-sealed.log`.

`--shared-case-final` forma parte de `scripts/verify.ps1`. `--shared-case-sweep` reproduce el barrido. Desktop ofrece plantillas guiadas a 0°, 30°, 90° y 180° y un V4 con encendido simultáneo. El montaje combinado de geometrías, auxiliares y boost y el reinicio conjunto se ejercen en API y pruebas.
