# Diseño de árbol de levas

1. Abra las herramientas de diseño 4T desde Desktop y elija ley de movimiento, mecanismo, seguidor, círculo base, alzada, duración y centro.
2. Revise holgura, rampas, continuidad y análisis cinemático a RPM de interés.
3. Verifique el análisis de contacto/undercut. Un resultado geométrico no acredita fatiga, lubricación, fabricación ni estabilidad dinámica completa.
4. Aplique el perfil al proyecto como variante controlada; el solver consume el perfil de válvula generado.
5. Exporte CSV de alzada y DXF 2D. Compruebe unidades mm, círculo base, alzada y puntos de cierre antes de usarlo en otro CAD.

Los perfiles de balancín no se exportan como contorno de leva fabricable si faltan las posiciones 2D del pivote y eje. La herramienta debe comunicar esa limitación.
