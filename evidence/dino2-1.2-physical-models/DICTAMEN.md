# Dictamen — Dino2 1.2 modelos físicos 2T

**APTO para distribución como Dino2 1.2**, con la clasificación siguiente
(ningún modelo nuevo supera el nivel de verificado numéricamente):

| Funcionalidad | Clasificación | Estado |
|---|---|---|
| Admisión por pistón | ALTERNATIVO | Implementada e integrada (falda, perfil, garganta, Cd fwd/rev, bidireccional); periódica y conservativa en pruebas; Greeves no validado por falta de geometría fiel |
| Disco rotativo | ALTERNATIVO | Modelo existente verificado (ley de área, cruce por 0°, duración, validación); editor integrado; sin validación experimental nueva |
| Láminas dinámicas | ALTERNATIVO | Modelo modal conservado y verificado contra viga exacta (<2 % en f₁) y oscilador amortiguado; editor integrado; sin segundo modo (sin evidencia que lo exija) |
| Combustión turbulenta | EXPERIMENTAL | Duración desde el estado (MK + C_turb declarado) con banderas de dominio; forma Wiebe conservada; fuera de dominio típico en 2T de competición |
| Wiebe / láminas estáticas | PREDETERMINADO | Sin cambios; siguen siendo la ruta por defecto |

La matriz de aceptación (6 casos a 5 000 rpm, todos periódicos) y las
suites Core/Desktop/2T quedan verdes sin reabrir la validación experimental
ni ejecutar campañas extensas. Se mantiene el dictamen científico de la
1.0: capacidad comparativa condicionada, 13 FAILED / 177 NOT VALIDATED /
0 VALIDATED en la campaña de la etapa 3.

El portable `Dino2-1.2-win-x64.zip` se verifica por SHA-256 externo e
interno (ver `VERIFICACION-PORTABLE.md` tras la publicación).
