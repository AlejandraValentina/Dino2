# Informe final — Revisión visual y cierre de Dino2 1.3.1

**Rama:** `feature/dino2-1.3-usability` · **Commits de esta ronda:** `da7e972` (selector de barrido, acceso a competición, resultados en dos niveles, pulidos) + `d0ad7f4` (corrección «Abrir proyecto…» desde la bienvenida, encontrada en la aceptación final) · **Base:** `0288fe6` · **Main:** `7f2f05a` intacto, sin push. **`Dino2.Core` idéntico a `7f2f05a`** (diff vacío). **`verify.ps1` exit 0.**

## Sesión gráfica recuperada e inspección real

La sesión RDP volvió a renderizar capturas correctas (verificado con ventana real del portable final, no solo offscreen). Se inspeccionaron en directo: bienvenida, menú global, rail, Motor 2T (Básico y Lumbreras con el selector), Motor 4T, Verificar, Herramientas de diseño (Lumbreras con panel de 340 px ya sin recorte y combo «Tipo de lumbrera»), curvas/resultados, A/B y mensajes de error. Capturas en `capturas/` (sesión actual al 100 % salvo la ventana arrastrada; ver `AUDITORIA-VISUAL.md` para 1366×768 y 1920×1080).

Defectos visuales corregidos en esta ronda: línea roja de pistón → discontinua etiquetada «Pistón (180°)»; nota de «geometría de demostración» en el editor de lumbreras; botones Inicio/Herramientas/Configuración con estilo oscuro compartido (ya no bloques blancos); título del rail sin truncar; botones de espacio de trabajo deshabilitados en la bienvenida.

## Cambios funcionales de interfaz (sin tocar el solver)

- **Selector gráfico de barrido** en 2T y Multi 2T: Histórico, Blair SCRE/Yamaha6/Yamaha14, Jet–masa, Perfil personalizado y Geométrico, más extracción Homogénea/Por volumen/JetReach. Cada opción muestra descripción, clasificación, procedencia y requisitos junto al combo; la selección es atómica con `Validate()` (las incompatibilidades aparecen al instante en la barra de error, p. ej. Yamaha6 sin ports-v4). Se sincroniza con proyectos históricos (la plantilla 2T-125cc abre como «Histórico») y con el editor JSON (`Populate` tras aplicar opciones). En Multi 2T existe además el estado «Por cilindro» cuando hay perfiles individuales.
- **Acceso a competición desde el editor:** botones en Lumbreras (transfers independientes, diseñar lumbreras), Escape (auxiliares/boost/válvula) y Combustión (detonación/barrido avanzado) que abren las ventanas existentes ya en la sección correcta; el resumen permanente cuenta lo activo al momento.
- **Resultados en dos niveles** (2T y 4T): vista principal por defecto (régimen, potencia indicada/cigüeñal, par, BMEP, consumo en 2T, estado y diagnóstico), alternable sin recalcular; filas fuera de dominio/no convergidas con fondo; nulos como «—». Las exportaciones no cambian.
- **Navegación localizada:** Esquema y Verificar promovidos, buscador en el menú, mensajes con foco correcto (incluida la corrección del «Abrir proyecto…» de la bienvenida).

## Aceptación (resumen; detalle en PRUEBAS-ACEPTACION.md)

Escenarios A–G ejecutados sobre el binario (arnés en proceso sobre el mismo Desktop + UIA/PrintWindow sobre el portable definitivo): primer uso con plantilla, competición con selector y auxiliar (46,75 s), 4T completo por defecto (11/11, 109.170 ms en el portable final), A/B con cabeceras [%], estudio terminado, Multi 4T con barra de problema y Multi 2T con selector, dominio reproducido y recuperado, cancelación operativa. Sin tocar una línea de `Dino2.Core`.

## Portable definitivo

`artifacts/dino2-1.3.1-final2/distribucion/Dino2-1.3.1-win-x64.zip` — 68.564.980 bytes, 443 archivos, SHA-256 `96CA24CA48836FB7301D7B0E726DEFC5231D2C611F1205504F40FC2022F8D9CC`, `RELEASE.json` con commit `d0ad7f4…` y árbol limpio; 442/442 entradas de `SHA256SUMS.txt` verificadas tras extraer en directorio independiente. Arranque fuera del repo, simulación 2T (3/3, 26,10 s), guardado y reapertura («Proyecto 2T recuperado») verificados sobre este ZIP. Los portables anteriores (`-ux`, `-final` intermedio) se conservan sin sobrescribir.

## Estado de la matriz

25 hallazgos: **15 resueltos, 9 parcialmente resueltos, 1 fuera de alcance** (U-24), ninguno abierto en U0/U1. Los parciales son honestos (gesto de grupos por documento, banners conservados por honestidad, precisión de campos intocada por diseño, JSON completo relegado a Avanzado). Detalle en `MATRIZ-USABILIDAD-DEFINITIVA.csv`.
