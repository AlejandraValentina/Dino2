# Dictamen final — Dino2 1.3 (ramas `research/dino2-1.3-priority-limitations`)

Base: `main` en `eea464d` (Dino2 1.2 consolidado). `main`, las etiquetas
v1.0/v1.1/v1.2, los portables anteriores y el proyecto V4 (directorio externo
y rama `design/v4-500-2t`) quedan intactos. Sin push.

## Veredicto por limitación (justificado en los documentos citados)

| ID | Estado | Clave |
|---|---|---|
| L01 | **NO RESUELTA** | Sin datos nuevos por subsistema; la capacidad predictiva absoluta sigue no validada (0 VALIDATED de la etapa 3 se conserva). Cifras de la auditoría corregidas (VALIDACION-COMPARATIVA). |
| L02 | **MODELO EXPERIMENTAL IMPLEMENTADO** | Curva geométrica generada y contrastada en el banco; su realización protegida colapsa el paso en el solver (registrado, no oculto). |
| L03 | **RESUELTA PARCIALMENTE** | Biblioteca con dominios trazables y rechazo fuera del casco; 0 % fuera de dominio en el caso de referencia. Mapas medidos nuevos: no (sin banco de flujo). |
| L04 | **MODELO EXPERIMENTAL IMPLEMENTADO** | Indicador Livengood–Wu/Douaud–Eyzat con ON declarado e incertidumbre explícita. No declara segura ninguna CR/avance. |
| L05 | **MODELO EXPERIMENTAL IMPLEMENTADO** | Entrainment cuasidemensional acoplado; sin calibración con p(θ) predice peor que Wiebe/MK en el caso de referencia — no predeterminado. |
| L06 | **RESUELTA PARCIALMENTE** | Dominio de la malla identificado (escape) y cuantificado; presets conservados con sesgo conocido. |
| L07 | **RESUELTA PARCIALMENTE** | Auxiliares/boost/powervalve representados y verificados numéricamente (conservación ~1e-12, regresión 1.2 intacta); sin contraste experimental de esas geometrías. |
| L08 | NO RESUELTA | Sin cambios (sin lift medido). |
| L09 | **MODELO EXPERIMENTAL IMPLEMENTADO** | JetReach multicara operativo en el solver; no sustituye la caracterización SEv(SR) por cilindro. |
| L10 | **RESUELTA PARCIALMENTE** | Editores gráficos 1.3 sin JSON (verificados por humo UI); la importación de mapas Cd sigue en CLI. |
| L11 | **RESUELTA** | Contorno variable punto a punto en ambos lienzos. |
| L12 | RESUELTA | (desde 1.2; `verify.ps1` verde). |
| L13/L14 | NO RESUELTA | Fuera de alcance declarado (CAD/optimizador; co-simulación/tiempo real). |
| L15 | **RESUELTA PARCIALMENTE** | Arquitecturas V/bóxer/en línea con fuerzas/momentos verificados contra el cálculo independiente del V4 y normalización corregida (√2 y 2,000×, no 0,71×/1,00×). No es cálculo estructural. |
| L16 | **RESUELTA PARCIALMENTE** | Periódico a 12000/13500 rpm en el caso; 15000 rpm rechazado por dominio declarado. |

## Qué se implementó (con fundamento, en código)

- **Lumbreras avanzadas**: escapes auxiliares con conducto 1D propio o
  descarga directa a un colector bien mezclado antes de la cámara; boost
  ports independientes; powervalve con ley por régimen, posiciones
  intermedias/fijas y modos RoofShift/HeightScale (también sobre auxiliares).
  Cada ventana con geometría, área efectiva, Cd/mapas y conducto propios;
  conservación de masa/especies/energía/trazador verificada, y los casos
  1.2 reproducen bit a bit sus resultados (2067,52102 W de referencia).
- **Arquitecturas multicilíndricas**: cinemática exacta, fases/encendidos/
  orden, par instantáneo por cilindro (inercia + gas declarado), fuerzas
  primaria/secundaria/cuarta y momentos; selector Desktop y fases derivadas
  para el solver gaseoso cuando son representables.
- **Barrido**: JetReach multicara por runner + curva SEv(SR) geométrica
  experimental (sin coeficientes nuevos). SCRE sigue predeterminado.
- **Cd**: biblioteca trazable con dominios y rechazo fuera del casco.
- **Combustión**: entrainment cuasidemensional experimental (no
  predeterminado) contrastado por CA10/50/90 — resultado negativo honesto.
- **Detonación**: indicador Livengood–Wu/Douaud–Eyzat experimental.
- **Numérica**: diagnóstico de malla/periodicidad con hipótesis (sin tocar
  las ecuaciones; coste de 96 celdas de escape ≈ 7× el de 24, innecesario
  refinar admisión).
- **Desktop**: pestaña «Escape avanzado 1.3», selector de arquitectura,
  contorno variable punto a punto (L11) y persistencia completa de las
  geometrías nuevas en el proyecto (compatibilidad histórica intacta).

## Qué no se afirma

- Ninguna potencia/presión absoluta nueva queda validada experimentalmente.
- El indicador de knock no declara segura ninguna CR ni avance con
  gasolina de 95 RON.
- La mecánica V/bóxer no es cálculo estructural, fatiga ni certificación.
- No se forzaron los 180 CV del V4 ni se ajustó parámetro alguno a una
  cifra de banco: los casos de caracterización y de evaluación se
  mantuvieron separados y las variantes fallidas se registran como tales.

## Distribución

Portable Dino2 1.3 generado con `scripts/publish-dino2-1.3.ps1`:
`artifacts/dino2-1.3/distribucion/Dino2-1.3-win-x64.zip`, 68 521 018 bytes,
436 archivos, SHA-256 `B05A332AA395ED725CACD20D77BF381D76983292B1F7695103CCBC51C56F1F42`
(registrado también en `portable.sha256.txt` de esta evidencia). Verificado:
integridad interna 0 discrepancias, arranque fuera del repositorio y
ejemplos 1.3 incluidos. Regresión integral (`scripts/verify.ps1`) verde.
