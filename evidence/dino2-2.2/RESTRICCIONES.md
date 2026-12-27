# Restricciones y dominio

Las restricciones duras implementadas por la campaña son presión máxima del cilindro, atrapamiento mínimo y masa fresca neta al escape máxima. Su medición se calcula sobre la grilla RPM del proyecto; presión usa el máximo, los dos indicadores de intercambio usan promedio trapezoidal. Sin puntos completos el candidato es inelegible.

La validación geométrica delega a `TwoStrokeConfiguration.Validate`: cotas positivas y rangos configurados, consistencia de ventanas, puertos, transfers y componentes de escape. También se aplica el dominio operativo en cada RPM y el estado convergente del solver. Los parámetros de lumbreras y ductos existentes (techo/altura/ancho/garganta, longitud de transfer 1D, volumen de cárter, avance, admisión y tramos principales del escape) se cambian mediante `TwoStrokeParameters`.

No hay certificación de colisión mecánica con biela, tolerancias de manufactura, resistencia térmica, fatiga, ruido, emisiones reglamentarias ni límites de material. Son verificaciones de ingeniería/fabricación externas, no restricciones físicas modeladas. No presentar estos resultados como autorización para fabricar.
