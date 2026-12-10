# Desarrollo 2T: importación CFD y estado de integración

Fecha de trabajo: 2026-12-10. Base solicitada: `4c8b61d` en `research/2t-scavenging-physical-model`.

## Resultado implementado

- `CfdScavengingProfileImporter` lee el JSON heredado de Muse, resuelve el CSV de curva relativa al perfil, y carga SEv(SR) directamente. También acepta tablas JSON y retiene pureza, eficiencia de atrapamiento, cortocircuito, evolución del trazador, geometría, condiciones, dominio, incertidumbre, resolución, verificación, validación y procedencia cuando existan.
- La importación no ajusta la curva a Blair 1990. El validador de perfil comprueba el origen residual, cobertura del dominio, orden SR, monotonía SEv, pendiente secante físicamente admisible y límites de pureza. Los datos de origen no se editan ni se recortan.
- El comando de CLI genera el objeto `customBlairProfile` en JSON y presenta la clasificación de evidencia `Cfd`. `Source.Sha256` identifica el CSV tabulado de SEv.
- Se añadieron contratos de prueba con un CSV de interoperabilidad que compara todos los pares SR/SEv sin refit, verifica pureza/metadatos/hash y comprueba que el perfil slice disponible se rechaza con la causa de cobertura insuficiente. El caso sigue siendo sintético/no validado.

## Ejecución y limitación del entorno

El entorno inicialmente solo tenía SDK `9.0.312`, mientras `global.json` fija `10.0.100`. A petición del usuario se instaló .NET SDK `10.0.100` en `%USERPROFILE%\.dotnet`; `global.json` no se modificó. Resultado de `dotnet run --project tests/Dino2.TwoStroke.Tests -- --2t-predictive-contracts`: `2T_PREDICTIVE_CONTRACTS=PASS`.

La prueba comprueba además la incompatibilidad real del artefacto heredado: `perfil_cilindro_slice.json` declara SR máximo 2,0, pero `cilindro_alpha0.csv` termina en SR=1,9694. El importador informa la discrepancia en vez de extrapolar o insertar un punto final.

## Hallazgos físicos y trabajo pendiente

- `TwoStrokeConfiguration.Validate` todavía rechaza explícitamente `UsesBlairScavenging && IndependentTransfers != null`. El flujo 1D actual suma las caras antes de que el mecanismo Blair aplique su ruta de desplazamiento/cortocircuito. Habilitarlo sin cambiar ese armado daría donors zonales incorrectos y no satisface el paquete individual, retorno por cara ni simetría de orden. Por eso la importación no relaja esa guarda.
- `MultiTwoStrokeConfiguration.Validate` rechaza perfiles Blair. El solver multicilíndrico 2T mantiene estado por miembro, pero aún no reserva y propaga el progreso Blair y los inventarios de zona por cilindro. No se declara integración multicilíndrica.
- Los runners ya observan geometría TransferJet y paquetes firmados de sus caras; no hay aún banco de permutación de orden ni cierre Blair por cara.
- El perfil CFD slice disponible solo contiene SEv, pureza de salida, incertidumbre agregada y metadatos cualitativos. No identifica de forma independiente mezcla, desplazamiento, cortocircuito ni intercambio zonal. El importador conserva canales auxiliares si un exportador futuro los suministra, pero no los inventa.
- No se ejecutaron campañas de motor, contrastes X30/Cartwright, bancos de integradores, caracterización de período 2 ni el V4. El archivo de investigación de Muse bajo `evidence/2t-cfd-scavenging-development/` permanece intacto.

## Comando

```text
Dino2.Cli --import-cfd-scavenging-profile <perfil-muse.json> <perfil-dino.json>
```

El archivo producido se asigna a `customBlairProfile` de una configuración 2T. El solver actual admite ese perfil únicamente con transfer agregado, límite que continúa siendo explícito.
