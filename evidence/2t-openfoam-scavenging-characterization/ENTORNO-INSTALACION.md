# Entorno CFD reproducible (OpenFOAM 1912 en WSL2 sobre E:)

## Sistema anfitrión verificado (2026-12-10)
i5-10400 (6C/12T), RAM 20 GB, sin GPU útil. Disco: C: 5,3–5,7 GB libres (crítico),
E: 29,7 GB libres tras limpieza. Todo el CFD vive en E:\Dino2-CFD (fuera del repo).

## Instalación (reproducible, pasos exactos)
1. Descarga rootfs Ubuntu 22.04 WSL (325 MB) desde cloud-images.ubuntu.com/wsl/jammy/current/ubuntu-jammy-wsl-amd64-ubuntu22.04lts.rootfs.tar.gz a E:\Dino2-CFD\.
2. `wsl --import DinoCFD E:\Dino2-CFD\distro E:\Dino2-CFD\ubuntu-rootfs.tar.gz --version 2`
   (la distro preexistente Ubuntu queda intacta en C:).
3. Dentro: `apt-get update && apt-get install -y openfoam gmsh python3-gmsh`
   (paquetes Debian: openfoam 1912.200626-1, gmsh 4.8.4). Sin reinstalar .NET ni tocar C:.
4. Entorno (el paquete Debian no trae foamEtcFile; se fijan variables a mano):
   WM_PROJECT_DIR=/usr/share/openfoam, WM_PROJECT_INST_DIR=/usr/share,
   FOAM_ETC=/usr/share/openfoam/etc, WM_PROJECT_VERSION=v1912,
   WM_OPTIONS=linux64GccDPInt32Opt. Binarios en /usr/bin (sin sourced bashrc completo).
5. Usuario `foam` (OpenFOAM prohíbe codedFixedValue como root; aquí no se usa coded en absoluto).
6. Paralelo: decomposeParDict método hierarchical (scotch ausente en el paquete Debian).

## Recursos medidos
Distro+OpenFOAM en E: tras instalar (verificar con df). Casos de trabajo en
/home/foam/work (fs de la distro) y resultados copiados a E:\Dino2-CFD\work\<caso>.
Malla cilindro lc=0,006: ~51k elementos tet. dt limitado por celdas mínimas en
intersecciones conducto-pared (dt≈2,5e-5 con U=6 m/s) → runs paralelos (6 cores)
de decenas de minutos para SR≈1,2. Sin GPU.
