# Auditoría inicial de arquitectura

Fecha: 2026-12-16. Commit de partida registrado: `88045daabcc7d9463c19ccef5436521a079a4505`.

## Consolidación y estado

- La rama activa ya era `feature/dino2-1.4-multicylinder`; `main` local y la rama feature apuntaban al mismo commit.
- `v1.3.1` existe y apunta a `d0ad7f4`, el commit de código del portable definitivo descrito en `evidence/dino2-1.3.1-ux-final-review/DICTAMEN-FINAL.md`.
- Se comprobó localmente el ZIP preservado: `Dino2-1.3.1-win-x64.zip`, 68 564 980 bytes, SHA-256 `96CA24CA48836FB7301D7B0E726DEFC5231D2C611F1205504F40FC2022F8D9CC`; coincide con el dictamen UX final.
- El commit de trabajo de 1.4 es descendiente de ese portable y contiene el cierre de revisión UX. Se actualizó el inventario histórico en `evidence/dino2-1.3-final-consolidation/INVENTARIO-VERSIONES.md`.
- El árbol no estaba limpio al comenzar: había modificaciones en `CrankArchitecture`, `MultiConfiguration`, `MultiSimulator`, componentes 2T, `TwoStrokeSimulator` y pruebas; también existían cuatro archivos nuevos de arquitectura/configuración generalizada. No se descartaron ni se convirtieron en baseline limpia.
- No se hizo merge, reset, push ni cambio de ramas. La investigación OpenFOAM externa no se consultó ni modificó.

## Capacidades observadas en el árbol de trabajo

1. `GeneralizedArchitecture` modela cilindros con IDs, orientación, estación axial, dimensiones, masas, grupo de muñequilla y fase de ciclo. El ciclo admite 360°/720°; el validador permite 2–32 cilindros y declara plantillas verificadas hasta 16.
2. Plantillas generales incluyen Inline, V, Boxer y W. W distingue tres bancadas y cuatro filas angulares; el helper W12 de cuatro filas evita describirlo como V12.
3. La cinemática calcula recorrido exacto de biela-manivela, derivadas, fuerzas declaradas de gas e inercia, componentes rotativas declaradas, momentos y proyecciones armónicas 1/2/4. El propio API excluye análisis estructural, torsional y de fatiga.
4. La configuración generalizada 4T admite geometría/configuración por cilindro y asignación explícita a grupos de admisión/escape, con grupos común, por bancada, por fila o ramales individuales.
5. El modelo generalizado 4T sigue usando el contrato legado de ductos por cilindro y `ManifoldSide` como volumen de unión + tronco. No es aún un grafo libre de componentes con IDs y puertos arbitrarios.
6. La configuración 2T generalizada está presente; esta inspección inicial no encontró evidencia para afirmar que soporte toda la variedad de redes, cárteres compartidos físicos o topología general especificada.

## Bloqueos y riesgos técnicos encontrados

- `SplitPinOffsetDeg` se almacena en `GeneralizedArchitecture` y aparece en helpers, pero `FinishBanked` deriva `CrankPhaseDeg` de la fase de encendido y no usa el offset para fijar la geometría relativa de muñequillas. En modo `SplitPin`, el identificador de grupo se comparte, pero el validador no comprueba la relación angular esperada entre cilindros del grupo. No declarar muñequillas split-pin verificadas hasta formalizar y contrastar esa relación.
- El validador W comprueba el conjunto de ejes, pero no demuestra por sí solo el mapeo completo fila/bancada/estación ni el cigüeñal constructivo de una variante real. Las plantillas son parametrizaciones genéricas, no especificaciones de fabricante.
- `GeneralizedFourStrokeConfiguration.Template` replica una configuración de gas idéntica. Aunque se permite editar por cilindro después, la interfaz y persistencia de esa edición no se observaron en esta revisión inicial.
- La agrupación de red toma el lado de contorno del primer grupo miembro, expresamente documentado en el contrato; no promedia ni valida identidad de mezcla/reservorio entre miembros.
- Las fases duplicadas ya se expresan como eventos simultáneos en el modelo generalizado. Hace falta validar que todos los integradores y detectores de eventos conservan ese carácter sin jitter angular y con invariancia a permutar cilindros.
- El catálogo mecánico, el simulador gaseoso, el editor Desktop y la persistencia no son equivalentes. La aceptación requiere la cadena completa, sobre todo W12/W16.

## Próxima secuencia

1. Formalizar con diagramas de cuerpo libre, geometría de manivela y convención de fase los contratos mecánicos antes de cerrar la API.
2. Auditar exhaustivamente las modificaciones locales y ejecutar verificaciones solicitadas en la especificación una vez trazables a casos.
3. Corregir y probar la geometría de pines compartidos/split-pin y las invariancias de orden.
4. Separar capacidad representable, plantilla generada, solver compatible y arquitectura gaseosa validada en evidencia y UI.

Este documento es una auditoría de código fuente y estado Git, no un dictamen de aceptación científica.
