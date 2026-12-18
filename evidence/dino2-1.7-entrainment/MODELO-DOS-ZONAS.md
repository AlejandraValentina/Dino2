# Modelo de dos zonas

**Estado: no implementado ni aceptado en 1.7.** Una presión común con masas, energías, composiciones y temperaturas distintas exige una partición geométrica compatible con `V=V_u+V_b`, estado de propiedades por especie, trabajo de frontera consistente y reglas conservativas para gases que cruzan la llama. El solver 4T actual resuelve una masa y energía de cilindro; el solver 2T calcula estados de barrido/intercambio del cilindro y de colectores con su propio ciclo periódico. El estimador histórico no proporciona esos balances.

La selección de una ruta de propiedades efectivas frente a termoquímica por especies queda pendiente. No se agrega calor a una zona con entalpía de formación y a la vez `PCI` como si fueran aportes independientes. No se declara balance de energía para el componente geométrico/másico.
