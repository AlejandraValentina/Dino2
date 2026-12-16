# Inventario de versiones definitivo

## Integración 1.3 en main

- `main` estaba en `eea464d`; `research/dino2-1.3-priority-limitations`
  contenía 5 commits por delante y 0 por detrás. Integración por
  `git merge --ff-only`: `main` queda en `a5217b7`. Sin push, sin eliminar
  ramas (se preservan todas, incluida `design/v4-500-2t`).
- Etiqueta local **`v1.3.0`** (ligera) sobre `a5217b7`, creada en esta
  consolidación. El commit documental de cierre es posterior a la etiqueta
  y no forma parte del código portable.

## Etiquetas de versión (código publicado)

| Etiqueta | Commit de código | Contenido |
|---|---|---|
| `v1.0.0` | `67f5915` | Primera versión de producto 2T/4T (cierre en `16c9b83`) |
| `v1.1.0` | `214b491` | Herramientas de diseño (lumbreras, áreas-tiempo, escapes) |
| `v1.2.0` | `0ca4f7c` | Admisión por pistón, disco y láminas dinámicas, combustión turbulenta MK |
| `v1.3.0` | `a5217b7` | Lumbreras avanzadas, powervalves, arquitectura V/bóxer, barrido geométrico/JetReach multicara, Cd con dominios, knock experimental, entrainment bloqueado a banco (5 commits sobre `eea464d`) |
| `v1.3.1` | `d0ad7f4` | Corrección de apertura de proyecto desde bienvenida; portable definitivo y revisión UX final |

La revisión UX de 1.3.1 quedó registrada en `feature/dino2-1.3-usability`.
La rama de trabajo 1.4 parte de `88045daabcc7d9463c19ccef5436521a079a4505`, posterior al commit portable `d0ad7f4`. Al iniciar esta etapa, `main` local y `feature/dino2-1.4-multicylinder` apuntaban al mismo commit. El árbol de trabajo tenía modificaciones de solver y pruebas sin commit; se preservaron y no se ejecutó una integración ni un cambio destructivo. No se hizo push.

Existen además etiquetas históricas de etapas de desarrollo
(`dino2-stage15-certified-*`, `dino2-stage16-*`, `dino2-consolidated-20261208`,
`dino2-main-pre-stage16-consolidation-20261203`, `dino2-mahapps-original-78df3e0`),
todas preservadas.

## Portables preservados (fuera de Git, en `artifacts/`)

| Versión | Ubicación | SHA-256 (completo) | Bytes |
|---|---|---|---:|
| 1.0 definitivo | `final-stage-04/distribucion/Dino2-1.0-win-x64.zip` | `2D4087168CD7A05B996BEE10BB26EAD6C0DD74E7B75E0BF910FE55B0850C9FA8` | 68 435 501 |
| 1.1 | `dino2-1.1/distribucion/Dino2-1.1-win-x64.zip` | `B6E262FD8AEC808457660070BB71BFDCD9F88F6A3362F46134466F57C870F011` | 68 461 864 |
| 1.2 (rama) | `dino2-1.2/distribucion/Dino2-1.2-win-x64.zip` | `1343A6507D9A6983E9A3E0D648217D21B176A388B00AB7DD7615D0EB1F0A30F3` | 68 468 702 |
| 1.2 (main, definitivo) | `final-consolidation/distribucion/Dino2-1.2-win-x64.zip` | `503C7FD13709542760634D26D03AB7016FD9AF284CAC0C21575A78CD5EA851F2` | 68 468 686 |
| 1.3 (desarrollo inicial) | `dino2-1.3/distribucion/Dino2-1.3-win-x64.zip` | `B05A332AA395ED725CACD20D77BF381D76983292B1F7695103CCBC51C56F1F42` | 68 521 018 |
| **1.3 (definitivo)** | **`dino2-1.3-final/distribucion/Dino2-1.3-win-x64.zip`** | **`30E6DE8ABE7E165731C27D7558D67CCF0B5ED7F650DD5D21B1BACF64D38943FA`** | **68 519 197** |
| **1.3.1 (definitivo)** | **`artifacts/dino2-1.3.1-final2/distribucion/Dino2-1.3.1-win-x64.zip`** | **`96CA24CA48836FB7301D7B0E726DEFC5231D2C611F1205504F40FC2022F8D9CC`** | **68 564 980** |

El portable definitivo 1.3 se generó desde el árbol limpio `a5217b7`
(`RELEASE.json` interno: version 1.3.0, commit `a5217b7…`, cleanTree true,
Release, win-x64, runtime 10.0.15; verificado en
`VERIFICACION-INTEGRACION.md`). No se regenera en esta consolidación.
El portable de desarrollo 1.3 difiere solo por las correcciones finales
posteriores a su generación; ambos se preservan.
