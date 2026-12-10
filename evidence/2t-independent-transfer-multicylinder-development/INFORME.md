# Dino2: transfers independientes y estado multicilíndrico Blair

Fecha: 2026-12-10. Rama: `research/2t-scavenging-physical-model`. Base de esta etapa: `1302f50`.

## Implementado en esta continuación

- Se conservan paquetes de cara por `TransferJet`: identidad estable, flujo firmado de especies, masa, trazador, entalpía, presión y estado termodinámico. Los paquetes se ordenan por ID antes del cierre; permutar la enumeración de runners no cambia la presión ni los resultados del ciclo.
- La ruta Blair zonal admite transfers independientes. Cada paquete entrante contribuye su propia temperatura, composición, entalpía y trazador al suministro; el cortocircuito usa las caras individuales; los flujos inversos salen del donante zonal correcto. El progreso SR responde al suministro aceptado y al estado/presión instantáneos del cilindro.
- Se quitó la guarda que impedía Blair con transfers independientes. Se conserva la restricción explícita de `BlairJetReach` para múltiples caras, cuya partición geométrica aún no tiene una regla caracterizada.
- Se quitó la guarda multicilíndrica para Blair. El ciclo conjunto ya mantiene inventarios y progreso de cada cilindro mediante su estado local; se agregó selección opcional de perfil personalizado en orden de fase con `BlairProfilesByCylinder`.
- La muestra pública `TransferJetSample` ahora conserva el vector de flujos de especie firmado por cara, además de masa, trazador, entalpía y condición de garganta.

## Verificaciones ejecutadas

- SDK .NET 10.0.100 existente, sin reinstalación.
- `--blair-independent-single`: PASS; cara identificada, progreso zonal, balance energético y trazador.
- `--blair-independent-multi-order`: PASS; dos caras identificadas, cierre energético/trazador y resultados invariantes al invertir el orden de runners.
- `--blair-thermodynamic-bank`: PASS; compresión, expansión, suministro simultáneo, intercambio, bypass, retorno inverso, nacimiento y agotamiento zonal. Residuos de masa/especies/trazador están en precisión de redondeo; energía de agotamiento `1.23e-6 J` (`2.02e-8` relativo).
- `--2t-predictive-contracts`: PASS, incluidos los contratos históricos de perfil agregado.
- `--blair-multicylinder-bank`: PASS para dos, tres y cuatro cilindros genéricos, con periodicidad global y balance por cilindro.
- `--blair-multicylinder-special`: PASS para perfiles incrementales propios por miembro y comparación contra monocilíndricos sin colectores compartidos. Desviación máxima observada: `0.72 W` y `1.11e-8 kg` de masa fresca atrapada.
- Se ejecutó `bancos/verificar-geometria-x30.ps1` contra los proyectos congelados Senior y Junior. Ambos solo declaran el área de garganta del puerto (0,0014 m²); no tienen `independentTransfers` ni geometría de runner 1D. El CSV con el resultado queda junto al script.

## Pendiente antes de declarar completa la etapa

- Completar verificación de reinicio y de elementos compartidos; los bancos de 2/3/4 cilindros, perfiles propios y equivalencia sin elementos compartidos ya pasan.
- Ampliar los bancos de motor con paquetes 1D de temperatura/composición deliberadamente distintos y medir convergencia espacial del acoplamiento independiente. Los bancos presentes cubren la refinación temporal del modelo zonal, conservación a precisión de redondeo, el agotamiento y los contratos de cara/permutación.
- Ejecutar X30 Senior y Junior a 8.500, 11.500 y 13.500 RPM, contrastar con resultados agregados sin ajustar parámetros a potencia experimental y documentar resultados. Este contraste queda pendiente por ausencia de geometría 1D de los runners; el chequeo mínimo reproducible está en `bancos/verificar-geometria-x30.ps1` y `bancos/geometria-x30-disponible.csv`. No asigné tubos arbitrarios para simular un motor físico.
- No se debe usar `BlairJetReach` con múltiples caras hasta que exista una partición de acceso por geometría caracterizada. Los perfiles por volumen o la extracción bulk predeterminada continúan disponibles.
- No se modificaron ni se deben incluir archivos de Muse del trabajo CFD concurrente.

## Restricciones del alcance

Sin cambios 4T, V4, portables, push o integración en `main`. No se ajustaron parámetros a potencia experimental.
