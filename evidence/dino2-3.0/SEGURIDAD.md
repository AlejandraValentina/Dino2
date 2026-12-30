# Seguridad, dependencias y datos locales

## Dependencias/runtime

`dotnet list src/Dino2.Desktop/Dino2.Desktop.csproj package --vulnerable --include-transitive` se ejecutó el 2026-12-30 contra NuGet y Microsoft SDK local: ningún paquete vulnerable reportado en los orígenes consultados. Los únicos `PackageReference` directos en los proyectos son MahApps.Metro 2.4.11 y MahApps.Metro.IconPacks.Material 6.2.1; versión/licencia y avisos siguen en `THIRD-PARTY-NOTICES.md`. El portable se fija a .NET 10.0.16 self-contained. La política oficial lista .NET 10 LTS activo y 10.0.16 como parche vigente desde 2026-12-08: [Microsoft .NET Support Policy](https://dotnet.microsoft.com/en-us/platform/support/policy) y [descarga oficial .NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

## Código de rutas y escrituras

El código revisado contiene `OutputPathGuard` con resolución de identidad física Windows, detección de hard links/junctions, guardas de rutas repetidas y leases exclusivos; varios serializers usan escritura temporal y reemplazo atómico. JSON/CSV son datos, no código ejecutable. Se revisaron puntos de importación CSV, mapas y campañas físicas.

Las referencias `ConfigurationFile`/`ResumeFrom` de campañas admiten `..` y en fixtures reales apuntan a `examples` fuera del subdirectorio de campaña; por eso no se puede imponer containment de forma global sin romper contratos. Son rutas locales dadas explícitamente por la campaña elegida por el usuario. No se demostró ejecución de código por esa ruta. La política requiere selección consciente de archivos y separación de proyectos propios; los límites universales de tamaño para todas las importaciones quedan pendientes de un riesgo reproducible.

No se encontró cliente HTTP, SDK de telemetría ni servicio externo en la lógica de producto; las URLs localizadas corresponden a bibliografía/DOI. No se añaden credenciales ni servicios de IA.

## Resultado

Dependencias consultadas: sin vulnerabilidades reportadas. Persistencia/escritura atómica: implementada en los contratos revisados. Pruebas de rutas concurrentes y symlink/hardlink: conservar los resultados existentes en `Dino2.Tests --output-paths`. Límites de tamaño y auditoría completa por deserializador: parcial; no se declara certificación de seguridad. Ver `HALLAZGOS-P0-P3.md` para riesgos residuales.
