# Transferencia térmica zonal

La implementación conserva Hohenberg sobre temperatura media volumétrica y reparte calor por fracción de volumen. No es un reparto de pared validado: no separa contacto quemado/no quemado en culata, pistón y camisa, y no sustituye área de llama por superficie de intercambio de pared.

No se cambiaron coeficientes para aumentar trabajo. Las transiciones registran temperaturas zonales y entropía, y el balance total permanece cerrado. Una alternativa basada en superficie de contacto requiere superficies mojadas de cada región y un cierre de intercambio con unidades/energía auditadas; no se puede obtener multiplicando el área de llama por un coeficiente de pared.

La pérdida puede influir en `T_u`, `S_L` y el tiempo de burn-up, pero esta ejecución no hizo una campaña aislada de Hohenberg frente a área zonal. Por lo tanto, no se identifica como causa cuantificada ni se cambian los multiplicadores existentes.
