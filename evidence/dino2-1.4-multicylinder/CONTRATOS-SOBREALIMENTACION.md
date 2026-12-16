# Contrato de integración para sobrealimentación

El punto de integración es la evaluación de interfaces y componentes de `PhysicalGasCycle.Evaluate`. El solver prepara estados de puertos desde el vector de etapa y aplica los flujos con signos opuestos a los inventarios conectados. Antes de registrar un tipo nuevo, se deben definir su geometría, puertos, inicialización, límites de modelo y estados propios.

| Intercambio | Requisito |
|---|---|
| Estado de gas | Presión [Pa], temperatura [K], especies, densidad, momento y energía total por volumen. Declarar condiciones de cobertura y la convención de eje. |
| Cara de fluido | Caudal firmado [kg/s], flujo de cada especie y del marcador [kg/s], flujo de energía total [W] y fuerza de momento [N]. Usar una solución común por cara y admitir donante inverso cuando el modelo lo permita. |
| Trabajo y calor | Potencia mecánica y calor [W] con signo explícito, destino declarado e integración en el balance junto al flujo de entalpía. |
| Dinámica | Aportar estados al vector conjunto, tasa por etapa, límites de paso, escalas de periodicidad y semilla. Los estados y acumuladores requieren contratos de persistencia diferentes. |
| Medición y control | Sensor de estado o de cara claramente identificado, unidades e instante común. Actuadores con eventos y estados integrados, saturación e histéresis según sus modelos. |

Una máquina de compresión necesita sus relaciones de caudal y energía y un puerto mecánico. Turbina y compresor de un turbo deben compartir el balance de potencia y la inercia del eje. Un intercooler requiere intercambio térmico explícito con gas, pared y refrigerante según su alcance. Wastegate y bypass requieren ramas físicas y leyes de área o pérdida, con el mismo flujo en las dos caras. Para cada dispositivo, registrar mapas, cobertura, extrapolación permitida, inversión y estado fuera del dominio. Los tipos reservados para estos dispositivos carecen hoy de ecuaciones ejecutables.
