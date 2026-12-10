# 04 — Dinámica de gases 1D, contornos y coeficientes de descarga

## 1. Estado en código
- Método de volúmenes finitos conservativo con reconstrucción MUSCL y flujos de cara
  únicos (`GasDynamics/DuctMesh.cs`, `DuctReconstruction.cs`, `DuctCoupling.cs`).
- Fronteras ports-v4 con capacidad monótona (`MonotonePortCapacity.cs`,
  `PortBoundary.cs`), mapas Cd (`DischargeMap.cs`, sin extrapolar) y contrato Cda de
  Blair (`BlairCdaMap.cs`: familias Cda(P) por k=A_t/A_p, interpolación en casco o
  plateau señalizado / política Throw).
- Boca exterior: reservorio de presión o modelo radial (`RadialMouth.cs`), con dominio
  de fallo documentado cerca de 200 K (sin clamp oculto).

## 2. Qué está validado y qué no
Validado: bancos QUB-SP (tubo recto, expansión) con resultados favorables; reproducción
de RMSE de escape en Cartwright mejora 0,44→0,34 con zonas (σ experimental ≈0,08: aún
lejos). Límites no ejercitados en condiciones de competición real: pulsos de gran
amplitud con choque, sección variable con fricción no estacionaria, bifurcaciones
(transfers múltiples como ramales), temperaturas de escape >1200 K con γ(T) y
composición variables, y flujo pulsante con reversión rápida. El banco de conservación
de este trabajo re-verifica ∫p·dV desde trazas (161,94 vs 162,0 J) y tiempos acústicos:
QUB-SP 2L/a = 34,4 ms a 293 K frente a retorno observado 38,2 ms (incluye válvula y
recipiente): un banco honesto fija ley de apertura medida, no ajusta L/a.

## 3. Cd/Cda: el cuello de botella cuantificado
- Blair (SAE 952138, 980764): Cda (área efectiva iterativa) ≠ Cdis/Cdi tradicionales;
  diferencias hasta ~20 % en caudal de área alta entre definiciones. Dino prescribe
  A_eff=Cda·A_t dentro de ports-v4: correcto si el mapa es Cda; incorrecto si se
  inyecta un Cd escalar de otra definición (queda como fallback señalizado).
- Fleck (SAE 962534, 2003-32-0029): Cd por puerto (escape, transfers laterales/
  auxiliares/central) y por sentido; el área de pared es aceptable como referencia;
  la interacción entre transfers adyacentes es medible y no despreciable.
- En Cartwright D, el plateau Cda cubre 76–79 % de muestras: la «validación» allí es
  extrapolación con otro nombre. Sensibilidad: ±10 % Cd → −5,3/+4,1 % potencia.

## 4. Estimación de Cd desde geometría (sin mediciones)
Posible solo como hipótesis con banda, usando: relación de áreas k, radio de entrada
(chaflán vs arista viva), longitud de garganta, dirección (entrada convergente vs
salida divergente asimétrica), fracción de apertura y número de Mach local.
Orden de magnitud publicable: orificios de arista viva Cda≈0,6–0,75; entradas con
radio generoso 0,85–0,95; lumbreras de cilindro con puente y curvatura 0,55–0,85 según
sentido. Keshavarz (2005) muestra que correlacionar Cd(grueso) con geometría exige
medir cada familia: los datos de pequeños puertos no transfieren a grandes.
Reducción de mapas: en vez de Cd(P, apertura) medido por puerto, usar Cd(k, sentido)
+ corrección de presión de Blair A2.3 es la mínima estructura defendible; todo lo
demás es interpolación con nombre propio. **Nunca etiquetar un Cd estimado como medido**:
el código ya distingue MeasurementClass; debe exigirse `Estimated` por defecto.

## 5. Fricción en ductos y pérdidas
P2/P3 con fricción y calor calibrados en banco (`TwoStrokeDuct.cs`, evidencias previas);
la fricción no estacionaria (histéresis de capa límite en pulso) no está modelada y
afecta fase más que amplitud. En escapes de competición cortos el error dominante
sigue siendo Cd de boca y radiación, no f de Darcy.

## 6. Recomendación
1. Medir o importar mapas Cda con procedencia y casco; política Throw por defecto en
   casos predictivos (plateau solo exploratorio y siempre reportado: P6).
2. Estimador geométrico de Cd con banda ±0,1 etiquetado `Estimated` (P7).
3. Extender QUB-SP a pulso grande y cono antes de creerse el escape completo.
