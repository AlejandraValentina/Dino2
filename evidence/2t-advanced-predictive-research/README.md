# Investigación científica ampliada — capacidad predictiva Dino2 (2T)

Base: `d18676f` + integración Codex sin commitear (registrada en `REGISTRO-CODEX.md`,
patch en `codex-working-tree.patch`). Alcance: evidencia únicamente. **No se modificó
el solver productivo, ni el 4T, ni se simuló el V4, ni se generaron portables.**
Sin push ni integración en `main`.

## Contenido
| Fichero | Tema |
|---|---|
| `INFORME-GENERAL.md` | Respuesta a la pregunta central (§14 del encargo) y dictámenes |
| `01-barrido.md` | Barrido multizona, protección de desplazamiento, parametrización desde geometría |
| `02-combustion.md` | Wiebe/Vibe, normalización, combustión escalada, oxidación parcial |
| `03-termica.md` | Hohenberg/Annand/Woschni, reparto por zonas, cárter/ductos |
| `04-gas-dinamica-cd.md` | 1D FV, ondas, Cd/Cda, estimación desde geometría, límites |
| `05-admision-friccion.md` | Láminas dinámicas, disco rotativo, fricción |
| `06-arquitectura-simuladores.md` | Dino vs EngMod2T/GT-SUITE/BOOST/WAVE (solo evidencia pública) |
| `07-predictividad-validacion.md` | Identificabilidad, protocolo de validación cruzada, UQ |
| `BIBLIOGRAFIA.md` / `CATALOGO-EXPERIMENTAL.csv` | Biblioteca ampliada y casos 50–500 cc clasificados |
| `MATRIZ-MODELOS.csv` / `MATRIZ-LIMITACIONES.csv` | Comparativa de modelos y limitaciones |
| `PROPUESTAS.csv` | Propuestas con los 10 criterios del §13 (fundamento→dependencias) |
| `PLAN-DESARROLLO.md` | Plan priorizado, imprescindibles/recomendables/opcionales |
| `bancos/` + `resultados/` | 4 bancos Python independientes y reproducibles + CSV/PNG |

## Dictamen global
**Dino2 es hoy un simulador comparativo bien verificado numéricamente, no una
herramienta predictiva de motores desconocidos.** La verificación (conservación,
convergencia — `evidence/2t-integrated-scientific-audit/INFORME.md` §2, re-confirmada
aquí) es sólida; lo que falta es física identificable: perfil de barrido por motor,
ley de combustión traducible, coeficientes Cd fuera de casco medido y calor por zonas.
Hasta resolver P1–P5 de `PROPUESTAS.csv`, toda predicción de potencia en un motor nuevo
lleva una incertidumbre de barrido de ±10–20 % que ningún ajuste posterior puede retirar
honestamente. Ver `INFORME-GENERAL.md` §2 para la respuesta completa a la pregunta central.
