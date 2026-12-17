# Auditoría de contratos 1.4 reutilizables para sobrealimentación

Punto de partida registrado: rama `feature/dino2-1.5-supercharging` desde
`407980c` (*Preserve post-1.4 navigation formatting changes*, sobre `f44eda2`).
`main` consolidado por fast-forward a `f44eda2`; etiqueta local `v1.4.0` sobre `f44eda2`.
Los cambios de formato de interfaz del usuario (ShellWindow.xaml/.cs, Styles.xaml) se
preservaron en el commit `407980c` sin sobrescribirse.

## Contratos reutilizados sin reconstruir el solver

| Contrato 1.4 | Uso en 1.5 |
|---|---|
| `PhysicalGasCycle.Evaluate` (fases decodificar→flujos→integrar conductos) | Los componentes son enlaces algebraicos sin estado en la misma fase de flujos; el trabajo/calor entra como término fuente en el volumen mixto destino, con el mismo patrón que el calor de pared de conducto. |
| Caudal firmado por enlace `From→To`, flujo de especies/tag/energía con donante | El flujo advectivo del compresor/intercooler/bypass usa exactamente esa convención (donante según el signo). |
| Libro contable (ledger) por conducto de flujos integrados + calor | Cada enlace-componente lleva un ledger propio (flujo integrado, trabajo integrado, calor integrado); `AccumulateResidual` cierra masa/especies/energía con esos libros. |
| `GasState/GasEquation` (ρᵢ parte, momento, energía total, tag) | Temperatura/presión/γ/R se decodifican del estado; la energía del gas se integra de forma conservativa y la temperatura emerge del balance, no se impone. |
| `SpeciesThermodynamics` (h, u, cp, γ, R de mezcla) | γ, R, cp congelados a la entrada para el trabajo específico; el balance de energía usa entalpías reales de mezcla. |
| `PhysicalGasNetwork` (nodos/conexiones/ramales con IDs estables) | Los componentes viajan en `GasLink.Component`; la topología (común/por bancada/serie/paralelo/bypass) es un grafo, no código por disposición. |
| `DuctMesh.AddValvePower` (precedente de potencia mecánica sobre el gas) | Patrón de inyección de potencia al volumen destino, ahora con libro contable explícito. |
| `MultiSimulator.Finish` (b[6]=trabajo neto, b[7]=bombeo, fricción FMEP) | La potencia absorbida se resta una sola vez del agregado: `brake = work − friction − compressorWork`; bombeo ya está dentro del trabajo neto (sin doble conteo). |
| Periodicidad/validación (`PeriodicError`, `Validate`) excluyen ledgers | Los ledgers de componente quedan fuera del error periódico, igual que los de conducto. |

## Lo que 1.4 no tenía (ampliación específica de 1.5)

- Ningún término de trabajo de eje en `GasEquation`/flujos: `PhysicalGasCycle` no conocía
  potencia mecánica. Se añade solo vía fuentes + ledgers, sin tocar el integrador.
- `PhysicalGasCycle` solo se instancia en 4T generalizado (720°). El 2T usa su propio
  anfitrión (`MultiTwoStrokeSimulator`/`TwoStrokeSimulator`): la compatibilidad 4T **no**
  implica 2T. En 1.5 el 2T se acopla en su admisión/cárter con su propio dominio declarado
  (ver SOBREALIMENTACION-2T.md); no se reutiliza `PhysicalGasCycle` en 2T.
- Enlaces mixto→mixto no existían (todo enlace exigía un conducto). Los enlaces-componente
  están exentos de esa regla con validación propia; el límite de paso usa el área equivalente
  `ṁ/(ρc)` del componente.
- `GeneralizedGasNetwork` ya reservaba los tipos `Compressor/Intercooler/Bypass` pero los
  rechazaba: la implementación real vive en el grafo físico, no en ese resolver histórico.
- Persistencia `.d4m`: `ProjectIntegrity.HistoricalDigest` permite campos opcionales nuevos
  sin romper documentos 1.4; se añade versión 4 explícita solo cuando hay sobrealimentación.

## Limitaciones heredadas que se conservan declaradas

- Fisher: la red física 4T rechaza pared dinámica en conductos (1.5 no la necesita: el
  intercooler avanzado es ε-NTU estacionario).
- Semilla de volúmenes desde la frontera más cercana (BFS): la temperatura semilla tras un
  compresor es fría; la periodicidad la lava (mismo comportamiento aceptado en 1.4).
- El momento en volúmenes mixtos se descarta por contrato (igual en toda la red); el
  compresor, como enlace mixto→mixto, comparte ese contrato sin pérdida adicional.
