# Turbulencia

En el estimador antiguo, `u'=C_turb U_p` y `lambda=(lambda/B)B`. Son parámetros calibrables declarados, sin medida propia y no inferidos de tumble, swirl o squish. El tiempo `tau=lambda/S_L` corresponde a una simplificación de consumo de eddy, no a un cierre universal de evolución de turbulencia.

El componente nuevo recibe una tasa de incorporación y un tiempo de consumo. No asigna valores a ellos. No se implementó una evolución cero-dimensional de turbulencia por falta de estados y parámetros experimentales identificables en la configuración.
