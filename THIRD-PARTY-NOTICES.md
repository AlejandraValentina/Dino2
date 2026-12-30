# Avisos de terceros (THIRD-PARTY-NOTICES)

Dino2 incluye, enlaza o distribuye componentes de terceros. Este archivo
detalla su procedencia, licencia y condiciones. Forma parte del LICENSE del
proyecto y debe acompañar a toda distribución.

## 1. Dependencias de NuGet (binarios redistribuidos en la distribución)

| Componente | Versión | Licencia | Titular del copyright | Uso en Dino2 |
|---|---|---|---|---|
| MahApps.Metro | 2.4.11 | MIT | MahApps y colaboradores | Framework de controles WPF; [licencia y avisos del proyecto](https://github.com/MahApps/MahApps.Metro) |
| MahApps.Metro.IconPacks.Core | 6.2.1 | MIT | MahApps / Jan Karger y colaboradores | Núcleo de los packs; [licencia upstream](https://github.com/MahApps/MahApps.Metro.IconPacks/blob/develop/LICENSE) |
| MahApps.Metro.IconPacks.Material | 6.2.1 | MIT para el paquete; Apache-2.0 y licencias de origen para glifos | MahApps / Jan Karger; Pictogrammers y titulares indicados por icono | Pack Material de la UI; [paquete NuGet](https://packages.nuget.org/packages/MahApps.Metro.IconPacks.Material/6.2.1) |
| ControlzEx | 4.4.0 | MIT | Jan Karger, Bastian Schmidt, James Willock | Dependencia transitiva de MahApps.Metro; [licencia upstream](https://github.com/ControlzEx/ControlzEx) |
| Microsoft.Xaml.Behaviors.Wpf | 1.1.19 | MIT | Microsoft y colaboradores | Dependencia transitiva de MahApps.Metro; [proyecto upstream](https://github.com/microsoft/XamlBehaviorsWpf) |
| .NET (runtime) | 10.0.16 | MIT | Microsoft y .NET contributors | Runtime autocontenido en la distribución; [código upstream](https://github.com/dotnet/runtime) |

Las versiones resueltas se contrastan con `src/Dino2.Desktop/obj/project.assets.json` y las licencias declaradas en NuGet. Se conserva este registro junto con cada distribución. Las referencias upstream enlazan los avisos de copyright/licencia del componente; para los glifos se declara además la licencia del conjunto de origen, que no coincide necesariamente con la licencia MIT del wrapper WPF.

## 2. Iconos y fuentes

- Los glifos de `PackIconMaterial` derivan de **Material Design Icons** de Pictogrammers. Su aviso oficial clasifica fuentes y parte de los iconos bajo Apache-2.0, y mantiene licencias de origen para otros iconos; la licencia MIT del código no sustituye esas condiciones de activos. [Licencia Pictogrammers](https://github.com/Templarian/MaterialDesign/blob/master/LICENSE) y [página oficial de la colección](https://pictogrammers.com/library/mdi/).
- Dino2 **no incluye** fuentes, imágenes ni iconos propietarios en sus
  activos de UI/producto: la UI usa los pictogramas vectoriales originales
  definidos en `src/Dino2.Desktop/SidebarIcons.cs` (código original del
  proyecto). Esta afirmación aplica a los activos del producto; el
  repositorio sí conserva artefactos de evidencia de terceros (páginas de
  Luján 2014), detallados en la sección 3.
- Las figuras PNG de `docs/figures` son gráficos generados por el proyecto y
  capturas de la propia UI.

## 3. Datos y evidencias de terceros

Datos usados solo para validación científica; se conservan con su procedencia
documentada y no se afirman como propiedad del proyecto:

| Banco | Fuente | Procedencia documentada |
|---|---|---|
| TCC-III | OpenFOAM ICengines (commit `8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1`) | `evidence/experimental-validation-13/tcc-iii/fuente.md` |
| X30 | Ortenzi & Bossaglia, DOI 10.3390/en16134947 (digitalización de Fig. 10) | `evidence/real-engines/REPRODUCIR.md` |
| Greeves 380 | Cahoon thesis (QUB), tablas 4.1–4.3 | `evidence/experimental-validation-13/greeves/fuente.md` |
| Luján 2014 | Luján et al., *Applied Thermal Engineering* (2014), DOI 10.1016/j.applthermaleng.2014.04.045; 10 páginas renderizadas a 300 dpi (`figures/page-*.png`) y figuras derivadas (`embedded/`, `composed/`, `digitalized/`) | `evidence/v4-2t-stage14-evaluacion/e1-lujan2014/INFORME.md` |
| Ortenzi & Bossaglia 2023 | PDF archivado (MDPI, acceso abierto), DOI 10.3390/en16134947; SHA-256 documentado en la fuente | `evidence/2t-scavenging-physical-model/source/ortenzi-bossaglia-2023.pdf` |

- La licencia de los datos de OpenFOAM ICengines (licencia de los archivos de
  entrada del commit citado) no ha sido verificada en línea (ver sección 4).
- Los datos digitalizados de X30 y Greeves provienen de publicaciones
  académicas citadas; su uso se limita a fines de validación y reproducción.
- El PDF de Luján 2014 no se copia ni redistribuye en el repositorio: solo
  están versionadas las imágenes de páginas extraídas como evidencia; la
  copia de consulta se conserva fuera del repositorio
  (`evidence/v4-2t-stage13/sources/SOURCE-REGISTER.md`).
- El PDF `ortenzi-bossaglia-2023.pdf` es una copia de acceso abierto
  archivada para validación científica; no se añade ni redistribuye más
  material de terceros.

## 4. Verificaciones pendientes

- Licencia de los datos de OpenFOAM ICengines en el commit citado.
- Reserva de redistribución de las imágenes de Luján 2014: el INFORME de
  `e1-lujan2014` declara que la licencia de redistribución del PDF requiere
  confirmación antes de compartirlo fuera del repositorio autorizado; las
  condiciones de las figuras derivadas (embedded/composed/digitalized)
  quedan pendientes de la misma confirmación.
- Licencia exacta del PDF abierto de Ortenzi & Bossaglia 2023 (MDPI) no
  verificada en línea; su uso se limita a validación con procedencia
  documentada.

Estas verificaciones de datos siguen abiertas y no se presentan como resueltas por la licencia del software. Las dependencias de código y el pack de iconos tienen las licencias declaradas arriba; las imágenes y datasets mantienen sus propias condiciones de redistribución y procedencia.

## 5. Ausencia de activos propietarios

Conforme a la misión del proyecto, Dino2 no copia interfaces, activos ni
recursos propietarios de simuladores comerciales. La referencia a esos
productos es exclusivamente funcional.
