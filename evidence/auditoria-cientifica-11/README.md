# Etapa 11 — entrega parcial: AC-05 y AC-12

Base: a21c9bf (auditoría 10), rama feat/scientific-corrections-11.
SDK .NET 10.0.404. Sin cambios en ecuaciones, flujos ni parámetros del solver.

## AC-05 — PARTIAL
El dominio práctico de la correlación identificado por la auditoría se centraliza en ConditionedBurn.IsWithinPracticalRange: 350–700 K, 1–50 atm, phi 0.8–1.5 y dilución a phi=1. Los límites de admisión de las rutas termoquímicas y las guardas de residuo se conservan. Se marca extrapolación tanto en la condición de inicio de combustión como en los parámetros de normalización. La ley Wiebe prescrita no usa esta correlación.

La prueba dirigida --combustion-domain terminó con código 0. El banco independiente reproduce exactamente las seis duraciones de la auditoría anterior (incluyendo la corrida rechazada). Los dos casos de 325 K y 0.6 atm pasan de Accepted a Extrapolated. No se acredita validez de la correlación fuera del dominio, ni se amplía el dominio rico/diluido. La comparación CA10/50/90 con mediciones sigue pendiente.

## AC-12 — PARTIAL
Modo adicional bench-fixed del arnés de auditoría; bench conserva la definición original de sondas. Se interpola presión y velocidad entre centros vecinos a coordenadas físicas de 0.24, 0.34 y 0.065 m, sin cruzar la transición de área. Las 27 corridas aprobaron la ejecución y el balance relativo máximo fue 4.20e-15 en masa y 1.07e-14 en energía.

MUSCL / 192 celdas: R=-0.976275 (presión fija), +0.976437 (rígido), +0.000169385 (histórico), -0.478563 (expansión compacta). Con 1536 celdas, expansión R=-0.577424 frente a -0.60 del modelo de discontinuidad compacta ideal. La transición tiene longitud finita y el pulso tiene ancho finito; esta diferencia no es exclusivamente error de discretización. No se modificaron las ecuaciones de propagación ni la condición de contorno de producción. Persisten dispersión, disipación y necesidad de contraste en amplitud/fase.

## Reproducción
Desde la raíz, con SDK 10.0.404:
```powershell
dotnet run --project tests/Dino2.Reactive.Tests -c Release -- --combustion-domain
dotnet run --project tools/ScientificAudit/Audit.csproj -c Release -- bench-fixed evidence/auditoria-cientifica-11
```
Los CSV y checks.txt contienen la evidencia de esta ejecución. El directorio de auditoría 10 se conserva. La regresión integral y la publicación de Desktop no forman parte de esta entrega parcial.

## Estado
AC-05, AC-12: PARTIAL.
AC-01, AC-02, AC-03, AC-04, AC-06, AC-07, AC-08, AC-09, AC-10, AC-11: OPEN.
4T y 2T: NOT VALIDATED. No hay nueva campaña experimental de motor completo.
