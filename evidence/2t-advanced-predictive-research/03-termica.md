# 03 — Transferencia térmica: correlaciones y reparto por zonas

## 1. Estado en código
- Cilindro: Hohenberg único (`Physics.cs:126-127`: h=130·V^−0,06·p^0,8·T^−0,4·(c_m+1,4)^0,8,
  p en bar) × multiplicador configurable; área por `ChamberWalls` o corona+camisa
  (`TwoStrokeSimulator.cs:433-437`). **Con zonas, tc = T_mezcla** (`:251`).
- Todo el Q se resta del complemento (mezcla): `mixingPower` absorbe el calor total
  (`TwoStrokeScavenging.cs:107`); desplazamiento no intercambia calor de pared.
- Ductos: fricción + calor de pared en malla 1D (`DuctWall.cs`); el retorno de escape
  trae entalpía del conducto (correcto).
- Cárter: sin correlación específica de cárter tipo Blair §5.3; el gas de cárter
  intercambia vía trabajo de bombeo y flujos, no pared dedicada.

## 2. Comparación sobre traza real (banco `combustion_ht_bank.py`)
Traza archivada Cartwright D-SCRE (11740 rpm, T_pared=450 K asumida, área camisa+corona):

| Correlación | h media (W/m²K) | Q ciclo (J) |
|---|---|---|
| Hohenberg (actual en Dino) | 1297 | 41,2 |
| Annand (a=0,26, 2T) | 2083 | 74,9 |
| Woschni | — | no comparable sin constante de familia calibrada |

El Q de Hohenberg reproduce el del solver en esa traza (43,8 J en auditoría, Δ≈6 % por
áreas/T_pared) — buena verificación cruzada. Pero Annand da ×1,8: **la elección de
correlación es una incertidumbre mayor que cualquier reparto por zonas**. Annand nació
en SI y su a=0,26 para 2T procede de ajustes ajenos; Hohenberg nació en diésel y se
valida mejor en presión (±10 % fuego, ±20 % motored, según literatura citada).
Evidencia externa mixta: Szklo 2017 encuentra Hohenberg el más preciso en presión/flujo
en SI etanol; Dabbaghi 2021 encuentra Annand el mejor en su motor crank-rocker
(no convencional). Conclusión honesta: ninguna es universal; en 2T de competición
con barrido, la transferencia está dominada por convección forzada del chorro
(transfers) que ninguna correlación de cilindro cerrado representa.

## 3. Reparto por zonas (F4, re-derivado)
Réplica de la auditoría sobre traza D-SCRE (ventana EVO→SOC): Q(T_mezcla)=5,5 J vs
Q(T_media ponderada por volumen)=3,2 J. El desplazamiento (T≈T_cárter < T_pared)
debería **ganar** calor de pared; con el código actual no gana ni pierde.
Efecto en potencia ≤~2 %, pero sistemático y con signo conocido: debe corregirse
evaluando h con la temperatura media ponderada por volumen y repartiendo Q por
fracción de superficie mojada (volumen como proxy hasta tener áreas por zona).
Ojo: esto no invalida el cierre de presión común; solo cambia el forzante térmico.

## 4. Dónde afecta cada elección (trazabilidad)
- **Densidad/masa atrapada:** Q↑ → T↓ en compresión → ρ↑ al cierre (segundo orden, ~1 %).
- **Temperatura de escape y a:** T_esc en traza ~450 K en 1ª celda, pero el gas de
  blowdown está a >1500 K: a varía ×1,8 en el escape; la fase de la onda de retorno
  depende de la T del ducto (modelo de ducto), no solo del cilindro.
- **pmax:** Q durante combustión recorta el pico (~1 % por cada 10 % de h en este rango).
- **Balance:** el término «duct wall heat» es −33,3 J en D-SCRE (frente a +43,8 J de
  pared de cilindro): los ductos enfrían el sistema casi tanto como el cilindro.
  Ignorarlos sesga la fase acústica, no solo la energía.

## 5. Recomendación
Mantener Hohenberg como default (verificado en presión, reproducible en traza), añadir
Annand como opción etiquetada para bandas de incertidumbre, corregir el reparto por
zonas (P5), y no calibrar el multiplicador contra potencia: solo contra T_pared medida
o balance de energía completo. Zonal (quemado/no quemado) es innecesario hasta tener
p(θ) que lo distinga; el coste no se justifica hoy.
