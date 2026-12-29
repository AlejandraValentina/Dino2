# Wizard y UX

Se añadió selector Guiado/Avanzado; guiado es el modo inicial y muestra campos principales. Avanzado expone controles tipados del paso. El cambio conserva la sesión. Revisión declara procedencia de datos guiados, referencia/incertidumbre disponibles y secciones heredadas.

Smoke: `dotnet run --project tests/Dino2.Desktop.Tests -c Release -- --wizard-smoke artifacts/dino2-2.6/wizard-smoke-rerun-20261229`; exit 0, 11 PASS. Intento anterior reutilizó archivo de salida existente y falló; repetición con destino limpio pasó.

Desktop turbo comprobó 1366×768, 1920×1080 y ventanas auxiliares 1150×680 en L4/V8/W12 y 2T. No cubre escala Windows 125/150/200%, contraste automatizado ni auditoría completa de teclado. No se declara accesibilidad completa.
