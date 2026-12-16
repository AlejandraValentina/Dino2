# Equilibrado, momentos y par

## Ecuaciones de referencia

Para cada cilindro i con desplazamiento sᵢ(ψᵢ), velocidad angular constante ω y masa alternativa mᵢ:

- `aᵢ = ω² sᵢ″(ψᵢ)`
- `Fᵢ,inertia = −mᵢ aᵢ eᵢ`
- `Fᵢ,gas = (pᵢ−p_ref) Aᵢ eᵢ`, si la presión y referencia están declaradas
- `Fᵢ,rot = Uᵢ ω² [cos/sin(θ+φᵢ)]` en el plano de manivela para desbalance Uᵢ declarado
- `F_total=ΣFᵢ`; `M_O=Σqᵢ×Fᵢ`
- `T_gas=ΣFᵢ,gas·(dsᵢ/dψᵢ)`; `T_inertia=Σ(−mᵢaᵢ)(dsᵢ/dψᵢ)`

Los signos deben seguir el convenio de fuerza y eje del cilindro. La potencia ideal indicada surge de `T_gas·ω`; la potencia al freno requiere pérdidas declaradas. Una suma escalar de fuerzas no da el desequilibrio vectorial ni el rocking moment. En el límite de biela infinita, `a≈rω²(cos ψ+(r/l)cos 2ψ)` aproxima términos de primer y segundo orden. Con biela finita, conservar la derivada exacta.

## Verificación local registrada

El modo `--generalized-mechanics` del arnés comprobó las normalizaciones V4 contra el modelo legado: Arquitectura A = √2 veces la amplitud primaria monocilíndrica y B = 2 veces. También distinguió B4 true boxer de V180 de muñequilla compartida y comparó posición/velocidad/aceleración de un cilindro con diferencias finitas independientes. Se comprobó catálogo cinemático de plantillas hasta 16, pero la secuencia de intervalos equidistantes de una plantilla no valida el balance real de W12/W16.

No existe todavía en esta evidencia una referencia independiente completa de los momentos 3D para las doce geometrías/fases del W12, ni se declara cálculo estructural, dinámico torsional, resistencia o fatiga. Contrapesos, masas de biela rotativa, cojinetes y flexibilidad son datos separados y no se inventan.

## Par instantáneo

Separar par indicado instantáneo por presión, par de inercia por piezas alternativas y oscilaciones por masas rotativas declaradas. Reportar por cilindro y total; el promedio por ciclo debe corresponder al trabajo integrado (`W=∫T dθ`). La velocidad de giro impuesta excluye torsión/variación dinámica del cigüeñal. El resultado actual `GeneralizedBalance` calcula torque de inercia y un rango de fase; cada demanda de par de gas requiere una función de presión/fuerza por cilindro con fase termodinámica alineada.
