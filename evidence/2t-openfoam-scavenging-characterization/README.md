# OpenFOAM 3D para caracterización del barrido 2T

Continúa `c1bface`; considera avances de Codex hasta `ae5ffd7`. Todo el cálculo vive en
E:\Dino2-CFD (fuera de Git); el repo guarda generadores, configuraciones y resultados reducidos.

| Pieza | Contenido |
|---|---|
| `ENTORNO-INSTALACION.md` | WSL2/OpenFOAM 1912/Gmsh en E:, versiones, comandos, recursos |
| `INFORME.md` | Verificación, cilindro 3D, contraste 2D/3D, dictámenes |
| `CONTRATO-INTERCAMBIO.md` | Interfaz Dino↔CFD alineada con el contrato de Codex |
| `bancos/gen_cases_v2.py` | Canal/chorro planar/confinado (parches físicos, sin coded) |
| `bancos/gen_cylinder_gmsh2.py` | Cilindro 3D parametrizable (conductos alineados al chorro) |
| `bancos/gen_cylinder_case.py` | Caso OpenFOAM cilindro (BCs, functionObjects) |
| `bancos/run_cyl.sh` | Runner WSL (gmsh→gmshToFoam→decompose→solver paralelo) |
| `bancos/postprocess.py` | SEv(SR)/pureza/cortocircuito desde volFieldValue |
| `resultados/` | Curvas y perfiles de los bancos ejecutados |

Veredicto al cierre: entorno OpenFOAM operativo; cilindro 3D en ejecución de campaña
(resultados parciales commiteados según disponibilidad); sin validación experimental.
