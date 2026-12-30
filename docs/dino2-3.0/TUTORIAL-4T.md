# Primer motor 4T

1. Abra el Wizard y seleccione 4T monocilíndrico. Introduzca geometría, combustible, válvulas y condiciones, y revise antes de crear.
2. Consulte `examples/4t-400cc.json` como caso reproducible; el ciclo Otto (`examples/otto-400cc.json`) es una referencia ideal y no una medición.
3. Ejecute primero un punto. Inspeccione cierre de masa/energía, presión, temperatura, bombeo, trabajo indicado, fricción y estado de solver.
4. Para sobrealimentación use configuración/mapa compatible; fuera de dominio o falta de convergencia se registra por punto.
5. Guarde el documento, cambie una variable de forma controlada y compare curvas/balances; no cambie varios supuestos a la vez al interpretar resultados.
6. Si usa diseño de levas, revise la ley y unidades, aplíquela al perfil del solver y compare con el caso base.

Un ciclo calculado o una curva smooth no constituyen validación predictiva. Consulte la ficha del modelo 4T antes de interpretar eficiencias.
