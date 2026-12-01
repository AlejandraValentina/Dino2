# Evidencia reproducible · etapa 16 final-r1

Commit de implementación: `8a868b18422389359f020eea669a9ab5c3dfea2c`  
Commit de documentación incluido en el portable: `d62bc60d792c344140cb471ff1b790bbf7e2f270`  
Rama: `stage16/calibration`  
Portable: `artifacts/Dino2-stage16-final-r1-win-x64.zip`  
Tamaño: 105207403 bytes  
SHA-256 ZIP: `B01388F8F1FF67AEB3655685BFABF1E5EAA97AEB001741C536F64168AC789DF6`  
SHA-256 del manifiesto interno: `538DC4BDDA94E366E1881A0465EACF3500314D611BFD8B5B99FC8F4FACD3081F` (697 archivos verificados tras extracción nueva).

## Regresión

`clean-regression.log` registra `scripts/verify-stage16.ps1` desde el worktree limpio `E:/dino2-stage16-clean`, commit `8a868b1`; termina `STAGE16_REGRESSION=PASS`. Incluye compilación, Core, regresiones Stage 15, solvers 2T/4T/reactivo, redes multicilíndricas, estudios, Desktop y campañas físicas sintéticas de las cuatro rutas. La cancelación Desktop conserva checkpoint; la reapertura persiste campaña y resultados.

## Portable extraído

`desktop-audit.log` es la auditoría final del Desktop extraído: inicio 1998 ms, 4T 2124 ms, 2T 9812 ms; capturas 4T, 2T y Otto adjuntas. El matcher acepta `N/N RPM`; la discrepancia anterior era del script.

`portable-cli-check.log`, los JSON auxiliares y la campaña contienen resultados obtenidos desde esa extracción. La campaña física 4T sintética estima fricción ≈62000 Pa en 69 evaluaciones; el perfil reoptimiza en cinco puntos. Para comprobar recuperación, se interrumpió el proceso tras guardar checkpoint con 2 evaluaciones objetivas completadas y se continuó con `exact-replay`; se reproduce la solución con 69 evaluaciones. Esto acredita recuperación después de interrupción y persistencia del CLI; la cancelación interactiva de Desktop está cubierta por la suite Desktop limpia. No se infiere calibración experimental de motor.

La acústica digitizada reproduce la referencia Eindhoven (β=0.27327831, δ=0.6464591, J=49.186067); térmica es un banco analítico; Cd es banco sintético con 16 nodos y 100 % de cobertura en las combinaciones observadas.

## Archivos

- `clean-regression.log`: regresión integral limpia.
- `desktop-audit.log`, `4t-curvas.png`, `4t-compacto.png`, `2t-curvas.png`, `2t-ciclo.png`, `otto-curvas.png`: UI publicada.
- `portable-SHA256SUMS.txt`: manifiesto incluido en el ZIP.
- `campaign.json`, `truth.json`, `fit.json`, checkpoint, configuración calibrada, perfil y resume: campaña física sintética, persistencia y recuperación.
- `acoustic-fit.json`, `thermal-fit.json`, `cd-fit.json` y request/CSV fuente en `examples/`: bancos auxiliares contrastados.
- `SHA256SUMS.txt`: hash de cada evidencia de esta carpeta (excluye el propio manifiesto).

La implementación se deja **parcial** por los límites técnicos enumerados en `docs/etapa16-entrega-parcial.md`; A0/A1/A4/A5 siguen abiertas por dependencias científicas externas.


