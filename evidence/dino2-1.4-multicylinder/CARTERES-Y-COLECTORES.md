# Cárteres, colectores y redes 2T/4T

## Cárteres 2T

Un cárter individual puede asociarse a un único pistón y su volumen instantáneo sigue su geometría declarada. Si varios pistones desplazan un volumen compartido, el volumen debe ser un estado geométrico de grupo: `V(t)=V_clearance+Σᵢ ΔVᵢ(t)` solo cuando las áreas/pistones realmente limitan el mismo volumen y las orientaciones de movimiento están definidas con signo. No se deben sumar resultados de simulaciones independientes. Verificar volumen mínimo, trabajo `−∫p dV`, masa/especies/energía y flujos de cada entrada/salida concurrente.

La configuración generalizada 2T ahora crea un inventario único de especies, energía interna y marcador fresco dentro del vector ODE conjunto. Todos los reed, transfer y boost de los cilindros conectados consultan la misma composición, temperatura y presión. Cada cara aporta flujos firmados al mismo derivado; el término de trabajo común se suma por pistón como `−p dVcᵢ/dθ`, equivalente a aplicar `−p dVcompartido/dθ` una vez. El estado común participa en periodicidad, reinicios y balance global. `Validate()` comprueba una condición inicial común, volumen muerto positivo y volumen total positivo durante el giro.

Prueba focalizada `--generalized-2t sharedcase`: un control sellado de dos pistones confirmó que 180° reduce, pero no anula, el bombeo con biela finita (15.705 cm³ contra 249.63 cm³ en fase); RK4 integró compresión y expansión por 43.5783 J con residuo neto energético `1.41e-7 J`. Luego el L2 2T en fase convergió como motor completo en 48 ciclos, residuo `1.27977e-4`, balances globales `9.97e-19 kg`, `5.68e-14 J` y `−1.92e-18 kg` de trazador. Ambos trazos comparten la misma presión instantánea. El control independiente convergió en 53 ciclos y produjo 5217.66 W frente a 5177.54 W compartido. Log: `runs/sharedcase-sealed.log`.

El cárter compartido ya es ejecutable para esta topología 2T con reed y transfers estándar, pero la aceptación sigue parcial. A 180° el volumen común solo oscila `15.7 cm³` pico-a-pico frente a `249.6 cm³` con pistones en fase: la geometría casi cancela el bombeo. El L2 compartido a 180° no alcanzó periodicidad en 160 ciclos (`7.89e-3` dominado por energía de celda de escape); subir el presupuesto a 400 redujo el residual a `4.63e-3`, pero no convergió. El caso compartido no acelerado y el de frontera a presión tampoco convergieron; Anderson probó 160 evaluaciones y descartó cinco reinicios. El control independiente a 180° sí convergió. No se declara periodicidad ni potencia para ese caso compartido. Queda pendiente examinar flujos simultáneos en sentidos opuestos, escapes auxiliares con cárter común, reinicio desde checkpoint y otras geometrías/fases. Componentes no admitidos siguen sujetos a sus validadores actuales.

## Colectores

Admisión y escape se asignan por cilindro a red individual, común, de bancada o fila. Un colector 0D compacto modela presión común y mezcla, pero no pérdidas 3D de bifurcación. Una red 1D conserva longitudes y fases de onda por rama. Las uniones 4-1, 4-2-1 y 6-1 son topologías distintas que se deben armar con nodos/conductos explícitos; una agrupación de cilindros a un solo volumen no sustituye longitudes de primarios y secundarios.

En 4T, los pulsos compartidos deben emerger del estado de colector común. En 2T, escapes auxiliares, ramas y powervalve conservan el alcance científico propio de cada modelo; combinar opciones nuevas requiere demostrar compatibilidad y balances.

## Datos por cilindro

Los canales de cilindro pueden diferir en geometría, eventos, válvulas/lumbreras y ramales. Las condiciones de contorno de un grupo común deben declarar coherencia de especie, temperatura y presión exterior. No se copiará silenciosamente el primer cilindro como estado válido para todos si la interfaz permite diferencias.

Estado: cárter 2T con inventario común implementado y probado en sealed L2 y motor periódico L2; red 4T explícita a colectores agrupados implementada. Las topologías de componentes en serie y aceptación amplia permanecen abiertas.
