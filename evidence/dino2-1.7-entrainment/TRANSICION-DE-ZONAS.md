# Transición global ↔ dos zonas

En ambos anfitriones, SOC es un evento exacto. La carga global existente aporta especies y energía NASA; el kernel se recorta geométricamente y su masa/especies/energía se trasladan desde la zona no incorporada. No se agrega energía de chispa ni masa quemada inicial.

Durante el intervalo cerrado se mantienen especies y energía por zona, Me/Mb y presión común. Cada paso adaptativo conserva el candidato local hasta aceptarlo; al rechazarlo no se alteran el estado zonal ni los acumuladores de trabajo y calor. Los motores solo habilitan esta fase si el anfitrión no intercambia masa por sus interfaces.

En EVO, especies y energías de U/B se suman al estado global y se recupera una temperatura global invirtiendo la energía NASA. Es mezcla instantánea y puede cambiar temperatura, presión y entropía respecto de la representación zonal. No se añade calor para ocultar esas discontinuidades. El salto entrópico se conserva como limitación pendiente de cuantificación; presión antes de EVO debe leerse en la traza zonal, no en la traza global mezclada.

Si queda combustible, continúa como inventario químico no reaccionado después del evento; no se fuerza una reacción completa. El adaptador 4T y el 2T dejan de evolucionar zonas en EVO; no mantienen un cilindro cerrado después de abrir una interfaz.
