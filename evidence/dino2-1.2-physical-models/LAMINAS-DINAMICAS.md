# Láminas dinámicas — consolidación del modelo modal

El modelo existente (`ReedDynamics.cs`: viga en voladizo uniforme reducida
al primer modo normalizado en punta, contacto perfectamente inelástico en
asiento/tope con disipación contabilizada, trabajo totalizado por pétalos)
**no se reemplaza**: no se ha demostrado una deficiencia que lo invalide
para su dominio, y la investigación previa (bancos Cartwright) ya fijó el
área modal de presión derivada de la forma del modo frente al área en
planta histórica.

## Verificación analítica (nueva, en la suite Core)

- **Frecuencia natural** frente a la viga exacta:
  `f₁ = (1,875104²/2π)·√(EI/(ρA·L⁴))`. El modelo reducido
  (`k=3EI/L³`, masa modal `0,236·M`) reproduce `f₁` dentro del 2 % en el
  caso Cartwright de prueba (lámina 38×22,7×0,42 mm, fibra).
- **Decaimiento libre**: integración del oscilador con `Advance` acotada
  por la envolvente analítica `exp(−ζωₙt)` en 2 000 pasos; lift dentro de
  `[0, tope]` siempre.
- **Apertura bajo Δp**: aceleración positiva con el área modal de franja
  completa derivada por `ModalEffectivePressureAreaM2` (Simpson 2000
  intervalos sobre la forma modal exacta).

## Segundo modo: no incorporado

Sin datos de alzada/presión distribuida de ningún motor de la campaña, no
hay evidencia de que el segundo modo sea necesario ni parámetros para
calibrarlo; añadirlo sería complejidad sin fundamento (criterio del
encargo). Queda como limitación documentada: presión modal uniforme sobre
la franja y un solo modo.

## Editor gráfico (pestaña Admisión y combustión)

Campos de lámina (longitud, anchura, espesor, módulo, densidad, ζ, tope,
pétalos, Δp de referencia) con lectura en vivo: masa total y modal,
rigidez en punta, frecuencia natural, área modal de la franja del puerto,
alzada estática estimada a la Δp indicada (tope incluido) y sistema
resultante. «Láminas dinámicas» aplica la hoja al proyecto abierto
(rechaza si convive con disco/admisión por pistón).

Respuesta en la matriz de aceptación (caso Cartwright de demostración,
6 pétalos, área modal 2,53 cm²): periódica a 5 000 rpm, 6,40 kW frente a
6,52 kW de láminas estáticas en la misma base — diferencia pequeña y
coherente (la dinámica apenas se excita a ese régimen con esa rigidez).

Clasificación: **ALTERNATIVO** avanzado (verificado analítica y
numéricamente; sin contraste de lift experimental propio).
