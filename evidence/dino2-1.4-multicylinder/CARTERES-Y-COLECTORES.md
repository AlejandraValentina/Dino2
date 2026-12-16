# Cárteres, colectores y redes 2T/4T

## Cárteres 2T

Un cárter individual puede asociarse a un único pistón y su volumen instantáneo sigue su geometría declarada. Si varios pistones desplazan un volumen compartido, el volumen debe ser un estado geométrico de grupo: `V(t)=V_clearance+Σᵢ ΔVᵢ(t)` solo cuando las áreas/pistones realmente limitan el mismo volumen y las orientaciones de movimiento están definidas con signo. No se deben sumar resultados de simulaciones independientes. Verificar volumen mínimo, trabajo `−∫p dV`, masa/especies/energía y flujos de cada entrada/salida concurrente.

La configuración generalizada 2T inspecciona la geometría del volumen conjunto, pero no dispone aún de un inventario de masa/energía compartido. `Validate()` ahora rechaza explícitamente esa opción con la causa hasta que exista el estado termodinámico común; no se ejecuta un cálculo que interprete cámaras separadas como una sola.

## Colectores

Admisión y escape se asignan por cilindro a red individual, común, de bancada o fila. Un colector 0D compacto modela presión común y mezcla, pero no pérdidas 3D de bifurcación. Una red 1D conserva longitudes y fases de onda por rama. Las uniones 4-1, 4-2-1 y 6-1 son topologías distintas que se deben armar con nodos/conductos explícitos; una agrupación de cilindros a un solo volumen no sustituye longitudes de primarios y secundarios.

En 4T, los pulsos compartidos deben emerger del estado de colector común. En 2T, escapes auxiliares, ramas y powervalve conservan el alcance científico propio de cada modelo; combinar opciones nuevas requiere demostrar compatibilidad y balances.

## Datos por cilindro

Los canales de cilindro pueden diferir en geometría, eventos, válvulas/lumbreras y ramales. Las condiciones de contorno de un grupo común deben declarar coherencia de especie, temperatura y presión exterior. No se copiará silenciosamente el primer cilindro como estado válido para todos si la interfaz permite diferencias.

Estado: diseño de dominio y límites iniciales; falta aceptación del caso de cárter compartido y las topologías generalizadas de colector.
