# 07 — Procedimiento de generación de perfiles, arquitectura Dino y plan Codex

## 1. Procedimiento automático de perfil personalizado (8 pasos)
1. **Entrada geométrica** por transfer: posición angular, altura/ancho, área(θ),
   vector de salida (inclinación vertical/horizontal), conducto (longitud, sección).
2. **Dino 1D** con perfil prior (B categórico) → historias instantáneas por transferencia:
   ṁ_j(θ), Uj(θ), p_carter(θ), p_cil(θ), T_j/T_res(θ).
3. **Penetración y llegada**: Lj(θ) Hill–Ouellette acotada por Lpath y contacto de pared;
   fracción núcleo y criterio de llegada al escape.
4. **Mezcla**: intercambio Ricou–Spalding acotado por inventarios.
5. **Curva SEv(SR)**: barrer SR en rig virtual termodinámico con (1)–(4) a varias
   velocidades; verificar invariancia de escala o promediar con St declarado.
6. **Parámetros admisibles**: ajuste mínimo a (SRM, SCPD, YMAX, SRPD, SCAT1) B90
   *o* (K0,K1,K2) B96 con restricciones de positividad/dominio (sin clamp silencioso).
7. **Exportación** con procedencia: {fuente: correlacion/CFD/rig, banda SEv, dominio SR,
   constantes usadas} — `MeasurementClass` honesto, nunca `Measured` por defecto.
8. **Incorporación al solver**: como perfil seleccionado (nuevo enum/preset), con
   A/B contra prior; prohibido seleccionarlo por potencia del motor objetivo.

Vías evaluadas: solo correlaciones (pasos 1–7, precisión ±0,07) · +CFD (precisión
objetivo ±0,03–0,05, coste días por cilindro) · biblioteca caracterizada (mejor
precisión donde existe rig; no escala a diseños nuevos) · sustituto entrenado con
CFD (solo tras tener ≥20–30 CFD etiquetados; hoy inviable por datos).

## 2. Arquitectura futura de geometría de barrido en Dino
Representación por chorro (sin duplicar estados conservativos):
```
TransferJet { Id, AngularPositionDeg, ExitVector (axial, tangential, radial),
              AreaTheta (perfil), DuctRef (1D existente), CdRef }
```
- Cada jet aporta ṁ_j, momento M_j y entalpía al **mismo** cierre de presión común
  (`ScavengingZones.CloseRates`); la identidad del chorro vive en el forzante, no en
  un nuevo estado. El trazador fresco por especie ya existe (`ScavengingZoneState`).
- Y/S/Lj se calculan por jet y se agregan por momento (limpieza de la hipótesis de
  transfer agregado que hoy bloquea Blair90 con transfers 1D).
- Extensión: disco/láminas cambian solo el donante de cárter (sin tocar zonas);
  multicilíndrico reutiliza por cilindro (quitar el rechazo de
  `MultiTwoStrokeConfiguration.cs:68` tras transfers 1D + prueba de periodicidad).
- Banco termodinámico Blair (`Blair1990ThermodynamicModel`) queda como referencia
  de rig para el paso 5; no se duplica en el solver.

## 3. Plan de implementación para Codex (priorizado, sin ejecutar)
1. **Perfil B96 de usuario** (K0,K1,K2 + dominio) integrado como alternativa a B90,
   con conversión volumen↔masa por donante (nada de imponer SE como fracción másica).
2. **YAM14 reconstruido** como preset etiquetado `Reconstructed`, tras contraste rig.
3. **Regla dinámica Lj opt-in** (C) como selector de reparto de salida, con banda
   exportada; default: regla actual. A/B obligatorio contra réplica de traza (±2 mg).
4. **Geometría de transfers por jet** (vector de salida + área(θ) por puerto) en la
   configuración; agregación por momento al cierre existente.
5. **Exportador de perfil generado** (pasos 5–7) como herramienta separada del solver,
   con JSON de procedencia; el solver solo consume perfiles congelados.
6. **Transfers 1D con barrido por conducto** (rutear `tagged` por cara) → desbloquear
   multi/V. Prueba de aceptación: periodicidad por cilindro y balances ≤1e-12.
Secuencia y dependencia estimadas: 1–2 (bajo riesgo) → 3 (medio) → 4–5 (medio-alto) →
6 (alto). Nunca seleccionar perfil por potencia; nunca presentar correlación como medición.
