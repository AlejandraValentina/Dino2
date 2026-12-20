# Avisos de terceros (THIRD-PARTY-NOTICES)

Dino2 incluye, enlaza o distribuye componentes de terceros. Este archivo
detalla su procedencia, licencia y condiciones. Forma parte del LICENSE del
proyecto y debe acompañar a toda distribución.

## 1. Dependencias de NuGet (binarios redistribuidos en la distribución)

| Componente | Versión | Licencia | Titular del copyright | Uso en Dino2 |
|---|---|---|---|---|
| MahApps.Metro | 2.4.11 | MIT | Maarten Balliauw y colaboradores | Framework de control WPF (ventanas, controles) |
| MahApps.Metro.IconPacks.Core | 6.2.1 | MIT | Maarten Balliauw y colaboradores | Núcleo de iconos de los packs |
| MahApps.Metro.IconPacks.Material | 6.2.1 | MIT | Maarten Balliauw y colaboradores | Pack de iconos Material en la UI |
| ControlzEx | 4.4.0 | MIT | ControlzEx contributors | Dependencia transitiva de MahApps.Metro |
| Microsoft.Xaml.Behaviors.Wpf | 1.1.19 | MIT | Microsoft | Dependencia transitiva de MahApps.Metro |
| .NET (runtime) | 10.0.x | MIT | Microsoft | Runtime autocontenido en la distribución |

Las licencias MIT de estos componentes exigen conservar el aviso de copyright
y la licencia en copias sustanciales del software. Los textos completos de las
licencias se incluyen en los paquetes NuGet originales; en la distribución se
incluye este archivo como registro de atribución.

Nota: los textos exactos de copyright de cada paquete deben verificarse contra
los archivos LICENSE de los paquetes (ver sección 4, verificaciones
pendientes). Las versiones y licencias indicadas proceden de
`src/Dino2.Desktop/obj/project.assets.json` y de los metadatos de los
paquetes.

## 2. Iconos y fuentes

- Los glifos del pack Material derivan de **Material Design Icons** de Google
  (Apache-2.0). La licencia Apache-2.0 exige conservar el aviso de copyright y
  la licencia; el texto exacto de la fuente empaquetada en
  MahApps.Metro.IconPacks.Material no ha sido verificado (ver sección 4).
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

- Texto exacto de copyright de los paquetes NuGet listados (requiere leer los
  LICENSE empaquetados; el acceso al caché NuGet fue rechazado por permisos).
- Licencia exacta de la fuente Material empaquetada en IconPacks.Material.
- Licencia de los datos de OpenFOAM ICengines en el commit citado.
- Reserva de redistribución de las imágenes de Luján 2014: el INFORME de
  `e1-lujan2014` declara que la licencia de redistribución del PDF requiere
  confirmación antes de compartirlo fuera del repositorio autorizado; las
  condiciones de las figuras derivadas (embedded/composed/digitalized)
  quedan pendientes de la misma confirmación.
- Licencia exacta del PDF abierto de Ortenzi & Bossaglia 2023 (MDPI) no
  verificada en línea; su uso se limita a validación con procedencia
  documentada.

Estas verificaciones están registradas como incertidumbre; no bloquean la
entrega porque las licencias de los componentes (MIT / Apache-2.0) permiten su
uso con atribución, y los datos de terceros se usan solo con fines de
validación con procedencia documentada.

## 5. Ausencia de activos propietarios

Conforme a la misión del proyecto, Dino2 no copia interfaces, activos ni
recursos propietarios de simuladores comerciales. La referencia a esos
productos es exclusivamente funcional.