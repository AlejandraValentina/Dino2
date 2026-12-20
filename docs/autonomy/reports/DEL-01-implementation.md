# DEL-01 — Licencia y atribuciones: informe de implementación

Fecha: 2026-12-20. Rama: `autonomous/work/del-01`. Alcance: agregar LICENSE en la raíz, documentar atribuciones de dependencias y activos, sin copiar interfaces ni activos propietarios. No se modificó código C# ni controles.

## 1. Archivos modificados o creados

| Archivo | Acción | Contenido |
|---|---|---|
| `LICENSE` | Creado | Licencia propietaria en español ("todos los derechos reservados"), con cláusula de exclusión de terceros que remite a THIRD-PARTY-NOTICES.md, exención de garantía y disclaimer de validación científica. |
| `THIRD-PARTY-NOTICES.md` | Creado | Tabla de dependencias NuGet (MahApps.Metro 2.4.11, IconPacks.Core/Material 6.2.1, ControlzEx 4.4.0, Microsoft.Xaml.Behaviors.Wpf 1.1.19, .NET runtime — todas MIT), iconos/fuentes, procedencia de datos de terceros (TCC-III, X30, Greeves) y verificaciones pendientes. |
| `scripts/publish.ps1` | Editado (2 líneas) | Copia `LICENSE` y `THIRD-PARTY-NOTICES.md` al ZIP de distribución. |
| `scripts/publish-portable.ps1` | Editado (1 línea) | Copia `LICENSE` y `THIRD-PARTY-NOTICES.md` al staging del portable. |
| `docs/autonomy/consultations/requests/Q-DEL-01-LIC-01-7d41c9a3e8.json` | Creado | Consulta no bloqueante sobre verificación de licencias de ICengines y fuente Material (el directorio de consultas está excluido del árbol git por `.git/info/exclude`). |

## 2. Decisiones y justificación

- **Licencia propietaria** en lugar de MIT/Apache: la misión define Dino2 como "producto comercial original" con "entrega comercial" (objetivo 6); no hay indicio de intención de open source. Se registró que el nombre de la entidad legal y los términos definitivos deben revisarlos el responsable legal antes de distribuir.
- **Atribuciones en THIRD-PARTY-NOTICES.md** además del LICENSE: las licencias MIT de los paquetes exigen conservar avisos de copyright; un archivo dedicado cumple eso y centraliza la procedencia de datos de terceros.
- **Scripts de publicación**: ambos distribuían README/docs/ejemplos pero no LICENSE; agregarlo es cambio acotado del alcance de entrega (objetivo 6 de la misión).
- **README.md no editado**: la actualización de cabecera de versión es alcance de DEL-02; se registra la superposición para que DEL-02 no duplique trabajo.
- **Consulta no bloqueante**: la verificación en línea de licencias exactas es imposible (webfetch denegado; caché NuGet rechazado por permisos, no reintentado). Las licencias conocidas (MIT/Apache-2.0) permiten el uso con atribución, así que se registró como incertidumbre en vez de bloquear.

## 3. Verificaciones ejecutadas

- `git status --short`: confirma exactamente los cambios esperados (2 scripts modificados, LICENSE y THIRD-PARTY-NOTICES.md nuevos).
- `git check-ignore`: confirma que `docs/autonomy/consultations/` está excluido del árbol tracked (gestionado por el orquestador), y que `docs/autonomy/reports/` sí está trackeado.
- Relectura de las secciones editadas de ambos scripts: las líneas de copia son sintácticamente consistentes con el estilo existente (`Copy-Item -LiteralPath`).
- Glob de activos binarios en `src/` (`*.ico,*.ttf,*.otf,*.woff,*.woff2,*.eot,*.png,*.jpg,*.jpeg,*.gif,*.bmp`): **vacío** — confirma que no se copiaron activos propietarios ni binarios de terceros al árbol del proyecto; los pictogramas de la UI son originales (`src/Dino2.Desktop/SidebarIcons.cs`).
- Versiones de dependencias verificadas contra `src/Dino2.Desktop/Dino2.Desktop.csproj` (líneas 24–25) y `obj/project.assets.json` (resueltos: ControlzEx 4.4.0, Microsoft.Xaml.Behaviors.Wpf 1.1.19, IconPacks.Core 6.2.1).
- No se ejecutó `dotnet build`: no hubo cambios de código; el build base (0 advertencias/0 errores, 11 proyectos) aportado por el orquestador no se ve afectado.

## 4. Limitaciones e incertidumbres registradas

- **Textos exactos de copyright de los paquetes NuGet no verificados**: el acceso al caché NuGet fue rechazado por permiso (`ACP permiso rechazado: mahapps*/**`); no se reintentó. Registrado en THIRD-PARTY-NOTICES.md §4.
- **Licencia de la fuente Material empaquetada en IconPacks.Material no verificada en línea** (webfetch denegado); se documenta la derivación de Material Design Icons (Apache-2.0) como dato bien establecido.
- **Licencia de los datos de OpenFOAM ICengines (commit `8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1`) no verificada en línea**; el uso se limita a validación científica con procedencia documentada (`evidence/experimental-validation-13/tcc-iii/fuente.md`).
- **Entidad legal del titular pendiente** de input del propietario; la línea de copyright usa "Copyright (c) 2026 Dino2".
- Los scripts de publicación no se ejecutaron (requieren árbol limpio y publican distribuciones); las ediciones se verificaron por relectura. `publish-portable.ps1` exige árbol limpio en runtime: los archivos nuevos deben estar commiteados por el orquestador antes de usarlo.
- Consulta Q-DEL-01-LIC-01 queda abierta (no bloqueante); si una respuesta futura cambia alguna licencia, debe corregirse THIRD-PARTY-NOTICES.md.

## 5. Criterios de aceptación

- LICENSE presente en la raíz: **cumplido**.
- Atribuciones de dependencias y activos documentadas: **cumplido** (THIRD-PARTY-NOTICES.md + procedencia de datos en evidencias).
- Sin activos propietarios copiados: **cumplido** (verificado por glob; UI usa pictogramas originales).

## 6. Parche de corrección tras revisión 2 (2026-12-20)

La revisión `DEL-01-review-2.json` dio veredicto `fix` con el seguimiento DEL-01b: THIRD-PARTY-NOTICES.md omitía dos activos de terceros presentes en el repositorio (páginas renderizadas de Luján 2014 y el PDF ortenzi-bossaglia-2023) y la afirmación de §2 sobre ausencia de imágenes propietarios no delimitaba el alcance. Se aplicó un parche acotado de documentación (sin cambios de código ni de controles):

| Archivo | Acción | Contenido |
|---|---|---|
| `THIRD-PARTY-NOTICES.md` | Editado (§2, §3, §4) | §2 delimita la afirmación de activos de UI/producto y corrige la descripción de `docs/figures` (gráficos propios + capturas de la UI); §3 añade las filas Luján 2014 (DOI 10.1016/j.applthermaleng.2014.04.045, 10 páginas 300 dpi y figuras derivadas, procedencia en `e1-lujan2014/INFORME.md`) y Ortenzi & Bossaglia 2023 (PDF MDPI, DOI 10.3390/en16134947, ubicación `evidence/2t-scavenging-physical-model/source/`), más notas de que el PDF de Luján no se redistribuye y de que no se añade material de terceros nuevo; §4 registra la reserva de redistribución de Luján y la licencia exacta del PDF MDPI como verificaciones pendientes. |
| `docs/autonomy/consultations/requests/Q-DEL-01-LIC-02-9f3c2a71b4.json` | Recreado | La consulta Q-DEL-01-LIC-01 anterior ya no existe en el directorio (vaciado); se recrea la solicitud no bloqueante con los pendientes de licencia (NuGet, fuente Material, ICengines, Luján, Ortenzi). El directorio sigue excluido del árbol git (`.git/info/exclude`). |

Verificaciones de este parche:

- `git status --short`: solo `THIRD-PARTY-NOTICES.md` modificado (más el presente informe); ningún activo nuevo añadido al árbol.
- Relectura completa de THIRD-PARTY-NOTICES.md tras las tres ediciones: secciones 2–4 coherentes; los DOI y rutas citados provienen de `e1-lujan2014/INFORME.md`, `2t-scavenging-physical-model/INFORME.md` (línea 28) y `SOURCE-REGISTER.md`.
- Glob de `evidence/v4-2t-stage14-evaluacion/e1-lujan2014/**` y `evidence/2t-scavenging-physical-model/source/*`: confirma los activos ya existentes (10 páginas `page-*.png`, `embedded/`, `composed/`, `digitalized/`, y el PDF) sin añadir ninguno nuevo.
- No se ejecutó `Get-FileHash` sobre el PDF de Ortenzi: la operación fue rechazada por permiso ACP y no se repite; el SHA-256 se cita desde `INFORME.md` (documentado en la fuente).
- `dotnet build Dino2.slnx --nologo -v q`: **Compilación correcta, 0 advertencias, 0 errores** (1:20). Sin cambios de código, la compilación no se ve afectada por el parche.

Limitaciones del parche: las verificaciones de texto exacto de licencias siguen pendientes (§4) y la consulta Q-DEL-01-LIC-02 queda abierta (no bloqueante). Los criterios de aceptación de la sección 5 siguen cumplidos, ahora con la validación completa del criterio 2 sobre activos de terceros en evidencia.