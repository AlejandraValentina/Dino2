# Modelos de barrido — implementación y estado

## Selector de referencia añadido

`ScavengingReference` incorpora límites teóricos seleccionables y construye una curva conservativa `SEv(SRv)` de resolución `ΔSR=0.001`:

- `PerfectMixing`: `SEv=1−exp(−(1−SC)SRv)`.
- `PerfectDisplacement`: `SEv=min((1−SC)SRv,1)`.
- `DisplacementThenMixing`: Benson–Brandham con `SRpd` aplicado a la entrega efectiva.

La referencia tiene dominio SR declarado, valida `SC∈[0,1)`, y conserva procedencia y clasificación `Derived`. El modo de mezcla perfecta se acopla al ciclo agregado actual, que ya representa salida de composición mezclada. A 4000 rpm, `RecoveryExample` reproduce el caso base dentro de `1e−14 kg` de masa fresca atrapada y `1e−7 W` de potencia de eje; por ello el selector explícito no introduce una mejora física frente a 2.2.

Los modos de desplazamiento puro y dos etapas pasan las ecuaciones y cotas del banco analítico. Su integración a través de las dos zonas Blair permanece bloqueada: el inventario bulk cae a aproximadamente `1e−16 kg` y el integrador Heun reduce el paso sin converger. La validación de configuración impide ejecutar esos dos modos en el ciclo hasta que se implemente y verifique la transición conservativa. No se da por implementada la integración de esos dos modos.

## Modelos existentes preservados

- Blair 1990 incremental SCRE/Yamaha6 y perfil derivado Yamaha14.
- Perfil custom tabulado, perfiles CFD importados y conversión de una curva a su routing conservativo.
- Inventarios jet/bulk, tracer y energía con cierre a presión común.
- Extracción protegida, volumétrica diagnóstica y JetReach experimental.

No se sustituyó el modelo predeterminado ni se calibraron coeficientes contra potencia X30. La tarea 2.3 aún no cumple el criterio de un cierre nuevo sustancial y acoplado cuantitativamente mejor que 2.2.

