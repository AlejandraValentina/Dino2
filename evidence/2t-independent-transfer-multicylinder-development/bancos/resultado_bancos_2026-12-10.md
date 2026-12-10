# Resultado de verificación 2T y regresiones

SDK .NET 10.0.100 ya instalado. Rama `research/2t-scavenging-physical-model`, base `ae5ffd7`.

| Verificación | Estado | Resultado |
|---|---|---|
| Blair termodinámico: compresión/expansión | PASS | masa/especies cerradas; energía ≤`9.24e-14 J` |
| Entrada simultánea, intercambio, bypass, retorno/reversa, nacimiento/agote zonal | PASS | masa ≤`5.43e-20 kg`, trazador ≤`6.58e-21 kg`; agotamiento energía `1.230076e-6 J` (`2.015196e-8` relativo) |
| Mecanismos SCRE/YAM6 | PASS | discrepancias de SE/TE ≤`9.99e-16`, presión ≤`1.02e-10 Pa` respecto a banco de referencia |
| Reversa antes de suministro fresco | PASS | masa relativa `2.28e-16`, energía `5.51e-17`, trazador `5.63e-17` |
| Cara individual y runners múltiples/permutados | PASS | paquete heterogéneo conserva cada especie, masa, entalpía y trazador; reverse conserva donante; salida idéntica al permutar runners |
| Multicilíndricos genéricos 2/3/4 | PASS | periodicidad, energía por cilindro/sistema y SR local |
| Perfiles personalizados/aislamiento | PASS | perfil individual por miembro; discrepancia mono/multi de referencia ≤`0.72 W`, `1.11e-8 kg` |
| Admisión y escape comunes, fases 120°, interacción | PASS | nodos comunes variables, balance global/local y SR de cada miembro |
| Persistencia y reinicio multicilíndrico | PASS | configuración y checkpoint round-trip; reanudación coincide con corrida continua |
| Malla 12/24/48 con paso fijo | PASS; espacial no convergido | potencia +8.52 %, masa fresca +5.63 %, presión pico +4.33 %, trapping +6.05 %; detalle en `analisis-convergencia.md` |
| Paso 0.65/0.325/0.1625° con malla fija | PASS | potencia −0.026 %, masa fresca −0.026 %, presión −0.015 % entre extremos |
| Importación CFD / perfiles predictivos 2T | PASS | `--2t-predictive-contracts` |
| Suite general, almacenamiento y campañas | PASS | `Dino2.Tests`: 43/43 grupos |
| Termoquímica reactiva | PASS | `Dino2.Reactive.Tests`: 17/17 grupos |
| Modelo 4T | PASS | `Dino2.FourStroke.Tests`: 25/25 grupos |
| Solución completa | PASS | `dotnet build Dino2.slnx --no-restore`: 0 advertencias, 0 errores |
| Sensibilidad X30 hipotética | PASS, sin validación experimental | 18 casos Senior/Junior, 8.500/11.500/13.500 RPM, 3 longitudes hipotéticas; CSV junto al script |

## Interpretación

La integración conserva balances y mantiene estado/perfiles por miembro, incluido el paso de reversa y el acoplamiento por presión común. En el banco numérico espacial domina la malla: las magnitudes aún varían apreciablemente por duplicación, por lo que no se declara convergencia espacial asintótica. La sensibilidad temporal en el caso probado sí es pequeña. Ninguno de estos resultados equivale a validar potencia experimental del X30; la geometría interna individual de los runners no está publicada en las fuentes consultadas. La prueba hipotética mide sensibilidad del modelo a longitudes inventariadas explícitamente como supuestos.

La guarda `BlairJetReach` con varias caras continúa activa porque no hay regla de acceso de chorro múltiple caracterizada. No se modificaron archivos CFD de Muse ni el modelo 4T.
