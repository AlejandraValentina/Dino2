# Arquitectura de sobrealimentación mecánica (1.5)

## Principio

Tres modos disjuntos y etiquetados, sin mezclar contabilidades:

1. **Atmosférico**: sin componentes (resultados históricos intactos).
2. **Admisión prescrita** (`PrescribedBoost`): presión/temperatura absolutas de borde.
   Frontera de referencia para sensibilidad. **No** contabiliza trabajo de compresión:
   la aplicación lo advierte en Desktop y en resultados (no hay potencia neta realista).
3. **Sobrealimentación física**: componentes reales en el grafo gaseoso. La presión emerge
   del acoplamiento compresor↔plenum↔demanda del motor; el trabajo absorbido se integra
   por ciclo y se resta una sola vez de la potencia al eje.

## Componentes (`src/Dino2.Core/Supercharging/`)

- `CompressorModels.cs`: `CompressorInlet`, tobera compresible común (fugas y bypass),
  Roots (sin compresión interna, forma de Cole), tornillo (Πi=Vi^γ, p–V ideal).
  Entrada/salida SI; composiciones congeladas de la mezcla evaluada.
- `CompressorMap.cs`: mapa centrífugo con metadatos de procedencia (fabricante, modelo,
  fuente, fecha, clase de dato: medido/digitalizado/estimado/sintético, condiciones de
  referencia). Validación estricta (η∈(0,1], PR monótona decreciente desde surge, caudales
  crecientes, ≥2 líneas). Interpolación lineal sin extrapolación: fuera del mapa se fija el
  borde y se reporta Surge/Choke/Overspeed/OutsideMap. Importación/exportación CSV y JSON.
  `SyntheticCompressorMap`: generador analítico identificado como sintético.
- `CentrifugalCompressorModel`: resuelve el punto de funcionamiento por bisección sobre la
  rama estable a la velocidad corregida impuesta. Recibe el régimen del eje como entrada
  explícita: en 1.6 la turbina lo impondrá sin cambiar el componente.
- `IntercoolerAndBypass.cs`: intercooler (efectividad prescrita o ε-NTU flujo cruzado sin
  mezcla; Δp=K·½ρu²) y válvula bypass (tobera compresible firmada; apertura fija, por
  régimen o proporcional a presión sobre el área física).
- `SuperchargingConfiguration.cs`: `GasLinkComponent` (registro plano persistible, sin
  polimorfismo JSON), `CompressorDriveSource` (`Crankshaft` en 1.5; `TurboShaft` reservado
  y rechazado explícitamente hasta 1.6), `PrescribedBoost`, y el evaluador de enlace puro
  y sin estado (exigido por el integrador predictor/corrector de etapas).

## Integración en la red (Ronda 2)

- `GasLink` gana un componente opcional. Enlaces-componente: extremos mixtos/frontera
  (entrada) → volumen mixto (salida), solo lado de admisión, exentos de la regla
  "al menos un conducto". Cada uno asigna un ledger (`Size` flujos + trabajo + calor)
  tras los nodos, limpiado por ciclo, fuera del error de periodicidad.
- En `PhysicalGasCycle.Evaluate`: el flujo advectivo usa el donante según el signo; el
  trabajo del compresor (o el calor extraído del intercooler) entra como fuente de energía
  solo en el volumen destino. `AccumulateResidual` descuenta trabajo/calor de los libros
  igual que el calor de pared: masa, especies y energía cierran sin correcciones ad hoc.
- `MultiSimulator.Finish`: trabajo de compresores por ciclo = ledgers de trabajo de los
  enlaces-compresor (J/ciclo); `BrakePower = (work − friction − compressorWork)·rpm/120`
  a nivel agregado. Los `CylinderContribution` por cilindro conservan su definición
  histórica (sin compresor) y el agregado declara el término de compresor por separado
  (`MultiMetrics.CompressorWorkJ/PowerW` opcionales; compatibilidad en `MultiFiles`).
- Disposiciones sin duplicar código: común, por bancada, por grupo, en paralelo y en serie
  son grafos distintos sobre los mismos enlaces; la validación de red garantiza frontera y
  ramales por subred. La potencia de cada compresor se contabiliza exactamente una vez.
- Régimen del compresor: `N_eje = DriveRatio · N_cigüeñal` (1.5). Par resistente y pérdidas
  mecánicas: `ηmec` separa potencia al gas de potencia al eje; `1−ηmec` se reporta como
  pérdida mecánica y nunca entra al gas.

## 2T

El anfitrión 2T no es `PhysicalGasCycle`. El acoplamiento 2T usa los mismos modelos puros
en la frontera de admisión (cárter/plenum de barrido) del solucionador 2T, con dominio
explícito y sin modificar el modelo de barrido (ver SOBREALIMENTACION-2T.md).

## Preparación 1.6 (sin implementar turbina)

Mismo `GasLinkComponent` con `DriveSource=TurboShaft` (hoy rechazado), mismo mapa e
interpolación, mismos ledgers de trabajo: la turbina aportará el trabajo del eje y el
balance dinámico vivirá fuera del componente de compresión. Ver
CONTRATOS-TURBOCOMPRESORES-1.6.md.
