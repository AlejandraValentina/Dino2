# Mejoras físicas 4T

## Corrección verificada: masa de combustible desde AFR

En `FourStrokeSimulator`, el estado `y[2]` se integra como trazador de masa fresca: su derivada recibe el caudal de admisión positivo y elimina la fracción fresca en los caudales salientes. Por tanto `y[2]` en cierre de admisión es masa de aire fresco atrapada en el modelo pseudoaire. La configuración declara AFR como relación aire/combustible en masa. La identidad física es

```text
m_fuel = m_air / AFR
```

El cálculo anterior dividía por `AFR + 1`, que solo sería correcto si el numerador fuese masa total de mezcla aire+combustible. No lo es en ese estado. La corrección está en `src/Dino2.Core/FourStroke/FourStrokeSimulator.cs`; no cambia tolerancias, condiciones de borde, PCI ni la ley de combustión.

### Prueba focalizada y resultado

Comando reproducible:

```powershell
dotnet run --project tests/Dino2.FourStroke.Tests -c Release --no-build -- --fuel-mass-balance
```

Antes del cambio el test falló con aire atrapado de `2,7637868487269273e-5 kg` calculado a AFR 14,7 y combustible informado `2,5877494698271232e-5 kg`. Después del cambio pasa. El resultado de la simulación completa a 3000 rpm es `m_air=0,00040653904538493407 kg`, `m_fuel=2,765571737312477e-5 kg`, AFR 14,7.

La prueba 4T completa del punto base pasa 25/25 grupos, con cierre de masa/energía y refinamiento conservados. Para el ejemplo a 3000 rpm, el trabajo indicado pasa de 458,65001144748067 a 488,6931277436648 J, la potencia de freno de 9752,096036828396 a 10481,7780361615 W, y la eficiencia volumétrica reportada de 0,8723947406799374 a 0,9323430520365105. El incremento viene de corregir el combustible usado por el Wiebe y sus indicadores; no de cambiar mediciones ni ajuste.

La prueba no demuestra exactitud frente a banco. Los casos públicos disponibles no combinan aquí una sesión fired trazable, curvas de presión y pérdidas necesarias para validar cuantitativamente este cambio. El valor corregido se limita al modelo 4T pseudoaire; los modelos termoquímicos 2T/4T usan composiciones explícitas y no reciben este cambio.

## Trabajo restante

Transferencia térmica, fricción, flujo de válvula y combustión mantienen cierres estimados. No se retocan correlaciones sin una serie experimental que permita separarlas. La incorporación de mapas Cd y alzadas medidas ya existente se conserva; su procedencia y dominio siguen siendo responsabilidad de cada proyecto.

## Fixture sintético F-69 después del cambio 4T

La campaña de integración `examples/physical-4t-friction-campaign.json` y su truth se regeneraron desde `physical-4t-friction-design.json` con el modelo 1.9 y `friction_constant = 62000 Pa`. La observación nueva es `10361.140878263652 W`. Resultado focalizado del smoke de escritorio: 69 evaluaciones de calibrador, 43 ejecuciones del solver, ajuste `61999.99809265137 Pa`, residuo `1.91747603821568e-5 W`. Es una comprobación sintética del flujo de calibración; no es calibración experimental.
