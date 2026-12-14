# Manual de Dino2 1.0

## Configuración 2T

**Básico · Motor y regímenes** contiene diámetro, carrera, biela, compresión y RPM. Cilindrada y relaciones de compresión efectivas aparecen al pie. El modelo termoquímico usa iso-octano y permite editar la relación aire/combustible. Actualizá la geometría principal antes de editar perfiles de lumbrera.

**Avanzado** reúne láminas y admisión, escape de expansión, lumbreras, transfers, combustión y pérdidas. La plantilla nueva activa Blair 1990 incremental con extracción protegida, SCRE, lámina estática, Hohenberg zonal y fricción Blair 1996. Mantiene la Wiebe histórica mientras falten parámetros propios de combustión. La fricción Blair es un prior de motocicleta con banda orientativa de ±50 %.

**Transfers 1D por cara** permite especificar geometría, fases y mapas Cd de cada extremo. Usá transfer agregado cuando solo se conozca el área global. Los mapas Cd masivos de los puertos siguen el contrato que anuncia el diálogo de importación. Los mapas Cda de escape se declaran en **Opciones físicas…**, junto a su procedencia y política de dominio.

**Opciones físicas…** abre el editor científico de Desktop con parámetros SI en JSON. Para cargar un perfil propio, poné **blair1990Scavenging** en **null** y completá **customBlairProfile** con **id**, **source**, **maximumSr** y una representación incremental o tabulada. El proyecto **2t-perfil-sintetico.json** contiene un ejemplo. Para activar una Wiebe explícita, declará **wiebe** con **a** y **normalize**, y completá duración, exponente, fase y fracción quemada en **Combustión y pérdidas**. Annand, extracción JetReach, lámina modal, disco y bocas radiales o radiativas son opciones de investigación. La ayuda contextual del encabezado resume la configuración efectiva.

| Resolución 2T | Celdas por rama de transfer | Admisión | Expansión |
| --- | ---: | ---: | ---: |
| Exploración | 12 | 12 | 32 |
| Habitual | 24 | 24 | 64 |
| Precisión | 48 | 48 | 128 |
| Personalizada | Editor de ramas | Resolución numérica | Resolución numérica |

Los tres presets aplican paso máximo 0,65°, Courant 0,44, Heun y tolerancia periódica 5×10⁻⁵ a los conductos del cilindro. En una red las celdas de los colectores compartidos se ajustan por separado. Un transfer agregado carece de malla por rama. Usá 48 en regímenes seleccionados para comprobar la sensibilidad a la malla.

## Configuración 4T y multicilíndrica

En 4T revisá geometría, compresión y RPM en la vista básica. En **Avanzada**, elegí la familia termoquímica y, para modelos con ondas, completá longitudes, secciones, paredes y condiciones exteriores. Editá distribución, combustión, transferencia térmica y fricción dentro de las secciones correspondientes. Los perfiles de válvula CSV permiten declarar una ley de alzada medida. Las opciones científicas permiten secciones interiores y oxidación parcial donde la familia lo admite.

En los módulos multicilíndricos seleccioná dos, tres o cuatro cilindros en línea, configurá sus fases y decidí si comparten colectores. El 2T conserva cárteres separados. Los perfiles personalizados por cilindro se declaran en **blairProfilesByCylinder**, en orden de encendido, con el barrido Blair habilitado. La red valida las opciones que admite y exige Heun.

## Comparación, estudios y persistencia

Conservá A después de simular el original. Editá y simulá B. En **A/B** compará potencias, pares y su variación sobre el valor absoluto de A en las RPM comunes. Revisá los avisos de malla, formulación y procedencia. Para resolver diferencias pequeñas usá el contraste de resolución de la fila elegida.

En **Estudios**, tomá la configuración de referencia y activá entre uno y tres ejes con límites y pasos. Revisá el número de combinaciones y el objetivo antes de ejecutar. El ranking requiere resultados completos según el objetivo. Inspeccioná las filas inválidas y seleccioná una variante válida para recuperarla. **study-ducts-muscl.dino-study.json** se abre desde el panel de estudios 4T.

**Guardar** y **Guardar como…** conservan configuración, referencias y resultados compatibles. Para compartir una simulación incluí el proyecto y los CSV. Los CSV usan UTF-8, coma de campo y punto decimal. Usá el menú contextual del gráfico para PNG. La recuperación del borrador reaparece al abrir el módulo tras una interrupción. En 2T, **Reanudar EVO** retoma un punto con estado guardado y aumenta el límite de intentos de paso.

## Interpretación y solución de problemas

- El trabajo indicado y la potencia al cigüeñal difieren por la pérdida mecánica modelada. BMEP corresponde al trabajo al eje por volumen desplazado. Para presión angular, P‑V, temperaturas y caudales seleccioná un régimen en la vista de ciclo. **Ondas 1D** muestra el campo de presiones donde está disponible.
- En 2T monocilíndrico, cada TE acompaña su denominador. Son transfer bruto, suministro neto con retorno, transfer bruto más retorno de escape y admisión neta. CE Blair y carga sobre masa barrida tienen referencias distintas.
- Una fila sin periodicidad, fuera de dominio o con presupuesto agotado carece de potencia comparable. Revisá su diagnóstico. Plateau Cda señala extrapolación y los resultados identifican su fracción cuando hubo consultas de mapa.
- Los campos marcados requieren valores válidos en las unidades indicadas. Si el archivo perdió su sello de integridad al editarlo a mano, restaurá el original y aplicá los cambios desde Desktop. Si la aplicación no arranca al abrir el ZIP, extraé todo su contenido antes de ejecutar.

[Inicio rápido](dino2-1.0-inicio.md)
