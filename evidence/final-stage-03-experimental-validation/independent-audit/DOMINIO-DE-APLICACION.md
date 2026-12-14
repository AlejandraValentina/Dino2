# Dominio de aplicación de Dino2 (2T)

| Uso | ¿Suficientemente útil? | Condiciones |
|---|---|---|
| Comparar diseños | **Sí** | Misma configuración congelada y misma malla en ambas ramas; reportar bandas. Es el uso con mejor respaldo (diferenciales X30 Junior−Senior y C−D limpios por construcción) |
| Estimar tendencias | **Sí** | Dirección de cambios (régimen, escape, geometría declarada) con la salvedad de que la forma puede desplazarse (X30 previo: pico +1 000/+2 500 rpm) |
| Optimizar geometrías | **Parcialmente** | Escape y régimen: tendencias útiles sin plateau Cda (>25 % fuera de dominio invalida la certificación). Transfers: solo exploratorio con `JetReach`; la orientación real no está caracterizada en ningún motor de la campaña |
| Estimar potencia y par | **No, en absoluto**, salvo motor caracterizado | Con perfil, Cd y Wiebe medidos del motor: objetivo de etapa 3 ±10 %/±250 rpm por verificar en la campaña. Con priors (Scre + Cd Estimated): orden de magnitud, no estimación |
| Diseñar preliminarmente motores nuevos | **Comparativo** | Dimensionar conceptos y descartar alternativas con bandas; nunca «perfil automático» desde geometría (correlación geometría→SEv no identificable con los datos públicos) |

Dominios físicos y de entrada:

- Régimen y geometría acotados por los casos con datos: 2T monocilíndrico con
  láminas estáticas y escape de expansión (Cartwright 125, X30 125); disco
  rotativo solo como alternativa declarada. Admisión por pistón (Greeves): fuera
  de dominio (sin subsistema).
- Barrido: SR dentro del dominio del perfil usado (Scre/Yamaha6/Yamaha14 ≤1,8/
  medido/CFD ≤1,199 según el caso); SR a presión instantánea ≈ definición
  ambiente solo si la entrega promedia ~1 atm.
- Cd: dentro del casco medido si hay mapa; con escalar, banda ±0,05–0,10 y
  sensibilidad obligatoria. Plateau: solo exploratorio señalizado.
- Combustión: parámetros declarados por motor; φ de oxidación parcial ≤25/17;
  sin predicción de detonación.
- Numérica: malla habitual 24/runner con verificación 24→48 reportada;
  12 solo exploración; 96 solo contraste puntual. APTO CONDICIONADO de la etapa 1.
- Fuera de dominio: motores 4T (LJ465Q y TCC-III son contrastes parciales de
  subsistemas, no validación 2T), multicilíndricos sin perfil por cilindro,
  y cualquier uso que requiera geometría por runner no publicada.
