# Manual de usuario Desktop

## Crear, abrir y guardar

Abra el Wizard desde la shell, elija 2T o 4T, complete las pantallas de datos y revisión, y cree un documento editable. Los campos estimados no deben confundirse con geometría medida; guarde el proyecto en una ruta elegida por usted. Los ejemplos incluidos permiten iniciar sin datos de usuario.

Use los accesos de la shell para motor 2T, motores multicilindro, 4T, Design Tools, estudios/optimización y calibración. Los nombres exactos visibles dependen del flujo admitido. Antes de ejecutar, revise régimen, paso, geometría, condiciones de frontera y estado de convergencia.

## Resultados

Resultados de solver, optimización, revalidación y validación experimental son productos distintos. Revise estados por punto; conserve fuera de dominio y no convergidos en el informe. Use unidades en el encabezado de cada curva/CSV. Compare A y B con la misma malla y condición.

## Exportar

Use la acción de exportación del editor correspondiente. CSV conserva datos tabulares; DXF de leva/cono es 2D y no representa un sólido, ensamble, resistencia ni aptitud de fabricación. El informe de calibración mantiene identificadores, procedencia y clase de datos.

Para perfiles específicos, siga los tutoriales de 2T, 4T, optimización, CAD y calibración.

La captura siguiente procede del smoke de la ventana Desktop 3.0 y muestra la pestaña de cámaras de expansión con el caso de ejemplo incluido:

![Design Tools: cámara de expansión y dimensiones calculadas](../capturas/design-tools-escape.png)

Las demás capturas de Design Tools están en `docs/capturas/` y su SHA-256 se registra en `evidence/dino2-3.0/ACCESIBILIDAD-Y-ESCALADO.md`.
