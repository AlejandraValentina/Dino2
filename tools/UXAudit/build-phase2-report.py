"""Render the phase 2 delivery record from the checked-in R4 matrix and local runs."""
import argparse
import csv
import html
import json
from pathlib import Path
import runpy

helper = runpy.run_path(str(Path(__file__).with_name("build-report.py")))
table, page, figures = (helper[name] for name in ("table", "page", "figures"))


def rows(path):
    if not path.exists():
        return []
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(row for row in stream if not row.startswith("#")))


def read(path):
    return path.read_text(encoding="utf-8-sig").strip() if path.exists() else ""


def write(path, entries):
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=entries[0].keys())
        writer.writeheader()
        writer.writerows(entries)


phase2 = {
    "U01": ("Parcial", "El editor de ramas de transfer usa cuatro modos de pared con selector. Faltan revisar los demás editores secundarios."),
    "U02": ("Verificado en 4T", "El selector físico 4T sigue en la cabecera. El árbol da acceso común a las secciones existentes."),
    "U03": ("Parcial", "Archivo reversible y referencias explícitas en los contenedores. Los editores históricos conservan sus propios comandos."),
    "U04": ("Parcial", "Aplicación explícita de ajustes desde una variante y recálculo de resultados afectados. Los contenedores nuevos guardan los ajustes efectivos y excepciones por variante."),
    "U05": ("Parcial", "Se conservaron el render fijo 4T y la recuperación ya comprobada. Los contenedores nuevos guardan borradores al actualizar su estado."),
    "U07": ("Abierto", "El contraste original conserva sus criterios y diagnósticos. El mapa y la clasificación no estiman bandas nuevas."),
    "U09": ("Parcial", "El asistente 4T sigue disponible. Los motores restantes se incorporan desde su editor o desde un archivo histórico."),
    "U10": ("Parcial", "Se conservaron las reglas inmediatas de los editores. Búsqueda contextual y enlaces a campos existentes."),
    "U13": ("Parcial", "Árbol y esquema fijo con navegación común para grupos, resultados y propiedades de los cuatro motores. Los editores centrales siguen siendo nativos por motor."),
    "U14": ("Verificado en 4T", "El contenedor 4T existente conserva la reapertura de resultados."),
    "U16": ("Parcial", "Se comprueba reapertura de proyectos con tres variantes y resultados en las tres familias nuevas. Los adjuntos pueden representar estudios, campañas y campos."),
    "U17": ("Parcial", "Tabla por variante y régimen con estados, diferencias y mensajes nativos. Vistas de diagnóstico existentes accesibles desde el árbol."),
    "U18": ("Parcial", "El contraste existente conserva el mensaje y el panel original. Queda integrar su seguimiento al planificador común."),
    "U19": ("Parcial", "Las variantes nuevas muestran diferencias en RPM comunes cuando coinciden las revisiones. La comprobación se consulta en el editor científico nativo."),
    "U22": ("Parcial", "Previsualización 2T existente y mapa de candidatos con estados. Queda implementar el mismo flujo en los otros módulos."),
    "U23": ("Parcial", "Creación visual de una campaña de fricción constante 4T mediante CSV con procedencia. Revisión con el contrato real y sesiones de validación separadas."),
    "U24": ("Parcial", "Potencia global y unidades de presión, temperatura y par en gráficos compatibles. Falta la conversión transversal de entradas y longitud."),
    "U26": ("Parcial", "Comandos comunes de proyecto en el shell, con acciones nativas históricas preservadas."),
    "U28": ("Parcial", "Árbol, búsqueda, selector de pared y asignación de eje con nombres de automatización. Falta la auditoría completa por teclado y lector."),
    "U30": ("Parcial", "Clic en potencia para ir al ciclo de RPM más cercano en los cuatro motores. P–V logarítmico en ambos monocilíndricos. Falta cobertura de P–V y cursor angular homogénea en las redes."),
    "U31": ("Parcial", "Informe HTML en las cuatro familias. El 4T existente exporta gráfico incrustado; los nuevos incluyen configuraciones, potencia y diagnósticos."),
    "U33": ("Parcial", "Mapa 2D interactivo para candidatos 2T. El refinamiento y el diagnóstico original siguen disponibles; falta cobertura equivalente transversal."),
    "U34": ("Parcial", "La longitud de una rama de transfer sigue como eje. La búsqueda permite asignar al primer eje las propiedades 2T presentes en el catálogo."),
    "U35": ("Parcial", "Turno compartido entre las colas de los contenedores nuevos. El progreso y la cancelación usan el solver existente. Otras operaciones y ETA quedan fuera."),
    "U36": ("Parcial", "Enlace directo desde la curva al ciclo y navegación del árbol con teclado. La inspección avanzada sigue en las vistas nativas.")
}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--repo", type=Path, default=Path.cwd())
    parser.add_argument("--audit", type=Path, required=True)
    args = parser.parse_args()
    root, audit = args.repo, args.audit
    run = root / "artifacts/ux-phase2"
    baseline = root / "evidence/ux-r4"
    output = root / "evidence/ux-phase2"
    output.mkdir(parents=True, exist_ok=True)
    matrix = rows(baseline / "hallazgos.csv")
    assert len(matrix) == 36
    for row in matrix:
        status, note = phase2.get(row["Id"], (row["Estado UX"], "Se conserva la cobertura documentada en la entrega UX previa."))
        row["Estado fase 2"] = status
        row["Evidencia fase 2"] = note
    write(output / "hallazgos.csv", matrix)
    flows = rows(baseline / "flujos.csv")
    assert len(flows) == 13
    recorded = {}
    for name in ("flujos-verificados.csv", "repeticion-t02-t03-t07-t08.csv"):
        for row in rows(run / "workflow" / name):
            recorded[row["flujo"]] = row
    for row in rows(run / "workflow-extra/t13-cola.csv"):
        recorded[row["flujo"]] = row
    for name, code in (("t01-450cc-4t", "T1"), ("t04-450cc-distribucion", "T4")):
        timing = read(run / (name + ".timing.txt")).split()
        result = rows(run / (name + ".csv"))
        previous = rows(root / "artifacts/ux-phase1" / (name + ".csv"))
        if timing and result and timing[0] == "0":
            exact = len(result) == len(previous) and all(
                all(a[k] == b[k] for k in a.keys() - {"elapsed_ms"}) for a,b in zip(result,previous))
            recorded[code] = dict(estado="Reproducción física CLI", calculo_ms=timing[1],
                alcance=f"{len(result)} regímenes. Paridad con la primera UX {'exacta' if exact else 'pendiente'}.",
                detalle="Asistente 4T también repetido." if code == "T1" and read(run/"ux-wizard.exit.txt") == "0" else "")
    original = read(run / "t09-original.json")
    stage9 = "Contraste original pendiente en este registro. Se conserva el diagnóstico histórico a 9000 RPM."
    if original:
        reference = json.loads(original)
        band = reference.get("ObservedBand")
        stage9 = ("Contraste original 2T del candidato 3 completado con banda " + str(band) + " W." if band is not None
            else "Contraste original 2T del candidato 3 incompleto. Sin banda. Se conservaron los niveles y sus diagnósticos.")
        if reference.get("Milliseconds") is not None:
            stage9 += f" Duración {reference['Milliseconds']/1000:.1f} s."
        failed = [level for level in reference.get("Levels",[]) if level.get("Error")]
        if failed:
            stage9 += " " + " ".join(f"Malla ×{level['Scale']}. {level['Error']}" for level in failed)
    for row in flows:
        code = row["Flujo"].split()[0]
        record = recorded.get(code, {})
        row["Estado fase 2"] = record.get("estado", "Sin medición posterior registrada")
        row["Acciones automatizadas fase 2"] = record.get("interacciones_automatizadas") or "—"
        value = record.get("calculo_ms","")
        row["Cálculo fase 2"] = f"{float(value)/1000:.3f} s" if value else "—"
        row["Tiempo de interacción fase 2"] = "Sin medición humana"
        row["Alcance fase 2"] = " ".join(filter(None,(record.get("alcance"),record.get("detalle"))))
        if code == "T9":
            row["Alcance fase 2"] += " " + stage9
    write(output / "flujos.csv", flows)

    source = read(run / "portable-commit.txt")
    digest = read(run / "Dino2-UX-fase2-r4-win-x64.zip.sha256").split()
    sha = digest[0] if digest else "pendiente"
    summaries = []
    for label, test in (("Construcción portable", "publish-r4"), ("Integridad ZIP", "integrity-r4"),
                        ("Integración y esquema de cuatro módulos", "topology-final"), ("Regresión científica y Desktop del bloque inicial", "regression"),
                        ("Desktop de la revisión distribuida", "desktop-r4"),
                        ("Navegación, recuperación del proyecto 2T y disposición nativa", "native-layout"), ("Recuperación nativa", "recovery-final"),
                        ("Mapa paramétrico", "heat-map"), ("Contraste original", "t09-original")):
        code = read(run / (test + ".exit.txt"))
        summaries.append((label, "Correcta" if code == "0" else "Fallo" if code else "Pendiente al corte", code or "—"))
    linkbar = ('<p><a href="informe.html">Informe</a> · <a href="arquitectura.html">Arquitectura</a> · '
               '<a href="integracion.html">Integración científica</a> · <a href="hallazgos.csv">36 hallazgos</a> · '
               '<a href="flujos.csv">13 flujos</a></p>')
    report = linkbar + f"""<p>Entrega parcial de evolución UX. Fuente <code>{source}</code>, derivada de <code>d08583c</code> en un worktree dedicado.</p>
<p><a href="../../artifacts/ux-phase2/Dino2-UX-fase2-r4-win-x64.zip">Portable Windows x64</a> ·
<a href="portable.sha256">SHA-256</a><br><code>{html.escape(sha)}</code></p>
<h2>Resultados</h2>
<p>Se probaron resultados reales de 2T monocilíndrico y de redes 4T y 2T. Cada archivo guardó tres variantes, una archivada, y reprodujo exactamente la potencia sin simular de nuevo. El 4T monocilíndrico conserva su contenedor y sus pruebas de reapertura.</p>
<p>La creación de campañas admite fricción constante para 4T y CSV de columnas conocidas. El motor de calibración revisa los observables y la procedencia. Las sesiones reservadas se conservan en otro archivo para evitar que entren en el ajuste. <a href="mediciones-ejemplo.csv">CSV sintético de ejemplo</a>.</p>
<p>{html.escape(stage9)} <a href="t09-original.json">Niveles del contraste</a>.</p>
<p><a href="../../artifacts/ux-phase2/topology-smoke/TwoStrokeProject.dino2">Proyecto 2T</a> ·
<a href="../../artifacts/ux-phase2/topology-smoke/MultiProject.dino2">Red 4T</a> ·
<a href="../../artifacts/ux-phase2/topology-smoke/MultiTwoStrokeProject.dino2">Red 2T</a></p>
{table(("Comprobación","Estado","Salida"),summaries)}
<p><a href="verificacion.csv">Registro de verificación</a> · <a href="REPRODUCIR.txt">Reproducción</a></p>
<h2>Flujos de trabajo</h2>
<p>El CSV distingue la auditoría R4, la primera entrega UX y los ensayos actuales. Los tiempos de máquina pueden variar por la concurrencia de la campaña. Los datos KLM de las dos versiones anteriores se conservan. Los ensayos actuales son ejecuciones automatizadas.</p>
{table(("Flujo","Cálculo R4","Cálculo primera UX","Cálculo fase 2","Alcance fase 2"),
        ((r["Flujo"],r["Cálculo R4"],r["Cálculo UX"],r["Cálculo fase 2"],r["Alcance fase 2"]) for r in flows))}
<h2>Comparación de capturas</h2><div class=grid>
{figures(audit / "report/annotated/inv-motor-2t-00.jpg","Auditoría R4 · editor 2T")}
{figures(run / "portatil-proyecto-2t.png","Portable actual · proyecto 2T")}
{figures(run / "portatil-inspector-4t.png","Portable actual · árbol y búsqueda de propiedades")}
{figures(run / "portatil-esquema-4t.png","Portable actual · topología fija 4T y navegación por componente")}
{figures(run / "mapa-2t.png","Desktop · 15 combinaciones del estudio de transfers")}
</div>
<h2>Pendientes</h2>
<p>El esquema técnico fijo enlaza los componentes reales a sus editores. Quedan pendientes el inspector único que se adapte a cada componente, las conversiones de unidades de edición en todos los motores, la integración de toda la ejecución al planificador y la ampliación de la creación de campañas a otros contratos. Las pruebas actuales tampoco cierran la auditoría integral de accesibilidad ni todos los contrastes originales de malla.</p>"""
    architecture = linkbar + """<h2>Contenedores y editores</h2>
<p><code>EngineeringProjectFiles</code> implementa el ZIP versionado y la huella del contenido. El contenedor histórico del 4T monocilíndrico conserva su versión. <code>EngineWorkspaceFiles</code> reutiliza el archivo, verifica el tipo de motor y usa los validadores nativos de 2T y las dos redes. Las variantes guardan sus snapshots científicos, identificadores, referencia y estado de archivo. Los adjuntos incluyen la huella de su contenido y del motor al vincularlos.</p>
<p>El shell hospeda los controles WPF existentes. Al cambiar de familia conserva el editor, sus vistas y el proyecto de esa familia. El árbol selecciona pestañas y grupos reales y la búsqueda enfoca los campos del editor. El esquema central usa la configuración efectiva del editor, distingue depósitos, ramales, colectores, láminas y ramas de transfer, y vuelve al grupo al activar un componente. Las propiedades 2T con un eje registrado se pueden llevar al plan desde el menú contextual. El ancho del árbol se conserva en el perfil local.</p>
<h2>Ejecución y ciencia</h2>
<p>Las colas de los contenedores nuevos comparten un turno de ejecución. Cada cálculo usa un snapshot y un token de cancelación. La interfaz publica resultados completados y el borrador los conserva en un archivo atómico. Los trabajos del editor histórico y calibración mantienen sus rutas.</p>
<p>En las redes se conservan las trazas por cilindro y los estados de unión que proporciona el solver. Un mapa espacio-temporal de red necesita observaciones por celda y rama. Los formatos nativos actuales no proporcionan ese campo general.</p>
<p>El ranking 2T sigue a cargo del estudio científico vigente. El mapa 2D codifica el valor del objetivo y distingue candidatos pendientes o con diagnóstico. El color no representa incertidumbre. La calibración revisa el contrato existente antes de guardar y mantiene separadas las sesiones reservadas.</p>
<h2>Extensión</h2>
<p>Los enlaces a los editores representan campos reales. Para ampliar el inspector conviene modelar los descriptores de propiedades con un identificador estable, aplicabilidad, unidad SI, edición y operador que los admite. Los descriptores permitirían sustituir los enlaces por nombre de grupo al reutilizar las figuras paramétricas existentes.</p>"""
    integration = linkbar + """<h2>Comparación de ramas</h2>
<p>Se leyó <code>feat/predictive-capacity-12</code> en <code>fbc4476</code>. La rama agrega bocas radiales opcionales, oxidación parcial restringida y revisiones nuevas de los resultados. El punto común con UX sigue siendo <code>1107904</code>. El árbol científico quedó fuera de las modificaciones.</p>
<h2>Compatibilidad</h2>
<p>La unión futura debe revisar <code>TwoStrokeStudy.cs</code>, que en UX agrega ejes de transfer y en ciencia refina las bocas radiales. Ambos cambios se necesitan para comparar al variar longitudes. Los validadores nativos ya usados por el contenedor proporcionan el punto de extensión para los modelos nuevos.</p>
<p>Conviene representar las bocas y la oxidación parcial como descriptores con aplicabilidad por familia, estado explícito, rangos del modelo y revisión en la huella. El editor no debe limpiar esos campos al guardar una propiedad ajena al modelo. Las variantes de red deben seguir presentando solo las opciones que valida su configuración.</p>
<p>La prueba de integración debe cubrir JSON histórico, campos observados, química rica/diluida, selección de bocas, carga de resultados de otra revisión y comparación pareada manteniendo el operador común. El análisis de ramas se hizo sin merge.</p>"""
    for name,title,body in (("informe","Dino2 · Evolución UX y fase 2",report),("arquitectura","Dino2 · Arquitectura del espacio de trabajo",architecture),
                           ("integracion","Dino2 · Integración con la etapa científica 12",integration)):
        (output / (name + ".html")).write_text(page(title,body),encoding="utf-8")


if __name__ == "__main__":
    main()
