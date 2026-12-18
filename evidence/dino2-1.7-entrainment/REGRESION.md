# Regresión

`scripts/verify.ps1` se ejecutó sobre el código final, Release y con Desktop habilitado. `global.json` exige SDK 10.0.100; inicialmente solo había SDK 9.0.312 instalado. Se instaló SDK 10.0.100 en carpeta temporal del sistema y no se cambió la configuración del repositorio.

Resultado: `VERIFY_EXIT_CODE=0`, build con 0 advertencias/errores. Pasaron versión centralizada, flujos Desktop L4/V8/W12/2T turbo, 62 grupos Dino2.Core/Storage (incluido entrainment), 25 grupos 4T, 20 reactivos, 7 estudios, pruebas 2T, redes, sensibilidad L4/V8 y Desktop turbo agrupado, Desktop 4T, generalizado y sobrealimentación, y CLI Otto/4T/2T. Versionado: 1.7.0.0 y `Dino2 1.7` visible en el shell. Los tiempos por etapa están en `verify-full.log`. Los logs de corridas preliminares con dos aserciones de prueba corregidas se conservan como `verify-preliminary*.log`.

La regresión preserva la cobertura de 1.6. **No verifica integración física del entrainment**: los únicos tests nuevos son componentes de geometría y evolución de masa; la función de motor sigue bloqueada.
