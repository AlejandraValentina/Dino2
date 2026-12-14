# Registro de calibración y contraste reservado

Se utilizaron **0 de las 2 rondas** permitidas. Las configuraciones de la campaña A son la referencia final de cada motor. Los escenarios B quedan archivados como diagnósticos, con sus parámetros y SHA-256 en [SENSIBILIDADES.csv](SENSIBILIDADES.csv) y los proyectos completos en [originales-b.zip](originales-b.zip).

| Parámetro | Caso habilitado | Información necesaria | Decisión |
| --- | --- | --- | --- |
| Perfil de barrido y Cd | Cartwright D | Suministro y atrapamiento con denominador y planos identificados, mapa Cda que cubra la abertura y relación de presiones | Mantener SCRE y el contrato publicado. El contraste de C/D ya permite estimar la sensibilidad a descarga. |
| Fase y ley de combustión | Cartwright D | Presión continua alrededor del PMS de encendido, presión de arrastre o una referencia de CA10/50/90 | Mantener los parámetros del banco previo. Los cuatro nudos de compresión y cinco de expansión dejan sin observar el intervalo próximo al pico. |
| Térmica y fricción | Cartwright D y X30 Senior | Flujo de calor o temperaturas comparables en el mismo plano, y trabajo mecánico independiente o arrastre | Mantener correlaciones. La potencia al eje agrega los efectos de carga, combustión, térmica y fricción. |
| Perfil y combustión X30 | X30 Senior | Trazas de presión, suministro, atrapamiento y geometría de runners | Mantener prior SCRE, ley histórica y transfer agregado. La potencia de la Fig. 10 por sí sola admite explicaciones incompatibles entre sí. |

## Escenarios diagnósticos

- **Cartwright D.** Se pasó de 24 a 48 celdas en admisión y expansión; se contrastaron los perfiles SCRE y Yamaha6, +2° de avance, +10 % del multiplicador Hohenberg, ±0,05 de Cd de transfer y +3 % de presión de depósito de cola. Yamaha6 es un perfil de otra familia y el paso de 3 % de presión es un supuesto de diagnóstico. Ninguno constituye una estimación medida del motor. C menos D cambia el contrato de descarga de escape sin cambiar el resto del proyecto.
- **X30 Senior.** A 11.500 RPM se contrastaron Yamaha6, +2° de avance, Cd de transfer ±0,05 y longitud del conducto de admisión +10 %. La longitud representa una perturbación de la geometría proxy ya declarada. Senior y Junior tienen verificación a 48 celdas en 8.500, 11.500 y 14.500 RPM. Se añadió un punto a 48 en el máximo muestreado de cada curva, 16.000 y 13.500 RPM respectivamente, para verificar el orden de potencia sin repetir las curvas.
- **Fricción.** La banda orientativa del ±50 % del prior de Blair se propagó al eje mediante la diferencia entre potencia indicada y al eje. Se conserva la solución fluidotérmica de A.
- **TCC-III.** Se usó un único refinamiento del integrador de arrastre a paso máximo 0,25° y tolerancias 5×10⁻⁸ y 2,5×10⁻⁷. Los cambios de temperatura de pared a 310,05 K, Cd de admisión a 0,60 y Cd de escape a 0,60 son variantes independientes. La temperatura proviene de una lectura de pared exterior de referencia y ambos Cd son escenarios.

El contraste reservado reutiliza las ejecuciones A de Cartwright C, X30 Junior y TCC-III porque sus entradas, condiciones y código coinciden exactamente con las de cierre. El contraste C/D usa un banco común y X30 Junior comparte arquitectura, publicación y varias hipótesis con Senior. TCC-III había sido examinado previamente. Greeves Mk II/III se conserva como contraste documental reservado por falta de un proyecto representativo.
