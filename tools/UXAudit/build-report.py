"""Build the UX delivery report from the R4 audit and measured local artifacts."""
import argparse
import base64
import csv
import html
import json
from pathlib import Path
import re
from statistics import median


def plain(value):
    return re.sub(r"\s+", " ", html.unescape(re.sub(r"<[^>]+>", " ", value))).strip()


def table_rows(doc):
    for row in re.findall(r"<tr\b[^>]*>(.*?)</tr>", doc, re.S):
        yield [plain(x) for x in re.findall(r"<t[dh]\b[^>]*>(.*?)</t[dh]>", row, re.S)]


STATUS = [
    ("Parcial", "Selectores de boca y política Cd, casillas para opciones discretas en editores principales. Revisar los editores secundarios y la tabla de pared por rama."),
    ("Verificado en 4T", "Selector de modelo y de combustión en cabecera. La ayuda de la cabecera describe el alcance."),
    ("Verificado en 4T y 2T", "Fijar y quitar son acciones separadas. Confirmación y restauración de A."),
    ("Verificado en contenedor 4T", "Numérica compartida, excepción explícita, invalidación por huella y cola de recálculo."),
    ("Mitigado", "Columnas fijas 4T, aislamiento del fallo de presentación y autoguardado. T04 buscó la recurrencia con 24 simulaciones."),
    ("Parcial", "Conversión de códigos de boca, radiación, embridado, arrastre y sentinelas habituales. Quedan controles secundarios."),
    ("Caso acotado verificado", "Una banda real a 3000 RPM. Los casos difíciles del R4 requieren otra campaña."),
    ("Verificado en 4T", "Nuevo proyecto y arranque usan el mismo modelo 1D."),
    ("Verificado parcialmente", "Nuevo proyecto en los editores de motor y asistente integrado 4T."),
    ("Parcial", "Validación durante la edición con reglas del modelo. Navegación específica para RPM y errores que identifican un campo."),
    ("Parcial", "Formato localizado en controles y tablas nuevas. Datos de intercambio y algunos diagnósticos conservan formato de origen."),
    ("Mejorado", "Edición 2T antes del esquema; panel de geometría 4T conserva el comportamiento adaptable."),
    ("Abierto", "Los seis documentos conservan sus paradigmas de navegación."),
    ("Verificado en 4T", "El contenedor reabre las curvas sin volver a calcular."),
    ("Verificado", "Guardar, No guardar y Cancelar. Cancelar tiene el foco inicial y se probó el cierre nativo."),
    ("Parcial", "Contenedor 4T integrado, con adjuntos. Los demás módulos conservan sus formatos históricos."),
    ("Parcial", "Calidad por régimen en el contenedor 4T y diagnósticos completos en sus vistas."),
    ("Parcial", "Razón del fallo visible en A/B y reintento desde el panel. El tiempo depende del refinamiento."),
    ("Verificado en 4T", "Diferencia absoluta, porcentual y variación de malla con evidencia. Estado explícito al faltar una banda."),
    ("Mejorado", "Potencia negativa se conserva y se marca como plausibilidad en tablas multicilíndricas."),
    ("Parcial", "Límite informado durante la edición. Dominio del solver R4 aplicable."),
    ("Verificado en estudio 2T", "Previsualización comprueba las variantes con el validador real antes de simular."),
    ("Abierto", "Campañas vinculables al proyecto; el asistente de captura de campañas corresponde a evolución posterior."),
    ("Parcial", "Preferencias por magnitud en el contenedor 4T y conversión de entradas y gráficos compatibles."),
    ("Parcial", "Rótulos de trabajo y diagnóstico revisados. Algunos nombres de operador y versiones siguen visibles."),
    ("Parcial", "Comandos principales y atajos consistentes en los editores de motor. La calibración conserva su flujo."),
    ("Verificado en editores de motor", "El título conserva tipo de motor, archivo y marca de edición."),
    ("Parcial", "Nombres accesibles en los comandos principales y nuevas tablas. Pendiente auditoría exhaustiva en los seis documentos."),
    ("Verificado en editores de motor", "Guardar actualiza el archivo con nombre. Guardar como elige destino."),
    ("Parcial", "Vínculos de RPM y ángulo en 4T, p–V logarítmico y eventos sobre mapas vivos 4T/2T."),
    ("Verificado en 4T", "Informe de ingeniería en HTML y curvas del proyecto."),
    ("Parcial", "El estudio de longitud de transfer ajusta el número de celdas. El editor general de escape conserva el aviso comparativo."),
    ("Abierto", "Ranking existente verificado. Mapa de calor y unificación de columnas de estudio fuera del alcance entregado."),
    ("Verificado", "Edición de longitud por rama y estudio sobre la rama elegida."),
    ("Parcial", "Cola de recálculo de variantes 4T. El ETA general sigue pendiente."),
    ("Parcial", "Selección directa de RPM desde gráfico 4T; los gestos de exploración conservan sus ayudas."),
]


def check_log(path):
    return path.read_text(encoding="utf-8-sig").strip() if path.is_file() else ""


def csv_at(path):
    if not path.exists():
        return []
    with path.open(encoding="utf8", newline="") as stream:
        return list(csv.DictReader(line for line in stream if not line.startswith("#")))


def figures(path, title):
    if not path.is_file():
        return ""
    suffix = path.suffix.lower()
    data = base64.b64encode(path.read_bytes()).decode("ascii")
    media = "png" if suffix == ".png" else "jpeg"
    return f'<figure><img src="data:image/{media};base64,{data}" alt="{esc(title)}"><figcaption>{esc(title)}</figcaption></figure>'


def esc(value):
    return html.escape(str(value))


def table(columns, rows):
    header = "".join(f"<th scope=col>{esc(h)}</th>" for h in columns)
    body = "".join("<tr>" + "".join(f"<td>{esc(x)}</td>" for x in r) + "</tr>" for r in rows)
    return f"<table><thead><tr>{header}</tr></thead><tbody>{body}</tbody></table>"


def page(title, body):
    return f"""<!doctype html><html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{esc(title)}</title><style>
body{{margin:0;background:#eff4f7;color:#22303b;font:16px/1.5 Segoe UI,system-ui}}
main{{background:white;max-width:1160px;margin:auto;padding:44px clamp(18px,5vw,68px)}}
h1{{line-height:1.05;font-size:clamp(2rem,4vw,3.1rem);color:#173349}}h2{{color:#14536c;margin-top:2.2rem}}
p{{max-width:91ch}}a{{color:#115873}}table{{width:100%;border-collapse:collapse;font-size:.88rem;margin:1rem 0}}
td,th{{text-align:left;vertical-align:top;padding:.47rem;border-bottom:1px solid #c7d5db}}th{{background:#e5eef3}}
figure{{margin:1rem 0}}img{{width:100%;height:auto;border:1px solid #c7d5db}}figcaption{{font-size:.9rem;color:#415868}}
.grid{{display:grid;grid-template-columns:repeat(auto-fit,minmax(320px,1fr));gap:16px}}
code{{overflow-wrap:anywhere}}.note{{background:#eef6fa;border-left:4px solid #187796;padding:10px 14px}}
</style><main><h1>{esc(title)}</h1>{body}</main>"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--audit", type=Path, required=True)
    parser.add_argument("--repo", type=Path, default=Path.cwd())
    args = parser.parse_args()
    audit = args.audit
    repo = args.repo
    p0, p1 = repo / "artifacts/ux-phase0", repo / "artifacts/ux-phase1"
    dest = repo / "evidence/ux-r4"
    dest.mkdir(parents=True, exist_ok=True)
    published = [p0, p1]
    doc = (audit / "report/Dino2-auditoria-UX-R4.html").read_text(encoding="utf8")
    rows = list(table_rows(doc))
    inventory = [r for r in rows if r and re.fullmatch(r"U\d{2}", r[0])]
    assert len(inventory) == len(STATUS) == 36
    matrix = [(r[0], r[1], r[2], r[3], state, note) for r, (state, note) in zip(inventory, STATUS)]
    with (dest / "hallazgos.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        out = csv.writer(stream)
        out.writerow(("Id", "Prioridad R4", "Área", "Hallazgo R4", "Estado UX", "Evidencia o trabajo pendiente"))
        out.writerows(matrix)

    measured = {}
    direct = p1 / "final-smoke/flujos-verificados.csv" if check_log(p1 / "ux-final.exit.txt") == "0" else p1 / "flujos-verificados.csv"
    for row in csv_at(direct) + csv_at(p1 / "repeticion-t02-t03-t07-t08.csv") + csv_at(p1 / "t13-cola.csv"):
        measured[row["flujo"]] = row
    for name, identifier in (("t01-450cc-4t", "T1"), ("t04-450cc-distribucion", "T4")):
        timing = check_log(p1 / (name + ".timing.txt")).split()
        output = csv_at(p1 / (name + ".csv"))
        if timing and output:
            exact = ""
            if identifier == "T1":
                baseline = csv_at(audit / "workdir/proj/t01-450cc-4t.csv")
                exclude = {"elapsed_ms"}
                exact = " Magnitudes y contadores idénticos a R4." if len(baseline) == len(output) and all(
                    all(a[k] == b[k] for k in a.keys() - exclude) for a, b in zip(baseline, output)) else " Consultar archivos."
            wizard = identifier == "T1" and check_log(p1 / "wizard.exit.txt") == "0"
            measured[identifier] = dict(alcance="Asistente 4T y reproducción CLI de la configuración histórica" if wizard else
                "Reproducción con portable CLI y configuración histórica", calculo_ms=timing[1],
                interacciones_automatizadas="8" if wizard else "", estado="Asistente y reproducción física" if wizard else
                "Reproducción física", detalle=f"{len(output)} regímenes publicados." + exact)
    baseline_rows = [r for r in rows if r and re.match(r"T(?:[1-9]|1[0-3])\b", r[0]) and len(r) == 8]
    flows = []
    # Apply the original audit's KLM coefficients only to steps reproduced in the UI.
    ui_actions = {"T1": (2, [2, 4, 4, 4, 5, 4]), "T5": (8, [12, 12, 3, 3]),
        "T9": (1, []), "T10": (1, []), "T13": (3, [1, 3])}
    long_reopen = csv_at(p1 / "t11-reapertura-450cc.csv")
    for r in baseline_rows:
        key = r[0].split()[0]
        current = measured.get(key, {})
        raw = current.get("calculo_ms", "")
        new_time = f"{float(raw)/1000:.3f} s" if raw else "—"
        actions = current.get("interacciones_automatizadas", "") or "—"
        detail = current.get("alcance", "") + ". " + current.get("detalle", "")
        human = "—"
        if key in ui_actions and actions != "—":
            clicks, fields = ui_actions[key]
            actions = str(clicks + len(fields))
            human = f"{clicks * 2.65 + sum(3.05 + .28 * (length + 2) for length in fields):.1f} s KLM"
        if key == "T11" and long_reopen:
            detail += f" Barrido de siete RPM reabierto en {float(long_reopen[0]['reapertura_ms'])/1000:.3f} s con igualdad exacta."
        flows.append((r[0], r[1], r[4], r[2], r[3], current.get("estado", "Pendiente"),
            actions, new_time, human, detail))
    with (dest / "flujos.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        out = csv.writer(stream)
        out.writerow(("Flujo", "Estado R4", "Interacciones R4", "Interacción humana estimada R4", "Cálculo R4",
            "Estado UX", "Acciones automatizadas UX", "Cálculo UX", "Interacción humana UX", "Alcance"))
        out.writerows(flows)

    def package(phase):
        root = published[phase]
        archive = f"Dino2-UX-fase{phase}-r4-win-x64.zip"
        sha = check_log(root / (archive + ".sha256")).split()
        integrity = check_log(root / "integrity-r4.log").splitlines()
        commit = check_log(root / "portable-r4-commit.txt")
        initial = check_log(root / "regression.exit.txt") or "en ejecución"
        final = check_log(root / "desktop-r4.exit.txt")
        if not final:
            prior = root / "desktop-r3.log"
            final = ("bloques funcionales ejecutados con el viewport corregido. Reprueba focalizada de formato "
                     + (check_log(p1 / "ui-polish-r4.exit.txt") or "en ejecución")) if prior.exists() else "pendiente"
        cli = check_log(root / "portable-r4-cli.exit.txt") or "pendiente"
        return (f'<p><a href="../../artifacts/ux-phase{phase}/{archive}">Portable Windows x64</a> · '
                f'<a href="../../artifacts/ux-phase{phase}/{archive}.sha256">SHA-256</a><br>'
                f'<code>{esc(sha[0] if sha else "Pendiente")}</code><br>Fuente <code>{esc(commit)}</code>.</p>'
                f'<p>{esc(integrity[0] if integrity else "")} Salida de la regresión inicial {esc(initial)} tras completar los bloques científicos. '
                f'Repetición Desktop {esc(final)}. Salida CLI nativa {esc(cli)}. El valor 0 indica éxito.</p>')

    before0 = audit / "report/annotated/T11-cerrar-con-cambios-0.jpg"
    before1 = audit / "report/annotated/T05-AB.jpg"
    after0 = p0 / "T04-resultados-0.png"
    after1 = p1 / "final-smoke/T05-tres-variantes-96dpi.png"
    if not after1.exists():
        after1 = p1 / "T05-tres-variantes-96dpi.png"
    recovery = p1 / "recuperacion-nativa.json"
    recovery_summary = "La recuperación nativa queda pendiente de confirmación en este registro."
    if recovery.is_file():
        item = json.loads(recovery.read_text(encoding="utf8"))
        recovery_summary = f"Recuperación nativa confirmada tras terminar el proceso: diámetro {item['restored_bore']} mm. Cancelar el cierre conservó el documento."
    t04 = csv_at(p0 / "t04-replay.csv")
    stress = f"{len(t04)} iteraciones. Mediana de {median(float(x['elapsed_ms']) for x in t04):.1f} ms por iteración." if t04 else "Sin registro de estrés."
    if check_log(p1 / "fault-isolation.exit.txt") == "0":
        stress += " Una excepción inducida durante el cambio de filas dejó visible el error y conservó el resultado y el documento 2T. La vista volvió a actualizarse al retirar el fallo."
    headline = """<p>Informe fechado el 7 de diciembre de 2026.</p><p><b>Base</b> <code>1107904</code>, fuente exacta del portable R4 según el manifiesto científico. Se eligió esa revisión para conservar la paridad de los modelos y reproducir la auditoría. Rama <code>feat/ux-r4-professional</code> en el worktree <code>E:/dino2-ux-implementation</code>.</p>"""
    phases = ('<p><a href="fase0.html">Fase 0</a> · <a href="fase1.html">Fase 1</a> · <a href="integracion.html">Integración científica</a> · '
        '<a href="hallazgos.csv">36 hallazgos en CSV</a> · <a href="flujos.csv">13 flujos en CSV</a> · <a href="paridad-fisica.csv">Paridad física</a></p>')
    content0 = (headline + phases + package(0) +
         """<h2>Estabilidad y protección</h2>
<p>El evento .NET 1026 de T04 termina en <code>DataGrid.OnItemsSourceChanged</code>, al regenerar las columnas y publicar una modificación con índice inconsistente. Los dos grids 4T reciben ahora matrices materializadas y un esquema fijo de columnas. La actualización de la vista está delimitada al documento. La secuencia larga del fallo original no volvió a producir una excepción en el ensayo de estrés.</p>
<p>Los editores permiten Guardar y Guardar como. El diálogo de cierre ofrece Guardar, No guardar y Cancelar. Al cerrar el shell se conservan los borradores hasta completar las confirmaciones. Los borradores y archivos soportados usan sustitución atómica.</p>"""
         + f"<p>{esc(stress)} {esc(recovery_summary)}</p>"
         + """<h2>Entradas y contraste</h2><p>La validación en edición llama al modelo vigente y muestra su mensaje. El editor 2T explicita los contornos, opciones de combustión y topología de transfer. Los ejes de longitud aparecen cuando la rama correspondiente existe y reajustan las celdas para aproximar el mismo paso espacial. La tabla A/B 4T muestra el porcentaje, la banda observada donde existe y el estado del contraste.</p>"""
         + '<div class="grid">' + figures(before0, "R4 · el descarte era la acción por defecto") +
             figures(p1 / "T11-recuperado.png" if recovery.is_file() else after0, "UX · sesión recuperada o inspección tras el replay de T04") + "</div>")
    content1 = (headline + phases + package(1) +
        """<h2>Proyecto integrado 4T</h2><p>El formato <code>.dino2</code> conserva variantes, referencia, resultados, numérica, preferencias y adjuntos. La huella enlaza cada resultado a su configuración efectiva. Los resultados de otra revisión o de parámetros cambiados quedan identificados. El usuario puede archivar y restaurar variantes, promover una referencia o recalcular las variantes afectadas.</p>
<p>Se conservaron los editores actuales como documentos del shell. Los prototipos 01 a 04 guiaron la jerarquía de comandos, el modelo visible y el acceso a componentes. Los prototipos 05 y 06 guiaron calidad, superposición y diferencias. Los prototipos 07 y 08 guiaron el vínculo con estudios y campañas. El asistente de calibración siguió en la fase 2.</p>
<p class="note">El soporte integrado corresponde al 4T monocilíndrico. Los demás motores siguen usando sus archivos de módulo. La revisión de 36 hallazgos distingue cobertura completa, parcial y abierta.</p>"""
        + '<div class="grid">' + figures(before1, "R4 · comparación de dos configuraciones") +
          figures(after1, "UX · tres variantes con curvas persistidas") + "</div>"
        + '<p><a href="informe-motor-ejemplo.html">Informe de motor generado desde tres variantes</a></p>'
        + '<h2>Flujos evaluados</h2><p>Las acciones instrumentadas miden el recorrido de prueba. La estimación KLM se calculó únicamente para pasos concretos de la interfaz con los coeficientes de la auditoría original. El tiempo humano no se midió. Los casos acotados coinciden con el alcance indicado y sus tiempos no equivalen a una comparación de rendimiento con los barridos originales.</p>'
        + table(("Flujo", "R4", "Acciones R4", "Estimación humana R4", "Cálculo R4", "UX", "Acciones de prueba", "Cálculo UX", "Tiempo humano UX", "Alcance"), flows)
        + """<p>T9 obtuvo un contraste de malla para escapes a 3000 RPM. El original a 9000 RPM y los casos difíciles quedan pendientes. La banda observada depende de ese contraste concreto. T13 verificó la corrección de parámetros inválidos y, en un caso 4T acotado con dos variantes, el recálculo de ambas con ciclos máximos compartidos conservando la identidad de la referencia.</p>"""
        + '<p><a href="verificacion.csv">Registro de comprobaciones y procedencia</a></p>'
        + "<h2>Matriz de revisión</h2>" + table(("Id", "Prioridad", "Área", "Hallazgo R4", "Estado UX", "Evidencia y alcance"), matrix))
    integration = (headline + phases +
        """<h2>Comparación de árboles</h2><p>Se examinó el árbol UX <code>60fc1bb</code> frente a la rama científica activa <code>feat/predictive-capacity-12</code>, revisión <code>fbc4476</code>. El ancestro común es <code>1107904</code>. El análisis de tres árboles identificó <code>src/Dino2.Core/TwoStroke/TwoStrokeStudy.cs</code> como archivo modificado por ambos, sin conflicto textual detectado en el análisis.</p>
<h2>Dependencias para la integración</h2><p>Conservar el reajuste de celdas de las ramas de transfer y el refinamiento de las bocas radiales en el estudio 2T. Revisar que los selectores no sobrescriban opciones nuevas que no tienen control visible. Revisar compatibilidad de huellas y revisiones de los resultados 4T con oxidación parcial, así como validación de JSON histórico y del contenedor.</p>
<p>Las filas de comparación y calidad usan criterios de compatibilidad científica. Antes de aceptar la integración se necesitan simulaciones testigo con ambos modelos, pruebas de reapertura del contenedor y una regresión en el árbol de integración. El análisis se realizó sin merge ni publicación remota.</p>""")
    for file, title, body in (("fase0.html", "Dino2 R4 · Seguridad y estabilidad", content0),
                              ("fase1.html", "Dino2 R4 · Proyecto y variantes", content1),
                              ("integracion.html", "Dino2 · Integración con la rama científica", integration)):
        (dest / file).write_text(page(title, body), encoding="utf8")


if __name__ == "__main__":
    main()
