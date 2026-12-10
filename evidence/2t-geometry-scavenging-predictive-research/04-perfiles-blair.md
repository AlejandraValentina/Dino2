# 04 — Perfiles Blair: reconstrucción completa y base de datos

## 1. Qué hay realmente publicado (verificado en `docs/investigacion/datos-qub/`)
- **B96**: 10 ajustes K0/K1/K2 = mediciones de rig ajustadas (no datos crudos):
  UNIFLOW, LOOPSAW, SCRE, CROSS, QUBCR, GPBDEF, YAM1, YAM6, YAM12, YAM14.
- **B90 Fig.3.14**: 6 ajustes M/C (UNIFLOW, SCRE, YAM1, YAM6, CD, QUBCR).
- **B90 incremental**: solo 2 parámetros completos publicados (SCRE, YAM6).
- **Geometría fina por familia**: NO publicada en estas fuentes (solo arquitectura
  y nº de puertos). Bore/stroke/ángulos/áreas por familia = `unknown` en la base de datos.

## 2. Base de datos entregada
`BASE-DATOS-CILINDROS.csv` (12 filas): las 10 familias con K, SEv/TEv/pureza@SR=1,
M/C B90 cuando existe, parámetros B90 publicados (SCRE/YAM6) o **reconstruidos**
(ajuste de la familia B90 —SRPD=0,YMAX=1,SCAT1=0— a la curva B96, RMSE_SE 0,006–0,035),
más Cartwright y X30 como contexto de motor (geometría conocida, perfil no medido).
Etiqueta de evidencia por fila: `publicado_B90` vs `reconstruido_ajuste_B96(no_medicion)`.

## 3. Agrupación por características físicas
SEv(1) por familia: UNIFLOW 0,787 · QUBCR 0,773 · SCRE 0,763 · GPBDEF 0,756 ·
LOOPSAW 0,752 · YAM1 0,745 · YAM14 0,744 · CROSS 0,729 · YAM6 0,697 · YAM12 0,681.
- Uniflow (sin cortocircuito por diseño) encabeza, como debe ser físicamente. ✓
- Loop 5 puertos (YAM) no domina: 0,68–0,75 solapado con todo. Nº de puertos ≠ calidad.
- Cross con deflector rinde como loop moderno: la orientación/foco compensa la arquitectura.
- Parámetros reconstruidos (SRM, SCPD): SCPD>0 solo en YAM1/6/12/14 (0,12–0,21):
  cortocircuito inicial en esa familia; resto SCPD≈0. SRM 0,56–1,07 sin patrón por n.
Conclusión: agrupar por **arquitectura+orientación** sí; por nº de puertos, no.

## 4. ¿Se puede inferir geometría→(SRM, SCPD, YMAX, SRPD, SCAT1)?
Con los datos públicos: **no de forma identificable**. Solo hay 2 vectores completos
publicados y la geometría fina no consta. Cualquier regresión SRM=f(geometría) sobre
10 puntos categóricos sería sobreajuste con n=2 efectivos. Lo que sí se puede:
prior categórico (media por arquitectura, LOCO RMSE 0,032 en SEv) y, para cilindros
nuevos, medición/CFD propios. Convertir K de B96 en parámetros B90 por ajuste
(Banco A-reconstruido) es legítimo **como representación**, jamás como medición;
la distinción queda etiquetada en la base de datos y debe viajar al solver.
Nota: YAM14 reconstruido aquí (SRM=0,927, SCPD=0,116) vs auditoría previa
(0,945/0,114): misma familia de ajuste, diferencias de rejilla; la banda es ±0,02.
