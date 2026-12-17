# Investigación bibliográfica — Sobrealimentación mecánica (Dino2 1.5)

Fecha de consulta: 2026-12-17. No se copió ninguna implementación propietaria; los mapas
comerciales no se reproducen como datos: el mapa de demostración es sintético e identificado.

## Roots (desplazamiento positivo sin compresión interna)

- Cole et al. (Purdue ICEC, *Analysis of Flow Through Roots Blower Systems*) y Brynych et al.
  (citados en la tesis de Elarrami, Univ. de Huddersfield, 2018): forma lumped con fugas.
  Con θ=p2/p1, ηv rendimiento volumétrico (incluye fugas):
  - `Tout/Tin = 1 + (1/ηv)·((γ−1)/γ)·(θ−1)`
  - `W/(R·Tin) = (1/ηv)·(θ−1)` (trabajo específico por kg entregado)
  - `ηis = [γ/(γ−1)]·ηv·(θ^((γ−1)/γ)−1)/(θ−1)`
- Fugas como tobera equivalente de área efectiva Cd·A0 con corrección de expansión térmica
  (Cole et al.): el flujo de fuga va de descarga a admisión a través de la holgura.
  Winter (Purdue ICEC, *Volumetric Efficiency of a Roots Blower*): flujo por tobera, sónico
  por encima de θ≈1.9 en su caso; Schopper: coeficiente empírico función de Δp.
- Dominio: referencias experimentales/CFD típicas θ≤1.6–2; unidades automotrices de
  sobrealimentación trabajan θ≈1.5–2.5. Incertidumbre del modelo lumped: media, depende de
  la calibración de Cd·A (área equivalente de fuga declarada por el usuario).

## Tornillo (compresión interna)

- ASHRAE Handbook ch.38 y Stosic et al.: relación volumétrica interna
  `Vi = Vadmisión/Vdescarga-borde`, relación de presión interna `Πi = Vi^k`.
- Trabajo indicado por volumen aspirado (diagrama p–V ideal: llenado a p1, compresión
  isentrópica hasta Vi, igualación a volumen constante con la descarga, expulsión a p3):
  `W/V1 = p1·[(Vi^(γ−1)−1)/(γ−1) + PR/Vi − 1]`, que se reduce al trabajo isentrópico
  `cp·T1·(PR^((γ−1)/γ)−1)·ρ1` cuando Πi=PR (verificado analíticamente en la suite).
- Subcompresión (Πi<PR): reflujo de descarga a la cámara al abrir el puerto.
  Sobrecompresión (Πi>PR): soplado a la línea de descarga. Ambas aumentan el trabajo
  específico y reducen ηis (IOP Conf. 2019, *high built-in volume ratio*; TAMU dry-screw).
- Vi habituales 2.2–5.0 en tornillos industriales a θ altos; en automoción se usan Vi
  menores. Dino2 admite Vi∈[1.2,8] como parámetro declarado, sin atribuirlo a un fabricante.

## Centrífugo (mapas)

- Convenciones de fabricante (Garrett Motion, *Turbo Compressor Map*; MathWorks Compressor;
  literatura de mapas de turbo): caudal corregido
  `ṁcorr = ṁ·sqrt(T01/Tref)/(p01/pref)`, velocidad corregida `Ncorr = N·sqrt(Tref/T01)`,
  relación de presiones totales `PR = p02/p01`, rendimiento isentrópico
  `η = (PR^((γ−1)/γ)−1)/(T02/T01−1)`.
- Líneas de velocidad constante, isla de rendimiento máximo, surge a caudal mínimo por línea
  (inestabilidad) y choke a caudal máximo (Mach sónico local / caída de η; Garrett define
  choke por debajo de η≈58 % en sus mapas). Entre líneas se interpola linealmente.
- Rotrex/Garrett publican mapas gráficos/CSV de turbos; en 1.5 no se digitaliza ningún mapa
  comercial: se provee importador CSV/JSON con procedencia y un generador sintético
  explícitamente identificado. Cuando el usuario aporte un mapa digitalizado, los metadatos
  conservan fabricante/modelo/fuente/fecha/clase de dato.

## Intercooler

- Efectividad `ε=(T1−T2)/(T1−Tcool)` en [0,1]: el modelo básico nunca enfría por debajo del
  refrigerante.
- Nivel avanzado efectividad-NTU, flujo cruzado sin mezcla (Incropera): 
  `ε = 1 − exp((NTU^0.22/Cr)·(exp(−Cr·NTU^0.78)−1))`, `Cr=Cmin/Cmax`, con
  `Q=ε·Cmin·(T1−Tcool)`.
- Pérdida de presión `Δp=K·½ρu²` en el área frontal declarada (correlación de datos del
  fabricante o literatura); en red, esta correlación invertida es la ley de caudal del enlace.

## Bypass / válvulas

- Flujo por tobera compresible (Saint-Venant): fracción crítica `(2/(γ+1))^(γ/(γ−1))`,
  rama estrangulada constante por encima. Misma función para fugas internas y bypass:
  un solo cierre auditado.

## Fuentes consultadas (selección)

- Elarrami, A. (2018). *Experimental and numerical based analysis of performance
  characterisation of Roots blower*. Univ. of Huddersfield.
- Cole et al.; Winter; Schopper — Purdue ICEC (Roots leakage/volumetric efficiency).
- ASHRAE Handbook, cap. 38 *Compressors* (relación volumétrica interna y Πi=Vi^k).
- Stosic et al.; IOP Conf. Ser. 604 (2019) 012014 (Vi alto, pérdidas por desajuste).
- Texas A&M / Turbomachinery Lab (dry screw performance range).
- Garrett Motion, *How a Turbo Works — Turbo Compressor Map* (surge/choke/islas).
- MathWorks Simscape, *Compressor (G)* (caudal/velocidad corregidos, parametrización por mapa).
- KTH diva-portal 1981401; ScienceDirect S2590123025016482 (CFD Roots, validación PIV).
