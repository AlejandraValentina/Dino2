# Integración temporal

El componente de masa resuelve exactamente en cada paso la ecuación lineal `dMb/dt=(Me-Mb)/tau` si `Me` crece linealmente a una tasa constante. Si se agota la mezcla disponible, separa el subintervalo con incorporación del subintervalo sin aporte. El tiempo se expresa en segundos y los ángulos se convierten con `dt=dCA/(6 RPM)` únicamente en el adaptador anfitrión, aún pendiente.

La prueba analítica compara masa quemada con `r[t-tau(1-exp(-t/tau))]`. No hay todavía integración adaptativa dentro de los integradores ODE de 2T/4T, ni rechazo/rollback de estado de entrainment, checkpoint o periodicidad acoplados. Por tanto no se declara convergencia temporal del motor.
