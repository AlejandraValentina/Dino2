# Cámara de expansión 2T

La geometría de cámara, difusor, cono convergente y stinger se toma de la configuración X30 congelada en `evidence/real-engines/configurations/X30-*-fig9-sweep.json`. El solver usa las áreas por celda que derivan de esa geometría; esta versión no agrega una ley nueva de pared ni un modelo de acústica de boca.

La mejora verificada en 2.4 integra el término de presión sobre el cambio de área para la reconstrucción MUSCL. El estudio de boquilla muestra error de caudal decreciente con el refinamiento y orden MUSCL medido cercano a 1.89 frente a 1.00 en FirstOrder, con residuales de balance por debajo de 2.1e-15 en los seis puntos. Es una verificación numérica estacionaria de sección variable, no validación de ondas de retorno en escape real.

Para X30 los modelos de barrido se comparan sobre geometrías y RPM coincidentes en `COMPARACION-X30.csv`. No se infiere que una potencia superior prediga mejor el motor: faltan señales sincronizadas de presión/ondas y datos experimentales trazables con los que separar masa atrapada, retorno de onda y pérdidas.
