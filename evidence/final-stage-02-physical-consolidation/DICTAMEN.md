# Dictamen de la etapa 2 — Consolidación física

**Dictamen: APTO CONDICIONADO para iniciar la validación experimental (etapa 3).**

Selección congelada (detalle en `MODELOS-PREDETERMINADOS.md` y `MATRIZ-MODELOS.csv`):

- Barrido Blair 1990 incremental con extracción protegida; perfil medido del
  cilindro cuando exista (`Measured` > derivado > CFD experimental) y, en su
  ausencia, prior genérico `Scre` declarado. Histórico y jet–bulk quedan como
  legacy no predeterminado; extracción por volumen, cota diagnóstica;
  `JetReach`, experimental.
- Wiebe prescrita explícita sin renormalización oculta; prohibido el escalado
  4T (Metghalchi–Keck) en 2T y el ajuste contra potencia.
- Hohenberg zonal firmado por defecto; Annand experimental (la anomalía
  Cartwright C/D persiste a paso fino y no se resuelve con la evidencia
  disponible: queda como contraste reservado, no como criterio de elección).
- Fricción Blair 1996 motocicleta como prior en nuevos (±50 %), legacy para
  compatibilidad y FMEP medida.
- Cd por contrato: mapa medido con `Throw` (Cda solo escape) o escalar
  `Estimated` con banda; plateau solo exploratorio y contado.
- Lámina estática por defecto; dinámica, disco, bocas radiativa/radial:
  experimentales declarados.

Condiciones (no subsanables sin evidencia nueva, se trasladan a la etapa 3):

1. Numérica APTO CONDICIONADO (etapa 1): no hay convergencia espacial formal;
   presets 12/24/48 con verificación obligatoria y 96 solo puntual.
2. Sin perfil medido del cilindro ni Cd medido, Dino2 predice tendencias y
   comparaciones, no potencia absoluta certificable.
3. La CFD disponible respalda mecanismos (orientación, participación parcial
   del núcleo) sin calibrar ningún coeficiente del solver reducido.
4. Cartwright y X30 ya están vistos: su papel es de calibración; el contraste
   independiente descansa en Cartwright C, X30 Junior, Greeves Mk II/III y
   TCC-III (subsistema), ninguno ajustable.

No equivale a validación experimental de ningún motor. La etapa 3 no se inicia
automáticamente con esta entrega: requiere antes las partidas C1–C10 de
`PLAN-CODEX.md` (o su renuncia documentada) y la congelación de entradas de
`PLAN-VALIDACION.md`.
