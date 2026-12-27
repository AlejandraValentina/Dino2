# Mejoras físicas 2T

## Resultado de la revisión

No se cambió el solver 2T en este bloque. La línea base reproduce 19 regímenes Senior y 15 Junior dentro del dominio. Los cuatro puntos altos del Junior quedan explícitamente fuera de dominio por fracción residual 0,30057–0,32401, sobre el límite declarado 0,30 de la correlación activa. No se amplió ese límite ni se forzó convergencia.

La evidencia anterior ensayó perfiles de barrido y transferencias 1D. En X30 Senior redujo el RMSE agregado desde 7,062 kW a 4,580 kW con transferencias 1D, y a 3,906 kW con mezcla por zonas, pero el perfil cambió de signo y sobrepredijo distintos tramos. Es una comparación diagnóstica sobre la misma curva digitalizada, no una selección independiente de modelo ni una mejora predictiva validada. Las masas, eficiencia de atrapamiento y barrido de esas variantes no tienen medida X30 sincronizada para cerrar la inferencia.

## Mecanismos inspeccionados

La ruta acopla dinámica de gases/transferencias, perfiles Cd, transporte por especies, bancos de barrido Blair y cierres de combustión/energía. Las pruebas conservan balances de masa, energía y especies, dominio de mapas y periodicidad. La inspección no demostró un error de implementación que justifique sustituir esos mecanismos. Un solver 1D recalibrado a la misma figura podría reducir un escalar mientras deteriora la curva local.

## Siguiente contraste discriminante

Para elegir una mejora física hacen falta, en un mismo X30 y sesión: geometría interna del escape y admisión, presión pulsante en cilindro y conductos, fase encoder, caudal aire/combustible, composición/trapping o indicador de cortocircuito, pérdidas mecánicas, incertidumbre de canal y puntos reservados. Hasta disponer de ello, la brecha Senior/Junior no identifica si domina masa atrapada, onda, cortocircuito, fricción o combustión. La limitación es científica/de datos, no una tolerancia de código.
