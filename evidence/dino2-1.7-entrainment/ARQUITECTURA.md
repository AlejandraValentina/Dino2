# Arquitectura y límite de aceptación

La nueva biblioteca reusable está en `src/Dino2.Core/Combustion/`:

1. Geometría explícita de cilindro equivalente y centro/radio esférico.
2. Intersección de superficie de llama y volumen encerrado con culata, pistón y pared lateral.
3. Estado de masa independiente para mezcla disponible, incorporada y quemada.
4. Consumo exponencial exacto durante cada paso para tasa de incorporación constante.

La biblioteca no decide la turbulencia, kernel, composición, temperatura de zona, especies, transferencia térmica o energía química. No crea un modelo completo por composición de estos submodelos.

La interfaz compartida es adecuada para ser llamada por 2T y 4T, pero aún no hay adaptadores conectados. Las soluciones actuales de ambos anfitriones tienen estados diferentes; el 4T de especies/reactivo y el 2T periódico no comparten actualmente un estado homogéneo de dos zonas. Añadir adaptadores a esas rutas sin resolver el volumen común, trabajo de presión y transferencia entre zonas dejaría un acoplamiento incompleto.

Por ello se conserva el rechazo del entrainment histórico. Wiebe sigue siendo la opción predeterminada, MK conserva su camino existente y no se aplica un fallback silencioso.
