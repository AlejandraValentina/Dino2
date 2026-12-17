# Persistencia de turboalimentación

El proyecto generalizado 4T guarda los ejes y los enlaces físicos con su componente real. Las tablas de ambos mapas permanecen en el proyecto con metadatos y referencias. La prueba Desktop L4 reabre las curvas y los puntos operativos junto con los ledgers de ciclo y el estado de los ejes. `TurbineMap.Metadata` declara su inclusión para el serializador de proyectos que omite propiedades calculadas de solo lectura. Los resúmenes históricos que carecen de la nueva muestra final pueden abrirse mediante el campo opcional.

El proyecto 2T guarda la configuración de turbo medio y su diagnóstico en el resultado del régimen. La ruta combinada guarda también el compresor de barrido. Las propiedades de turbo se omiten cuando son nulas y la revisión científica identifica la nueva física al activarla. Los datos no requieren un archivo de mapas paralelo para reabrir configuraciones válidas.

Las exportaciones de la red 4T agregan `turbo-shafts.csv` y `turbo-components.csv` al ZIP cuando hay ejes turbo. El CSV 2T agrega `turbo_cycle_mean_json` al activar el modelo medio. Los estados 2T fallidos se guardan con diagnóstico y sin punto acoplado.

[Ejemplo L4 turbo cartografiado](../../examples/turbo-l4-mapped.d4m)
