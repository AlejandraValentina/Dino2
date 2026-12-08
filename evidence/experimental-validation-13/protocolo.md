# Protocolo congelado de la campaña experimental 13

Base del solver: 3cab7142dbfaadaac50f9917cfc5a64e787a53b7. Este protocolo se fija antes de ejecutar las comparaciones nuevas. Las curvas y los ensayos X30 y Darmstadt ya publicados constituyen información previa.

| Caso | Rol de los datos | Objetivos y dominio |
| --- | --- | --- |
| TCC-III 4T | Sin ajuste. La presión de cámara OpenFOAM se reserva completa y permanece fuera de la entrada. La tabla A2 del artículo se usa como comprobación de identidad y de orden de magnitud entre sesiones. | 800 rpm, aproximadamente 95 kPa de admisión, arrastre. Error p(θ), pico, fase, integral p dV, bombeo y caudal simulado. La rama 0D aproxima los contornos por depósitos y no representa las ondas del circuito de laboratorio. |
| X30 Senior/Junior 2T | Repetición diagnóstica de series ya inspeccionadas. Las variantes y todos los regímenes de Fig. 10 están excluidos de cualquier validación independiente de un ajuste futuro. | 6500–15500 rpm donde coincidan simulación y banco. Potencia al plano de banco, par derivado de la misma potencia, trabajo por vuelta y pérdida Senior−Junior, con atención especial a 7000–10000 y 11500 rpm. |
| Darmstadt 4T | Contraste histórico condicionado por un punto de presión inicial. | Ventana cerrada a 800 rpm / 0,95 bar. Reutilizar evidencia archivada y separar su sesgo de los resultados TCC. |
| Maxter, Greeves y otros 2T | Reservar configuraciones de geometría y sesiones primarias completas para otra comparación. | Componentes de descarga, gas de intercambio, presión angular y efecto de conductos. |

## Criterios y propagación

- Presión absoluta en Pa, sin alinear picos ni ajustar el cero o la fase al modelo. El pico y su fase se evalúan en la rejilla observada. Para trabajo y bombeo se integra por trapecios con la misma cinemática en ambas curvas. Se retienen las diferencias entre puntos de la misma rejilla y la convención de ángulo de escape en cero.
- MAE, RMSE, sesgo y media del error relativo absoluto sobre los puntos comunes. Las observaciones de una curva son correlacionadas. Para contrastes geométricos resta Senior−Junior en cada RPM común.
- TCC: documentar el cambio al dividir el paso y reducir las tolerancias. La dispersión angular, de pico y de caudal de la tabla A2 se usa como escala diagnóstica de repetibilidad; no representa una incertidumbre expandida del archivo OpenFOAM. Sin identificación de sesión, incertidumbre angular/covarianza transferible y caracterización de Cd/contornos, el veredicto del motor completo queda NOT VALIDATED. Un error por encima de esa dispersión muestra desacuerdo con esa escala, pero no atribuye el error a un fenómeno particular.
- X30: ±0,2 kW es cota de lectura de figura. ±0,4 kW para la diferencia de dos lecturas, por suma de cotas. Las diferencias fuera de esta cota exceden el error de lectura. Siguen abiertas las incertidumbres del banco, el plano de medición y la reconstrucción. No hay criterio de certificación. Faltantes incompatibles o sin convergencia se registran como tales, sin completar artificialmente la curva.
- Para un futuro VALIDATED se requieren datos de sesión independiente, incertidumbre experimental declarada, propagación de geometría y parámetros y error numérico estimado. Un FAILED requiere que el exceso sobre el criterio predefinido permanezca después de la propagación. El dominio siempre identifica motor, condición y observable.
- No ajustar parámetros de potencia. Los cambios univariables de entrada del TCC y los resultados archivados de perturbaciones del X30 sirven para sensibilidad. Un parámetro no se declara identificable si el observable también responde a otros parámetros sin observaciones que los separen.
