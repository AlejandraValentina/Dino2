# Configuración numérica de producción (desde la etapa 1, sin reabrirla)

Fuente única: `evidence/final-stage-01-numerical-closure/` — dictamen
**APTO CONDICIONADO**, caso sintético SCRE 4000 rpm, runners 60/40 %,
`MaximumStepDeg=0,65°`, Courant 0,44, integrador Heun, periodicidad 5e-5.

| Nivel (celdas/runner) | Admisión / Expansión | Potencia | Masa atrapada | Presión pico | Tiempo/punto |
|---:|---:|---:|---:|---:|---:|
| 12 | 12 / 32 | 2.648 W | 57,57 mg | 41,89 bar | ~34 s |
| 24 | 24 / 64 | 2.756 W | 59,09 mg | 42,77 bar | ~111 s |
| 48 | 48 / 128 | 2.874 W | 60,81 mg | 43,71 bar | ~418 s |
| 96 | 96 / 256 (tope) | 2.938 W | 61,74 mg | 44,17 bar | ~1.885 s |

Incrementos: 48→96 = potencia +2,23 %, masa +1,53 %, pico +1,04 % (potencia no
alcanza el criterio <2 %; sin orden asintótico formal). A malla fija, reducir el
paso temporal mueve la potencia <0,03 %; la sensibilidad dominante es espacial
(resolución de runners y su acoplamiento por cara: refinar solo transfers a 48
reproduce +8,70 % de potencia; admisión/escape solos, −0,75 %). No se ejecutó 192.

## Presets adoptados

- **Exploración rápida:** 12/runner (admisión 12, expansión 32), paso 0,65°,
  Courant 0,44, Heun. Solo tendencias relativas dentro de una misma familia de
  configuraciones; error frente a 96 en el caso de referencia ≈ −10 % en
  potencia. Nunca para valores publicados.
- **Simulación habitual (producción):** 24/runner (24 / 64), paso 0,65°,
  Courant 0,44, Heun, periodicidad 5e-5. ~111 s/punto en el caso de referencia
  (escala con ciclos, régimen y n.º de cilindros). Todo barrido de producción
  usa esta malla y verifica un subconjunto (≥3 regímenes) a 48.
- **Verificación de precisión:** 48/runner (48 / 128) en el subconjunto; se
  reporta Δ(48−24). Si Δpotencia >5 % entre 24 y 48, el punto se marca
  «no resuelto espacialmente» y no se publica sin la salvedad.
- **96:** solo contraste puntual de un caso ya congelado; prohibido como malla
  de barrido paramétrico (≈31 min/punto y ∝ n.º de puntos/cilindros).

Mantener `MaximumStepDeg` y Courant al cambiar de malla (refinar malla con
Courant constante refina también el paso efectivo vía CFL; declararlo).
El integrador RK4 queda como experimento; Heun es el de referencia de la
etapa 1. La auditoría numérica optativa (paso aceptado, CFL por conducto,
rechazos, proyecciones zonales) cuesta ~1,5 % y se enciende en las corridas
de verificación.

Reporte mínimo por corrida: celdas por conducto (no solo «12»), paso máximo,
Courant, integrador, ciclos, error de periodicidad, tiempos y nivel de la
escala 12/24/48 usado. La malla 48→96 no convergida es una limitación
declarada (APTO CONDICIONADO), no un detalle a ocultar subiendo la malla.
