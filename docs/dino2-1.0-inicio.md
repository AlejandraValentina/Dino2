# Inicio rápido de Dino2 1.0

1. Extraé el ZIP completo en una carpeta con permiso de escritura. Abrí **Dino2.Desktop.exe**. La distribución incluye .NET 10 para Windows x64.
2. Elegí **Motor 2T**, **Motor 4T** o uno de los dos módulos **Multicilíndrico** en el panel izquierdo. En pantallas estrechas el panel muestra iconos con ayuda contextual.
3. Pulsá **Nuevo proyecto** o **Abrir…** y elegí un ejemplo de la carpeta **examples**. Para aprender el flujo, usá **2t-125cc-dino2-1.0.json** o **4t-physical-stage12.json**.
4. Revisá el diámetro, la carrera, la biela, la compresión y el intervalo de RPM. Pulsá **Simular** o **F5**. La barra inferior informa el estado y permite cancelar.
5. Inspeccioná **Curvas** y **Resultados**. Seleccioná un régimen periódico para ver su ciclo. **Exportar…** genera CSV. El menú contextual del gráfico permite guardar PNG.
6. Para comparar diseños, conservá el resultado como A, editá un parámetro, simulá B y abrí **A/B**. Guardá el proyecto con ambas configuraciones antes de cerrar.

La potencia calculada depende de los modelos, la geometría y las entradas. SCRE es un prior genérico de barrido. La periodicidad indica que el ciclo se repite en el modelo. La aptitud experimental se evalúa por separado.

[Manual de configuración y resultados](dino2-1.0-manual.md)
