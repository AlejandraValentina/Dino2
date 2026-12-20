# SCI-03 · Revisión de acceso TCC-III y alternativas

Rol: investigador. Fecha: 2026-12-20. Tarea `SCI-03` (stream `science`, depende de `SCI-01`).
Alcance: registrar el bloqueo de acceso al repositorio Deep Blue (HTTP 403) para el conjunto fired de TCC-III, evaluar alternativas de fuentes públicas con referencias locales y decidir si la tarea se bloquea por falta de datos. No se edita producto, no se ejecuta el solver y no se declara validación experimental de ningún caso. No se asigna iso-octano a mediciones de metano/propano.

Corrección de trazabilidad (fase de implementación SCI-03, 2026-12-20): se separan el 403 fired, el 404 motored y la incompatibilidad de combustible (§1.1, §3), y se aclara que Deep Blue y el sitio Michigan son vías de acceso al mismo banco TCC-III y que ICengines motored no sustituye un conjunto fired (§2). Hallazgos y decisión final no cambian.

## 0. Estado verificado del entorno de esta sesión

- Rama de trabajo: `autonomous/work/sci-03`; árbol limpio (`git status --short` sin entradas, código 0).
- Buzón `docs/autonomy/consultations/answers/`: 16 respuestas disponibles (glob + lectura del directorio). Ninguna es una consulta de esta tarea; dos son relevantes como antecedente de licencia de TCC-III: `Q-DEL-01-LIC-01-7d41c9a3e8.md` (ICengines/TCC-III) y `Q-DEL-01-LIC-02-9f3c2a71b4.md`.
- No se escribió request nuevo: las dudas de esta tarea se resuelven con evidencia local (documentos del repositorio y respuestas de licencia ya emitidas). La re-verificación en red del 403 no es posible ni necesaria en esta fase: los comandos permitidos se limitan a Git de lectura y dotnet, y el bloqueo ya está registrado en fases anteriores.
- Fase previa interrumpida: `.git/dino2-autonomy/SCI-03-research-phase-memory.json` registra solo lecturas/búsquedas (sin pruebas ni informe). Esta sesión retoma desde ahí sin repetir suites: la tarea es documental y no requiere build.

## 1. Registro del estado TCC-III

### 1.1 Conjunto fired (bloqueado)

- Fuente anunciada: TCC-III, University of Michigan (Volker Sick), con DOI del depósito «fired full view» [10.7302/Z2H41PCD](https://doi.org/10.7302/Z2H41PCD) y sitio del equipo `https://volker-sick.engin.umich.edu/home/downloads`. Se anuncian geometría, presión, imágenes y condiciones; combustibles metano y propano (`docs/validacion-experimental.md` línea 9).
- Acceso fired: Deep Blue respondió **HTTP 403/Cloudflare** desde este entorno; no se descargaron trazas (`docs/validacion-experimental.md` línea 9; `docs/etapa16-calibracion.md` línea 28; `docs/informe-4t.md` línea 116). Hecho separado, no causa del bloqueo fired: el registro DOI del depósito «Motored Full View» respondió **404** durante la consulta (`evidence/experimental-validation-13/tcc-iii/fuente.md` línea 3); ese 404 afecta solo al conjunto motored y se registra como dato de procedencia.
- Combustible: metano/propano está **fuera del modelo iso-octano** implementado; el protocolo prohíbe asignar iso-octano a esas mediciones (`docs/validacion-experimental.md` línea 9). La incertidumbre registrada exige, para un futuro caso fired, «planificar otra campaña, propano o metano según ensayo y coeficientes/condiciones propios» (`evidence/experimental-validation-13/incertidumbre.csv` línea 14).
- Veredicto vigente: `TCC-III fired` aparece como bloqueo en `docs/autonomy/reports/SCI-01-research.md` línea 160 y como banco de calidad D en `evidence/experimental-validation-13/calidad.csv` línea 19 (`BENCH-4T-005, TCCIII-Fired, D`).

### 1.2 Conjunto motored (existe en el repositorio, solo diagnóstico)

- Datos de arrastre motored ya incorporados: presión de cámara de 1440 muestras (0–719,5°, paso 0,5°) procedente del ejemplo 4T del repositorio OpenFOAM ICengines, commit `8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1`, con huella SHA-256 fijada en código (`src/Dino2.Storage/ExperimentalValidation.cs` líneas 34–43; `evidence/experimental-validation-13/tcc-iii/fuente.md`). Geometría y condiciones de la tabla A1/A2 de Schiffmann et al., DOI [10.2516/ogst/2015028](https://doi.org/10.2516/ogst/2015028); diámetros de válvula 30 mm, DOI [10.2516/ogst/2017036](https://doi.org/10.2516/ogst/2017036).
- Condición: 800 rpm, depósitos 95,0/101,5 kPa, sin liberación de calor, fricción cero; pico observado 18,2665 bar a 358,5° concuerda con la primera condición de la tabla A2 de Schiffmann et al. (18,10 bar, 358,6°) pero no se recuperó clave de sesión que vincule el archivo a esa tabla (`fuente.md` líneas 3, 13–24).
- Veredicto: **NOT VALIDATED** para el motor completo; contraste de arrastre exploratorio con discrepancia reproducible en el pico (`fuente.md` línea 25; `capacidad.csv` filas 9–10: «sobreestima pico; calibración indecidible por temperatura, gas atrapado y geometría de frontera» y «depósitos ideales; recuperar presión de puerto y caudal de la misma sesión»). Calidad: `BENCH-4T-004, TCCIII-Motored, B` (`calidad.csv` línea 18).
- Implementación: la pestaña Validación de Desktop compara la presión de arrastre TCC-III (`docs/biblioteca-validacion.md` línea 17) mediante `ExperimentalValidation.CompareTcc`, con escenarios adiabático, pared exterior 310,05 K y Cd 0,60/0,80 como sensibilidad sin probabilidad (`ExperimentalValidation.cs` líneas 100–109; `incertidumbre.csv` línea 6).

### 1.3 Incertidumbre registrada del caso motored (conservada)

- Muestreo 0,5°; desviaciones intertanda de pico hasta 3,4 kPa y fase hasta 0,2° (tabla A2 a 800 rpm); σ de pico intraensayo 16 kPa; caudal publicado 3,50 g/s con σ 0,02 g/s (`incertidumbre.csv` líneas 2–4).
- Área-tiempo y cámara: dimensiones tabuladas sin medición de contorno completa ni tolerancias de geometría; Cd y frontera térmica solo como escenarios sin probabilidad; depósitos y mezcla homogénea con discrepancia no atribuida (`incertidumbre.csv` líneas 5–8).

## 2. Alternativas evaluadas (solo fuentes documentadas en el repositorio)

| Alternativa | Referencia local | Qué aporta | Aptitud para Dino2 | Decisión |
|---|---|---|---|---|
| ICengines/OpenFOAM, ejemplo TCC-III motored (commit `8bba57f…`) | `evidence/experimental-validation-13/tcc-iii/fuente.md`; `THIRD-PARTY-NOTICES.md` §3 | Presión de arrastre experimental (1440 muestras) y geometría de tutorial | Conjunto motored; no sustituye un conjunto fired. Ya incorporado como contraste diagnóstico; licencia de los archivos **NO VERIFICADA** para redistribución comercial (`Q-DEL-01-LIC-01` línea 17) | Continuar solo como diagnóstico interno; no redistribuir en el artefacto comercial hasta probar licencia |
| Deep Blue fired full view | DOI 10.7302/Z2H41PCD (`docs/validacion-experimental.md` línea 9) | Geometría, presión, imágenes; metano/propano | HTTP 403; combustible fuera del modelo iso-octano. Vía de acceso al mismo banco TCC-III; no es una alternativa independiente del sitio Michigan | **Bloqueado** (causa doble: acceso y dominio de combustible) |
| Sitio del equipo Michigan (`volker-sick.engin.umich.edu/home/downloads`) | `docs/etapa16-calibracion.md` línea 28 | Anuncia depósitos motored/fired con geometría, PIV e imagen de llama | Segunda vía de acceso al mismo banco TCC-III; no es una fuente independiente. Descarga bloqueada (403/Cloudflare); PIV 2D no es observable de la ruta 0D/1D calibrable | Bloqueado en esta ejecución; sin importación de derivados |
| ETRF surrogate gasoline (Zenodo 21408734) | `docs/validacion-experimental.md` línea 10 | Canales agregados RPM/lambda/CA50/IMEP de mezclas de carburantes | Sin traza p–θ, geometría ni alzadas/Cd; calibración ECU ≠ calibración Dino2 | Insuficiente |
| Cruccolini (Mendeley 6tjbcd9csy) | `docs/validacion-experimental.md` línea 11 | Presión de 101 combustiones CH₄/aire λ=1,4 con corona | Combustible/mezcla y corona fuera del modelo implementado | Candidato de otro dominio, no validación |
| Yang et al. (Mendeley vp596b2kdn) | `docs/validacion-experimental.md` línea 12 | Presión, desempeño y emisiones dual metanol/gas natural | Requiere termodinámica de esos combustibles | Candidato de otro dominio, no validación |
| Darmstadt (Data in Brief, PMC9189782) | `docs/validacion-experimental.md` línea 13 | Geometría, válvulas y presiones tabuladas | La tabla 2 es dato **simulado** de contorno, no medición independiente | No presentable como medición |
| ROTAX 912 S (MDPI Energies 18(13)3440) | `docs/informe-4t.md` línea 116 | Datos experimentales de otro motor/modelo | Motor distinto; no se transfieren cifras ni se ajustan parámetros sin sus condiciones | No usado |

Ninguna alternativa entrega, con derechos verificados, un conjunto fired reproducible con geometría, condiciones, incertidumbre y reserva fuera del ajuste para el modelo iso-octano de Dino2 (criterio mínimo de `docs/validacion-experimental.md` §«Datos mínimos de un caso elegible»).

## 3. Decisión

- **TCC-III fired: BLOQUEADA con causa.** Causas del bloqueo fired, separadas: (1) acceso HTTP 403/Cloudflare al conjunto fired en Deep Blue, documentado en tres documentos del repositorio; (2) combustible metano/propano fuera del dominio iso-octano implementado, con prohibición de sustitución; (3) ninguna alternativa pública con derechos verificados y observables suficientes que entregue un conjunto fired reproducible. El 404 del registro DOI del depósito motored **no es causa del bloqueo fired**: es un hecho de procedencia del conjunto motored (§1.1) y no altera la decisión. El bloqueo es de la validación experimental fired, no de la tarea completa.
- **TCC-III motored: CONTINUAR como diagnóstico.** El contraste de arrastre ya está implementado y su veredicto `NOT VALIDATED` se conserva; sirve para bombeo/pseudoaire y sensibilidad de Cd/fricción térmica, no para validar combustión ni potencia.
- No se declara validación experimental de ningún caso; no se calibra a un único resultado; no se asigna iso-octano a mediciones de metano/propano.
- Huecos que alimentan SCI-05 (datos faltantes, no hipótesis): presión de puerto y caudal de la misma sesión (`capacidad.csv` fila 10), medición de contorno completa y tolerancias de geometría (`incertidumbre.csv` línea 5), y campaña propia con combustible declarado y coeficientes/condiciones propios (`incertidumbre.csv` línea 14).

## 4. Limitaciones de esta fase

- El 403/404 no se re-verifica en esta sesión: los comandos permitidos excluyen red y el bloqueo está documentado por fases anteriores; se registra como estado vigente, no como medición nueva.
- La licencia de los datos ICengines sigue NO VERIFICADA (`THIRD-PARTY-NOTICES.md` §4; `Q-DEL-01-LIC-01`): usarlos solo como evidencia interna de validación, separados del paquete comercial.
- No se ejecutaron build ni suites: tarea documental; la verificación numérica citada proviene de evidencia ya registrada (`INVENTARIO.md`, `evidence/dino2-1.7-entrainment/REGRESION.md`).

## 5. Referencias (localizadores en el árbol de trabajo)

- `docs/validacion-experimental.md` (líneas 9–14: TCC-III, ETRF, Cruccolini, Yang, Darmstadt, Metghalchi–Keck).
- `docs/etapa16-calibracion.md` línea 28 (descarga bloqueada 403/Cloudflare; PIV no observable 0D/1D).
- `docs/informe-4t.md` línea 116 (TCC-III identificada, sin descarga; ROTAX 912 S).
- `evidence/experimental-validation-13/tcc-iii/fuente.md` (procedencia ICengines, DOI 10.2516/ogst/2015028 y 10.2516/ogst/2017036, huellas SHA-256, veredicto).
- `evidence/experimental-validation-13/capacidad.csv` filas 9–10; `calidad.csv` filas 18–19; `incertidumbre.csv` líneas 2–8 y 14.
- `src/Dino2.Storage/ExperimentalValidation.cs` (caso `tcc-iii`, verificación de huella y escenarios de sensibilidad).
- `docs/autonomy/reports/SCI-01-research.md` líneas 106, 160, 169; `docs/autonomy/reports/INVENTARIO.md` líneas 34, 45; `THIRD-PARTY-NOTICES.md` §3–4; `docs/biblioteca-validacion.md` línea 17.
- Consultas previas: `docs/autonomy/consultations/answers/Q-DEL-01-LIC-01-7d41c9a3e8.md` y `Q-DEL-01-LIC-02-9f3c2a71b4.md`.
- DOI externos citados (como referencias bibliográficas, sin descarga en esta fase): 10.7302/Z2H41PCD (fired full view), 10.2516/ogst/2015028 (Schiffmann et al., tablas A1/A2), 10.2516/ogst/2017036 (válvulas 30 mm), 10.3390/en16134947 (X30).

## 6. Declaraciones de cierre

- Criterio 1 (registro del estado): §1 registra acceso bloqueado (403 fired, 404 DOI motored), motored disponible como diagnóstico y combustible fuera del modelo.
- Criterio 2 (alternativas y decisión): §2 contrasta ocho alternativas con referencias locales; §3 decide bloquear la validación fired con causa y continuar el motored como diagnóstico.
- Criterio 3 (sin inventar fuentes ni datos): todas las referencias provienen del árbol de trabajo o de DOI ya citados por el repositorio; no se añade ninguna fuente nueva ni dato medido.
- La validación experimental de Dino2 sigue `NOT VALIDATED` para TCC-III y para todo motor (`docs/validacion-experimental.md` línea 3; `SCI-01-research.md` §11).