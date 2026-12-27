# Investigación científica

## Criterios

Se separan balances y soluciones analíticas (verificación de implementación), datos de motores medidos (validación experimental) y geometrías/casos reconstruidos o sintéticos (exploración). No se ajustó el nuevo ordenamiento de diseños a X30 o Cartwright.

## Fuentes y ecuaciones transferibles

1. Gordon P. Blair, *Design and Simulation of Two-Stroke Engines*, SAE International, 1996, ISBN 978-1-56091-685-7. Las curvas experimentales SE–SR de banco se parametrizan por familia y relacionan eficiencia de barrido, atrapamiento y pureza de escape. El supuesto cuasiestacionario y la diferencia entre fracción volumétrica de banco y balance másico/termodinámico de motor limitan su transferencia directa. Referencia y discusión existentes: `evidence/2t-predictive-solver-development/INFORME.md` y `evidence/2t-geometry-scavenging-predictive-research/05-modelos-A-D.md`.
2. Blair, *The Basic Design of Two-Stroke Engines*, SAE, 1990. Sustenta perfiles de familias SCRE/YAM y el uso de SEv(SR); los perfiles no constituyen mediciones de la lumbrera del motor que se simula.
3. Heywood, *Internal Combustion Engine Fundamentals*, 2.ª ed., McGraw-Hill, 2018. Referencia de balances de masa/energía, tobera compresible, intercambio térmico y trabajo indicado; es una base metodológica, no un conjunto de validación de Dino2.
4. Sher, “Modeling Scavenging Process in the Two-Stroke Engine: An Overview”, SAE 890414, DOI [10.4271/890414](https://doi.org/10.4271/890414). Revisa modelos unifásicos, multizona e hidrodinámicos y sus compromisos de costo/información.
5. Lu y Wang, SAE 950225, DOI [10.4271/950225](https://doi.org/10.4271/950225). Modelo de dos zonas con mezcla perfecta/desplazamiento y variación ciclo a ciclo. La formulación publicada no elimina la necesidad de identificar los parámetros de intercambio para un cilindro concreto.
6. Garg, Kumar, Syed y Main, “CFD Modelling of a Two Stroke Engine to Predict and Reduce Short Circuit Losses”, SAE 2015-32-0702, DOI [10.4271/2015-32-0702](https://doi.org/10.4271/2015-32-0702). El estudio declara comparación con PIV y presión para un 70 cm³ loop-scavenged; demuestra por qué el flujo de puertos y las ondas de escape deben analizarse juntos, pero no transfiere una calibración universal a X30.
7. Ohira et al., “Exhaust Gas Flow Behavior in a Two-Stroke Engine”, SAE 930502, DOI [10.4271/930502](https://doi.org/10.4271/930502). LDV en motor encendido muestra flujo pulsante y acoplamiento con ondas de presión.
8. Kelsay y Margolis, “An Experimental Investigation of Two-Stroke Internal Combustion Engine Performance”, SAE 750859, DOI [10.4271/750859](https://doi.org/10.4271/750859). Cambios experimentales de longitud de cámara y tiempos/magnitudes de pulso conectan respuesta de escape con torque.
9. Zahn et al., SAE 2000-01-0900, DOI [10.4271/2000-01-0900](https://doi.org/10.4271/2000-01-0900). El concepto de carga estratificada protege el escape mediante aire de bypass; depende de distribución de mezcla y geometría particular, por lo que no se aproxima con un “factor de orientación” libre.

## Relaciones y límites

- Tobera ideal (flujo ahogado): `m_dot = Cd A p0/sqrt(R T0) * sqrt(gamma) * (2/(gamma+1))^((gamma+1)/(2(gamma-1)))`; subcrítico se usa la relación de presión aguas abajo y se limita el flujo al régimen sónico. Requiere estado del donante, área efectiva y Cd compatibles con la convención de presión.
- Eficiencias de barrido/atrapamiento/carga tienen denominadores distintos. Para el proyecto, contrastar `FreshTrappedKg`, `FreshExhaustOutKg - FreshExhaustReturnKg`, `ScavengingEfficiency`, `TrappingEfficiency` y `ChargingEfficiency` según sus definiciones en código; no inferir una de otra con etiquetas ambiguas.
- Las características 1D conservan flujo de masa, momento y energía en el modelo compresible; las pérdidas de fricción/calor/área se declaran por ducto. Una propagación de onda no es una trayectoria de partícula y el tiempo aproximado de retorno `L/a` no sustituye el cálculo con temperatura, reflexiones y flujo medio.
- Blair, Benson/Brandham y los modelos de mezcla necesitan condiciones de entrada y un mecanismo de reparto/arrastre. El barrido empírico debe etiquetar perfil, evidencia y dominio; el multizona debe conservar especies, masa y energía al transferir entre compartimentos.

## No identificable con estos datos

Los datos públicos locales no incluyen a la vez geometría angular de cada transfer, mapas de Cd estáticos y dinámicos, temperatura/mezcla en cada plano, presión sincronizada en cilindro, transfer y escape, y trazador de mezcla fresca perdida. Por eso no se puede escoger inequívocamente entre un error de Cd, distribución espacial del chorro, temperatura de ducto y fase/amplitud de onda en la discrepancia X30/Cartwright.
