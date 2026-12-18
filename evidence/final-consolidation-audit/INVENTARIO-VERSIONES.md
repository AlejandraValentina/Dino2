# Inventario de versiones y ramas

## Integración

- `main` estaba en `bd61212`; la rama `feature/dino2-1.2-physical-models`
  contenía 78 commits por delante y **0 por detrás** (base de fusión =
  `bd61212`, sin divergencia). Integración por `git merge --ff-only`:
  `main` queda en `dd0c40d`. Sin push, sin eliminar ramas.
- Todas las ramas existentes se preservan, incluida `design/v4-500-2t`
  (proyecto V4 independiente, sin cambios en esta consolidación).

## Etiquetas locales (código publicado) y cierres documentales

| Etiqueta | Commit de código (publicado en el portable) | Cierre/documentación posterior |
|---|---|---|
| `v1.0.0` | `67f5915` Handle first-run recovery and verify the selected portable workflow | `16c9b83` Close stage 4 Dino2 1.0 product release evidence |
| `v1.1.0` | `214b491` Add 1.1 engineering design tools for two-stroke engines | `2d82c42` Record verified Dino2 1.1 portable checksum |
| `v1.2.0` | `0ca4f7c` Add 1.2 piston intake, rotary and reed consolidation, turbulent burn | `dd0c40d` Record verified Dino2 1.2 portable checksum |

## Portables verificados (fuera de Git, en `artifacts/`)

| Versión | Ubicación | SHA-256 | RELEASE interno |
|---|---|---|---|
| 1.0 | `artifacts/final-stage-04/distribucion/Dino2-1.0-win-x64.zip` | `2D408716…850C9FA8` | `67f5915`, limpio ✓ |
| 1.1 | `artifacts/dino2-1.1/distribucion/Dino2-1.1-win-x64.zip` | `B6E262FD…870F011` | `214b491`, limpio ✓ |
| 1.2 (rama) | `artifacts/dino2-1.2/distribucion/Dino2-1.2-win-x64.zip` | `1343A650…1A30F3` | `0ca4f7c`, limpio ✓ |
| 1.2 (main, definitivo) | `artifacts/final-consolidation/distribucion/Dino2-1.2-win-x64.zip` | `503C7FD1…851F2` | `dd0c40d`, limpio ✓ |

Los cuatro portables se preservan; el definitivo de esta consolidación es
el de `main` (mismo código que el de la rama; difiere el commit de
`RELEASE.json` al ser posterior el cierre documental). La verificación
completa (integridad interna, arranque fuera del repositorio y caso
representativo) se documenta en `REGRESION.md`.

## Consolidación Dino2 1.5

- `main` estaba en `f44eda2`, ancestro de `feature/dino2-1.5-supercharging`; la integración `git merge --ff-only` lo llevó a `05dc769`. Los commits de evidencia `9da85c7` y `05dc769` quedan después de la etiqueta del código publicado.
- Etiqueta local `v1.5.0` en `fd5538b`, revisión exacta del portable 1.5. No se hizo push.
- Portable preservado: `artifacts/dino2-1.5-final/distribucion/Dino2-1.5-win-x64.zip`; SHA-256 `82E92DF9DC9DA0F9C2F35CA751C0EDD34B1F07E860A66953290E5031913A8382`.

## Consolidación Dino2 1.6

- `main` era ancestro de `feature/dino2-1.6-turbocharging`; integración por `git merge --ff-only` hasta `a0e862f`. Se preservan en `main` los commits de evidencia y verificación posteriores al portable.
- Etiqueta local `v1.6.0` sobre `bb0edcb9eade286f8a028e391b937672cb31d1f1`, commit exacto del portable. No se hizo push.
- Portable verificado: `artifacts/dino2-1.6-final/distribucion/Dino2-1.6-win-x64.zip`; SHA-256 `DD02CC19D0EF036B0AE7CDA749CE61FBBC1ABCF6B40482F330AA6170ABBA8CE8`.
- La evidencia final permanece en `evidence/dino2-1.6-turbocharging/`; la regresión completa y el smoke portable terminan con `VERIFY_EXIT_CODE=0`.
