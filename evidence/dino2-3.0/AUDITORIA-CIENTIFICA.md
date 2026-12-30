# Auditoría científica y numérica

## Separación de evidencias

1. **Implementación:** ecuaciones y contratos por modelo en `docs/modelo-2t.md`, `docs/modelo-4t.md`, `docs/modelo-multicilindrico-*.md`, `docs/modelo-termoquimico.md`, `docs/investigacion/` y evidencia de etapas 10–16.
2. **Verificación matemática/numérica:** balances, invariantes, pruebas de unidades, límites, conservación, perfiles de refinamiento y repetición de solver. Stage16 fixtures son sintéticos.
3. **Validación experimental:** solo la que tiene trazabilidad de fuente, procedimiento y datos reproducibles en `evidence/experimental-validation-13`, `evidence/real-engines`, `evidence/blair-engine-gas-dynamics-validation` y bancos históricos citados. No generalizar a otros motores o dominios.

## Contratos revisados

La cobertura de pruebas inspeccionada incluye masa, energía, composición, presión/temperatura, trabajo indicado, potencia-par, caudales, continuidad de ciclo, mapas, condiciones de contorno, restricciones de convergencia y calibración. Los documentos originales contienen los valores y métodos concretos; aquí no se sustituye evidencia original por una afirmación global.

Los puntos a mantener como hipótesis/limitación son: mezclas zonales y correlaciones Blair fuera de casos contrastados, pared/calor condicionado a datos y modelo, fricción y transferencia simplificadas en componentes, presión extrema/knock diagnósticos, modelos de válvula preliminares, interacción de sobrealimentación con modelos experimentales y cobertura de arquitecturas/contornos no ensayados.

## Errores de implementación demostrados

Se detectó en el diseñador de escape que una cámara calculada negativa era recortada a cero tras advertencia; esto desacoplaba la geometría presentada de la longitud acústica. Se elimina el recorte y se rechaza la geometría imposible. También se añade validación finita y dimensional antes de calcular onda/volúmenes. No se alteran límites de solver ni tolerancias termodinámicas.

La auditoría no encontró aquí evidencia que justifique reescribir el solver 0D/1D ni alterar los modelos de barrido. La matriz por solver/domino y las pruebas de cierre se mantienen como fuente de verdad; una prueba sintética no se convierte en validación experimental.
