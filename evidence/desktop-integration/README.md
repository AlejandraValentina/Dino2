# DINO2 · Integración Desktop MahApps

La rama `stage16/desktop-integration` parte de `4b8e0cf`. Se recuperaron el shell, los documentos, los recursos WPF, la validación y los gráficos del commit de interfaz `78df3e0`. Las capacidades científicas y los proyectos se verifican contra la referencia certificada. La integración recupera sus componentes de interfaz de forma selectiva.

## Recorridos

| Área | Acceso en Desktop | Capacidad conservada |
|---|---|---|
| Otto, 2T y 4T | Documento del panel lateral | Edición de geometría y controles, cálculo, gráficos, resultados, proyectos y CSV. |
| Multicilíndrico 2T y 4T | Documentos multicilíndricos | Fases, colectores, trazas y balances por miembro, comparaciones A/B y estudios por familia. |
| Transferencias y mapas | Editor del documento 2T y pestaña Mapas Cd | Geometría por cara, retorno al modelo agregado, mapas por cara y sentido, procedencia y covarianza nodal si está registrada. |
| Estudios | Pestaña correspondiente en cada simulador | Motor base o A, estimación de costo, ejecución, contraste, aplicación como B, guardado y exportación. |
| Campañas de etapa 16 | Documento Calibración | Apertura, ajuste, cancelación, continuación real, exportación de configuración y diagnóstico. |
| Identificabilidad | Residuos y covarianza, Perfiles | Residuos, autovalores, direcciones débiles, sensibilidad, condiciones rechazadas, gráfico ΔJ y umbral, costos del perfil. |
| Incertidumbre y refinamiento | Nodos Cd, Refinamiento | Intervalos, correlaciones y fuente. Comparación absoluta y diferencial, categorías y recuento de corridas. Se muestran `NumericallyUnresolved`, `NotApplicable` y `ObservableUnavailable` cuando aparecen en el diagnóstico. |
| Bancos y mapas | Pestaña dentro de Calibración | Banco acústico digitalizado, banco térmico, mapa Cd auxiliar e instalación en proyecto 2T con destino, cara, sentido e índice. |

Las ventanas nativas de selección de archivos y los editores modales de geometría quedan asociados al documento activo. El cambio de documento conserva su estado y el trabajo en curso. Los estados de origen y aceptación científica conservan su significado. [Manual](../../docs/manual-desktop.md)

## Capturas comparativas

Las capturas nativas corresponden al monitor Windows a 96 DPI y se tomaron desde las aplicaciones publicadas. El test WPF renderiza diseños de 1440 × 850 DIP a 96 DPI y de 1040 × 660 DIP a 144 DPI. El ajuste de 144 DPI es una prueba de render y tamaño, sin cambio de DPI del monitor de la sesión. Se incluyen gráficos, editor, navegación y calibración con resultados.

| Área | Referencia certificada | Rediseño |
|---|---|---|
| 4T | [Curvas](baseline/4t-curvas.png) · [Compacto](baseline/4t-compacto.png) | [Curvas](native/4t-curvas.png) · [Compacto](native/4t-compacto.png) |
| 2T | [Curvas](baseline/2t-curvas.png) · [Ciclo](baseline/2t-ciclo.png) | [Curvas](native/2t-curvas.png) · [Ciclo](native/2t-ciclo.png) |
| Otto | [Curvas](baseline/otto-curvas.png) | [Curvas](native/otto-curvas.png) · [Compacto 144 DPI](render/shell-otto-1040-144dpi.png) |
| Multicilíndrico | [4T](baseline/multi-curvas.png) · [2T](baseline/multi-2t.png) | [4T](render/shell-multi-4t-1440-96dpi.png) · [2T compacto](render/shell-multi-2t-1040-144dpi.png) |
| Calibración | [Ventana auxiliar en r12](baseline/calibracion.png) | [Parámetros](render/shell-calibracion-1440-96dpi.png) · [Residuos 144 DPI](render/shell-calibracion-residuos-1040-144dpi.png) |

## Verificación

La regresión integral de r3 se ejecutó desde un árbol independiente y limpio en `f038d7e` y terminó con `STAGE16_REGRESSION=PASS`. Incluyó las pruebas del shell y del rediseño, los recorridos de Desktop y las campañas por CLI. [Registro de la regresión](verification/regression-r3.log)

El contraste de equivalencia comprueba exportaciones de Desktop, trazas y resultados de campañas de los cuatro solvers. Los CSV conservan todas sus columnas científicas. La comparación omite únicamente el tiempo de ejecución y las líneas de procedencia que dependen de la sesión. El contraste JSON omite duración, rutas absolutas de salida y la huella de entrada de campañas generadas con rutas distintas. Las clases, estados, contadores, parámetros, objetivos y observaciones se comparan íntegramente. En r3 coincidieron las 4.992 filas de ocho CSV, el ajuste de Desktop y los resultados y refinamientos de las cuatro campañas físicas sintéticas. [Contraste de equivalencia](verification/equivalence-r3.log)

La verificación desde la extracción nueva terminó con `STAGE16_PORTABLE=PASS`. Comprobó las 705 entradas del manifiesto, las campañas de cuatro rutas, mapas Cd, Eindhoven, refinamientos, continuación y recorridos nativos de Desktop. Se reproduce F-69 con 69 evaluaciones objetivas y 43 corridas del solver. [Extracción](verification/portable/status.txt) · [Integridad](verification/portable/integrity.log) · [SHA-256 del ZIP](verification/portable-r3.sha256)

El portable final se compiló desde `f038d7e`. El ensayo adicional de Calibración, desde su extracción, verificó F-69, exportación del diagnóstico y configuración, refinamiento, perfil, instalación de cuatro nodos Cd e inspección nodal. Con un caso desfavorable, la vista mostró `NumericallyUnresolved` y la reexportación conservó `Indeterminate` y la covarianza vacía. [Prueba de Calibración](verification/native-unresolved-r3.log) · [Exportación auditada](verification/cd-unresolved-export.json)

Las pruebas específicas de Otto, 4T, 2T, multicilíndrico 2T y proyectos históricos se ejecutaron desde r2. El único cambio de producción entre r2 y r3 es la escritura de nombres de estados en la reexportación de Calibración. El caso histórico verifica que la curva de la revisión anterior se puede consultar, que A se recalcula explícitamente y que el proyecto se guarda y reabre preservando el historial. [Otto y 4T](verification/native-4t.log) · [2T](verification/native-2t.log) · [Multicilíndrico 2T](verification/native-multi2t.log) · [Proyecto histórico](verification/native-historical-retry.log)

La reproducción usa `scripts/verify-stage16.ps1` desde un worktree limpio, `scripts/publish.ps1` para generar el ZIP y `scripts/verify-stage16-portable.ps1` para validarlo con el SHA-256 esperado. `scripts/verify-desktop-output-equivalence.py` recibe los directorios de resultados Desktop y los directorios `checks` de los portables de referencia y rediseño. La revisión visual usa las pruebas WPF del shell y `scripts/audit-desktop.ps1`.

Los portables y ramas históricas siguen disponibles. La etapa 17 permanece sin iniciar. El rediseño mantiene el alcance experimental abierto de etapa 16. [Cierre científico certificado](../stage16-r12/README.md)
