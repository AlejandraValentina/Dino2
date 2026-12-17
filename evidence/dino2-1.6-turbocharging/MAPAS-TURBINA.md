# Contrato de mapa de turbina

`TurbineMap` acepta JSON y CSV SI. El contrato exige procedencia (fabricante, modelo, fuente, fecha y clase de dato), presión/temperatura de referencia, convención de presión de salida (estática o total), incertidumbre, régimen corregido, relación de expansión, flujo corregido y rendimiento isentrópico.

Convención almacenada:

```text
Ncorr = N · sqrt(Tref/Tin)
ṁcorr = ṁ · sqrt(Tin/Tref) / (pin/pref)
Πt = p_in,total / p_out, según la convención del mapa
```

La interpolación bilineal se realiza primero sobre relación de expansión en las dos líneas vecinas de régimen corregido y luego entre esas líneas. No se extrapola en ningún eje: velocidad o expansión fuera del dominio devuelven un estado explícito sin caudal ni eficiencia. Los datos requieren al menos dos líneas, dos puntos por línea, `Π > 1`, flujo no decreciente por línea y rendimiento en `(0,1]`.

Las pruebas usan datos sintéticos de fixture y comprueban interpolación, cobertura, CSV/JSON y rechazo de datos no monótonos. No se guardó un mapa comercial: la documentación pública consultada no proporciona aquí un conjunto tabular completo con permiso de redistribución confirmado. El contrato todavía no contiene incertidumbre numérica por punto ni huecos internos con cobertura irregular; esos casos se devuelven como fuera de cobertura si no están acotados por líneas adyacentes.
