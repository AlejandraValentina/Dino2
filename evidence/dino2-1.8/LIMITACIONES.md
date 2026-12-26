# Limitaciones técnicas y científicas

## Identidad predictiva

- TCC-III: curva y geometría no están enlazadas a una sesión completa de banco con incertidumbre/condiciones sincronizadas.
- X30 Senior/Junior: comparación de potencia digitalizada y reutilizada durante desarrollo; no es holdout; cuatro Junior superiores quedan fuera de dominio.
- No se dispone de campaña equivalente e independiente para la validez global del 4T o 2T. Bancos de componentes y referencias analíticas verifican componentes/métodos, no exactitud integral del motor.

## Física de orden reducido

- El 4T es 0D de cilindro con válvula/tobera idealizada, pseudoaire y combustión fenomenológica configurable. El gas path 1D no contiene una CFD de cilindro.
- El 2T agrega especies, cárter, barrido por zonas/correlaciones y ductos 1D, pero no resuelve el campo transversal 3D ni la atomización/cámara completas.
- Transferencia térmica, fricción, descarga, perfiles de alzada, mezcla, crevices, fuga y límites de banco necesitan datos por motor para identificación.
- Turbina genérica tiene supuestos declarados (gas congelado, adiabático, eficiencia impuesta); sin mapa de componente no equivale a modelado de rueda del fabricante.
- Elementos de red sin ecuaciones se rechazan explícitamente; no se convierten a colectores ficticios.

## Numérico y recursos

- Los resultados están condicionados por malla/paso, tolerancias, inicialización y periodicidad. Un punto no periódico o `DiscretizationSensitive` no se debe presentar como curva estable.
- El refinamiento TCC es pequeño para ese observable/caso solamente. El caso T09 2T intermedio no converge en evidencia heredada.
- El W12 turbo tuvo asignación acumulada alta en la prueba heredada; falta medir de nuevo y hacer perfil A/B.
- Una campaña de tests de calibración 2T consume varios minutos sin publicar etapas en su versión inicial. Se añadieron hitos temporales al test; la nueva compilación debe confirmar que el diagnóstico no cambia resultados.

## Datos, interfaz y portable

- Un Wizard puede registrar valores estimados y crear proyectos; eso no da trazabilidad experimental automática.
- Automatización WPF no reemplaza prueba visual manual en escalas/DPI/accesibilidad y un ciclo completo de interacción humana.
- La integridad de un paquete 1.7.1 no demuestra integridad de un nuevo portable 1.8. Se requiere compilar/publicar, generar manifiesto, calcular SHA-256 y correr smoke sobre la extracción real.

## Clasificación final

Dino2 es un simulador de ingeniería 0D/1D original útil para explorar comportamiento del modelo en dominios declarados. La evidencia aquí no sustenta garantía de potencia real, seguridad de motor, certificación ni equivalencia predictiva con simuladores comerciales.
