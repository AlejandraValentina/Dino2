# Entorno computacional evaluado (2026-12-10)

| Recurso | Valor | Implicación |
|---|---|---|
| CPU | Intel i5-10400, 6C/12T, 2,9 GHz | CFD propio viable; OpenFOAM lento pero posible |
| RAM | 19,8 GB (WSL: 9 GB) | mallas ≤ ~1–2 M celdas con OpenFOAM |
| GPU | Intel UHD 630 | sin cómputo GPU útil |
| Disco C: | **8,0 GB libres** | instalar OpenFOAM+dependencias en WSL es arriesgado |
| Disco E: | **4,9 GB libres** | idem; vhdx de WSL crece sobre el anfitrión |
| WSL2 | Ubuntu 22.04 (parado), rootfs virtual 949 GB «avail» | el límite real es el disco anfitrión |
| OpenFOAM/Gmsh | no instalados (ni Windows ni WSL) | — |
| Python | 3.11 (Windows) / 3.12 (WSL), numpy/scipy/matplotlib | vía ligera disponible sin instalar nada |

**Decisión:** no instalar OpenFOAM (riesgo de disco y tiempo) ni Gmsh. Se desarrolla
un solver FV/MAC propio en Python (`bancos/jet_cfd.py`, ~0 MB nuevos) verificado contra
literatura. Ruta futura si se libera disco: OpenFOAM en WSL con el mismo protocolo
(banco de chorro primero), reutilizando los casos y diagnósticos de aquí.
Costes medidos: factorización Poisson 1–2 s; chorro axisimétrico dx=0,05 t≤30: 438 s;
slice cilindro (17,5k celdas) por ángulo: 80–105 s; confinado Lx=20: 132 s.
En este equipo son razonables ~5–15 casos/día de este tamaño; campañas de decenas
de CFD 3D de motor completo no lo son.
