# Fundamentos matemáticos de las herramientas 1.1

Sin nuevas ecuaciones del solver termodinámico: todo lo calculado aquí es
cinemática, geometría y tiempos de onda, reutilizando los contratos
existentes (`PistonPort`, `PortWidthPoint`, `ExpansionChamber`, `ExpansionSegment`).

## 1. Cinemática (Blair §1.4.3; documentación del proyecto, `docs/investigacion/02-geometria.md`)

Con θ en grados tras el PMS, r = S/2 y biela L:

- Recorrido del pistón desde el PMS:
  `x(θ) = r·(1−cosθ) + L − √(L² − r²·sin²θ)`
- Volumen del cilindro: `V(θ) = V_clr + A·x(θ)`, con `A = πB²/4`,
  `V_clr = V_barrida/(CR−1)` (idéntico al `SliderCrank` del Core, no se duplica).
- Conversión ángulo→tiempo: `dt = dθ/(6·N)` (θ en grados, N en rpm).
- Apertura de una lumbrera de techo `h_sup` (distancia desde el PMS):
  primer θ con `x(θ) = h_sup` por bisección en [0,180]; cierre simétrico
  `360 − θ_ap` para lumbreras controladas por el borde superior del pistón.
  Duración = cierre − apertura. Blowdown = TPO − EVO (ángulos de apertura
  de transfers menos escape).
- CR atrapada (Blair Ec. 1.4.5): `V(θ_cierre_escape)/V_clr`.
- Anchura desarrollada (arco) `w` vs cuerda proyectada: `cuerda = 2R·sin(w/2R)`,
  `R = B/2`. El área de paso normal al flujo en la camisa se integra con el
  perfil `PortWidthPoint` (ancho en función de la altura descubierta),
  exactamente como `PistonPort.GeometricOpeningArea`; la garganta limita:
  `A_geom = min(A_garganta, A_descubierta)`.

## 2. Áreas-tiempo (Blair §6.1; documentación del proyecto)

- Área-ángulo: `∫A(θ)dθ` [m²·°]; área-tiempo: `∫A dt` [m²·s] con `dt=dθ/(6N)`.
- Específica: `Asv = (∫A dt)/V_barrida` [s/m] (derivación de la documentación
  del proyecto alineada con Blair §6.1.1, Ecs. 6.1.9–13 del volumen de 1996;
  regresiones publicadas en `docs/investigacion/datos-verificacion/area-tiempo-blair1996.csv`:
  admisión `BMEP=774·Asv−1,528`, transfers bandas `2400·Asv−9,66` y
  `587·Asv+0,128`, escape `1050·Asv−5,975`, blowdown `8187·Asv+1,75`, con BMEP
  en bar y Asv en s/m sin el factor 10000 del eje gráfico original).
  Se usan solo como referencia de orden de magnitud: los datos originales
  abarcan 50–500 cc, 3000–12000 rpm y 3,5–11 bar con gran dispersión.
- Área efectiva = `Cd·A_geom` **solo** con Cd escalar conocido. Si el Cd
  depende de la relación de presiones (mapas Cda/Cd), el área efectiva no es
  un número determinado sin presiones: la herramienta lo deja constancia
  (`Efectiva: no determinada`) en lugar de inventar un valor.
- Blowdown: integral del área de escape solo entre EVO y TPO.
- Contraste analítico en pruebas: el área-tiempo escala exactamente como
  1/N; la integral converge al refinar el paso angular (1° → 0,0625°) a
  menos del 1 %; el caso de área constante da `A·60/N` por construcción.

## 3. Generador de escapes — método de tiempos de onda (Blair caps. 2 y 6)

1. Velocidad acústica del gas de escape: `a = √(γRT)` (Blair Ec. 2.1.1;
   entrada con T y γ declarados; por defecto γ=1,35, R=287 J/kg·K).
   Opcionalmente la velocidad de propagación de onda finita sigue
   `CP = a·(6X−5)` para aire (Ec. 2.1.15) — no se aplica por defecto para
   no introducir una relación de presiones no declarada.
2. Sincronía de retorno: la onda emitida en EVOviaja al vértice del cono
   trasero y regresa como compresión al puerto en el cierre del escape.
   `L_vértice = a·(EPC−EVO)/(6N)·(1/2)`.
   Régimen de resonancia inverso: `N_res = (EPC−EVO)·a/(12·L_vértice)`.
3. Difusor y contracono por semiángulo declarado θ:
   `L = (D₂−D₁)/(2·tanθ)`. Los valores por defecto (7° difusor, 12° contracono)
   son **valores de partida del usuario**, no coeficientes de Blair: el
   generador avisa fuera de bandas habituales (>10° / >20°).
4. Cámara central: absorbe el resto hasta `L_vértice` menos colector y
   difusor; si queda <20 mm avisa (no recorta en silencio).
5. Volumen por troncos de cono: `V = πL/12·(D₁²+D₁D₂+D₂²)` por tramo.
6. Desarrollo plano (patrón de chapa) de un tronco (D→d, longitud L):
   generatriz `s = √(L²+((D−d)/2)²)`, radios del sector
   `R₁ = s·D/(D−d)`, `R₂ = s·d/(D−d)`, ángulo `θ = π(D−d)/s`.
   Verificación: `R₁·θ = πD` y `R₂·θ = πd` (arcos igualan las circunferencias).

No se implementa un segundo método: las fórmulas empíricas completas de
otros autores (p. ej. las de la literatura de escapes de competición) no
pudieron verificarse ecuación a ecuación contra una referencia local con
sus convenciones, y el encargo prohíbe reconstruirlas por ajuste.

## 4. Detección de solapes

Dos ventanas se solapan si sus intervalos circunferenciales
(centro ± semianchura angular, con envoltura en 360°) se intersectan **y**
sus rangos verticales [techo, techo+altura] se intersectan. Es una
comprobación geométrica de interferencia en el desarrollo, no una
verificación mecánica de puentes ni de segmentos.
