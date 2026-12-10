# Geometría → dinámica de chorros → barrido 2T (investigación)

Pregunta: ¿puede obtenerse SE/TE/cortocircuito de un cilindro nuevo desde su geometría
y condiciones instantáneas? Respuesta ejecutada con bancos: **parcialmente, con banda**
(`INFORME-GENERAL.md` §respuestas). Evidencia únicamente; sin tocar solver/4T/V4;
sin instalar CFD. Commit local solo de esta carpeta.

| Fichero | Contenido |
|---|---|
| `INFORME-GENERAL.md` | 12 respuestas obligatorias y dictamen |
| `01-fundamentos.md` | Mecanismos y reducibilidad |
| `02-geometria-dimensional.md` | Variables predictivas, grupos adimensionales |
| `03-chorros-penetracion.md` | Lj: correlaciones, confinamiento, crítica a Lj/H |
| `04-perfiles-blair.md` | 10 familias B96 + 6 M/C B90 + 2 B90; agrupación; límites de inferencia |
| `05-modelos-A-D.md` | Formulaciones A/B/C/D, RMSE, hipótesis, invalidación |
| `06-cfd-viabilidad.md` | OpenFOAM/Gmsh: protocolo banco de chorro → sector cilindro |
| `07-arquitectura.md` | Procedimiento 8 pasos de perfil personalizado + arquitectura `TransferJet` + plan Codex |
| `BIBLIOGRAFIA.md`, `CATALOGO-CFD-EXP.csv` | Fuentes con acceso honesto |
| `BASE-DATOS-CILINDROS.csv` | Perfiles con geometría donde existe (unknown donde no) |
| `MATRIZ-MODELOS.csv` | Veredictos A–D |
| `bancos/`, `resultados/` | `profile_db.py`, `models_bank.py`, `dimensional_bank.py` + CSV/PNG |
| `REGISTRO-ESTADO.md`, `codex-working-tree.patch` | Estado exacto de referencia (HEAD `d18676f`) |

Hallazgo central: las 10 curvas de Blair son excelentes pero su geometría fina no se
publicó; SEv(1) abarca solo 0,68–0,79 entre arquitecturas extremas. Por eso el prior
categórico (B, LOCO 0,032) compite con la dinámica (C, 0,070 sin ajuste) y ningún
perfil «automático» puede prometer más que ±0,05–0,07 en SEv sin rig o CFD propios.
