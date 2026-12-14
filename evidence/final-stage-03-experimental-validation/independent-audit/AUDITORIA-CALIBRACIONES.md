# Auditoría de calibraciones y correcciones

Regla: máximo dos rondas de corrección en la etapa 3. Ninguna modificación se
aprueba si su único fundamento es aproximar la potencia calculada a la
experimental. **Estado a esta auditoría: la campaña no se ha ejecutado
(`campaign_started=false`) y no hay ninguna propuesta de corrección de etapa 3.**
Lo auditable hoy es la ronda 0: la implementación de la consolidación de la
etapa 2 (`59d5e26` + `60e8c4e`), anterior a toda comparación de la campaña.

## Ronda 0 — cambios de consolidación de la etapa 2 (Codex)

| Cambio | Justificación física | Observable | Identificabilidad | ¿Ajustado a potencia? | Veredicto |
|---|---|---|---|---|---|
| Plantilla nueva: SCRE + extracción protegida (`MotorcycleTemplate`, `TwoStrokeConfiguration.cs`) | Estructura de zonas Blair 1990; prior genérico declarado con aviso en CLI | Ninguno (elección de prior) | N/A: no es un parámetro ajustado | **No**: ningún coeficiente se calculó contra un banco | APROBADA como prior etiquetado. Riesgo: que un usuario lo lea como perfil medido; mitigado por el aviso «prior ajeno» |
| Hohenberg zonal en plantilla (`splitByZoneVolume:true`) | Cierra F4: `h` a T media ponderada por volumen, ΔT firmado por zona | `p(θ)`/balance Q (banco zonal: 29,17 kW) | Identificable solo contra presión/Q, no contra potencia | No | APROBADA |
| Fricción Blair 1996 en plantilla | Correlación de familia declarada (SI motocicleta), banda ±50 % en el aviso | Indicated−shaft / motored (ausente en la campaña) | No identificable sin motored; se declara prior | No | APROBADA como prior; legacy se conserva para archivos y FMEP medida |
| Wiebe histórica conservada en la plantilla genérica (explícita solo en Cartwright) | Sin datos del motor genérico no se inventan `a/Cburn` | `p(θ)` cuando exista | La histórica está etiquetada en CLI | No | APROBADA; prohibido presentarla como ley del motor simulado |
| Exportación de las 4 TE + CE Blair + denominadores en kg | F2: la TE histórica doble-contaba el retorno de escape | TE/DR/CE con denominador declarado | Identidad verificada contra el banco predictivo (TE 0,699/0,573/0,558/0,723 en Cartwright D) | No (es contabilidad) | APROBADA |
| `cd_domain_json` (fracción fuera de dominio por cara) | Contar la extrapolación en vez de ocultarla | Fracción de muestras consultadas fuera del casco | Definición dependiente del muestreo (1°) y de «consultada»: comparable entre corridas, no absoluta | No | APROBADA con nota: el 76,3 % de Cartwright D depende de esa definición; el umbral del 25 % de certificación se aplica sobre ella |
| Entradas congeladas X30/Cartwright 24/48 (Scre, zonal, Blair) | Aplicación uniforme del predeterminado; diffs C/D y Senior/Junior limpios (§2 de AUDITORIA-DATOS) | Potencia y diferencial | Sin parámetros libres nuevos | No: `calibration_runs_during_stage_02=[]` en los 9 casos, verificado | APROBADA. Ojo: SCRE sobre X30/Cartwright es prior, no caracterización |
| Ejemplo sintético con perfil/Wiebe de demostración | Ilustrar el formato | Ninguno | Declarado «sin evidencia para un motor real» | No | APROBADA como demo; prohibido usarlo como caso |

Resultado de la ronda 0: **ninguna corrección fue ajustada contra potencia**;
los cambios son de configuración por defecto, contabilidad (TE) y etiquetado.
Los resultados originales se conservan (los ejemplos históricos reproducen
bit a bit sus potencias previas, VERIFICACION de la etapa 2).

## Rondas 1 y 2 — plantilla de auditoría para propuestas de la etapa 3

Cuando Codex proponga una corrección, esta auditoría exigirá, por partida:
(1) subsistema y defecto físico identificable con su observable propio
(`p(θ)` para combustión/térmica, DR/TE/BSFC para barrido, caudal estacionario
para Cd, motored para fricción); (2) parámetro y banda previa, sin tocar casos
reservados; (3) mejora simultánea en al menos dos observables independientes o
en el diferencial reservado previsto; (4) conservación de los CSV originales y
del diff de configuración; (5) reejecución de los casos de calibración *y* de
los reservados sin re-ajuste. Una corrección que solo mueva la potencia de
X30 Senior o de Cartwright D hacia la medida se rechaza por construcción
(no-identificabilidad: atrapado, fase, duración, calor, fricción y Cd son
compensatorios en potencia sola).

Adelanto de riesgos previsibles (no son propuestas): «subir el atrapado» para
cerrar el −20 % de X30 a régimen de pico desplazaría aún más el máximo;
«bajar la fricción» para acercar Cartwright taparía el exceso de atrapado que
la presión de expansión (−7,6 bar) delata; «tocar la duración» para mover el
pico de potencia es invisible en potencia (≤2 %) y visible solo en `p(θ)`.

## Veredicto de calibraciones

- Ronda 0 (consolidación): **aprobada** en los términos anteriores.
- Rondas 1–2 de la etapa 3: **sin propuestas**; quedan 2 rondas disponibles,
  reservadas a correcciones con observable propio e independencia de reservados.
- Actualización: la baseline de la campaña de Codex (§6 de AUDITORIA-DATOS)
  no ajusta ningún parámetro — ejecuta las entradas congeladas tal cual
  (incluido registrar el `OutsideDomain` de Cartwright D estricta). Esa es la
  conducta correcta y queda aprobada como baseline; cualquier corrección
  posterior de Codex deberá pasar la plantilla de rondas 1–2 anterior.
