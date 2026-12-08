"""Join the reviewed availability of each field to the preserved 27-entry catalogue."""
import csv
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
CATALOG = HERE.parent / "consolidacion" / "catalogo-validacion.json"
FIELDS = dict(
    D="diámetro", S="carrera", L="biela", R="compresión", H="cámara",
    V="distribución", A="áreas/Cd", I="admisión", E="escape", F="combustible",
    M="AFR", X="encendido", B="ambiente", T="temperaturas", P="presión",
    W="potencia/par", C="consumo", Q="caudal_aire", U="incertidumbre")
# doc: documentado; parte: parcial, nominal, o sin trazabilidad suficiente;
# banco: observación publicada, aunque pueda requerir digitalización; sim: ajeno/modelado;
# na: inaplicable en el ensayo. Un campo omitido se marca ? (sin evidencia recuperada).
REVIEW = {
    "2T-001": ("C", "Presión encendido Annex 33, ap. 8. Dinámica y contorno incompletos.",
               "D S R V:doc A:parte F M X:parte P:banco W:parte"),
    "2T-002": ("C", "Fig. 10, respuesta a restricción. Falta presión, caudal y metrología.",
               "D S R H V I:doc L A:parte E:doc F:parte M X:sim W:banco U:parte"),
    "2T-003": ("C", "Fig. 10, potencia y par derivado. Parámetros del modelo ajeno no se transfieren como medidas.",
               "D S R H V I E:doc L A:parte F:parte M X:sim W:banco U:parte"),
    "2T-004": ("B", "Banco Maxter: ajustes auxiliares de área efectiva; faltan planos y presiones para convertir al operador.",
               "D S H:doc R:parte V I E:parte A U:banco B T:parte F M X:na Q:banco"),
    "2T-005": ("D", "Resumen con banco y cambios de escape. Recuperar artículo y archivos antes de usar.",
               "E:parte P W:parte"),
    "2T-006": ("C", "Curvas normalizadas: efectos de escape y squish, sin escala absoluta.",
               "D S:doc H V A E:parte W:banco"),
    "2T-007": ("D", "RSA125: geometría útil para reconstrucción; potencia citada a la salida de caja.",
               "D S L H V I:doc R:parte A E:parte W:parte"),
    "2T-008": ("D", "Resumen con presión de cilindro. Definición de la compresión pendiente.",
               "R:parte P:parte"),
    "2T-009": ("C", "Escape recto 458 × 39,35 mm; presión en tres planos y delivery ratio.",
               "E:doc P W Q:banco V T:parte"),
    "2T-010": ("B", "Cahoon, caps. 2 y 4. Tres versiones para futura reserva, ancho doble escape y admisión de pistón; operadores por cotejar.",
               "D S L R H V:doc A I E:parte F:doc M B P W C Q:banco X T:parte U:parte"),
    "2T-011": ("D", "Asignación provisional; activo específico sin determinar.", ""),
    "2T-012": ("D", "SAE 978510: resumen con potencia y presión, datos numéricos pendientes.", "P W:parte"),
    "2T-013": ("D", "Identificador provisional, curvas y geometría pendientes.", ""),
    "4T-001": ("C", "Ensayo a carga parcial, velocidad medida, par reconstruido.", "W:parte"),
    "4T-002": ("D", "Resumen. Separar gas de gasolina; falta recuperación de series.", "D S R F:doc W:parte"),
    "4T-003": ("C", "Workshop: presión de figura y aire. Tabla 2 de Data in Brief corresponde al CFD.",
               "D S R H V:doc L A I E:parte F M X:na B T:doc P Q:banco U:parte"),
    "4T-004": ("B", "TCC-III. Traza de arrastre útil y repetibilidad entre tandas; sesión exacta y Cd sin identificar.",
               "D S L R H V:doc A I E:parte F M X:na B T:doc P Q:banco U:parte"),
    "4T-005": ("D", "Combustibles y repositorio identificados; trazas sin recuperar, química del motor fuera del alcance.",
               "D S L R H V F:doc I E A:parte P M X:parte"),
    "4T-006": ("C", "LJ465Q. Prestaciones de banco en figuras; campaña Dino2 proxy, p angular sin recuperar.",
               "D S R:doc V A I E F:parte W C:banco"),
    "4T-007": ("C", "CBR600RR en rodillos. Pérdidas de transmisión sin cuantificar.", "W:banco"),
    "4T-008": ("C", "Moto I3. Presión medida en condición publicada; separar series de GT-Power.", "D S R:parte P:banco W:parte"),
    "4T-009": ("C", "Ciclos medidos alrededor del PMS; turbo fuera de este contraste 0D.",
               "D S L R V A I E:parte F:doc P:banco T:parte"),
    "4T-010": ("D", "Depósito provisional, comprobar identidad y combustible.", ""),
    "4T-011": ("D", "Inyección dual fuera de los operadores usados, depósito pendiente.", ""),
    "4T-012": ("D", "Índice de repositorio; hace falta DOI de un banco específico.", ""),
    "4T-013": ("D", "Depósito por identificar. Evitar doble cómputo con 4T-003.", ""),
    "4T-014": ("D", "Registro provisional. Falta mezcla, aparato y series.", ""),
}

EXTRA = (
    ("ALT-2T-001", "Motor 2T arrastrado UMP/USQ", "https://umpir.ump.edu.my/id/eprint/1276/",
     "C", "A 1061 rpm, presión de cilindro y contorno de barrido. Requiere reconstruir aparato y escala angular.",
     "V A I E:parte F M X:na T:sim P:banco U:parte"),
    ("ALT-2T-002", "Banco OCP-X arrastrado", "https://doi.org/10.1243/0954407971526452",
     "C", "Velocidad local en lumbrera por LDA; comparar únicamente con un observable compatible.",
     "V A I E:parte F M X:na"),
    ("ALT-2T-003", "Tesis de barrido VU", "https://vuir.vu.edu.au/18232/",
     "C", "Presiones sincronizadas y escape ajustable entre 2200 y 4400 rpm; recuperar trazas y geometrías.",
     "V E:parte P:banco"),
    ("ALT-A-001", "Eindhoven · reflexión lineal", "https://research.tue.nl/en/publications/damping-and-reflection-coefficient-measurements-for-an-open-pipe-/",
     "B", "CSV digitizado archivado: calibración auxiliar de boca. Uso limitado al ensayo y banda ka ≤ 0,25.",
     "I:doc F M X:na P:banco U:parte"),
)

def write():
    records = json.loads(CATALOG.read_text(encoding="utf-8-sig"))["records"]
    assert len(records) == 27 and set(REVIEW) == {row["id"][6:] for row in records}
    inventory = [(r["id"], r["name"], r["url"], *REVIEW[r["id"][6:]]) for r in records] + list(EXTRA)
    with (HERE / "inventario.csv").open("w", encoding="utf-8", newline="") as stream:
        rows = csv.writer(stream)
        rows.writerow(("id", "caso", "fuente", "clase", "evaluación"))
        rows.writerows(row[:-1] for row in inventory)
    with (HERE / "calidad.csv").open("w", encoding="utf-8", newline="") as stream:
        rows = csv.writer(stream)
        rows.writerow(("id", "caso", "clase", *FIELDS.values()))
        for case, name, _, classification, _, availability in inventory:
            values = {}
            pending = []
            for token in availability.split():
                key, sep, quality = token.partition(":")
                pending.append(key)
                if sep:
                    assert quality in {"doc", "parte", "banco", "sim", "na"}
                    for field in pending:
                        assert field in FIELDS and field not in values, (case, field)
                        values[field] = quality
                    pending.clear()
            assert not pending
            rows.writerow((case, name, classification, *(values.get(key, "?") for key in FIELDS)))

if __name__ == "__main__":
    write()
