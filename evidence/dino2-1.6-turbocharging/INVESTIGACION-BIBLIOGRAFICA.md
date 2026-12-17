# Investigación bibliográfica de turbocompresores

Fecha de consulta: 2026-12-17. Las ecuaciones a continuación son contratos de modelado y no implican validación experimental del código Dino2.

## Fuentes trazables y uso

1. [Kim et al., Energies 12(20), 3934 (2019)](https://www.mdpi.com/1996-1073/12/20/3934), ensayo y corrección de mapas de turbina automotriz. Define expansión como `ΠT = p3t / p4s`, flujo reducido `ṁred = ṁ √T3t / p3t`, velocidad reducida `Nred = N / √T3t`; expresa la potencia ideal por `ṁ cp T3t [1 − (1/ΠT)^((γ−1)/γ)]`. Advierte que el flujo reducido depende de las condiciones térmicas y de contrapresión, por lo que la convención de un mapa debe acompañarse de referencias y ensayos. El trabajo mide turbinas WGT y VGT; no justifica universalizar una sola corrección.
2. [BorgWarner EFR Technical Training Guide](https://www.borgwarner.com/docs/default-source/iam/boosting-technologies/efr_technical_training_book.pdf), mapas y tecnología de fabricante. Las páginas de mapas de compresor exponen presión total-total, flujo corregido con referencias y límites/speed lines; las páginas de turbina muestran parámetros de capacidad y curvas de expansión para geometrías/housings concretos. Un gráfico comercial no sustituye los datos tabulados ni licencia de redistribución.
3. [Giampaolo et al., Energies 14(8), 2228 (2021)](https://www.mdpi.com/1996-1073/14/8/2228), caracterización experimental de turbina twin-entry bajo admisión completa, parcial y desigual. Distingue presión total de entrada y presión estática de salida; construye parámetro de flujo por entrada y total, y estima rendimiento termo-mecánico mediante balance con el compresor cuando la temperatura de salida es radialmente no uniforme. La arquitectura de dos entradas exige datos por scroll para representar el desbalance.
4. [Garrett Motion, guía de lectura del mapa de compresor](https://www.garrettmotion.com/de/turbocharger-technology/how-a-turbo-works/expert/), descripción pública de regiones de eficiencia, flujo, líneas de velocidad, surge y choke. Se utiliza solo como guía cualitativa; el mapa de un producto identifica sus propios límites.
5. [Idaho National Laboratory, TMAP8 shaft-connected compressor](https://tmap8.inl.gov/docs/PRs/292/site/source/components/ShaftConnectedCompressor1Phase.html), documentación pública de simulación de sistemas: mapas como curvas de relación de presión y eficiencia según flujo y régimen, junto con inercia del compresor. Sirve de referencia de contrato para acoplar mapas y eje, no de validación del modelo de Dino2.

## Ecuaciones y unidades implementadas en la aproximación genérica

Con gas perfecto caloríficamente perfecto y composición congelada (`cp` J kg⁻¹ K⁻¹, `γ` adimensional), de entrada total `p03,T03` a salida total `p04`:

```text
Πtt = p03 / p04
T04s = T03 (p04/p03)^((γ−1)/γ)
Δh_is = cp (T03 − T04s)                       [J/kg]
w_gas = ηtt Δh_is                             [J/kg]
P_gas = ṁ w_gas                               [W]
P_eje = ηm P_gas                              [W]
P_cojinete = (1−ηm) P_gas                     [W]
```

`GenericTurbineModel` requiere `Πtt > 1`, `0 < ηtt ≤ 1` y declara límites de expansión y temperatura. La eficiencia es total-total; el modelo no consume ni fabrica estados estáticos. Es una aproximación y no incluye un mapa ni capacidad de admisión.

Para el eje común, `E = ½ J ω²` y `dE/dt = Pt − Pc − Ploss`. El integrador de energía evita calcular aceleración con `1/ω`; a cero rpm el primer incremento de energía produce `ω = sqrt(2E/J)`. El equilibrio estacionario se busca como cero del residuo de potencia dentro del intervalo de régimen y responde explícitamente cuando no hay raíz.

## Incertidumbre y dominio aún no cubierto

No se incorporaron datos medidos ni digitalizados de turbina al repositorio. No se afirman mapas comerciales ni se copian implementaciones propietarias. No se implementan todavía mapa de turbina, capacidad de flujo, correlación de cp variable, composición cambiante, presión estática/total acoplada desde una red, turbina radial/axial/de flujo mixto detallada, calor del conjunto, pulsaciones, scrolls separados, VGT ni validación experimental. La aproximación no debe usarse para predicción absoluta.
