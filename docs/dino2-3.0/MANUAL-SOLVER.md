# Manual técnico del solver

Dino2 organiza Core (modelos/solver y búsqueda), Storage (archivos, proyectos y checkpoints), Desktop (WPF), y CLI (ejecución batch). La distribución self-contained empaqueta Desktop y CLI; no requiere servicio remoto para simulación.

## Modelos

Lea primero `docs/modelo-2t.md` y `docs/modelo-4t.md`; para redes consulte los manuales multicilindro y sobrealimentación. Los pasos 0D/1D, condiciones de contorno, química, transporte, fricción y transferencia se aplican según el contrato de cada arquitectura. No asumir que modelos experimentales son predeterminados o intercambiables.

## Determinismo

Resultados dependen de configuración, RPM, malla/paso, condiciones y runtime. Conserve `RELEASE.json`, input, hash y checkpoint. El solver puede marcar fuera de dominio/no convergido; no interprete falta de datos como cero. Refinamiento espacial/temporal/ciclos y residual de balance se informan por experimento. La regresión verifica contratos numéricos, no exactitud universal.

## Calibración y optimización

Bindings de campañas, seeds, presupuestos, checkpoints y revalidación se detallan en `docs/etapa16-calibracion.md` y `evidence/dino2-3.0/OPTIMIZACION.md`. Una campaña synthetic no constituye validación experimental.
