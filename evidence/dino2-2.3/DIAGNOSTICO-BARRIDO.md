# Diagnóstico de barrido y atrapamiento — corte inicial 2.3

Fecha de ejecución: 2026-12-28  
Checkout: `feature/dino2-2.3-advanced-scavenging`  
Base: `cf6ddcaa1f2715373d819f20566f6247cb05c8c7`

## Estado encontrado

El solver no es un modelo de mezcla perfecta único. Hay tres rutas distintas:

| Ruta | Implementación | Qué transporta | Estado de evidencia |
|---|---|---|---|
| Histórica | extracción basada en fracción fresca (`TwoStrokeSimulator`) | especies y marcador fresco en cilindro agregado | código existente; no identifica un patrón espacial de barrido |
| Jet–bulk | inventario jet como subconjunto y bulk como complemento (`TwoStrokeScavenging`, `ScavengingZones`) | especies, energía interna y tracer fresco; presión común | balances de banco archivados; parámetros de mezcla requieren caracterización |
| Blair incremental | avance de SR con desplazamiento, mezcla y cortocircuito (`Blair1990Scavenging`, `TwoStrokeSimulator`) | paquetes de cara, mezcla de escape, retorno, especie y energía | bancos analíticos e integración existentes; perfiles SCRE/Yamaha son perfiles de referencia |

Las configuraciones Blair usan `FreshExtractionRatio=1` y port-v4. En transfer agregado, el progreso SR se calcula con volumen equivalente de entrega a la presión de cilindro; en conductos independientes se usa el caudal y estado térmico de cada paquete de cara. El cortocircuito solicitado se contrasta con el caudal de escape alcanzable. El agotamiento del bypass solicitado no se contabiliza dos veces como masa que entra al cilindro.

## Balances y métricas

- Masa total y especies: las fuentes de entrada, retorno y salida se suman en las extensivas del cilindro, cárter, conductos y depósitos. Las dos zonas son particiones del cilindro; sus intercambios se cancelan al sumar zonas.
- Energía: `ScavengingZones.CloseRates` resuelve presión común y reparte el trabajo `p dV`; entalpía de paquetes de cara y calor de pared entran una vez. El balance integral de ciclo se exporta en `TwoStrokePoint.Balance`.
- Especies frescas: el tracer se conserva en paralelo a las especies. `FreshAccountingResidualKg` verifica atrapado − transferencia neta + escape neto.
- Eficiencia de barrido: masa fresca atrapada / masa total atrapada.
- Eficiencia de atrapamiento: masa fresca atrapada / masa fresca entregada.
- Eficiencia de carga: masa fresca atrapada / masa de referencia de desplazamiento a condiciones ambiente. No es sinónimo de eficiencia de barrido ni de atrapamiento.

## Límites observados

1. El perfil Blair fija una familia de barrido, pero no se deriva automáticamente de la geometría para todos los motores.
2. `BlairJetReach` es un cierre experimental con coeficiente declarado; no dispone de medición de penetración del cilindro X30.
3. Jet–bulk usa mezcla de primer orden y acceso al escape configurable. No es una simulación 3D de lazo, transversal o uniflow.
4. La ejecución de la prueba del cierre de referencia dio balance de energía `−4.690e−13 J` y residual de tracer `1.626e−19 kg` en el caso de 4000 rpm. El modelo de mezcla perfecta coincide con la ruta agregada histórica bajo las mismas entradas: no mejora sus predicciones.
5. Los límites exactos de desplazamiento y Benson–Brandham pasan el banco analítico, pero no el acoplamiento de ciclo: al aproximarse el inventario residual a cero, el paso Heun colapsa en la ruta de dos zonas. La configuración ahora bloquea explícitamente esos casos hasta que exista un evento conservativo de agotamiento.

## Interpretación

La estructura existente ya conserva inventarios y permite balances instantáneos. La limitación predictiva principal sigue siendo la selección/parametrización del perfil y el cierre de agotamiento de zonas, no una falta de nombres de modelos. El nuevo selector explícito permite comparar el límite de mezcla perfecta, pero su coincidencia con el caso base demuestra que esa selección por sí sola no constituye la mejora sustancial requerida para declarar Dino2 2.3 completa.

## Reproducción

Desde la raíz del repositorio:

```powershell
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --scavenging-reference-closures
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --blair-scavenging-bank
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --blair-thermodynamic-bank
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests
.\.tools\dotnet\dotnet.exe run -c Release --project tests/Dino2.TwoStroke.Tests -- --blair-trajectory-replay
```

