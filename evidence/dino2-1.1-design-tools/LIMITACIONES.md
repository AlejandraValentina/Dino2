# Limitaciones de las herramientas 1.1

1. **Sin ecuaciones nuevas del solver.** Lumbreras, áreas-tiempo y escapes
   son cálculos geométricos/cinemáticos sobre los contratos existentes.
   Ningún resultado de estas herramientas está validado contra banco.
2. **Codificación parcial al aplicar:** el solver 1.1 representa el escape
   principal (`Exhaust`) y el transfer agregado (`Transfer`, o runners
   independientes si se declaran aparte). No representa: escapes auxiliares
   múltiples como puertos independientes de simulación, boost port,
   admisión por pistón (geometría de diseño; simulación en 1.2), radios de
   esquina, ni orientación de chorro con efecto físico (sin JetReach
   activo es solo dato registrado). Aplicar avisa de esas pérdidas.
3. **Anchura de perfil:** con `WidthProfile`, el desarrollo dibuja la
   ventana rectangular equivalente (ancho total × altura); el perfil
   variable se integra correctamente en área (vía `PistonPort`) pero el
   dibujo no muestra el contorno variable punto a punto.
4. **Área efectiva indeterminada** cuando el Cd depende de la relación de
   presiones (mapas Cda/Cd): se muestra solo el área geométrica y la
   específica geométrica; no se inventa un Cd medio.
5. **Generador de escapes:** método de tiempos de onda simplificado
   (velocidad acústica constante del gas declarado). No modela reflexiones
   en cada cambio de sección, temperatura variable a lo largo de la cámara,
   ni pérdidas; el régimen de resonancia es una estimación del método, no
   un escape óptimo. Semiángulos por defecto (7°/12°) son valores de
   partida declarados y ajustables, no constantes de Blair. El stinger se
   fija por empaquetado (112 mm heredado de la base de diseño) salvo que el
   usuario edite el JSON de diseño: no hay optimización de stinger.
6. **Desarrollos de cono:** patrón plano correcto para troncos de cono de
   revolución (verificado por arcos); no incluye solapes de soldadura,
   tolerancias de chapa ni desarrollo del colector curvo.
7. **Puentes y segmentos:** los avisos son geométricos/orientativos
   (solapes y separaciones angulares). No certifican resistencia de puentes,
   anclaje de segmentos ni holguras de fabricación.
8. **Sin persistencia propia de las herramientas:** el diseño de lumbreras
   vive en la ventana; se persiste al aplicar al proyecto (perfil de ancho
   y campos de `PistonPort`) o exportando SVG/PNG/CSV. Los escapes se
   persisten al aplicar (segmentos guardados) o exportando CSV/SVG/DXF.
9. La demostración V4 (54×54,5×110) usa la geometría de la plantilla 1.0
   con los valores de las herramientas; no modifica los archivos de
   ingeniería de la etapa 5, que permanecen en su directorio externo.
