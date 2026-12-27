# Investigación científica y dominio de aplicación

## Criterio

Se distinguen identidades conservativas y solución numérica de validación experimental. Las correlaciones empíricas no se extrapolan para hacer converger un punto ni se trasladan a otra geometría o combustible sin comprobar sus rangos.

## Fuentes revisadas

| Fuente | Aporte verificable | Aplicación y límite para Dino2 |
|---|---|---|
| Heywood, *Internal Combustion Engine Fundamentals*, 2.ª ed., McGraw-Hill, 2018/2019. [Editorial](https://www.mheducation.com/highered/mhp/product/internal-combustion-engine-fundamentals-2e.html) | Gas exchange, mezcla/combustión SI, transferencia térmica, fricción y modelado de flujo real. | Texto de referencia; no es una medición del X30/TCC ni provee un set de parámetros universal. |
| Blair, *Design and Simulation of Two-Stroke Engines*, SAE, 1996. [Catálogo bibliográfico](https://catalog.slcpl.org/search/title.aspx?cn=79510&ctx=1.3082.0.0.7&lp=1&pos=1) | Flujo de gases, barrido, combustión y modelado 2T. | Los bancos de barrido son sensibles a geometría, estado y definiciones; los valores no se copian a otro motor sin correspondencia. |
| Ortenzi y Bossaglia, “A One-Dimensional Numerical Model for High-Performance Two-Stroke Engines”, *Energies* 16 (2023), 4947. [DOI](https://doi.org/10.3390/en16134947) | Modelo 1D de alto rendimiento y curvas X30 Senior/Junior. | Mismo conjunto de curvas usado en el diagnóstico Dino2; no es holdout independiente. |
| Garg et al., “CFD Modelling of a Two Stroke Engine to Predict and Reduce Short Circuit Losses”, SAE 2015-32-0702. [SAE](https://saemobilus.sae.org/articles/cfd-modelling-a-two-stroke-engine-predict-reduce-short-circuit-losses-2015-32-0702) | Validación CFD 3D con PIV, trapping y presión para un motor 70 cc de barrido loop. | Apoya medir cortocircuito y trapping por separado; motor/geometría no intercambiables con X30. |
| Tobis et al., “Scavenging of a Firing Two-Stroke Spark-Ignition Engine”, SAE 940393. [DOI](https://doi.org/10.4271/940393) | Muestreo de gases y estimación de eficiencia de barrido/trapping en un 2T fired. | Sustenta que composición y aire cortocircuitado importan; no aporta datos del X30. |
| Matthews et al., SAE 960072, peninsula-fractal SI combustion. [DOI](https://doi.org/10.4271/960072) | Comparación de modelos de quemado frente a dos motores e intervalos CA10–90. | Evidencia de que ajustes de combustión deben contrastarse con fase/quemado y más de un observable; no valida Dino2. |
| Lisboa, conjunto de datos de combustión ultra-lean methane/biogas en AVL 5402, Mendeley Data, DOI `10.17632/rg4tyrxv2j.1`, publicado 15-02-2026, CC BY 4.0. [Dataset](https://data.mendeley.com/datasets/rg4tyrxv2j/1) | Presión por ángulo, volumen, HRR, MFB y emisiones, λ≈5,5. | El combustible/mezcla y dilución están fuera del dominio actual de correlación de llama 4T (φ 0,8–1,5); conjunto experimental prometedor para una extensión separada, no comparable directamente ahora. |
| Raj et al., “Simulation and experimental data resemblance of Darmstadt spark ignition engine…”, *Data in Brief* 43 (2022), 108392. [Artículo abierto](https://pmc.ncbi.nlm.nih.gov/articles/PMC9189782/) | Geometría TUD y contraste motored/PIV; reporta 480 mg atrapados y ~13 bar de pico de compresión. | El paper analizado publica principalmente resultados CFD y entradas de presión; no es un holdout de presión simulada independiente para el actual 0D. Puede orientar reconstrucción de flujo frío/PIV, pero no validar combustión. |

## Consecuencia

Las fuentes refuerzan qué mecanismos medir y qué dominios respetar. No proporcionan por sí solas un set compatible, independiente y con incertidumbre para recalibrar X30 o TCC. No se modificaron descarga, residual, llama, transferencia térmica, fricción ni geometría de escape a partir de valores de otro motor.
