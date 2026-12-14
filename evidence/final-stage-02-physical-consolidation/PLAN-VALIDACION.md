# Plan de validación experimental (etapa 3) — conjunto cerrado

Congelado antes de ejecutar la campaña. Ningún caso reservado se usa para
ajustar; ningún parámetro se ajusta contra potencia sola. Este plan no ejecuta
campañas ni ajusta modelos.

## Clasificación de casos

| Caso | Rol | Datos disponibles | Magnitudes comparables | Limitación que impide validación plena |
|---|---|---|---|---|
| Cartwright 125 D (Blair 1996, 11 740 rpm) | **Referencia / calibración permitida** (ya vista en toda la investigación; no es ciega) | `p(θ)` Fig. 5.33, presión de escape a 100 mm Fig. 5.32, GPB, TE≈0,68±0,03 | `p(θ)` compresión/expansión (sesgo/RMSE por fase), pico y fase, potencia, TE solo con denominador declarado, T donante escape (plano por declarar) | Denominador de TE ambiguo; atrapado sin medida directa; Cda en plateau 76–79 % |
| Cartwright 125 C | **Reservado de contraste** (difiere de D solo en el mapa Cda del escape) | Idem D | El contraste C−D aísla Cd/térmica: reproduce o refuta la anomalía Annand C/D sin ajustar | Comparte motor y sesión con D; no es independencia total |
| IAME X30 Senior | **Referencia / calibración permitida** (ya vista; excluida de validación independiente, protocolo 13) | Potencia 6.500–16.000 rpm (Ortenzi Fig. 10, ±0,2 kW de lectura) | Potencia al freno, régimen de pico, forma de curva | Geometría interna por runner no publicada (longitudes/secciones); sin `p(θ)`, DR/TE ni Cd medidos: validación solo parcial de potencia |
| IAME X30 Junior | **Reservado de contraste** (diferencial por restricción de escape 22,7 frente a 39 mm) | Potencia idem; restricción documentada | Senior−Junior por régimen (±0,4 kW de lectura en la diferencia); desplaza el pico sin tocar combustión | Idem geometría; λ/avance publicados son parámetros del modelo ajeno, no mediciones |
| Greeves 380 Mk I/II/III (Cahoon, QUB) | Mk I: **referencia de diseño**; **Mk II y Mk III reservados** (respuesta a la geometría) | 41 puntos de potencia (13+14+14), bore/carrera/biela, CR atrapada 6,57/8,30/7,75, EVO/IVO/TFO, dos escapes primarios, presiones en 5 planos en la tesis (no extraídas) | Potencia y desplazamiento del máximo entre variantes; `p(θ)` si se extrae de la tesis | Admisión por pistón (sin subsistema en Dino2: proxy), escape doble (unión a media longitud), sin Cd ni áreas finas, sin incertidumbre por punto |
| LJ465Q | **Solo validación parcial / proxy** (I4 4T atmosférico, 65,5×78 mm, CR 9) | Geometría parcial, potencia/par/BSFC publicados | Sensibilidad de conductos y multicilíndrico; nunca validación 2T | Es 4T: no valida barrido, combustión 2T ni fricción 2T; errores publicados son del modelo ajeno |
| TCC-III (arrastre, `p(θ)` OpenFOAM/tabla A2) | **Reservado de subsistema** (4T sin combustión, 800 rpm) | `p(θ)` 0–719,5° cada 0,5°, geometría/eventos A1; curva fuera de toda entrada | Compresión/expansión cerrada, bombeo, trabajo indicado; contraste Cd/pared/CR a sesión no emparejada | Sesión de la curva no identificada; sin caudal simultáneo; no valida subsistemas 2T de intercambio |

Fuera del conjunto (no abrir en la etapa 3 sin decisión expresa): RSA125
(potencia a caja, proxy ya ejecutado), Screamer III (curva normalizada),
Maxter (Cd útiles para Cd, barrido solo CFD ajeno), Honda RS125 (texto
completo pendiente), Darmstadt (control histórico anclado en un punto).

## Congelación y criterios de aceptación

1. Antes de la primera corrida de la etapa 3: congelar predeterminados
   (`MODELOS-PREDETERMINADOS.md`), malla habitual 24 con verificación a 48,
   y entradas por caso con procedencia y SHA-256. Toda desviación posterior
   se registra como recalibración y retira el caso del contraste.
2. Calibración permitida solo en Cartwright D y X30 Senior, y solo contra el
   observable propio de cada parámetro (`p(θ)` para combustión/térmica,
   potencia+DR/TE para barrido, motored para fricción). Prohibido ajustar
   fricción o fase de combustión para absorber un error de barrido.
3. Contraste en reservados sin retocar: Cartwright C, X30 Junior (y el
   diferencial Senior−Junior), Greeves Mk II/III, TCC-III `p(θ)`.
4. Criterios por observable (no escalar único): potencia de pico ±10 % y
   régimen de pico ±250 rpm en cruce entre motores sin ajuste; en los casos
   de referencia, sesgo y RMSE de `p(θ)` por fase (admisión/compresión/
   expansión/escape) sin realinear ceros ni picos; TE solo con denominador
   explícito entre las cuatro definiciones exportadas; fracción de muestras
   Cda en plateau reportada (si >25 %, el caso no certifica el escape).
5. Veredictos por dominio (motor, régimen, observable): `VALIDATED` exige
   incertidumbre experimental declarada + propagación de entradas + error
   numérico estimado; si el exceso sobre el criterio persiste tras propagar,
   `FAILED`; en caso contrario `NOT VALIDATED` con causa. Nunca «validado»
   en general.
6. La campaña completa no se ejecuta en esta etapa; la etapa 3 empieza por
   Cartwright D/C (subsistemas con `p(θ)`) y el diferencial X30.
