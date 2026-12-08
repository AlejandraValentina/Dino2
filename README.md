# Dino2 Desktop

La consolidación reúne las etapas científicas 11 y 12, las campañas de motores reales y las fases 0–2 de la interfaz profesional. La aceptación experimental sigue abierta. El historial anterior de etapa 16 y el resultado de esta integración se describen en los informes correspondientes. [Informe de consolidación](docs/consolidacion-integral.md) · [Historial de etapa 16](docs/consolidacion-etapa16-main.md)

Dino2 calcula curvas de rendimiento para motores 4T y 2T monocilíndricos y en línea de dos, tres o cuatro cilindros. En 2T representa admisión por láminas o disco rotativo, cárteres separados y transfers independientes dentro del dominio de cada simulador. Permite gestionar variantes y evaluar estudios paramétricos. Incluye el ciclo Otto ideal como referencia independiente.

## Empezar en Windows

Extraé todo el ZIP Windows x64 y abrí **Dino2.Desktop.exe**. El portable incluye el runtime de .NET 10. Al iniciar se carga un caso sintético 4T. Desde esa ventana se puede abrir **Motor 2T**, **Multicilíndrico 2T**, **Multicilíndrico 4T** u **Otto de referencia**.

- [Manual de Desktop](docs/manual-desktop.md)
- [Biblioteca de validación y configuraciones reproducibles](docs/biblioteca-validacion.md)
- [Referencia científica y convenciones](docs/referencia-cientifica.md)
- [Guía para desarrolladores y publicación](docs/desarrollo.md)
- [Historial científico y documentación](docs/indice.md)
- [Modelo multicilíndrico 4T y alcance](docs/modelo-multicilindrico-4t.md)
- [Integración y verificación de etapa 9](docs/etapa9.md)
- [Modelo multicilíndrico 2T](docs/modelo-multicilindrico-2t.md)
- [Integración y verificación de etapa 10](docs/etapa10.md)
- [Recuperación científica de etapa 11 y dominio verificado](docs/etapa11.md)
- [Acoplamiento 0D–1D, resultados y dominio de etapa 12](docs/etapa12.md)
- [Descarga por aberturas parciales y dominio de etapa 13](docs/etapa13.md)
- [Coherencia termoquímica y resolución numérica de etapa 14B](docs/etapa14b.md)
- [Admisibilidad y verificación de interfaces 0D–1D en etapa 14C](docs/etapa14c.md)
- [Calibración y alcance técnico de etapa 16](docs/etapa16-calibracion.md)
- [Consolidación de etapa 16 en main](docs/consolidacion-etapa16-main.md)

## Compilar y comprobar

En Windows con SDK .NET 10:

~~~powershell
dotnet build Dino2.slnx -c Release
dotnet run --project src/Dino2.Desktop -c Release
.\scripts\verify.ps1
.\scripts\verify-stage16.ps1
.\scripts\publish.ps1 -Destination artifacts/stage16-consolidated-win-x64 -Archive artifacts/Dino2-stage16-consolidated-win-x64.zip
~~~

Los scripts detectan un SDK local en **.tools/dotnet** si existe. Las pruebas usan ejecutores de consola. **verify.ps1** devuelve un error si falla una comprobación. Los binarios y resultados generados quedan en **artifacts**.

La evidencia disponible es de verificación numérica. Los modelos para motor real conservan parámetros estimados y la validación experimental sigue pendiente. [Evidencia 4T](docs/validacion-experimental.md) · [Evidencia 2T](docs/datos-experimentales-2t.md).
