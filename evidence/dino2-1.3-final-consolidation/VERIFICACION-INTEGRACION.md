# Verificación de la integración 1.3 en main

Procedimiento ejecutado en esta consolidación (sin modificar código
ejecutable; por tanto sin repetir la regresión integral ya superada en
`a5217b7`):

## Integración

- Estado previo: `main = eea464d`, rama de investigación en `a5217b7`,
  **5 commits por delante, 0 por detrás** (`git rev-list --count` en ambos
  sentidos), árbol limpio. Sin divergencias.
- `git checkout main && git merge --ff-only research/dino2-1.3-priority-limitations`
  → `main = a5217b778f5e131a28c58988e011893788fce2bd`. Sin commits de merge.
- Etiqueta local `v1.3.0` sobre `a5217b7` (ligera, como v1.0.0–v1.2.0).
  Sin push. Todas las ramas y etiquetas anteriores preservadas.

## Compilación de confirmación

- `dotnet build Dino2.slnx -c Release` sobre el `main` integrado:
  **0 advertencias, 0 errores** (exit 0). El código es idéntico al de
  `a5217b7` por construcción (fast-forward sin cambios).

## Portable definitivo (preservado, no regenerado)

- Ubicación: `artifacts/dino2-1.3-final/distribucion/Dino2-1.3-win-x64.zip`.
- SHA-256 recomputado: `30E6DE8ABE7E165731C27D7558D67CCF0B5ED7F650DD5D21B1BACF64D38943FA`
  (68 519 197 bytes) — coincide con el fichero `.sha256` externo y con lo
  declarado para esta consolidación.
- `RELEASE.json` interno leído del ZIP: product Dino2, **version 1.3.0**,
  **commit a5217b7…**, configuration Release, rid win-x64, runtime
  10.0.15, selfContained true, **cleanTree true**.
- Identidad código↔portable: el commit del manifiesto es exactamente el
  HEAD integrado (`main = v1.3.0 = a5217b7` en el momento de la
  verificación, antes del commit documental de cierre).

## Ensayo del portable (script del propio proyecto)

`evidence/dino2-1.3-final-corrections/verify-portable.ps1` ejecutado sobre
el `main` integrado (exit 0):

- SHA del ZIP == fichero externo; extracción fuera del repositorio;
  manifiesto Release limpio del commit integrado.
- **435 archivos** con SHA-256 verificados contra `SHA256SUMS.txt`
  interno (sin faltantes ni sobrantes).
- `Dino2.Desktop.exe` extraído inicia (WaitForInputIdle) y se cierra limpio.
- Editores y simulación con las DLL del ZIP: humo Desktop completo
  (powervalve, auxiliar, boost, knock, perfil geométrico, guardado y
  reapertura) y caso Blair a 5000 rpm: **4446,227 W**, residuo de energía
  4,5e-13 J.

## Ejemplos históricos

Presentes en el ZIP y en el repo (`examples/`): 2t-125cc (1.0), escape-ab,
transfer-faces, perfil-sintetico, stage12 físico (2T/4T/multi), estudio
MUSCL, más los ejemplos 1.3 (powervalve, auxiliares, boost, knock,
entrainment-banco). Los proyectos v1/v2 cargan con los campos 1.3 nulos.
