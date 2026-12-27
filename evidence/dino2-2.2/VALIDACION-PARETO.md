# Validacion de Pareto

La dominancia maximiza potencia, par, banda util y eficiencias; minimiza BSFC, presion pico y masa fresca en escape. Un candidato debe ser estrictamente mejor en al menos un objetivo y no peor en los demas. Solo candidatos con curva completa, scores finitos y restricciones satisfechas entran al frente.

La grilla es determinista; el orden de evaluaciones no interviene en puntajes o dominancia. La huella SHA-256 enlaza un checkpoint con la solicitud completa. `dotnet run --project tests/Dino2.TwoStroke.Tests -- --2t-pareto-hardening` termino `2T_PARETO_HARDENING=PASS`; cubre banda util, limite duro, huella, reanudacion, paralelismo, igualdad de resultados y cancelacion inmediata. La prueba `--2t-pareto-design` cubre Pareto basico.

La CLI real completo 3 candidatos, frente `[0,1]`, `CLI_PARETO=PASS`; una segunda invocacion reanudo desde checkpoint en 17 ms y reprodujo candidatos y frente. Los resultados son predicciones del modelo, no intervalos de confianza ni un optimo continuo. La incertidumbre experimental y de parametros no se reduce al ampliar la grilla.
