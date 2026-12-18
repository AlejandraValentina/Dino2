# Inicialización conservativa del kernel

`InitializeWithKernel` calcula el volumen de la esfera centrada recortado por el cilindro instantáneo, estima densidad fresca como masa global/volumen de cilindro, y extrae del estado global la fracción de masa correspondiente al volumen de kernel. La misma fracción se aplica a cada especie. La energía NASA de cada nueva partición se vuelve a evaluar a la temperatura global instantánea.

Inicializa `Me` con la masa transferida al segundo compartimento, `Mb=0`, y pending species idénticas a las especies frescas del kernel. No inicializa productos, masa reaccionada ni calor de chispa. Exige que el kernel quepa en la carga. El 4T lo invoca en el evento SOC del estado reactivo global; el 2T usa el estado atrapado `Old` más `Uc` al SOC del anfitrión.
