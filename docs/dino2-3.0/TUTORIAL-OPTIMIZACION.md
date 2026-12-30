# Optimización de diseño

1. Guarde baseline A y cree una campaña con un conjunto finito de parámetros y rangos justificados.
2. Elija objetivo, límites físicos/de fabricación, presupuesto y semilla. Verifique que cada binding llegue a una variable del solver.
3. Ejecute una búsqueda reproducible. Pause/cancele con checkpoint cuando corresponda; reinicie solo si el checkpoint mantiene identidad/configuración.
4. Inspeccione frente Pareto, estados inválidos, restricciones y curvas A/B. Un candidato no dominado solo lo es entre los muestreos ejecutados.
5. Revalide las mejores opciones con la malla/precisión disponibles (×1/×2/×4). No publique candidatos que no convergen, están fuera de dominio o no pasan restricciones.
6. Aplique Variante B explícitamente; no sobrescriba baseline A.

Las mejoras reportadas son simuladas. No equivalen a ganancia de potencia real.
