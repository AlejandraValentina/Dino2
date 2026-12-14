# Dino2 1.0 · consolidación y distribución

Dino2 1.0 se entrega como aplicación WPF portable para Windows x64. Se completaron dos rondas de trabajo. La primera auditó los flujos existentes e integró la selección física y numérica 2T, la persistencia, la lectura de resultados y la documentación. La segunda ejecutó las pruebas de aceptación, corrigió los defectos detectados y verificó la distribución autocontenida.

La apertura de un documento nuevo 2T usa Blair 1990 con extracción protegida, SCRE identificado como prior, Hohenberg zonal y fricción Blair 1996. El editor científico conserva las alternativas y sus parámetros explícitos. Los presets cambian la resolución solo cuando se eligen. El reinicio EVO recupera un punto compatible y mantiene el estado de los restantes. La pantalla de validación comunica el dictamen de etapa 3.

Se detectó que el editor de transfers generaba ramas sin las identidades que requiere Blair para ordenar la actualización multicara. El editor asigna identidades a las ramas nuevas y conserva los datos explícitos de las existentes. También se corrigió la comparación del contenido persistido cuando un proyecto y su resultado deserializan por separado las listas de perfiles.

| Distribución | Valor |
| --- | --- |
| Archivo | **artifacts/final-stage-04/distribucion/Dino2-1.0-win-x64.zip** |
| Origen publicado | **67f5915** en la rama research/2t-scavenging-physical-model |
| Plataforma | Windows x64, Release, WPF y runtime .NET 10.0.15 autocontenido |
| Tamaño comprimido | 68.435.501 bytes |
| Contenido | 427 archivos, incluido manifiesto. Runtime, aplicación, ocho ejemplos, manuales y datos mínimos de las dos reproducciones en Desktop. |
| SHA-256 | **2D4087168CD7A05B996BEE10BB26EAD6C0DD74E7B75E0BF910FE55B0850C9FA8** |

La edición básica y los estudios funcionan dentro de Desktop. Las formulaciones especializadas se declaran en el editor científico SI. La aplicación incluye los modelos existentes y los contratos de validación del solver. La etapa 4 conserva las ecuaciones y la evidencia de las etapas 1 a 3.

[Auditoría funcional](AUDITORIA-FUNCIONAL.md) · [Matriz](MATRIZ-FUNCIONALIDADES.csv) · [Compatibilidad](COMPATIBILIDAD.md) · [Pruebas](PRUEBAS-ACEPTACION.md) · [Dictamen](DICTAMEN.md)
