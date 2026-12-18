# Dictamen de Dino2 1.7 — maduración física de entrainment

## Resultado de implementación

Se corrigieron las inconsistencias de inventario Me/Mb, volumen de la zona incorporada, contacto de camisa y kernel semilla en el commit B1/B2 `1953e1b`.

Se integró una combustión de dos zonas acoplada al paso aceptado del integrador real en monocilíndrico reactivo 4T y en el anfitrión real 2T, en commits independientes `2c92779` y `f1aeede`. Ambos caminos son opt-in con identificadores propios; Wiebe/MK existentes permanecen disponibles, los valores predeterminados no cambian y no se ofrece selector Desktop.

Las referencias B3/B4 convergieron periódicamente, pero ambas terminaban con combustión incompleta; se conservan sin alteración funcional como regresiones. C1 añade trazas de tasa e inventario, dos opciones explícitas de burn-up, una opción laminar 1977 con dominio propio y cierres correlacionados de turbulencia/escala para 4T. La formulación superficial es una simplificación empírica; no se presenta como implementación exacta de Blizard–Keck/Tabaczynski. C2 añade diagnósticos de reunión conservativa y un punto 4T sintético que alcanza CA10/50/90 con EVO 500°. La evidencia y sus configuraciones están en `VALIDACION-MOTORES-REPRESENTATIVOS.md`.

## Límites de alcance

El punto 4T nuevo es aceptación numérica sintética, no validación experimental: conserva parámetros proxy y no ha pasado todavía una matriz completa de refinamiento/variación de inicialización para este cierre. El motor 2T representativo sigue sin aceptar; las corridas con el cierre alternativo alcanzan el límite de 750 K y se rechazan. Los puntos históricos de 4T/2T siguen incompletos y sus CA50/CA90 permanecen NA. No se fuerza combustión completa.

La suma de calor Hohenberg se divide por fracción volumétrica de zonas. La reunión conserva masa y energía, con saltos de presión y entropía congelada cuantificados en `TRANSICIONES-TERMODINAMICAS.md`; no se añade energía para eliminarlos. La temperatura de la mezcla entrained no es una temperatura independiente de la submasa pendiente. Correlaciones turbulentas y transferencia térmica mantienen limitaciones declaradas. C3 (Blair, multicilindro y sobrealimentación) y C4 (Desktop, persistencia y distribución) no están aceptados ni iniciados: dependen de un punto 2T aceptado y de refinamientos adicionales. La matriz de bloqueos permanece explícita.

La regresión integral posterior al último cambio funcional terminó con código 0 y Desktop habilitado; el resumen está en `REGRESION.md` y la salida completa en `verify-C1-C2-full.log`. No se modificó main, Design Tools, OpenFOAM ni proyectos V4 externos. No se hizo push ni se generó distribución portable, selector Desktop o integración multicilindro de entrainment.
