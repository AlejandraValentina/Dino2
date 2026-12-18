# Geometría de llama confinada

`ConfinedFlameGeometry` calcula el área de la esfera dentro de una cámara cilíndrica y el volumen de intersección. La cámara tiene pared radial `B/2`, pistón `z=0` y culata `z=H`. Se admiten centros desplazados en x/y/z. La sección circular de la esfera se recorta por el disco de bore; el área se integra sobre z con fracción angular analítica. El volumen integra la intersección de dos discos.

La cuadratura midpoint se evalúa con N y 2N intervalos. El resultado incluye cambio relativo entre refinamientos, no una cota rigurosa de error. Las pruebas comparan esfera completa y semiesfera contra `4 pi r²`, `4 pi r³/3`, `2 pi r²` y `2 pi r³/3`, y verifican clipping lateral, desplazamiento y refinamiento.

La esfera es una idealización cuasitridimensional. Este cálculo no infiere una cámara exacta desde cilindrada/CR, no representa válvulas, squish, quenching, deformación de frente o expansión de productos, y no identifica volumen de llama con masa fresca usando una única densidad. La geometría por sí sola no determina la masa incorporada.
