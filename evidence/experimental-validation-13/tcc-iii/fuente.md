# TCC-III de arrastre

La presión de cámara procede del ejemplo 4T del repositorio OpenFOAM ICengines, revisión `8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1`. Su script de comparación identifica el archivo como experimental. El control del ejemplo especifica 800 rpm. El pico de 18,2665 bar a 358,5° concuerda con el entorno de la primera condición de la tabla A2 de Schiffmann et al. (18,10 bar y 358,6°). No se recuperó una clave de sesión que vincule el archivo a esa tabla. El registro DOI del depósito Motored Full View respondió 404 durante la consulta.

- [Archivo exacto de presión](https://raw.githubusercontent.com/OpenFOAM/ICengines/8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1/tutorials/tcc3/constant/engineData/chamberPressure.txt)
- [Identificación explícita de la curva como experimental](https://github.com/OpenFOAM/ICengines/blob/8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1/tutorials/tcc3/plot_scripts/chamberPressure.py)
- [Geometría y estadística del equipo experimental, tablas A1 y A2](https://doi.org/10.2516/ogst/2015028)
- [Repositorio del equipo de Michigan](https://volker-sick.engin.umich.edu/home/downloads)
- [Diámetros de válvulas de 30 mm](https://doi.org/10.2516/ogst/2016061)

La presión absoluta viene en Pa. El PMS de escape es 0°, el de compresión 360°. Los instantes 0 a 719,5° se conservan con el intervalo original de 0,5°. Para el trabajo de ciclo se cierra el último intervalo con la muestra de 0°.

| Parámetro | Valor y procedencia |
| --- | --- |
| Diámetro, carrera, biela y CR geométrica | 92,0 mm, 86,0 mm, 231 mm y 10,0. Documentados en tabla A1. |
| Cámara | Pistón y culata planos con elementos ópticos. La holgura equivalente deriva de la CR. Se omite el intercambio con los volúmenes de intersticios. |
| Eventos IVO, IVC, EVO y EVC | −7,2°, 240,8°, 484,8° y 732,8°, con origen en PMS de escape. Documentados en tabla A1. |
| Diámetros y alzada máxima | Diámetros de 30 mm documentados. Máximos 8,889 y 8,890 mm tomados de las tablas del tutorial. La ley seno al cuadrado aproxima la alzada entre los eventos de la publicación. Los perfiles de alzada del tutorial emplean otras ventanas. Se conservan como fuente de los máximos. |
| Descarga | 0,70 en ambos sentidos y válvulas. Valor de partida de Dino2, estimado. Los escenarios 0,60 y 0,80 ilustran sensibilidad y no representan un intervalo de confianza. |
| Admisión y escape | Depósitos de 95,0 y 101,5 kPa. Escenario de contorno medio de tabla A2. No se reconstruyen las líneas, sus ondas ni la pérdida entre depósito y puerto. |
| Temperaturas | Admisión 318,15 K, según tabla A2. Escape 318,15 K estimado. Pared nominal 318,15 K a partir de la consigna de refrigerante. La alternativa 310,05 K representa la temperatura externa publicada, que no equivale a la temperatura de toda la superficie interna. |
| Combustión y fricción | Sin liberación de calor. AFR y duración son campos estructurales de la configuración de pseudoaire. La fricción se fija a cero para limitar la comparación a trabajo indicado. |
| Numérica | Paso máximo 0,5°, tolerancias relativa 2×10⁻⁷ y periódica 10⁻⁶. Refinamiento 0,25°, 5×10⁻⁸ y 2,5×10⁻⁷. |
| Comparación | Presión completa de una curva promediada fuera de toda entrada y ajuste. La dispersión de otras tandas de 800 rpm se usa como referencia de escala. |
| Veredicto | NOT VALIDATED para el motor completo. Contraste de arrastre exploratorio con discrepancia reproducible en el pico. |

Huellas SHA-256 sobre los archivos de fuente con finales de línea LF:

```text
df6802e2159cbf193639ceb74debade9a2c58211bdb0b644411245234fde9da8  chamberPressure.txt
30c3c231960031c23b4994221e427a5b8f994841c935f71b604e9b00a7792b11  exhaustLift.txt
b7a260f115eb0b80d09c64cd959b100f79a3843b08d0afcc9b74c0be6a0e095b  intakeLift.txt
```
