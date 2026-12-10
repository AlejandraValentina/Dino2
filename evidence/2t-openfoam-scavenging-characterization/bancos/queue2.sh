#!/bin/bash
R=/mnt/e/dino2-consolidated/evidence/2t-openfoam-scavenging-characterization/bancos/run_cyl.sh
PAR=6 bash $R cyl_a90_coarse 90 0 0.009 1.0
PAR=6 bash $R cyl_a70_med 70 0 0.006 1.0
PAR=6 bash $R cyl_a50_med 50 0 0.006 1.0
echo QUEUE2-DONE
