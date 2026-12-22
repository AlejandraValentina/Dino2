# Documentación de Dino2

## Vigente

| Necesidad | Documento |
|---|---|
| Instalar, configurar, simular y recuperar | [Manual de Desktop](manual-desktop.md) |
| Ecuaciones, magnitudes, versiones y alcance | [Referencia científica](referencia-cientifica.md) |
| Estructura, compatibilidad, pruebas y publicación | [Desarrollo](desarrollo.md) |
| Auditoría Desktop y aceptación | [Etapa 8](etapa8.md) |
| Multicilíndrico 4T, integración y aceptación | [Modelo](modelo-multicilindrico-4t.md) · [Etapa 9](etapa9.md) |
| Multicilíndrico 2T, integración y aceptación | [Modelo](modelo-multicilindrico-2t.md) · [Etapa 10](etapa10.md) |
| Recuperación de contornos, paredes, integridad y dominio | [Etapa 11](etapa11.md) |
| Acoplamiento de válvulas, lumbreras y colectores | [Etapa 12](etapa12.md) |
| Calibración, límites y veredicto de etapa 16 | [Etapa 16](etapa16-calibracion.md) · [Consolidación oficial en main](consolidacion-etapa16-main.md) |
| Datos, identificación y evaluación experimental | [4T](validacion-experimental.md) · [2T](datos-experimentales-2t.md) |
| Combustión entrainment dos zonas (1.7, opt-in), límites y regresión | [Dictamen 1.7](../evidence/dino2-1.7-entrainment/DICTAMEN-FINAL.md) · [Matriz de limitaciones](../evidence/dino2-1.7-entrainment/MATRIZ-LIMITACIONES.csv) · [Regresión](../evidence/dino2-1.7-entrainment/REGRESION.md) |

## Referencias de modelo

Los documentos de esta sección conservan las derivaciones. Las convenciones y el flujo de trabajo del producto vigente están en la referencia científica y en el manual.

- [Otto ideal](modelo-otto.md)
- [Modelo abierto 4T de pseudoaire](modelo-4t.md)
- [Composición, energía química y modelos de combustión 4T](modelo-termoquimico.md)
- [Equilibrio UV y comparación independiente con Cantera](informe-etapa3.md)
- [Dinámica de gases 1D y acoplamiento 0D–1D](informe-etapa4.md)
- [MUSCL y resolución numérica](cierre-etapa4.md)
- [4T en línea, colectores y balances](modelo-multicilindrico-4t.md)
- [Motor 2T de láminas](modelo-2t.md)
- [Estudios y contraste de variantes](etapa5.md)

## Evidencia histórica por etapa

Las instrucciones de empaquetado, capturas, cifras de rendimiento y estados de interfaz de estos informes corresponden a sus versiones. La evidencia queda disponible para reconstruir decisiones y regresiones.

| Etapa | Evidencia |
|---|---|
| 0 | [Arquitectura inicial](arquitectura.md) · [Comprobaciones del Otto](verificacion.md) |
| 1 | [Arquitectura 4T de la época](arquitectura-4t.md) · [Informe 4T](informe-4t.md) |
| 2 | [Propiedades y combustión](informe-etapa2.md) |
| 3 | [Disociación, recombinación y evidencia](informe-etapa3.md) |
| 4 | [Informe numérico](informe-etapa4.md) · [Cierre](cierre-etapa4.md) |
| 5 | [Estudios paramétricos 4T](etapa5.md) |
| 6 | [Primera entrega 2T](etapa6.md) |
| 7 | [Consolidación 2T, barrido RPM y validación posible](etapa7.md) |
| 14C | [Contrato de interfaces y verificación adversarial](etapa14c.md) |
| 15 | [Avance de cierre científico](etapa15-cierre-cientifico.md) · [Redes y dominios verificados](etapa15-redes-y-dominios.md) |
| Evolución | [Decisiones anteriores y transición de modelos](evolucion.md) |
