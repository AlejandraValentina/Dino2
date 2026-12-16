# Red física 4T

`PhysicalGasNetwork` conecta conductos 1D, volúmenes mezclados y fronteras mediante IDs y puertos. Cada cilindro conserva dos conductos primarios, su cámara y sus válvulas resueltas. Un `GasRunnerLink` conecta la boca exterior de uno de esos primarios a un volumen de red. Una boca sin asignación conserva su frontera local. En 2T los puertos y lumbreras siguen dentro de los modelos de cilindro, transfer y escape de esa arquitectura.

| Elemento | Estado | Interfaz |
|---|---|---|
| Conducto 1D | Densidades de especies, momento, energía y trazador por celda | Dos caras, `Start` y `End` |
| Volumen, plenum, colector o unión | Densidades de especies, energía y trazador en un volumen finito mezclado | Puerto `Mixed` con múltiples conexiones |
| Frontera | Presión, temperatura y composición del depósito | Puerto `Mixed`, con Riemann histórico o presión impuesta |
| Cilindro y válvulas | Cámara, primarios y eventos del modelo reactivo 4T existente | Admisión y escape en la boca de cada primario |

Las uniones declaran volumen positivo y reciben la suma de flujos con su signo. El soporte de un volumen mezclado absorbe el momento dirigido de las ramas. Unión, plenum y colector comparten la ecuación de volumen mezclado y permiten nombrar su función dentro de la red. Los ductos conectados directamente requieren diámetro común en la interfaz. Se pueden usar tramos cónicos o un volumen de unión para enlazar diámetros diferentes.

Conductos y cámaras avanzan en el mismo paso Heun y respetan el menor límite CFL. Se reconstruyen los estados de cara del mismo vector de etapa y se evalúa un único flujo por conexión. Masa, especies, energía y trazador aparecen con signos opuestos en los dos elementos. El cierre local comprueba también el trazador de red. La energía incluye la entalpía convectiva, el trabajo de presión y el calor de pared. El cierre global contabiliza las fronteras y el trabajo, calor y reacción del cilindro. Se mantiene el balance histórico de momento en los primarios.

Los ejes `Start → End` suelen ir desde la frontera hacia los cilindros, también en escape. El editor dibuja las flechas de escape en el sentido nominal inverso. Caudal negativo en ese eje significa que el gas fluye hacia `Start`. El caudal mostrado para un conducto corresponde a la celda central. Los volúmenes y las fronteras muestran estado termodinámico y carecen de un caudal axial único.

Se validan puertos ocupados, tipo, lado, compatibilidad del área de cara, volumen e islas sin frontera o cilindro. Se pueden modelar ramas, conductos en serie y colectores de distintas bancadas o filas. Las pérdidas 3D de una unión, las paredes térmicas dinámicas en ductos 4T y los dispositivos de sobrealimentación quedan fuera de este alcance. El solver por grupos permanece disponible para proyectos 1 y 2. La acción explícita de aplicar una red física cambia el proyecto a la versión 3.
