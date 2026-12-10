# Verificación avanzada CFD y caracterización tridimensional del barrido

Continúa `4c8b61d`. Sin tocar solver/4T/V4. Commits por etapa; sin push.

| Pieza | Contenido |
|---|---|
| `INFORME.md` | Auditoría, diagnóstico, correcciones, canónicos, chorro v2, zonal, dictámenes |
| `CONTRATO-ACTUALIZADO.md` | Compatibilidad con el contrato de Codex + pendientes |
| `bancos/jet_cfd2.py` | Solver v2 auditado (flujos axisimétricos, −νv/r², no-slip, ledger) |
| `bancos/canonical.py` | Advección/difusión/Poiseuille, 3 resoluciones, órdenes |
| `bancos/freejet_v2.py` | Chorro libre v2 (dx=0,05 t≤30; fina estable) |
| `bancos/zonal_slice.py` | Confinado v2 + slice con edad/inventarios (extracción zonal) |
| `bancos/export_v2.py` | Perfil `curve` + observables extendidos (formato contrato) |
| `configuraciones/perfil_slice_v2.json` | Perfil exportable (Cfd, no validado) |
| `resultados/` | CSV canónicos/chorro/zonal + figuras |

Dictamen: verificación 2D APTO CONDICIONADO (advección orden 1); validación NO.
3D propio no ejecutado (presupuesto + disco): ruta OpenFOAM con requisitos en INFORME §6.
