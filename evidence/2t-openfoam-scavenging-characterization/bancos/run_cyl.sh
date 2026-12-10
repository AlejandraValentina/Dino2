#!/bin/bash
# Uso: bash run_cyl.sh <tag> <alpha_h> <beta> <lc> <esc_scale>
# Replica: copia caso de /mnt/e/Dino2-CFD/work/<tag>, malla gmsh, gmshToFoam, solver, copia resultados.
set -e
TAG=$1; AH=$2; BETA=$3; LC=$4; ESC=${5:-1.0}
export WM_PROJECT_DIR=/usr/share/openfoam WM_PROJECT_INST_DIR=/usr/share FOAM_ETC=/usr/share/openfoam/etc WM_PROJECT_VERSION=v1912 WM_OPTIONS=linux64GccDPInt32Opt
GEN=/mnt/e/dino2-consolidated/evidence/2t-openfoam-scavenging-characterization/bancos/gen_cylinder_gmsh2.py
rm -rf /home/foam/work/$TAG
cp -r /mnt/e/Dino2-CFD/work/$TAG /home/foam/work/
chown -R foam:foam /home/foam/work/$TAG
su foam -c "
export WM_PROJECT_DIR=/usr/share/openfoam WM_PROJECT_INST_DIR=/usr/share FOAM_ETC=/usr/share/openfoam/etc WM_PROJECT_VERSION=v1912 WM_OPTIONS=linux64GccDPInt32Opt
cd /home/foam/work/$TAG
python3 $GEN $LC $AH mesh.msh $ESC $BETA > log.gmsh 2>&1
gmshToFoam mesh.msh > log.gmshToFoam 2>&1
checkMesh > log.checkMesh 2>&1 || true
if [ -n "$PAR" ]; then
  cat > system/decomposeParDict <<EOF
numberOfSubdomains $PAR;
method scotch;
EOF
  decomposePar > log.decompose 2>&1 || true
  mpirun -np $PAR buoyantBoussinesqPimpleFoam -parallel > log.pf 2>&1 || true
  reconstructPar > log.reconstruct 2>&1 || true
else
  buoyantBoussinesqPimpleFoam > log.pf 2>&1 || true
fi
grep -E 'ExecutionTime|FOAM FATAL' log.pf | tail -2
"
mkdir -p /mnt/e/Dino2-CFD/work/$TAG/postProcessing
cp -r /home/foam/work/$TAG/postProcessing/* /mnt/e/Dino2-CFD/work/$TAG/postProcessing/ 2>/dev/null || true
cp /home/foam/work/$TAG/log.* /mnt/e/Dino2-CFD/work/$TAG/ 2>/dev/null || true
echo "done $TAG"
