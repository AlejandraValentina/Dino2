# Pruebas de escenarios A–G sobre Dino2 1.3.1 (antes/después)

Método: portable 1.3.1 extraído en `%TEMP%\opencode\dino2-ux131-v2` (SHA verificado, `RELEASE.json` commit `348bd5b`, árbol limpio), perfil limpio (preferencias apartadas y restauradas después). Interacción por UI Automation y por arnés en proceso `--ux131-captures` de la suite Desktop (mismo binario Desktop, `tests/Dino2.Desktop.Tests/Ux131Captures.cs`): el log completo está en `harness-escenarios.log`. Tiempos de solver = los que declara la propia app; tiempos de configuración = acciones UIA/arnés equivalentes (sin clics humanos literales). Comparación numérica en `COMPARACION-ANTES-DESPUES.csv`.

## Primer uso

- **Antes (1.3.0):** arranque directo en Motor 4T MUSCL, sin elección ni ejemplos visibles.
- **Después (1.3.1):** título «Dino2 · Inicio» a los 5,5 s; tarjetas de motor, 9 plantillas con destino y detalle (`uia-bienvenida.txt`), recientes (vacío en perfil limpio), Herramientas de investigación separadas y checkbox «Abrir directamente el último motor». Sin simulaciones automáticas.

## Escenario A — 2T 125 cc

Misma provocación combinada de la auditoría, ahora con selección de grupo previa a cada campo (CR 12, RPM fin 8000, admisión 150 mm, colector 33 mm, AFR 13, Cd transfers 0,72):

- **Antes:** «0/5 regímenes periódicos · 0,10 s», curvas vacías, causa solo en la columna 38.
- **Después:** «0/5 regímenes periódicos · 0,04 s» **con aviso en Curvas** (conteo por estado + causa + Ir a Resultados/Ir al campo); el botón Ir al campo se pulsó en el arnés y selecciona el grupo Combustión y enfoca AFR (la medición de foco del arnés no fue concluyente por referencia obsoleta al textbox, `focused AFR: False` en el log — se declara, no se oculta).
- Recuperación revirtiendo a valores de plantilla: **3/3 periódicos · 24,71 s** (antes: 24,95/24,19 s limpios). AFR 13 a solas: 3/3 en 25,52 s en ambas versiones (la causa es la combinación, no un campo único: no se afirma más de lo medido).
- Modo Básico: el resumen (124,8 cm³ · atrapada · primaria) y la barra de la shell son visibles sin scroll; los campos avanzados de Cárter/Combustión aparecen plegados con el texto de modo.

## Escenario B — 2T de competición

Sin re-simulación en esta ronda (Core idéntico; la suite DesignToolsSmoke y la simulación portable `--portable-1.3` corren dentro de `verify.ps1`: verde). Cambios verificados por suite y por inspección: combos descriptivos en Tipo/Modo/auxiliares, paneles de 340 px, ejes en Áreas-tiempo, y resumen permanente de la shell contando auxiliares/boost/powervalve desde la configuración activa.

## Escenario C — 4T

Suite verde (`verify.ps1`): defaults físicos 11/11 periódicos, contraste de malla A/B habilitado (tras revertir el formateo de campos a round-trip `R`), roundtrips guardar/abrir/exportar. Cambios UI verificados en capturas de la suite (14:10): menú visible, barra de resumen (con el defecto «ComboBoxItem:» ya corregido después, ver `CAMBIOS-INTERFAZ.md`), pestañas avanzadas ocultas en Básico, indicada verde discontinua / cigüeñal naranja continua.

## Escenario D — Herramientas

Suite `--design-tools-1.1` y `--portable-1.3` dentro de `verify.ps1`: verde. El arnés capturó las tres pestañas afectadas (imágenes negras por la degradación de sesión, ver `AUDITORIA-VISUAL-FINAL.md`); la verificación es por suite + lectura de código (anchos 340, combos, ejes).

## Escenario E — A/B y estudios

Suite de estudios y Phase2 dentro de `verify.ps1`: verde. Rótulos Inicio/Fin/Paso incorporados en el panel 2T. Sin re-medición temporal del estudio (129 s en 1.3.0; el solver no cambió).

## Escenario F — Multicilíndricos

Suite Multi/Multi2T dentro de `verify.ps1`: verde. En el arnés: fases duplicadas en Multi 4T (3 cilindros, fase3 = fase2) con la barra `InputProblem` visible («No se puede simular: Los desfases…», captura 13 afectada por el negro de sesión; evidencia por log + suite). Fases de ejemplo anunciadas al cambiar el número de cilindros (código + suite).

## Escenario G — Errores y recuperación

- Formato inválido / CR negativa: Simular deshabilitado **con barra de aviso y foco al campo** en 2T/4T/Multi (antes: solo estado inferior u obsoleto).
- Dominio AFR (combinado): aviso en Curvas con causa y salto (antes: columna 38).
- Cancelación: sin cambios (la suite la verifica; mensaje «Cancelado. Se conservan los resultados anteriores» en Multi, «Cálculo cancelado» en 2T/4T ya existentes).

## Resoluciones y escalados

Probado realmente: ventana a 1440×900 y capturas de la suite a 1440×850@96dpi y 1040×660@144dpi (equivalente a 1560×990) — en esas capturas la navegación compacta a iconos funciona y las barras envuelven. **No verificado en esta sesión:** 1366×768 y 1920×1080 en hardware ni escalado 100 %/150 % interactivo (la sesión RDP cambió de 1536×864@125 % a 1920×1080 durante la jornada y su renderizado se degradó; ver `AUDITORIA-VISUAL-FINAL.md`). Las capturas de la suite a 1440/1040 son la evidencia de layout disponible.
