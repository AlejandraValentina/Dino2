# Verificación de la etapa 2

Compilación Release de `Dino2.slnx` con SDK 10.0.100, **0 advertencias y 0 errores**. La suite 2T cubrió geometría, conservación, periodicidad, límites, reinicio, almacenamiento y CSV. También pasaron los contratos predictivos y los bancos focalizados Blair de barrido, termodinámica, mecanismos e inversiones de flujo. El banco termodinámico vuelve a escribir `fixed-volume-recovery.csv`; se restauró esa salida generada.

Al ejecutar la suite general 2T se incluyeron inadvertidamente sus fixtures de ondas segmentadas a 96 y 192 celdas y un pulso radiativo a 96 celdas. Esas comprobaciones internas constan en su salida. El único punto de malla del motor de etapa 1 ejecutado aquí fue el caso habitual a 24 celdas por runner, 24 de admisión y 64 de expansión.

## Resultados

| Prueba | Resultado |
| --- | --- |
| Compatibilidad de ejemplo histórico, SHA-256 del archivo y potencia frente al binario de `a02df6f` | Huella `374bf0caf8fc7e9b58573551688898cf0e004537af9ee107fe3d178e08b24962` y potencias idénticas bit a bit a 4.000, 5.000 y 6.000 RPM. Respectivamente 3.076,9190380539408, 5.064,687113674632 y 4.495,834836040337 W. |
| Contrato de plantilla y persistencia | SCRE protegido, Hohenberg zonal, Blair 1996, Heun y malla habitual. La extracción volumétrica se guarda solo cuando se selecciona. Los proyectos conservan configuración y resultados. |
| Cartwright D SCRE, 11.740 RPM | 29,242636 kW. TE 0,699472 / 0,573099 / 0,558093 / 0,723209. CE Blair 0,825852. Plateau en escape, 132 de 173 muestras consultadas (76,30 %). |
| Cartwright D Hohenberg zonal, 11.740 RPM | 29,171030 kW y 138,9144 mg atrapados. |
| Cartwright D Wiebe explícita, 11.740 RPM | CA50 10,41521° DPMS y 28,486378 kW al eje. El banco usa 41°, a=5,25, m=1,25, Cburn=0,85 y `normalize: false`. |
| Referencia habitual etapa 1, 4.000 RPM | 2.756,221024 W, 59,09443 mg, 42,77127 bar y residual periódico 3,5682×10⁻⁵. Cumple 2.756 W ±1 %. |
| Perfil sintético, 4.000 RPM | 3.698,429802 W, 30 ciclos. Se comprobó la identidad entre la diferencia de potencia indicada y al eje y la pérdida por FMEP Blair. |

Las tres entradas de Cartwright se regeneraron con el constructor y los parámetros del banco anterior. Sus hashes coinciden con los del [CSV predictivo](../../2t-predictive-solver-development/cartwright.csv). Cada contraste cambia solo la variante descrita respecto de SCRE. El diagnóstico de Cartwright se verificó contra los conteos de la traza y sin exportar traza. Las variantes de comprobación son las del banco anterior a 0,5° y quedan diferenciadas de los proyectos de etapa 3.

## Reproducción focalizada

Desde la raíz, con el SDK local y Python ya disponibles:

```powershell
$dotnet = './.tools/dotnet/dotnet.exe'
$cli = 'src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll'
$tests = 'tests/Dino2.TwoStroke.Tests/bin/Release/net10.0/Dino2.TwoStroke.Tests.dll'
$evidence = 'evidence/final-stage-02-physical-consolidation/implementation'
$out = 'artifacts/final-stage-02'
New-Item -ItemType Directory -Force $out | Out-Null
& $dotnet build Dino2.slnx -c Release
& $dotnet $cli --example-2t "$out/template.json"
& $dotnet $cli --2t "$out/template.json" "$out/template.csv"
& $dotnet $tests --final-stage-02-contracts . "$out/template.json"
& $dotnet $tests --2t-predictive-contracts
& $dotnet $tests --final-stage-01-case all-cfl 24 0.44 "$out/numerics"
python "$evidence/verificar.py" --cartwright "$out/cartwright"
```

`verificar.py` sin argumentos comprueba las huellas locales del manifiesto. Coincidieron los SHA-256 de los 33 archivos locales. El contrato final carga las diez entradas 2T congeladas y verifica sus presets sin ejecutar esos puntos. A ambas mallas se verificó que el contraste Cartwright C/D exploratorio difiere solo en los dos mapas Cda y que Senior/Junior difiere solo en la restricción de escape. El banco Cartwright focalizado utiliza entradas del conjunto predictivo preexistente.
