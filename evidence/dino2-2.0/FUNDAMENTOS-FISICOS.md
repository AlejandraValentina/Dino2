# Fundamentos físicos de Dino2 2.0

## Correlación de combustión 2T

Se implementó como alternativa seleccionable la correlación global de Galindo, Climent, Plá y Jiménez para motores SI 2T pequeños de cárter comprimido. El artículo ajusta una ley de Wiebe con `a = 6,9` y correlaciona la duración `Δα` y el exponente `m` con densidad al encendido `ρ_ST`, velocidad media del pistón `c_m`, avance `α_ST` y fracción residual atrapada `x_r` (Ec. 14). Las unidades de ajuste son kg/m³, m/s y grados BTDC.

```text
Δα = 97 (1/ρ_ST)^0,8 (1 - (1/c_m)^0,34)
     (1/(1 - 2,06 x_r))^0,46 (0,0004 α_ST² - 0,024 α_ST + 1)

m  = 1,37 (1/c_m)^0,25 (1/(1 + α_ST))^0,48 (1 + 6,3 x_r)
```

La entrada `ρ_ST` usa la masa atrapada calculada y el volumen geométrico a la posición de chispa. `x_r` se calcula del cociente entre masa fresca que llega a la chispa y masa total atrapada. La singularidad empírica `1 - 2,06 x_r <= 0` produce `OutsideDomain`; no hay recorte ni extrapolación. La fracción final liberada usa `a=6,9` (fin aproximado de 99,9 % de la curva de Wiebe).

La correlación es fenomenológica y específica a los ensayos publicados de dos motores. No sustituye el transporte conservativo ni calcula velocidad de llama local. El artículo reporta ajuste de IMEP con R² 93 % y 91 % para el ajuste global en sus dos motores, y no demuestra capacidad predictiva sobre Dino2, X30 ni Cartwright.

## Conservación y tratamiento temporal

La reacción sigue usando el balance de especies y energía del solver 0D existente. La alternativa cambia duración y forma de liberación, no los rendimientos, el poder calorífico, las tolerancias ni el límite de masa. El final de combustión calculado en cada ciclo se añade como tope de paso del integrador, además de los eventos geométricos preexistentes. Esto evita que un paso cruce el cambio de derivada cuando la duración calculada difiere de la duración nominal configurada.

## Referencia

Galindo, J.; Climent, H.; Plá, B.; Jiménez, V. D. “Correlations for Wiebe function parameters for combustion simulation in two-stroke small engines.” *Applied Thermal Engineering* 31 (2011), 1190–1199. DOI: [10.1016/j.applthermaleng.2010.12.020](https://doi.org/10.1016/j.applthermaleng.2010.12.020). Manuscrito público del repositorio de la Universitat Politècnica de València: <https://riunet.upv.es/server/api/core/bitstreams/27a86b21-4bf8-4232-b3a1-afd169bdde2c/content>.
