# Casos de diagnóstico y siguientes comparaciones admisibles

## IAME X30 Senior y Junior

- Banco digitalizado de Fig. 10, DOI 10.3390/en16134947. La potencia se tabuló cada 500 rpm. El par y el trabajo efectivo se derivan de la misma medición. La cota de lectura de ±0,2 kW equivale a ±1,04 J/ciclo a 11500 rpm y excluye sesgo del banco.
- Configuraciones de Fig. 9 en `../real-engines/configurations/X30-*-trazado-fig9-sweep.json`. Reconstrucciones de conductos y restricción con las hipótesis y huellas descritas en `../real-engines/REPRODUCIR.md`. Los planos de presión del banco, su incertidumbre y el combustible caracterizado siguen pendientes. La simulación opera con iso-octano, `rich UV` parcial y `ports-v4` según el sello del resultado.
- Una lectura de potencia mide la combinación de trabajo indicado y pérdidas mecánicas. Para estimar trabajo indicado se necesita presión de cilindro referida al PMS y volumen. Con ello y par al plano de freno se puede inferir pérdida mecánica. Caudal de aire y de combustible, un trazador de gas fresco o HC/O₂/CO₂ de escape y residuales permiten distinguir aire entregado, carga atrapada y cortocircuito. Termopares de pared, temperatura de gases y productos incompletos en el escape ayudan a separar calor cedido de energía química remanente. Presiones sincronizadas antes y después de la restricción, en el puerto y aguas abajo, con medición de temperatura, separan fase y amplitud de la onda.
- El factor de escape y las variantes de pared, barrido y combustión ya se modificaron en la campaña energética. Sus resultados se reutilizan para sensibilidad y no se ofrecen como reserva independiente. El ensayo diferencial Junior−Senior requiere certificar montaje, Cd direccional y ausencia de otros cambios entre sesiones.

## Alternativa 2T prioritaria

La tesis de Cahoon en Queen’s University Belfast ofrece tres variantes del Greeves 380 con instrumentación en cinco planos, caudal de aire, consumo, carga y respuesta a cambios geométricos. Conserva diámetro/carrera/biela de 82/72/139,7 mm y CR **atrapada** de 6,57/8,3/7,75. El escape abre a 96/96/89° después del PMS. El transfer abre a 115/111/111°. El banco utiliza lumbrera de admisión comandada por pistón y dos primarios de escape que confluyen en el difusor. La admisión de láminas o disco y un escape único sólo permitirían un proxy. El capítulo 2 detalla transductores y calibres. La precisión de presión se estima en torno a ±3% de escala completa y se describen errores de resonancia en el conducto de toma. El capítulo 4 incluye las comparaciones experimentales de presión, aire y rendimiento. Selección para una futura validación primaria 2T de ondas e intercambio. Reservar Mk II/Mk III al definir la reconstrucción de Mk I y cotejar los planos instrumentados antes de ajustar.

[W. L. Cahoon, tesis y archivo](https://pure.qub.ac.uk/en/studentTheses/unsteady-gas-flow-through-a-naturally-aspirated-two-stroke-intern/)

El motor arrastrado de UMP/USQ aporta una presión de 9,282 bar a 1061 rpm y contorno de presión por el lado de carga. La coincidencia publicada pertenece a su CFD y la instalación requiere documentar la alimentación presurizada. Es candidato a componente o contraste de arrastre sujeto a recuperación de geometría.

[Motor arrastrado de UMP/USQ](https://umpir.ump.edu.my/id/eprint/1276/)

El banco Maxter trae cuatro repeticiones y barras al 95% en las figuras 2 y 6. El Cd de la figura 2 divide por área de pistón y el Cf de la figura 6 por área de lumbrera descubierta, ambos con densidad de remanso. El banco fija el caudal de máxima apertura en 0,05 kg/s mediante un salto de presión. Para transferir al operador Dino2 hacen falta la presión total/estática por montaje y el área descubierta por punto. El CFD de barrido del artículo no suministra medidas de carga atrapada. 

[Masi et al., Universidad de Padua](https://hdl.handle.net/11577/3366819)

## Otros motores

Darmstadt se conserva como control histórico de modelo cerrado, con anclaje de presión al inicio. El banco publicó 800 rpm, 0,95 bar de admisión y 11,5 kg/h de aire (±2%). La tabla 2 de Data in Brief es un contorno obtenido de CFD. LJ465Q conserva el proxy multicilíndrico para sensibilidad de conducto. Para el RSA125 queda la comparación cualitativa de potencia específica y topologías. La cifra a la salida de caja requiere medir o caracterizar pérdidas de transmisión para cotejar con cigüeñal.

[Banco TU Darmstadt](https://www.rsm.tu-darmstadt.de/home_rsm/events_3/darmstadt_engine_workshop/index.en.jsp) · [LJ465Q](https://doi.org/10.1155/2021/6673612)
