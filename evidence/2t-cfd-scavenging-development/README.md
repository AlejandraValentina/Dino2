# CFD para caracterización del barrido 2T

Continúa `5536420`. Banco ejecutable propio (sin OpenFOAM: disco insuficiente, ver `ENTORNO.md`).
Sin tocar solver/4T/V4. Commits locales independientes; sin push.

| Pieza | Contenido |
|---|---|
| `INFORME.md` | Resultados ejecutados, límites, respuestas por objetivo |
| `ENTORNO.md` | CPU/RAM/disco/WSL y decisión de vía ligera |
| `bancos/jet_cfd.py` | Solver FV/MAC (axisim/planar, Smagorinsky, MUSCL blend, trazador) |
| `bancos/free_jet.py` + `free_jet_long.py` | Chorro libre: mallas, exponente vs Hill–Ouellette |
| `bancos/confined_cylinder.py` | Confinado (Lx=5/10/20) + cilindro slice rig (α=0/20/40°) |
| `bancos/export_profile.py` | Reducción B90 + contrato Dino↔CFD (JSON) |
| `configuraciones/` | `perfil_cilindro_slice.json`, `dino_cfd_interface.json` |
| `resultados/` | CSV de bancos + figuras (trazador, penetración, SEv) |
| `PLAN-INTEGRACION.md` | Plan para Codex (tabla SEv recomendada sobre B90) |

Veredicto: campo cercano verificado; transición lejana incompleta (+28 % vs HO);
confinamiento invalida Lj libre para Lx/d≳10; slice α=0 da SE≈0,75 (media Blair);
reducción B90 pobre (0,082) → exportar tablas. Sin validación experimental (no hay
caso público con geometría completa): banco sintético declarado.
