# Portable Dino2 3.0

Stage16 de fuente pasó (`STAGE16_REGRESSION=PASS`, exit 0; ver `STAGE16.stdout.log`). Falta publicar el ZIP desde el commit limpio final y verificarlo extraído. La publicación debe corresponder al commit limpio de producto, incluir documentación de `docs/dino2-3.0/`, ejemplos, avisos, `RELEASE.json` y `SHA256SUMS.txt`, y registrar SHA-256 externo.

La verificación debe extraer en carpeta separada, contrastar cada entrada del manifiesto, ejecutar Desktop y CLI, reproducir 2T/4T/multicilindro/continuación/calibración y probar exportaciones. Los tests sintéticos se clasificarán como verificación numérica. La pantalla/arranque no certifica validación experimental.
