# Investigación científica y alcance del modelo 4T

## Fuentes consultadas

- John B. Heywood, *Internal Combustion Engine Fundamentals*, 2.ª ed., McGraw-Hill, ISBN 978-1-260-11611-3. Referencia de ciclos, intercambio de gases, combustión, transferencia térmica, fricción y parámetros de desempeño. [Ficha de McGraw-Hill](https://www.mheducation.com/highered/mhp/product/internal-combustion-engine-fundamentals-2e.html?viewOption=student).
- Gordon P. Blair, *Design and Simulation of Four-Stroke Engines*, SAE R-186, 1999, DOI 10.4271/R-186, ISBN 978-0-7680-2554-5. Referencia de diseño 4T, gasdinámica, simulación y desempeño. [Ficha SAE](https://saemobilus.sae.org/books/design-simulation-four-stroke-engines-r-186).
- Robert L. Norton, *Cam Design and Manufacturing Handbook*, 2.ª ed., Industrial Press, 2009, ISBN 9780831133672. Referencia para funciones de movimiento, síntesis de leva y mecanismos seguidor-leva. [Ficha del editor](https://books.industrialpress.com/9780831133672/cam-design-and-manufacturing-handbook/).
- Huber et al., SAE 2010-01-1057, DOI 10.4271/2010-01-1057; Poonia et al., SAE 2022-28-0074, DOI 10.4271/2022-28-0074. Se registran como antecedentes técnicos; este trabajo no reproduce sus datos ni afirma validación contra esos estudios.

## Traducción de la literatura a Dino2

El solver 4T preexistente conserva sus submodelos de termodinámica/reactividad, MUSCL 1D, intercambio de gases, transferencia térmica, fricción, bombeo y multicilindro/sobrealimentación. La intervención de 2.5 produce perfiles de válvula y se los entrega por el contrato `PoppetValve.LiftProfile`; el área de cortina y el flujo de válvula se vuelven a evaluar en cada estado del solver. No se añadió una segunda pérdida de área en paralelo.

Las leyes de movimiento son funciones analíticas/spline propias, implementadas desde sus expresiones matemáticas. No se incorporan curvas ni código de las referencias. Spline conserva monotonicidad por tramos mediante pendientes armónicas, con extremos fijados; esto no convierte por sí solo el perfil en fabricable.

## Ecuaciones y unidades

Para una leva radial directa, la envolvente de paso se expresa como `r(θ)=Rb+rr+s(θ)` para rodillo, o `Rb+s(θ)` para seguidor plano, donde `θ` es ángulo de árbol [rad], `Rb` radio base [m], `rr` radio del rodillo [m] y `s` desplazamiento de seguidor [m]. El seguidor plano usa la normal de la curva polar y la geometría por derivada radial; un rodillo usa el offset de la curva de paso y se verifica el signo/radio local de curvatura para advertir socavado.

El tiempo angular se transforma con `ωc=2π·RPM/60` [rad/s] en cigüeñal. Velocidad, aceleración y jerk son derivadas de la alzada respecto a tiempo; la cinemática las estima numéricamente con stencil centrado de cinco puntos. El ángulo de árbol es la mitad del ángulo de cigüeñal en 4T; el informe conserva ambas unidades.

El modelo preliminar del resorte usa `F_s=F_0+k·y`, `F_i=m_eq·ÿ`, `F_d=c·ẏ`, `F_contact=F_i+F_d+F_s−F_g`, `f_n=(1/2π)√(k/m_eq)` y margen de bloqueo `h_inst−y−h_solid`. Los signos corresponden a fuerza de gas positiva en dirección de apertura. Es balance prescrito de un grado de libertad, no dinámica distribuida.

El análisis geométrico de tapa estima área de cortina `A_c=nπD_v L`, área garganta `A_t=nπD_t²/4`, área gobernante `min(A_c,A_t)` y su integral temporal por ciclo; al dividir por cilindrada resulta una métrica de área-tiempo específica [s/m]. No se traduce a caudal sin Cd, presión/temperatura, dirección y mapa aplicable.

## Evidencia

La verificación numérica sintética de familias, fuerzas, solver y exportación está en `VALIDACION-MATEMATICA.md` y `evidence/dino2-2.5/BASELINE-4T.log`. No hay validación experimental nueva de estos perfiles.
