# Validación de arquitecturas

## Estado de pruebas

La compilación Release y `scripts/verify.ps1` terminaron correctamente en el estado inicial de trabajo. Luego se ejecutaron pruebas focalizadas generalizadas con salidas crudas en `runs/`.

## Matriz de casos

| Caso | Verificación mecánica | Gases completos | Persistencia/UX | Estado |
|---|---|---|---|---|
| L4 | cinemática template; referencia independiente completa pendiente | red común sintética convergida | pendiente | numérico parcial |
| L6 | cinemática template | red común sintética convergida; inversión de orden preservó trabajo | pendiente | numérico parcial |
| V4 2T pines compartidos | balances A/B y simultaneidad conservados en plantilla | simulación sintética con eventos simultáneos periódica | proyecto externo no tocado; persistencia 1.4 pendiente | numérico parcial |
| V6/V8/V10/V12/V16 | plantillas disponibles; V12 mecánica/orientación y fases visibles desde Desktop | V8 y V12/V16 con redes por bancada; V12 además simulado desde Desktop a 4000 RPM | V12 `.d4m` con B1 editada, colectores y trazas reabierto | V12 numérico/persistencia aprobado; aceptación amplia pendiente |
| B4/B6 | B4 true boxer distinguido de V180; B6 template generado | B4 sintético con grupos compartidos | pendiente | numérico parcial |
| W12 cuatro filas | cuatro ejes; diagrama y fases visibles; split-pin tiene plantilla explícita separada | red sintética por macro-bancada y W12 Desktop convergidos a 4000 RPM | `.d4m` guardado/reabierto con doce trazas; split-pin editado y guardado aparte | W12 genérico aprobado en flujo sintético; no es cigüeñal comercial |
| W16 cuatro filas | plantilla visible; referencia mecánica independiente pendiente | red sintética por macro-bancada convergida a 4000 RPM | persistencia Desktop aún no simulada para W16 | numérico parcial |

## Criterios analíticos

Comparar el estado por cilindro y las sumas globales contra un script independiente de la implementación productiva. Informar error máximo/rms y tolerancia por magnitud. La solución de slider-crank debe usar biela finita, y las aproximaciones de balance armónico deben identificarse como aproximaciones. Comprobar propiedades al permutar cilindros y al sumar eventos simultáneos.

## Alcance científico

Una arquitectura que se valida cinemáticamente no queda por ello validada como red gaseosa. Un proyecto que calcula potencia con plantillas genéricas no constituye validación experimental ni prueba el diseño real de un cigüeñal.
