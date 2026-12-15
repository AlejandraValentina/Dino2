# Auditoría visual

Método: capturas `PrintWindow` del portable en la misma sesión RDP (1536×864 físico, 125 %). Lista de archivos en `capturas/` (48 imágenes). Advertencia de método: en esta sesión el ~5 % inferior del bitmap puede perder la barra de estado y el pie del rail (botones Herramientas/Configuración y línea «Dino2 1.2…» existen según UIA con rectángulos dentro de la ventana; en las capturas aparecen recortados o ausentes). Los hallazgos de esta sección distinguen **defecto en pantalla** de **artefacto de captura**; donde no se pudo discriminar, se dice expresamente y no se contabiliza como defecto confirmado.

## 1. Jerarquía, espacio y densidad

- **Shell (01, 03):** rail oscuro legible, títulos con subtítulo explicativo («Láminas · cárter 0D»). El problema no es el rail sino lo que lo rodea: 4 botones superiores de igual peso (Árbol/Esquema/Proyecto/Configuración), toolbar del documento y —en 2T— 21 botones en tres filas. La acción primaria («Simular», teal) compite con «Nuevo proyecto» también en relleno sólido en el 4T.
- **Editor 2T (03–08):** el campo ocupa una columna estrecha con scroll vertical permanente y el diagrama de geometría bajo los campos empuja el contenido fuera de pantalla. El resumen de cilindrada/compresiones queda al final del scroll (U-11). Los grupos «Básico» y «Avanzado» se distinguen solo por el prefijo del combo.
- **Editor 4T (01, 26):** lista lateral de 10 grupos (bien como índice) pero cada grupo antepone un diagrama técnico grande (emisores/gráficos enlazados) que obliga a hacer scroll para llegar a los campos numéricos. En Válvulas, el diagrama «Culata y distribución» es excelente como mapa; como antesala de los campos, retrasa.
- **Esquema técnico (43):** la pantalla visualmente más clara de la aplicación (bloques Admisión → Láminas → Transfers → Cilindro → Escape con datos vivos). Debería ser la portada de orientación; hoy es un destino más entre cuatro botones.
- **Proyecto y variantes (44):** 15 botones en dos filas que se desbordan por la derecha («Archivar o restau…») y un área de gráficos desplazada a la derecha con el estado vacío a la izquierda: composición desbalanceada.

## 2. Texto, contraste y alineación retenida

- Paleta y tipografía (Segoe UI 13, labels 12 muted `#56687A` sobre blanco) resultan legibles en captura; el contraste de los rótulos secundarios es el mínimo aceptable y se degrada a 1366 px.
- **Textos cortados en pantalla (no artefacto):** banners amarillos y líneas de estado a la derecha en 2T/4T/Otto/Validación («Predicción absol…», «potencia pro…»); cabeceras de tabla de Transfers 1D («Intercambio con la pare…», «Rugosidad [µm»); «Cambio potencia pct» como nombre de columna crudo (21).
- **Panel derecho recortado en Herramientas (02, 16, 19, 20):** a 1240×780 los campos del panel fijo de 430 px (`DesignToolsWindow.cs:105,124,151`) quedan parcialmente fuera por la derecha y el texto informativo se corta («área efe…», «Desa…»). El patrón se repite en 3 de las 5 pestañas y coincide con anchos fijos en código; se clasifica como defecto probable de layout a ese tamaño (U-09), con la salvedad de que la verificación en hardware a 100 % sigue pendiente.
- **Tabs que desbordan (01, 27):** en 4T, «Mapas Cd» queda al borde y «Motor en ciclo»/«Ondas 1D» fuera del viewport sin flechas de scroll visibles. En 2T las 8 tabs sí encajan a 1536 px.

## 3. Tablas y gráficos

- **Tablas:** cabeceras en fondo claro y rejilla horizontal fina legibles; el problema es de cantidad y formato: Resultados 2T con 38 columnas y valores a 5 decimales (10), A/B con deltas útiles pero sin redondeo (21), Candidatos truncando «Pendiente de refinamiento» (24). La columna Diagnóstico —la que explica un fallo— es la última.
- **Gráficos de curvas (11, 27, 32, 35):** ejes y rejilla correctos, tooltip por punto con valores (útil). Indicada y cigüeñal comparten naranja y solo difieren en el guion (U-14). El eje X puede extender el dominio más allá del último punto medido (4000–5400+ visible con datos hasta 6000 en captura 11: el punto de 6000 queda junto al borde en esta captura; se verificó por UIA que el plot existe completo dentro de la ventana).
- **Ciclo (12, 28, 36):** pilas verticales de 4 gráficos con scroll; en 2T la línea de residuales al cierre se corta por la derecha (texto corrido de especies). En Multi 2T, presiones C1/C2 sobre «ángulo común» es una buena idea con tabla superior desbordada.
- **Áreas-tiempo (20):** curvas sin ejes ni leyenda en el modal: sin referencia no son interpretables. Es el defecto visual más claro del conjunto de Herramientas.

## 4. Resoluciones y escalado probados

| Configuración | Resultado |
|---|---|
| Maximizada (≈1536×824 físico, 125 %) | Base de la auditoría. Todo lo descrito arriba |
| Ventana 1366×700 (45) | La shell se mantiene; las toolbars envuelven a 2–3 filas y el resto se recorta por la derecha sin indicador; el pie del rail entra en la captura (botón Herramientas visible como franja inferior) |
| Ventana 1000×650 (46) | `CompactNavigation` reduce el rail a iconos (correcto); los rótulos quedan en tooltip; Calibración/Validación comparten icono gráfico; la toolbar de Proyecto y variantes envuelve a 3 filas y sigue cortando por la derecha |
| 1920×1080 / 100 % / 150 % | **No probables en esta sesión** (pantalla remota única 1536×864 al 125 %). Por código: `DesktopLayout.Fit` recorta la ventana al área de trabajo y `MinWidth=960/MinHeight=540` de la shell; el riesgo a 1366×768 reales es el mismo patrón de desborde de tabs/toolbars observado a 1366×700 |

## 5. Estados deshabilitados y avisos

- Deshabilitados en gris claro sin explicación: Exportar (hasta simular), Fijar como A, Quitar/Restaurar A, FMEP, Tolerancia local 4T, fases C3/C4 sin cilindros (estos últimos correctos por contexto). El patrón «gris = existe pero no ahora» funciona cuando la causa es obvia (sin resultados) y falla cuando la causa es una regla (U-04/U-19).
- Avisos del modelo: banda amarilla permanente por documento (bien intencionada y honesta) pero duplicada en dos líneas en 4T y truncada en 2T. «Sin resultados» en gráficos vacíos es correcto; que toda la Curva quede vacía por un punto fuera de dominio sin un rótulo en la propia Curva es el defecto central (U-03).

## 6. Consistencia entre ventanas

Fuentes y radios son consistentes (Styles.xaml centralizado: botones 28 px de alto, campos 26 px, tabs 13). Las inconsistencias son de **contenido**, no de piel: orden y conjunto de botones por documento, navegación de parámetros distinta por motor, «Calcular» en Otto frente a «Simular» en el resto (razonable pero sin traducir), y dos sistemas de variantes. La ventana Configuración (42) es limpia y pequeña; sus combos de Presión/Temperatura/Par admiten texto libre (no verificado que se valide la unidad escrita).
