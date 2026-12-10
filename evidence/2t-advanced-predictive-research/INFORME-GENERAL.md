# Informe general — ¿Qué necesita Dino2 para predecir un motor 2T nuevo?

## 1. Punto de partida (verificado, no asumido)
- HEAD `d18676f`; integración Blair-1990 de Codex en working tree (+172/−37, 9 ficheros),
  registrada con SHA256 + patch (`REGISTRO-CODEX.md`). Hasta que ese commit exista como
  unidad separada, ninguna conclusión sobre `blair1990Scavenging` es reproducible desde Git (F0).
- Verificación numérica: APTO (auditoría `d18676f` §2: reproducción exacta de 15 puntos,
  convergencia ≤0,2 % en malla, ≤0,1 % en paso, ∫p·dV independiente). Este trabajo lo
  re-confirma desde trazas archivadas: ∫p·dV = 161,94 J (D-SCRE) y 78,94 J (histórico)
  frente a 162,0/79,0 J del solver (`bancos/conservation_acoustics_bank.py` →
  `resultados/conservation.csv`). El flujo neto por ciclo recalculado es 0,37–0,43 mg
  sobre ~200 mg de throughput (0,2 %; ventana de traza 81–441°, no alineada con frontera
  de ciclo: es residuo de ventana, no fuga).
- Consistencia física: CONDICIONADO. Tres extrapolaciones no justificadas del rig isobárico
  de Blair al motor (F1 protección, F4 calor, F2 indicadores), efectos acotados y medidos.
- Contraste experimental: PARCIAL (Cartwright: potencia/escape mejoran, presión no —
  errores compensatorios; X30: magnitud sí, forma no, pico desplazado +500…+2500 rpm).
- Capacidad predictiva: NO APTA aún para diseño. Es el dictamen de `d18676f` y este trabajo
  no encuentra evidencia que lo levante; al contrario, lo refuerza (§3).

## 2. Respuesta a la pregunta central
Para predecir un motor nuevo (potencia desconocida), Dino2 necesita, en orden de bloqueo:

1. **Un perfil de barrido derivado de la geometría, no prestado por analogía.**
   Hoy solo existen `Scre`/`Yamaha6` (`TwoStrokeSimulator.cs:59-62`), usados en motores
   ajenos (Cartwright, X30). La dispersión entre perfiles es 2,5–12 % en potencia y el
   pico del X30 se desplaza. Se necesita: (a) curva SEv(SR) o parámetros (SRM, SCPD, …)
   obtenidos de rig/CFD del cilindro objetivo, o (b) una correlación geometría→perfil
   validada en ≥2 cilindros distintos (padres distintos: SCRE tipo vs Yamaha tipo).
   Candidato ya construido y admisible: YAM14 (SRM=0,945, SCPD=0,114) — falta contra-
   prueba experimental, no selección por potencia. Ver `01-barrido.md` §4.
2. **Una regla de salida de la zona de desplazamiento físicamente parametrizada.**
   La protección total actual es el límite Lj→∞; la ponderada por volumen de la auditoría
   es el límite Lj→0. Ninguna es «la» solución: el banco nuevo (`scavenging_bank.py`)
   muestra una familia continua según penetración del chorro Lj/H estimada desde
   geometría (ángulo/área de transfers, presión de entrega, altura disponible).
   Sin ese parámetro, el atrapado lleva un sesgo de −7…−10 % en Cartwright.
3. **Una ley de combustión traducible y escalable.**
   El 2T usa Wiebe prescrita con a=6,908 fijo normalizado (`Physics.cs:107`): ni siquiera
   puede reproducir el Vibe de Blair (a=5,25, m=1,25, Cburn=0,85) sin doble conteo.
   La vía `ConditionScaledWiebe` (Metghalchi–Keck) existe solo en la ruta termoquímica 4T
   (`ConditionedBurn.cs:32-42`) y **no** alimenta el 2T. Se necesita portar el escalado
   (o un entrainment turbulento tipo Ortenzi/Bozza) a la ruta 2T con validación de presión.
   Sensibilidad medida: CA50 ±2° → pmax ∓4,7 %; duración ±20 % → pmax ∓13 %; trabajo
   apenas ±1–2 % → la potencia casi no ve estos errores, la presión sí (banco 02).
4. **Coeficientes Cd con cobertura o política honesta de extrapolación.**
   El plateau Cda cubre 76–79 % de muestras en Cartwright D: ±10 % en Cd = −5,3/+4,1 %
   de potencia. Estimar Cd desde geometría (correlaciones k=A_t/A_p, radio de entrada,
   dirección) es posible como hipótesis etiquetada, nunca como valor medido (§4).
5. **Calor por zonas con T_media, no con T_mezcla.**
   Hohenberg evaluado con T de mezcla sobreestima el término de barrido ~70 % de un
   término de ≤2,3 J (~1,4 % de W). Hohenberg vs Annand difieren ×1,8 en Q de ciclo
   sobre la misma traza (41,2 vs 74,9 J): la incertidumbre de correlación domina sobre
   el reparto por zonas. Hay que elegir con datos de pared/flujo, no por costumbre.
6. **Indicadores armonizados (F2) antes de cualquier validación.**
   TE exportada 0,558 vs TE metered/análoga-O₂ 0,723 vs medido ≈0,68 (Cartwright D-SCRE):
   comparar contra el denominador equivocado fabrica validaciones falsas.
7. **Un protocolo de validación cruzada que prohíba ajustar y validar en el mismo motor**
   (`07-predictividad-validacion.md`). El banco de identificabilidad demuestra que
   potencia-sola no identifica: 11/240 puntos LHS caen en ±1 % de potencia base con
   pmax desviado >5 % (`resultados/iso_power.csv`). Sin observables adicionales
   (p(θ), T_esc, BSFC, DR), calibrar es decorar.

## 3. Qué NO es el problema
- Conservación y cierre de zonas: correctos e independientemente verificados.
- Convergencia temporal/espacial: cerrada (≤0,2 %).
- Gasodinámica 1D en bancos QUB-SP: favorable; sus límites aparecen en pulsos grandes,
  bifurcaciones y temperaturas altas, no en el tubo recto (`04-gas-dinamica-cd.md`).
- Fricción: las dos formulaciones (legado / Blair1996 105·S·N, `TwoStrokeConfiguration.cs:401`)
  difieren en ~7,8 J/ciclo en Cartwright; no explican el exceso de potencia ni su forma.

## 4. Arquitectura para motores nuevos (resumen; detalle en 06)
La estructura subconjunto/complemento de zonas (`ScavengingZones.CloseRates`) es la
pieza correcta: conserva especies/energía/trazador a presión común y se reutiliza por
cilindro en multi (`MultiTwoStrokeSimulator.cs:592`). Bloqueos reales, en orden:
(1) transfers 1D independientes incompatibles con Blair90 agregado (el donante `tagged`
asume cárter agregado) — rutear especies por conducto; (2) prohibición explícita de
Blair90 en multi (`MultiTwoStrokeConfiguration.cs:68`) a retirar tras (1) y prueba de
periodicidad por cilindro; (3) disco rotativo rígido con Cd escalar sí/no — sin bloqueos,
pero sin dinámica de disco flexible ni mapas; (4) láminas: modelo modal de primer modo
solo — sin segundo modo ni acoplamiento fluido-estructural distribuido. V2/V4 y
cámaras independientes son viables tras (1)–(2); **no se ha simulado el V4 de 500 cc**
(consigna) y no debe hacerse hasta cerrar P1–P4.

## 5. Incertidumbre honesta hoy (motor nuevo, sin calibrar)
| Fuente | Magnitud en potencia |
|---|---|
| Perfil de barrido prestado (SCRE↔YAM6) | 2,5–12 % |
| Regla de salida de desplazamiento | hasta ~7 % del atrapado |
| Plateau Cd (±10 %) | −5,3/+4,1 % |
| Fase/duración de combustión (±2°/±20 %) | ∓1–2 % (pero ∓5–13 % en pmax) |
| Correlación de calor (Hoh. vs Annand) | ~1–2 % directo, más vía densidad/ondas |
| **Total sin calibrar (motor desconocido)** | **±15–25 %; forma (rpm de pico) no fiable** |

## 6. Entregables
Informes por subsistema (01–07), biblioteca (`BIBLIOGRAFIA.md`, 28 entradas con DOI/
acceso honesto), catálogo experimental clasificado, matrices de modelos/limitaciones,
`PROPUESTAS.csv` (12 propuestas × 10 criterios), plan priorizado y 4 bancos reproducibles.
Prioridad de implementación: ver `PLAN-DESARROLLO.md`.
