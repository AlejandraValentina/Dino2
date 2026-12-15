# Regresión — Dino2 1.3.1 frente a 1.3.0

## Solver idéntico (verificable por Git)

`git diff 7f2f05a..HEAD -- src/Dino2.Core` vacío; también sin cambios en `src/Dino2.Storage` ni `src/Dino2.Cli`. Todo el trabajo está en `src/Dino2.Desktop`, `scripts/publish-dino2-1.3.1.ps1` y el arnés de capturas en tests. Ninguna ecuación, modelo ni formato de archivo cambió.

## Suite completa

`scripts/verify.ps1` (build Release + Dino2.Tests, FourStroke, Reactive, Studies, TwoStroke ×2, Multicylinder, **Desktop** + reproducciones CLI Otto/4T/2T): **exit 0** en la corrida final sobre el commit `348bd5b` (log de sesión conservado por el operador; la suite incluye roundtrips guardar/abrir/exportar, equivalencia Desktop y el contraste de malla A/B).

Nota de proceso (transparencia): una primera corrida de `verify.ps1` falló en «Equivalent A/B enables resolution check». Causa raíz aislada: el formateo de campos editables a 10 cifras significativas rompía la igualdad exacta de configuraciones que exige `DuctResolution.CanEvaluate`. Se revirtió todo el formateo de TextBox a round-trip `"R"` (la precisión persistida no se toca; el formateo limpio queda para tablas/resúmenes) y la suite volvió a verde. El mensaje de inelegibilidad de malla ahora enumera la propiedad que difiere en vez del texto genérico.

## Equivalencias antes/después (mismo solver)

| Comprobación | 1.3.0 | 1.3.1 |
|---|---|---|
| Plantilla 2T limpia 4000–6000/1000 | 3/3 en 24,95 s y 24,19 s | 3/3 en 24,71 s (arnés, tras revertir provocación) |
| AFR 13 sola (misma edición) | 3/3 (arnés previo: 25,52 s) | 3/3 en 25,52 s (misma corrida de arnés) |
| Provocación combinada A | 0/5 en 0,10 s sin aviso en Curvas | 0/5 en 0,04 s **con aviso y salto al campo** |
| CLI Otto/4T/2T (`verify.ps1`) | verde | verde (mismos scripts y salidas `artifacts/verification/*.csv` regeneradas) |
| Portable | 1.3.0 en `artifacts/dino2-1.3-final/` (no sobrescrito) | 1.3.1 en `artifacts/dino2-1.3.1-ux/distribucion/` (443 archivos) |

## Persistencia y compatibilidad

- Los formatos de proyecto no cambiaron: los proyectos 1.3.0 se abren en 1.3.1 (suite + `LoadFrom`/`LoadProjectAsync` sin cambios de formato) y las plantillas se abren como copia (el `projectPath` se limpia tras cargar, así que Guardar siempre pide destino nuevo).
- Preferencias nuevas en `%LOCALAPPDATA%\Dino2\Recovery\ux-preferences.json` (o `DINO2_RECOVERY_DIRECTORY` si se define): son de interfaz y no afectan a ningún proyecto.
- Accesibilidad UIA: se mantuvieron/ampliaron los nombres accesibles (menú, bienvenida, avisos, Verificar); la suite Desktop ejercita la navegación por UIA/agentes en cada corrida.

## Portable 1.3.1

- ZIP: `artifacts/dino2-1.3.1-ux/distribucion/Dino2-1.3.1-win-x64.zip`, 68.559.240 bytes, 443 archivos.
- SHA-256: `E8F0BE785E957A76E540AB33520C6FB5A6F0AEFD4011EE4B83FA0F1A141EB25D` (fichero `.zip.sha256` junto al ZIP, verificado tras extraer).
- `RELEASE.json` dentro del ZIP: `version 1.3.1`, `commit 348bd5b9d96c921d4f8b651eeb7aa3a65ed59407`, `cleanTree true`, runtime 10.0.15 — generado por `scripts/publish-dino2-1.3.1.ps1` solo con el árbol limpio.
- La distribución 1.3.0 (`artifacts/dino2-1.3-final/`) no fue modificada.
