# Biblioteca bibliográfica ampliada (con acceso honesto)

Categorías de acceso: **L** = leído (texto/resumen sustancial vía fuente pública),
**A** = abstract público, **R** = referencia registrada sin acceso al contenido completo
(no se le atribuyen ecuaciones). DOI cuando es público y verificable.

## Libros base (ya en `docs/investigacion/`)
- Blair, *The Basic Design of Two-Stroke Engines*, SAE R-104, 1990. ISBN 1-56091-008-9. **L** (local)
- Blair, *Design and Simulation of Two-Stroke Engines*, SAE R-161, 1996. ISBN 1-56091-685-0. **L** (local)

## Barrido y simulación 1D/0D
- Merker & Gerstle, «Evaluation on Two Stroke Engines Scavenging Models», SAE 970358, 1997. DOI 10.4271/970358. **A**
- Bozza & Gimelli, «A Comprehensive 1D Model for the Simulation of a Small-Size Two-Stroke SI Engine», SAE 2004-01-0999. DOI 10.4271/2004-01-0999. **L** (abstract+estructura)
- Bozza et al., «1D-3D Analysis of the Scavenging and Combustion Process…», SAE 2008-01-1087. DOI 10.4271/2008-01-1087. **A**
- Brynych, Macek, Novella & Thein, SAE 2018-01-0166 (curvas de barrido CFD→1D). DOI 10.4271/2018-01-0166. **A**
- Rothbauer et al., SAE 2006-32-0059 (interfaz multidimensional 3D/1D/0D). DOI 10.4271/2006-32-0059. **A**
- Foteinos et al., Energies 12(9):1719, 2019 (3 zonas desde CFD, marino uniflow). DOI 10.3390/en12091719. **L**
- Liu et al., Frontiers in Energy Research, 2022 (4 etapas 0D validado vs CFD). **L** (abstract+resultados)
- Sher, Heywood & Sher, *The Two-Stroke Cycle Engine* (modelos clásicos, mezcla perfecta). **R**

## Motores de competición validados
- Fleck et al., SAE 2004-01-3561 (Honda RS125, p(θ) cilindro/escape, 9000–13000 rpm). DOI 10.4271/2004-01-3561. **A**
- Fleck, Kee et al., SAE 2006 (CFD barrido 125 cc racing, QUB). **A** (registro QUB)
- Ortenzi & Bossaglia, Energies 16(13):4947, 2023 (X30 + Screamer KZ, K–k–ε, RMSE 0,5 kW). DOI 10.3390/en16134947. **L**
- Hooper & Al-Shemmeri, Aircraft Eng. & Aerospace Tech. 89(1), 2017 (WAVE en UAV 2T, Sher). **A**

## Cd / puertos (QUB)
- Blair et al., SAE 952138, 1995 (Cda vs métodos tradicionales; CFD de contraste). DOI 10.4271/952138. **A**
- Fleck & Cartwright, SAE 962534, 1996 (Cd en alta performance). DOI 10.4271/962534. **A**
- Blair et al., SAE 980764, 1998 (fundamentos Cd, efecto del ducto). DOI 10.4271/980764. **A**
- Fleck et al., SAE 2003-32-0029 (mapas 3D por puerto, interacción). DOI 10.4271/2003-32-0029. **A**
- Benson, Proc. IMechE 1959 (puertos escape estacionario/no estacionario). **A**
- Keshavarz et al., IMechE 2005 (Cd grandes puertos, modelo geométrico). DOI 10.1243/146808705x7383. **A**

## Admisión: láminas y disco
- Fleck, Blair & Houston, SAE 871654, 1987 (modelo lámina mejorado, visualización). DOI 10.4271/871654. **A**
- Fleck & Cartwright, SAE 972738, 1997 (láminas hasta 12 290 rpm, materiales). DOI 10.4271/972738. **A**
- Cunningham, Kee & Kenny, IMechE Part D, 1999 (CFD 1D lámina con malla móvil). DOI 10.1243/0954407991526658. **A**
- Jajčević et al., SAE 2010-32-0015 (FSI lámina 2D completo). DOI 10.4271/2010-32-0015. **A**
- Mitianiec & Bogusz, SAE 961802, 1996 (placa PDE, motor 125 cc). DOI 10.4271/961802. **A**

## Combustión laminar/turbulenta y termoquímica
- Metghalchi & Keck, Combustion & Flame 48:191–210, 1982 (Su, rango y dilución). **L** (PDF público MIT)
- Keck, Int. Symp. Combustion 19:1451, 1982 (entrainment turbulento, parámetros UT, ℓT). **L**
- Kuo & Reitz, SAE 920425, 1992 (CFD 2T con residuo en tiempo característico). DOI 10.4271/920425. **A**
- Heywood, *Internal Combustion Engine Fundamentals* (cap. llama turbulenta/Wiebe). **R**

## Calor de pared
- Annand 1963; Woschni 1967; Hohenberg 1979 (correlaciones originales). **A** vía comparativas:
- Szklo, Applied Thermal Eng. 2017 (Hohenberg mejor en SI etanol). **A**
- Dabbaghi et al., Alexandria Eng. J. 2021 (Annand mejor en crank-rocker no convencional). **A** (DOI 10.1016/j.aej.2021.01.035)

## Simuladores (solo público)
- AVL BOOST Theory Manual (scavenging user-defined tipos A/B, Wiebe 1/2 zonas). **L** (documento público)
- EngMod2T documentación (vannik.co.za: GPB, Blair refinado, combustión dual). **L**
- GT-SUITE / Ricardo WAVE: sin manual público completo consultado — **R** (no se atribuyen internos).

## Registro honesto
Entradas **R** se citan solo como existencia; ninguna ecuación de este informe procede
de una fuente R. Los PDF de Blair permanecen locales fuera de Git (ver `fuentes.md`).
