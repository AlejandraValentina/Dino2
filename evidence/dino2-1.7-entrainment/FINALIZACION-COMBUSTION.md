# Finalización de combustión

La combustión zonal no se finaliza por CA50/CA90, una fracción prescrita ni por tocar una pared. El integrador mantiene la zona hasta la apertura de escape en 4T o el EVO/retorno de intercambio en 2T. Si queda `Me−Mb>0`, esa mezcla y su combustible permanecen en el inventario conservativo al reunir las zonas. Esta es combustión incompleta, no un error numérico.

No se aplica una tolerancia de masa pendiente para apagar la modalidad: no hay una justificación para eliminarla antes de demostrar sensibilidad frente a una cota de masa. Agotamiento de `Mavailable−Me`, `Me−Mb≈0`, agotamiento de combustible/oxidante, salida de dominio de `S_L` y apertura de escape se mantienen como estados distintos.

La opción de quema laminar explícita usa la misma lógica de inventario y no fuerza el final. En la configuración 4T representativa con EVO 500° se alcanzan CA10/50/90 antes de EVO. En los casos 2T probados no se obtuvo una combustión completa dentro del dominio laminar respaldado; se conserva el resultado incompleto y el rechazo al salir del dominio.
