# SCI-02 · Informe de implementación

Rol: implementador (fase documental). Fecha: 2026-12-20. Tarea `SCI-02` (stream `science`, depende de `SCI-01`).
Alcance: revisión de la evidencia X30 Senior/Junior (geometrías Fig. 9, potencia de banco Fig. 10) — sesgo, huecos y por qué el contraste Fig. 10 no es independiente; hipótesis alternativas y datos faltantes sin calibrar arbitrariamente. **Esta fase no edita producto, no ejecuta el solver y no declara validación experimental.**

## 0. Veredicto

- **`NOT VALIDATED`** se conserva para X30 Senior/Junior y para el contraste Fig. 10 (diagnóstico de modelo, no validación). Las causas quedan documentadas en `SCI-02-research.md` §2–§4 y fueron re-verificadas contra la evidencia local en esta fase.
- No se declara validación experimental de ningún caso X30 ni de Dino2. No se calibró nada arbitrariamente a un único resultado.

## 1. Archivos modificados

| Archivo | Cambio |
|---|---|
| `docs/autonomy/reports/SCI-02-research.md` | Dos correcciones acotadas (ver §4): cita inexistente en la línea de la campaña etapa 3 y HEAD desactualizado en §0. Ningún hallazgo científico, métrica ni veredicto cambió. |
| `docs/autonomy/reports/SCI-02-implementation.md` | Este informe (creado). |

No se tocó ningún otro archivo: sin cambios en `src`, `tests`, ejemplos, ecuaciones, controles, scripts del orquestador, `AGENTS.md` ni el contrato. No hubo push ni operaciones de escritura en git (las ramas las administra el orquestador).

## 2. Comandos ejecutados (solo lectura) y resultados

| Comando | Resultado |
|---|---|
| `git status --short` | Sin salida (árbol limpio al inicio de la fase) |
| `git log -1 --format="%H %s"` | `069d3703ec0a820f03e2c9cf867fbf493ebf5ffc` «autonomy SCI-02: research» |
| `git branch --show-current` | `autonomous/work/sci-02` |
| `git show --stat --format="%H %s" 069d3703…` | El commit añade solo `docs/autonomy/reports/SCI-02-research.md` (106 líneas) |
| `Get-ChildItem .git\dino2-autonomy` | `SCI-02-implement-phase-memory.json` presente; `tests: []`; solo entradas de read/grep/glob |

No se ejecutaron build, suites de pruebas ni `analizar.py`: tarea documental; la evidencia archivada conserva hashes en `x30-root-cause/fuentes.sha256`. No se usaron pipes, redirecciones ni variables de shell; la lectura de `.git/dino2-autonomy` se hizo con `Get-ChildItem` simple tras el rechazo previo de un comando con pipe.

## 3. Verificación de las afirmaciones del informe de investigación

Cada afirmación de `SCI-02-research.md` fue contrastada contra la fuente citada en esta fase (read/glob/grep):

| Afirmación (§ del informe) | Fuente verificada | Estado |
|---|---|---|
| Métricas RMSE/sesgo y picos (§4): referencia 7,062/−6,505 kW y 11 000 rpm; transfer_1d 4,580/−3,782 kW, pico simulado 12 500 rpm; jet 3,906/−1,304 kW, pico 13 500 rpm; banco 11 500 rpm; 21,345 kW | `x30-root-cause/metrics.json` (4,5798/−3,7815; 3,9063/−1,3039; picos 12 500/13 500) y `x30-root-cause/INFORME.md` (tabla de contraste, fila de referencia y fila de banco) | Confirmado |
| Errores Senior −1,44…−10,12 kW; Junior −1,86…−8,65 kW; 4 puntos ≥14 000 rpm `OutsideDomain` con residual 0,30057–0,32401 frente a guarda 0,30 (§4) | `x30-comparacion.csv` (líneas 2–20 Senior; 21–39 Junior; filas OutsideDomain 36–39 y 55–58) | Confirmado |
| Resta Senior−Junior: banco +5,89 kW a 12 000 rpm; simulación +5,59 kW a 11 500 rpm y cambio de signo hasta −1,76 kW a 13 000 rpm (§4) | `x30-comparacion.csv` filas 40–58 | Confirmado |
| Sensibilidades de fricción/acceso: acceso 0,5 a 13 500 rpm → 27,228→12,373 kW y 133,639→74,880 mg; Blair mejora 11 500 (−5,400) y empeora 12 500 (+3,060), 13 500 (+12,952) y Junior (−5,278); FMEP = 105 × carrera[m] × RPM (§4, §6 H3/H4) | `evidence/x30-friction-scavenging/INFORME.md` (líneas 9, 19–24, 32) | Confirmado |
| Particiones 45/45/40 mm y fracciones 0,343/0,343/0,314 son estimaciones; trazas simuladas sin curva angular experimental; prueba discriminante propuesta (§1, §5, §7) | `x30-root-cause/INFORME.md` (líneas 34, 38, 41, 48) | Confirmado |
| Huecos de datos y categorías C/D (§1, §5): filas 6, 15, 16, 18, 20 de `capacidad.csv`; fila 18 «exceso de sensibilidad en 7000–10000 rpm; sin reserva independiente» | `capacidad.csv` (líneas 6, 15, 16, 18, 20; todas `NOT VALIDATED`) | Confirmado |
| Incertidumbre: ±0,2 kW lectura, ±0,4 kW resta, derivados correlacionados; filas 9–13 X30 (§8) | `incertidumbre.csv` (líneas 9–13) | Confirmado |
| Inventario: BENCH-2T-002/003 categoría C; «Parámetros del modelo ajeno no se transfieren como medidas»; Junior «falta presión, caudal y metrología» (§1) | `calidad.csv` líneas 3–4; `inventario.csv` líneas 3–4 | Confirmado |
| Refinamiento zonal ~0,55 % a 11 500 rpm y malla 64 −1,24 % (§4) | `docs/investigacion/10-numerica.md` línea 6 (escrito «~.55% a11500») y `docs/investigacion/trazabilidad.csv` V08; citado por SCI-01 §5 (línea 123) | Confirmado |
| Fuente OB23 = Ortenzi y Bossaglia, Energies 16(13), 4947, 2023 (§0) | `docs/investigacion/fuentes.md` línea 4 | Confirmado |
| Geometrías Fig. 9 reconstruidas existen (§1) | `evidence/real-engines/configurations/X30-Senior-trazado-fig9.json` y `X30-Junior-trazado-fig9.json` | Confirmado |
| Bloqueo 403 de TCC-III (§9) | `SCI-01-research.md` líneas 106, 160, 169; `INVENTARIO.md` líneas 34, 45 | Confirmado |
| Regla de clasificación (contraste con la curva que motivó la selección es diagnóstico) (§2, §3) | `SCI-01-research.md` §1 línea 22; `x30-root-cause/INFORME.md` línea 7; `docs/validacion-experimental.md` (existe) | Confirmado |
| Campaña etapa 3 `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED` (§2) | `README.md` raíz línea 3; `evidence/dino2-1.3-final-consolidation/INFORME-GENERAL.md` línea 31 | Confirmado, con corrección de cita (ver §4) |

## 4. Correcciones aplicadas al informe de investigación

Ambas correcciones son acotadas, no debilitan pruebas previas y no declaran validación; siguen el precedente de corrección fechada usado por SCI-01 §0.

1. **Cita inexistente (línea de la campaña etapa 3, §2):** el texto citaba `evidence/experimental-validation-13/README.md`, que no existe (glob del directorio sin ese archivo; grep sin coincidencias en ese directorio). La cifra `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED` está respaldada por el `README.md` raíz (línea 3) y por `evidence/dino2-1.3-final-consolidation/INFORME-GENERAL.md` (línea 31), y SCI-01 §1 cita el README raíz. Se corrigió la cita y se añadió nota fechada.
2. **HEAD desactualizado (§0):** §0 declaraba HEAD `e21ec6b`, correcto al escribir la fase de investigación; el HEAD vigente es `069d3703` («autonomy SCI-02: research»), commit que solo añade `SCI-02-research.md` (verificado con `git show --stat`). Se añadió nota fechada con el HEAD vigente, sin alterar el texto histórico.

## 5. Observaciones y dudas resueltas

- **Falsa alarma del refinamiento:** una búsqueda inicial de `0,55` en `docs/investigacion` no encontró coincidencias, lo que sugería que la cifra ~0,55 % no tenía fuente. La revisión completa mostró que `10-numerica.md` línea 6 la escribe como «~.55% a11500» (sin coma), y SCI-01 §5 la cita. La afirmación está confirmada; no se requirió corrección.
- **Registro de fase:** `SCI-02-implement-phase-memory.json` solo contiene entradas de read/grep/glob (`tests: []`), coherente con una fase documental; no se repitió trabajo completado en fases previas.
- **Consultas y permisos:** `docs/autonomy/consultations/**` sigue vacío (glob sin archivos); ninguna duda técnica quedó sin resolver con evidencia local, por lo que no se escribió request ni request de permiso en esta fase.

## 6. Limitaciones de esta fase

- Tarea documental: no se reejecutaron build, pruebas ni `analizar.py`; las métricas citadas provienen de evidencia archivada con hashes (`x30-root-cause/fuentes.sha256`) y no se recalculan aquí.
- El veredicto `NOT VALIDATED` se conserva por diseño: ninguna mejora de RMSE frente a la Fig. 10 es evidencia de validación (contraste in-sample, fuente única, derivados correlacionados; `SCI-02-research.md` §3).
- La prueba discriminante de `SCI-02-research.md` §7 (sesión independiente con geometría del escape medida, presión angular pulsante e indicador de atrapamiento, con protocolo y predicciones congeladas antes de abrirla) sigue pendiente; es requisito para SCI-05 y no sustituye a las suites del verificador.
- Las hipótesis H1–H6 quedan como sensibilidad documentada con sus observables discriminantes; ninguna se eligió para igualar la curva y no se implementó ningún modelo alternativo con coeficientes supuestos.
- No hubo push, ni escritura en git, ni cambios de controles; el árbol queda con las dos modificaciones documentadas en §1 para que el orquestador gestione la rama.

## 7. Cierre

- Archivos modificados: `docs/autonomy/reports/SCI-02-research.md` (2 correcciones acotadas, §4) y `docs/autonomy/reports/SCI-02-implementation.md` (este informe).
- Comandos: solo lectura de git y listado simple de `.git/dino2-autonomy` (§2); sin build, sin pruebas, sin solver.
- **Veredicto: `NOT VALIDATED`** (conservado). No se declara validación experimental de ningún caso X30 ni de Dino2.