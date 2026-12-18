# Auditoría del entrainment histórico

`src/Dino2.Core/TwoStroke/EntrainmentBurn2T.cs` es un estimador fuera del solver. Calcula la evolución usando una mezcla no quemada motorizada isentrópica desde SOC, una llama hemisférica y un paso de 0,25 grados. Detiene el cálculo al primer contacto con una pared y solo retorna CA y fracciones. No entrega fuente de energía al cilindro anfitrión.

`TwoStrokeConfiguration.Validate` rechaza `EntrainmentCombustion` en la simulación ordinaria. Esa protección es correcta: conectar el estimador existente como calor liberado violaría la dependencia del estado instantáneo y no cerraría el balance de energía.

La velocidad turbulenta se aproxima como `S_L + C_turb U_p`; el radio de remolinos es una fracción declarada del diámetro. Esos son parámetros de entrada de investigación, no predicciones de turbulencia del motor. El radio inicial de 1 mm no añade masa quemada, pero no está acoplado a una energía de chispa.

`ConditionedBurn` implementa Metghalchi–Keck para iso-octano y declara un casco práctico más estrecho que el dominio algebraico. La función de estimación solo acepta su casco de uso práctico. `RhodesGasoline` reproduce otra correlación con dominio parcial y sin aplicar todavía la ley documentada de residual; no se selecciona para un modelo predictivo.

Las antiguas pruebas Stage13 comprueban monotonía, límites de masa del estimador y rechazo de dominio. No verifican integración acoplada, interacción pared-llama ni energía del cilindro. Véase `evidence/dino2-1.3-priority-limitations/COMBUSTION-TURBULENTA.md` y `evidence/dino2-1.3-final-consolidation/MATRIZ-LIMITACIONES-DEFINITIVA.csv`.
