# Limitaciones y dominio de Dino2 1.9

## Verificación numérica

La corrección del cálculo 4T AFR tiene una prueba explícita y mantiene balances/ciclo periódico del caso. El modelo 4T pseudoaire sigue usando correlaciones y parámetros estimados para calor, transferencia térmica, válvulas y fricción. Su contador de masa describe el gas pseudoaire y el trazador fresco; el combustible se representa como fuente de calor y no se introduce como especies/masa de gas. No equivale a balance completo de combustible/especies.

## Física 2T

La predicción X30 permanece fuera de validación independiente. La configuración no contiene medición del ducto/escape completo, ondas pulsantes, trapping, composición y pérdidas del motor de prueba. Los regímenes Junior excluidos superan el dominio residual de la correlación; no se extrapolan.

## Validación experimental

TCC y X30 son comparaciones heredadas de 1.8 y no holdouts. El dataset Mendeley methane/biogas es de combustible ultralean fuera del dominio actual. Greeves no coincide con topología X30 y exige digitalización/reconstrucción. Las fuentes públicas examinadas no habilitan afirmar exactitud de predicción independiente de Dino2 1.9.

## Uso de ingeniería

Las ecuaciones 0D/1D y los balances pueden apoyar estudios preliminares condicionados a parámetros y dominio documentados. Potencia/presión no deben usarse como garantías de producto ni para dimensionar un motor comercial sin medición, sensibilidad e incertidumbre validadas en esa familia concreta. No hay evidencia comparable que establezca equivalencia con GT-POWER o AVL BOOST.

## Software y portable

Estado de regresión, interfaz y portable se declara en `REGRESION.log`, `PORTABLE.md` y `DICTAMEN-FINAL.md` al completar el cierre. Un build o un test numérico no reemplaza una prueba de flujo Desktop ejecutada ni una validación experimental.
