# Pruebas de aceptación

## Pruebas de Desktop y almacenamiento

| Verificación | Evidencia |
| --- | --- |
| Solución Release | Compilación con cero advertencias y cero errores. |
| Cuatro tipos de documento y navegación | ShellSmoke y prueba gráfica 1.0. Se abrieron las cuatro vistas WPF y se ejecutaron simulaciones en las cuatro familias mediante los recorridos de Desktop. |
| Edición, flujo de cálculo, errores y cancelación | FourStrokeSmoke, DesktopAuditSmoke y pruebas multicilíndricas. Resultados A preservados al editar B y al cancelar. |
| Ciclos, gráficos, unidades y balance | Pruebas gráficas de Desktop, CSV de los casos de aceptación y capturas a 96 y 144 DPI de render. |
| A/B y estudios | FourStrokeSmoke, StudySmoke, MultiDesktopSmoke y MultiTwoStrokeSmoke. Se verificaron cambios en B, discrepancias de revisión, ranking y recuperación del estudio. |
| Perfiles y compatibilidad | Prueba 1.0 para tablas personalizadas, Wiebe explícita, perfiles por cilindro, CSV con configuración y sello de integridad. Contrato histórico de etapa 2 para igualdad de potencia bit a bit. |
| EVO | Se agotó el presupuesto de un punto incremental, se guardó y reabrió su reinicio, y se reanudó hasta alcanzar periodicidad. Una prueba con perfil tabulado también conservó el estado de fallo y lo volvió a leer sin reinterpretarlo como periódico. |
| Avisos | Encabezado de 2T nuevo, pantalla Validación, resultados por RPM y captura gráfica. |

No se cambió la escala de Windows durante la prueba de DPI. Se comprobó el layout compacto y se renderizaron capturas a ambas densidades.

## Capturas

- [Inicio 4T](capturas/inicio-4t.png) · [Comparación A/B](capturas/4t-comparison.png) · [Ranking del estudio](capturas/stage5-ranked.png)
- [Curvas 2T](capturas/motor-2t-curvas.png) · [Resultados 2T a 144 DPI](capturas/motor-2t-resultados-144dpi.png) · [Red 2T](capturas/multicilindrico-2t.png)
- [Red 4T](capturas/multicilindrico-4t.png) · [Pantalla de validación](capturas/dictamen-experimental.png)

## Reproducción

Desde la raíz, compilar **Dino2.slnx** con **dotnet build Dino2.slnx -c Release**. Ejecutar **Dino2.Desktop.Tests** en Release, sin recompilar, y repetir con **--product-1.0 artifacts/final-stage-04/producto**. La sesión debe permitir que WPF abra sus ventanas y que UI Automation lea los controles nativos.

Para empaquetar ejecutar **scripts/publish-dino2-1.0.ps1**. Para comprobar la entrega ejecutar **scripts/verify-dino2-1.0-portable.ps1**. Esta última verifica SHA-256, extrae el ZIP en una carpeta temporal fuera del repositorio e invoca el recorrido nativo sobre el ejecutable de esa extracción.
