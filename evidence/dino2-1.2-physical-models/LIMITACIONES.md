# Limitaciones 1.2

1. **Clasificación honesta:** admisión por pistón y disco son ALTERNATIVOS
   (implementados y verificados numéricamente, sin contraste experimental
   propio); láminas dinámicas, ALTERNATIVO avanzado (verificadas analítica
   y numéricamente); combustión turbulenta, EXPERIMENTAL y típicamente
   FUERA DE DOMINIO del ajuste laminar en 2T de competición. Nada de lo
   nuevo es VALIDADO experimentalmente ni pasa a ser predeterminado.
2. **Admisión por pistón:** la ventana se dibuja integrada con el perfil
   desde el borde inferior; el perfil de anchura variable se integra desde
   abajo (el perfil declarado se interpreta con esa orientación).
   Greeves 380 sigue sin representación fiel (escape doble, Cd y áreas
   finas ausentes, IVO con signo por resolver en el ledger).
3. **Disco rotativo:** no hay deformación del disco, juego axial ni mapas
   de Cd por presión/posición: solo Cd escalares directo/inverso. La fase
   disco-conducto debe diseñarse conjuntamente; el caso de demostración
   de la matriz no está emparejado y rinde poco por sincronía, no por el modelo.
4. **Láminas dinámicas:** un solo modo de flexión (sin segundo modo: no hay
   evidencia ni datos para justificarlo), presión modal uniforme sobre la
   franja, contacto perfectamente inelástico. Sin lift medido, el
   comportamiento acoplado (p. ej. período-2 con tractos cortos) sigue
   siendo hipótesis sensible a datos no publicados.
5. **Combustión turbulenta:** predice solo la duración (la forma quemada
   sigue siendo Wiebe); φ y residuo al SOC son estimaciones declaradas;
   C_turb es un coeficiente del usuario sin valor universal. Fuera del
   dominio MK (T>700 K o φ fuera de 0,8–1,5) los valores se saturan a los
   bordes del ajuste y deben leerse como orden de magnitud experimental.
6. **Sin combinaciones híbridas:** pistón+disco, pistón+lámina dinámica y
   mapas de láminas con disco/pistón se rechazan en validación.
7. **Desktop:** los editores viven en la pestaña «Admisión y combustión»
   de Herramientas de diseño (1.1) y aplican al documento 2T abierto;
   no es un rediseño de la aplicación ni un editor CAD.
