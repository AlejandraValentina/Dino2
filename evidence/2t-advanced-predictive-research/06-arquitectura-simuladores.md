# 06 — Arquitectura futura y comparación con simuladores profesionales

## 1. Capacidad de la arquitectura actual (verificada en código)
| Capacidad | Estado | Evidencia |
|---|---|---|
| Barrido termodinámico generalizado (2 zonas, presión común) | Implementado (Blair90 agregado + jet–masa) | `ScavengingZones.cs`, `TwoStrokeScavenging.cs` |
| Combustión predictiva en 2T | **No**: Wiebe prescrita (a fijo) | `Physics.cs:107`, ruta 2T sin `ConditionScaledWiebe` |
| Transfers 1D independientes + Blair90 | **Bloqueado**: donante agregado | `TwoStrokeSimulator.cs:420-421` (tagged asume cárter) |
| Admisión disco rotativo | Área exacta, Cd escalar, sin mapas | `RotaryIntake.cs:10-15` |
| Láminas dinámicas | Modal 1er modo, contacto inelástico | `ReedDynamics.cs` |
| Multicilíndrico | Reutiliza `Evaluate`/`MergeScavengingZones` por cilindro; Blair90 prohibido en multi | `MultiTwoStrokeSimulator.cs:592`, `MultiTwoStrokeConfiguration.cs:68` |
| V2/V4, cigüeñales, escapes independientes | Viable tras transfers 1D + retirar rechazo; **no simulado** (consigna) | §4 informe general |
| Paramétrico/optimización | Estudios por barrido existentes; sin UQ integrada | `TwoStrokeStudy.cs` |

Limitación estructural principal: el estado jet es **subconjunto** del total
(especies fresco/residual + energía). Es conservativo y elegante, pero el complemento
(mezcla) sufre cancelación cuando desplazamiento→total (F9: mezcla mínima observada
26 mg; no disparado). Para transfers 1D hay que rutear especies del donante del
conducto por cara manteniendo la misma contabilidad — cambio localizado, no rediseño.

## 2. Simuladores profesionales (solo documentación pública)
| | EngMod2T | GT-SUITE | AVL BOOST | Ricardo WAVE |
|---|---|---|---|---|
| Método gases | GPB (Blair) + ductos | FV/MOC según versión | FV (implícito/explícito) | FV con elementos |
| Barrido 2T | Blair refinado, medido en rig propio | Multizona / perfil usuario | Perfect-mixing / perfect-displacement / **user-defined** SE(SR) con zonas disp/mezcla y tipos A/B | 2 zonas (nuevo/viejo) + modelos fully-mixed/cubic/user (Sher) |
| Combustión | Wiebe prescrita **o** entrainment turbulento 2 zonas | Wiebe / entrainment / CFD acoplado | Wiebe 1 y 2 zonas, Vibe tabla | Wiebe (con parámetros Sher b=5, c=3–3,2 sin datos) |
| Admisión | Reed (cilindro/cárter/Boyesen), disco, tambor, pistón, válvula | Genérica por válvula/área | Por área/Cd | Reed válvulas con modelo propio |
| Multicilindro | 1–8 cil., V/boxer/opposed/uniflow | Sí | Sí | Sí |

Fuentes públicas: docs de BOOST Theory (scavenging types A/B, SE(SR) de usuario),
documentación EngMod2T (vannik.co.za: GPB, Blair refinado, combustión dual),
Hooper & Al-Shemmeri 2017 (WAVE/WAE342: 2 zonas + Sher, Wiebe sin datos propios).
**No se atribuyen internos propietarios sin evidencia.** Lo públicamente comparable es:
todos los profesionales exponen SE(SR) de usuario o entrainment; ninguno elimina la
necesidad de medir el perfil del cilindro objetivo. EngMod2T es el más cercano a Dino
en espíritu (GPB/FV 1D + Blair), y aun así declara sus refinamientos como propios.

## 3. Qué le falta a Dino para paridad de investigación/diseño
1. Curva SE(SR) de usuario (ya existe la versión incremental B90; falta B96 integrado).
2. Entrainment o escalado MK en 2T (alternativa a Wiebe prescrita).
3. Transfers 1D con barrido por conducto.
4. Mapas Cd por puerto con política de casco (ya existe el contrato; faltan datos).
5. UQ/sensibilidad global integrada (`07` da el protocolo; el banco lo demuestra).
GT-Power/WAVE/BOOST no son «predictivos mágicos»: con perfil prestado hacen lo mismo
que Dino con SCRE — reproducir la analogía con mejor interfaz.
