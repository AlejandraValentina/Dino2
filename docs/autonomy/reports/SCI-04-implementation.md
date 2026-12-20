# SCI-04 · Informe de implementación — revisión Blair 1990/1996 y escalones de entrainment/combustión

**Tarea:** `SCI-04` (stream `science`, depende de `SCI-01`). **Rol:** ingeniero (implementación y verificación). **Fecha:** 2026-12-20.
**Rama:** `autonomous/work/sci-04`, HEAD `48eb856` («autonomy SCI-04: research»). **Árbol:** limpio al inicio y al cierre de esta fase (`git status --porcelain` sin entradas; `git diff --stat` vacío). No se hizo push ni se modificó el repositorio original.

## 1. Alcance y naturaleza de la tarea

SCI-04 es una tarea de revisión documental con verificación de estado del código: distinguir los bancos Blair (referencia) de la validación de motor, documentar el estado del escalón de entrainment y del indicador de detonación, y recopilar referencias donde existan. **No se modificó código ni pruebas**: el entregable es este informe, que consolida y verifica el informe de investigación `docs/autonomy/reports/SCI-04-research.md` contra el árbol de trabajo vigente.

## 2. Verificación de las afirmaciones del informe de investigación contra el código actual

Todas las referencias de código citadas por `SCI-04-research.md` fueron recontrastadas con el árbol actual (rama `autonomous/work/sci-04`):

| Afirmación (SCI-04-research) | Verificación en esta fase | Estado |
|---|---|---|
| Guarda REG-SCI-01 en el acoplador: omite el chequeo de dominio solo con zona no quemada vacía (`massU <= 1e-14`) | `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs:83-99` (comentario de intención :83-89, guarda :90); tasa cero en `:152`; el dominio «still applies» con masa fresca | **Confirmado** |
| Enumerado de correlación laminar con Metghalchi 1977 | `EntrainmentTwoZoneCoupler.cs:11-15` | **Confirmado** |
| Indicador de detonación diagnóstico: Livengood–Wu + Douaud–Eyzat, `I<1` no declara seguridad | `src/Dino2.Core/TwoStroke/KnockRisk2T.cs:11-22` (doc), `:27-33` (τ), `:47-50` (avisos ON), `:73-74` (avisos de resultado) | **Confirmado** |
| Banco Blair independiente con balances explícitos de masa/energía/trazador | `src/Dino2.Core/TwoStroke/BlairThermodynamicBank.cs:46-54` (doc y tolerancias), `:161-193` (residuos de masa, energía, trazador y especies) | **Confirmado** |
| Banco cuasidemensional `EntrainmentBurn2T` bloqueado para simulación normal; predeterminada Wiebe | `src/Dino2.Core/TwoStroke/TwoStrokeConfiguration.cs:1021-1022` (`ModelDomainException` «Entrainment experimental disponible en banco desacoplado…»), `:505` (identificador `-entrainment-bench-only-v2`); `README.md:5`; `src/Dino2.Cli/Program.cs:288,443` (`BurnLaw.PrescribedWiebe`); `src/Dino2.Desktop/DesignToolsWindow.cs:278,349` («Wiebe (predeterminada)») | **Confirmado** (evidencia adicional local: `TwoStrokeConfiguration.cs:1021-1022`, no citada en el informe de investigación) |
| Entrainment dos-zonas 1.7 opt-in con identificadores propios | `TwoStrokeConfiguration.cs:506-508` (`-entrainment-two-zone-v1`, `-laminar-surface-pending-v1`, `-mk1977-stoich-v1`) | **Confirmado** |
| Clasificación de datos: declarar clase no certifica la fuente | `docs/etapa16-calibracion.md:98`; clases en `src/Dino2.Core/Calibration/CalibrationModels.cs` (contrato citado por SCI-01) | **Confirmado** |
| Criterios SCI-01 (referencia vs validación, `0 VALIDATED`, bloqueos E08/E10/E13) | `docs/autonomy/reports/SCI-01-research.md:20-22,47-54,64,86,108,117,135,157-159,168-172` | **Confirmado** |

**Correcciones al informe de investigación: ninguna.** Los localizadores citados coinciden con el árbol vigente (la única diferencia observada es cosmética: el bloque de documentación del acoplador abarca `:57-63` y el informe cita `:57-62`, dentro del mismo bloque; no altera ningún hallazgo). No se modificó `SCI-04-research.md`.

## 3. Pruebas ejecutadas y resultados reutilizados

No se ejecutaron pruebas en esta fase porque **no hubo cambios de código** (árbol limpio, sin diff): no hay pruebas afectadas ni fallo que reproducir. Se reutilizan los resultados del checkpoint de fase registrado en `.git/dino2-autonomy/SCI-04-implement-phase-memory.json` (ejecuciones de esta misma tarea, exit confirmados):

| Comando | Exit | Resultado |
|---|---|---|
| `dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --entrainment-only` | 0 | `PASS 4T entrainment is coupled from global SOC through conservative EVO reunion (127329 ms)`; 1/1 grupos. Observación: cierre por correlación bloqueado fuera de dominio a 371,58° (`OutsideCorrelationDomain`, Metghalchi1977, Tu≈750 K); CA50=NaN en la corrida de diagnóstico (combustión incompleta, consistente con SCI-01:161) |
| `dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --two-zone-thermo-only` | 0 | `2/2 reactive test groups passed` (presión común, transferencia inter-zona, reacción, refinamiento RK4; geometría de llama con límites de correlación) |
| `dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --two-stroke-entrainment-only` | 0 | `PASS 2T entrainment participates in periodic host integration and reunites before EVO (72828 ms)`; 1/1 grupos. Observación: corridas bloqueadas por dominio declarado a 343,88° y 350,81° (límite 750 K, Metghalchi1977); CA50=NaN (consistente con E08) |

Estos selectores son diagnóstico parcial (no sustituyen la suite completa Reactive 24/24); la suite completa la ejecutará el orquestador tras la auditoría. Los bloqueos por dominio observados **no son fallos**: son el rechazo declarado y conservador que el propio informe documenta como estado esperado (MATRIZ E06/E08).

## 4. Consultas externas

Se escribió `docs/autonomy/consultations/requests/Q-SCI-04-BIBLIO-1.json` para las fichas primarias que la copia local no conserva (Douaud–Eyzat 1978, Livengood–Wu, ficha completa de Metghalchi–Keck 1982). No hay respuestas disponibles al inicio de la fase (buzón vacío); la tarea no depende de ellas: la aceptación se cumple «donde existan» con los ISBN/DOI/URL locales y los huecos quedan registrados como limitación (§5).

## 5. Limitaciones e incertidumbre

- **Sin validación experimental:** ningún caso Blair, entrainment o knock alcanza validación de motor; el estado general conservado es `0 VALIDATED` (etapa 3, `README.md:3`; SCI-01:20,64,117). Los bancos Blair son referencia/contraste de modelo (`analytical`/`experimental-digitized`), no banco independiente.
- **Verificación numérica parcial del entrainment:** 4T monocilíndrico y punto sintético verificados; punto 2T representativo no aceptado (límite 750 K); multicilindro (C3) y Desktop/persistencia (C4) bloqueados sin iniciar (SCI-01:81-83,158-159).
- **Bibliografía:** sin acceso web en esta sesión; los DOI locales no se resolvieron. Faltan fichas primarias de Douaud–Eyzat 1978 y Livengood–Wu, y título/revista/páginas de Metghalchi–Keck 1982 (consulta Q-SCI-04-BIBLIO-1 abierta). No se inventa ninguna fuente.
- **Evidencia archivada:** la carpeta `evidence/dino2-1.7-entrainment/` y los CSV de `docs/investigacion/datos-qub/` no se reanalizaron valor a valor en esta fase; las afirmaciones que dependen de ellos se atribuyen a SCI-01/REG-SCI-01.
- **Pruebas:** solo selectores de diagnóstico reutilizados del checkpoint (exit 0 confirmado); la suite completa Reactive y las baterías de aceptación corresponden al orquestador. No se repitieron builds ni suites sin cambios relevantes.
- **Incertidumbre de los cierres Blair:** la pureza de escape 1996 depende de la corrección de signo de la ec. 3.3.12 y de una regularización de nulos iniciales no documentada (`Blair-1996-FUENTE-VERIFICADA.md:5`); el caso Cartwright 125 no es ejecutable completo (faltan conductos, mapa de válvula y condiciones; YAM14 asumido).

## 6. Correspondencia con la aceptación de SCI-04

- ✅ Informe que distingue bancos Blair (referencia) de validación de motor: `SCI-04-research.md` §0, §1 (H1–H2), §2, §6.4, verificado en §2 de este informe.
- ✅ Estado del banco de entrainment (cuasidemensional bloqueado `TwoStrokeConfiguration.cs:1021-1022`; dos-zonas opt-in verificación parcial; arreglo REG-SCI-01 presente y con corridas de diagnóstico exit 0) y del indicador de detonación diagnóstico (`KnockRisk2T.cs`) documentado: §2–§3.
- ✅ Referencias con autor/título/página/ISBN/DOI/URL donde existen en la copia, con huecos explícitos: `SCI-04-research.md` §5 y §4 de este informe.

**Cierre:** SCI-04 queda documentado como **implementación + verificación numérica parcial, sin validación experimental**. No se modificó código, pruebas ni informes ajenos; único entregable de esta fase: este informe y la consulta bibliográfica abierta. Pendientes que alimentan tareas futuras: ficha bibliográfica primaria (§4), aceptación de un punto 2T dentro de dominio (E08) y digitalización separada de las series Blair 1990/1996 (`SCI-04-research.md` §6.2–6.3).