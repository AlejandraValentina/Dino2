# Capacidades actuales de Dino2 para el proyecto V4 500 cc (solo diagnóstico)

Alcance: qué puede estudiarse **hoy** con Dino2 1.3 (`a5217b7`) del diseño V4
documentado en `E:\V4-2T-viabilidad\etapa-05-diseno-final\` (ese directorio y
la rama `design/v4-500-2t` no se modifican). No se ejecutan campañas nuevas
ni se intenta alcanzar de nuevo el objetivo de 180 CV.

Referencia del diseño (sin cambios): V4 90°, 4×124,82 cc (54×54,5 mm, biela
110 mm), cárteres independientes, láminas por cilindro, cuatro escapes
independientes, CR geométrica 14 (atrapada histórica ≈6,7), candidato A de
cigüeñal con dos pines compartidos desfasados 90°.

## Qué ya puede estudiarse con 1.3

- **Arquitectura y fases reales**: `MulticylinderArchitecture.Vee` con pines
  compartidos (A) o independientes (B): eventos, intervalos y orden de
  encendido derivados de la geometría (A: 180-90-0-90; B: 90° regular).
  Cuando las fases son representables, el Desktop las aplica a la red
  gaseosa; con encendidos simultáneos (A) el módulo cinemático los reporta
  y el solver gaseoso conserva sus fases declaradas (no inventa equivalencia).
- **Fuerzas de inercia y momentos**: resultantes primaria/secundaria/cuarta
  exactas y momento de vuelco con estaciones axiales declaradas. Valores de
  referencia verificados: A 60 856 N/kg = **1,414×** un cilindro; B 86 063 =
  **2,000×** (normalización corregida respecto del informe original, que
  usaba 2·r·ω² como unidad y rotulaba 0,71×/1,00×).
- **Par instantáneo**: por cilindro (inercia + gas declarado) y combinado,
  incluidos los pulsos dobles del calado A (parejas simultáneas).
- **Física por cilindro (monocilíndrica cerrada)**: Blair zonal combinado
  ahora con escape principal y auxiliares (directos o con conducto 1D a
  colector común), transfers independientes, boost ports y powervalve, con
  extracción protegida o por volumen: periodicidad y balances verificados
  en la campaña de correcciones (`blair-combinations.csv`, combinación
  completa a 5000 rpm con cierre ~1e-12).
- **Barrido zonal con múltiples lumbreras**: jets por runner con azimuth
  declarado (JetReach multicara experimental para el escape principal);
  perfil geométrico experimental estable en los casos evaluados.
- **Indicador experimental de detonación**: integral de Livengood–Wu sobre
  la historia del cilindro unitario para sensibilizar CR atrapada (≈6,7
  histórica) y avance con Súper 95 declarada — como riesgo, nunca como
  garantía.
- **Powervalves en el escape unitario**: ley de apertura por régimen con
  posiciones intermedias, para estudiar el compromiso firmado en el diseño.

## Qué sigue impidiendo una evaluación completa del V4

1. **Sin cierre mecánico**: fuerzas/momentos son cinemática de rígidos con
   masas supuestas (0,25 kg/cil. en los estudios); no hay cálculo
   estructural, fatiga, apoyos ni dinámica torsional del cigüeñal real
   (fuera del alcance del simulador; plan de prototipo del proyecto V4).
2. **Red gaseosa ≠ V mecánica**: la red multicilíndrica conserva su propia
   topología de escapes (individuales o colector de red existente); el
   colector avanzado por cilindro es del solver monocilíndrico. Las fases
   del calado A con encendidos simultáneos no son representables en
   `FiringPhases` del solver gaseoso.
3. **Sin datos del V4**: Cd/Cda por puerto, SEv(SR) de sus cilindros,
   p(θ) y turbulencia no están medidos; el barrido geométrico y el
   indicador de knock son experimentales sin calibración propia.
4. **Combustión sin entrainment en simulación**: bloqueado a banco;
   la duración/fase reales a 14000–15000 rpm de diseño no tienen modelo
   predictivo (Wiebe prescrita o MK experimental con aviso de dominio).
5. **Validación global**: la predicción absoluta sigue no validada
   (etapa 3: 0 VALIDATED); los resultados por cilindro son comparativos
   condicionados, no certificación de los 180 CV.
6. **Régimen extremo**: a 15000 rpm el caso de referencia cae por dominio
   de punto de operación (combustión prescrita fuera de la ventana
   cerrada) antes que por periodicidad; el régimen de diseño exige
   rehacer la combustión declarada, no solo refinar mallas.

En síntesis: 1.3 permite estudiar la arquitectura, sus fases, cargas
cinemáticas y la física gaseosa por cilindro con lumbreras avanzadas, pero
la evaluación completa del V4 sigue dependiendo del prototipo y de
mediciones propias (barrido, Cd, p(θ), knock), como ya indicaba el
diagnóstico de la etapa 5 del proyecto V4.
