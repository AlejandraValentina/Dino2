# Inventario funcional definitivo — Dino2 1.3

Categorías: **Predeterminada** (ruta normal), **Alternativa** (opción
soportada y verificada), **Experimental estable** (corre y conserva, sin
validación experimental suficiente), **Experimental bloqueada** (banco
desacoplado: no apta para simulación normal), **No implementada**.

| Capacidad | Estado | Notas |
|---|---|---|
| Simulación 2T monocilíndrica (curva, trazas, balances) | Predeterminada | Solver 1D con conductos; periodicidad |
| Simulación 4T monocilíndrica | Predeterminada | Pseudoaire y variantes termoquímicas 1.0–1.2 |
| Multicilíndricos 2T en línea (2–4) y 4T | Predeterminada | Admisión/escape compartidos opcionales; colector avanzado por cilindro solo monocilíndrico |
| Termodinámica / termoquímica (especies, equilibrio, oxidación parcial) | Predeterminada/Alternativa | Opciones declaradas por proyecto; conservación verificada |
| Dinámica de gases 1D (MUSCL, conductos, bocas, paredes, restricciones) | Predeterminada | Presets de malla 12/24/48; convergencia de escape a 48+ (RÉNDIMIENTO 1.3) |
| Admisión por láminas estáticas | Predeterminada | Ruta simple clásica |
| Láminas dinámicas (1er modo modal) | Alternativa experimental | Verificada analíticamente; sin lift medido; sin 2º modo (L08) |
| Admisión por pistón | Alternativa | Verificada; sin contraste experimental propio |
| Disco rotativo | Alternativa | Ley trapezoidal verificada; sin validación experimental nueva |
| Transfers independientes 1D por cara | Alternativa | Cd por cara/dirección; paquetes Jet por runner |
| Barrido zonal Blair 1990 (SCRE/Yamaha6/Yamaha14/personalizado/CFD) | Predeterminada en plantilla moto | Requiere ports-v4; SCRE es prior genérico ajeno al cilindro |
| Barrido geométrico (curva SEv(SR) desde accesos) | Experimental estable | Estable en solver (X30 3 regímenes); precisión sin datos por cara; perfiles guardados exigen regeneración desde parámetros del banco |
| JetReach multicara (extracción orientada) | Experimental estable | Escape principal con azimuth por runner; con auxiliares/boost requiere geometría relativa de chorros |
| Barrido histórico jet–bulk / homogéneo | Alternativa (legacy) | No predeterminado desde 1.0 |
| Escapes auxiliares (directos y con conducto 1D) + colector común | Alternativa | Con Blair: extracción protegida o por volumen; JetReach conjunto aún condicionado |
| Boost ports | Alternativa | Cara cárter→cilindro independiente; con Blair ídem anterior |
| Powervalves (RoofShift/HeightScale, ley por régimen, fija) | Alternativa | También sobre auxiliares si se declara; ley geométrica sin validación |
| Cámaras de expansión por cilindro / colectores de red | Predeterminada | Una por cilindro o compartida según topología de red |
| Arquitecturas en línea / V / bóxer | Alternativa (cinemática) | Fases, pines compartidos/independientes, fuerzas 1/2/4, momentos y par; no estructural |
| Indicador de detonación Livengood–Wu/Douaud–Eyzat | Experimental estable | Diagnóstico con ON declarado; no declara seguridad |
| Combustión Wiebe prescrita | Predeterminada | Ley histórica/conducible por parámetros declarados |
| Combustión turbulenta MK 1.2 (duración) | Experimental | Fuera de dominio MK en 2T típico; avisado |
| Entrainment cuasidemensional | **Experimental bloqueada** | Banco desacoplado: el solver lo rechaza para simulación normal (seleccionar Wiebe o MK) |
| Condición de Darcy/Wiebe escalada 4T (ConditionScaled) | Alternativa | Con Metghalchi–Keck y dominio declarado |
| Cd escalares / mapas Cd (0D y ports-v4) / Cda Blair | Alternativa | Contratos diferenciados; biblioteca con dominios; escalares = supuestos identificados |
| Herramientas de diseño de lumbreras (desarrollo plano, solapes, STA) | Predeterminada (Desktop) | Perfil variable dibujado punto a punto; radio de esquina no transferido al solver (avisado) |
| Calculadora de áreas-tiempo | Predeterminada (Desktop/Core) | Con regresión de Blair como orden de magnitud |
| Generador de cámaras de expansión | Predeterminada (prediseño) | Método de tiempos de onda; no es escape validado |
| Estudios paramétricos | Predeterminada | Planes, objetivos y verificación |
| Comparación A/B | Predeterminada | Con compatibilidad científica exigida |
| Persistencia y exportación (proyectos, CSV, restart, estudios) | Predeterminada | Formatos v1/v2 con integridad SHA-256 |
| Importación CAD (DXF/STEP) | No implementada | Flujo CAD→modelo manual |
| Optimización automática | No implementada | Estudios paramétricos manuales del usuario |
| Co-simulación, tiempo real, acústica completa de planta | No implementada | Fuera de alcance declarado |
| Validación experimental absoluta | No demostrada | 0 VALIDATED (etapa 3); uso comparativo condicionado |

Lectura: las rutas predeterminadas reproducen el comportamiento 1.2 cuando
no se declara ninguna opción 1.3. Toda opción experimental se anuncia en
`ConfigurationNotices` del proyecto y en sus resultados.
