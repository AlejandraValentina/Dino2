# 05 — Admisión (láminas, disco) y fricción mecánica

## 1. Láminas dinámicas (`ReedDynamics.cs`)
- Viga en voladizo uniforme reducida a primer modo, forma normalizada a punta
  (`ModalMassKg=0,236·M`, :12; rigidez a punta :13; amortiguamiento modal :14).
- Área de presión modal derivada de la integral del modo sobre la franja del puerto
  (`ModalEffectivePressureAreaM2`, :24-41; Cartwright: 2,53e-4 m² frente a 6,27e-4 en planta).
- Contacto asiento/tope perfectamente inelástico con impulso y pérdida contabilizados
  (:70-78); trabajo sobre el gas totalizado por `PetalCount` (:19).
- Acoplado al tracto, el sistema reducido exhibe período-2 estable insensible a
  paso/malla (evidencia previa): oscilación física del sistema reducido, pero sensible
  a parámetros no publicados (longitud de tracto, amortiguamiento). Sin lift medido
  del motor objetivo, el período-2 es hipótesis, no predicción.
- Literatura (Fleck SAE 871654/972738, Cunningham 1999, Jajčević SAE 2010-32-0015):
  modelos 1D de lámina + CFD con malla móvil correlacionan lift y DR hasta 12 290 rpm
  con Cd estacionario medido. Dino está en el nivel 1D modal; le falta el segundo modo
  y la presión distribuida no uniforme (hoy: área modal × Δp uniforme).

## 2. Disco rotativo (`RotaryIntake.cs`, 26 líneas)
- Ventana anular sectorial arrastrada a velocidad de cigüeñal; área geométrica exacta
  (:10-15) × Cd_forward / Cd_reverse escalares.
- **No hay dinámica**: disco rígido impuesto por el cigüeñal (correcto para disco
  clásico con accionamiento positivo), pero sin juego axial, deformación ni mapas Cd.
  La RSA125 (disco de fibra con válvula de escape + disco) no es representable solo
  con dos escalares si hay reversión con presión ambiente variable en airbox.
- Sin bloqueos estructurales: el donante de cárter es el mismo; basta cambiar el
  modelo de área efectiva A_eff(θ, p_up, p_down) por un mapa como en puertos.

## 3. Fricción mecánica
- Dos opciones: legado (constante + término en pmax + cuadrático, `LossModels.FrictionMep`)
  y Blair1996: FMEP = 105·S·N (motocicleta SI), es decir 3150 Pa/(m/s) de velocidad
  media de pistón (`TwoStrokeConfiguration.cs:401`, `TwoStrokeCycleEnergy.cs:74-77`).
- En Cartwright la fricción Blair1996 es 7,8 J/ciclo: no explica el exceso de potencia
  de SCRE (+3,2 kW) ni la forma del X30. Congruente con auditoría previa
  (`evidence/x30-friction-scavenging`): cambiar de familia mueve el RMSE, no valida.
- Modelo por componentes (cojinetes, pistón/segmentos, sellos) bloqueado por falta de
  cargas/lubricante/geometría: no inventar reparto. Para motores nuevos, FMEP Blair
  como prior con banda ±50 % es lo máximo defendible hoy.

## 4. Veredicto admisión/fricción
Láminas: física correcta de primer modo; falta segundo modo y dato de lift.
Disco: estructura suficiente, Cd escalar insuficiente para predictivo.
Fricción: problema menor frente a barrido/combustión/Cd (≤3 % de potencia).
Prioridad baja salvo que el motor objetivo sea de disco (entonces P8).
