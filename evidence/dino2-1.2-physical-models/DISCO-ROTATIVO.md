# Disco rotativo — consolidación

Modelo existente revisado (`RotaryIntake.cs`): ventana anular sectorial
arrastrada a velocidad de cigüeñal. Ley de área trapezoidal al barrer la
ventana sobre el puerto: rampa de subida durante la anchura de ventana,
meseta y rampa de bajada, con duración `Wrap(Cierre−Apertura)` que admite
aperturas que atraviesan 0°. Cd directo e inverso separados; acoplamiento
con conductos/cárter idéntico al de láminas (superficie de admisión).

Verificación previa a cualquier ampliación (pruebas nuevas):

- Área cero en apertura y cierre, rampa lineal con cruce por 0°
  (apertura 350°, cierre 170°: área a 20° = sector × 30°), meseta igual a
  la ventana completa.
- Duración con envoltura = 180° en ese caso.
- Rechazo de configuración con ventana mayor que la duración.

No se encontró deficiencia que exigiera cambiar la ley de área; los únicos
cambios son de visibilidad del contrato (`DurationDeg` y `Validate`
públicos para las herramientas/pruebas). Consolidación hecha en la
pestaña «Admisión y combustión»: editor con apertura/cierre, radios,
anchura de ventana y Cd directo/inverso, lectura del área instantánea al
ángulo del deslizador de Lumbreras y aplicación al proyecto abierto
(excluye lámina dinámica y mapas, como ya exigía la validación).

Matriz de aceptación: el caso de demostración (300°→120°, ventana 70°) es
periódico a 5 000 rpm (63 ciclos) pero rinde poco (1,77 kW) porque la
sincronía aprovechable con el conducto de 140 mm de la base no es la de
ese disco: es un dato de emparejamiento, no un fallo del modelo — el disco
exige diseñar fase y conducto conjuntamente (RSA125 es la referencia de
aplicación documentada en la biblioteca; su geometría completa no consta
y no se ha copiado).

Clasificación: **ALTERNATIVO** (verificado numéricamente; sin validación
experimental propia en esta etapa — verificación ≠ validación).
