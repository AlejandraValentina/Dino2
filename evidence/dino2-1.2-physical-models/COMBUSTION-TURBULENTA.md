# Combustión turbulenta reducida (experimental)

## Qué se implementó

`TurbulentBurn2T` (Core) + hook en la integración 2T al llegar al SOC:
la duración de combustión se calcula del estado al encendido en lugar de
prescribirse, y la fracción quemada sigue usando la forma de Wiebe con esa
duración (la forma no se cambia; cambia la duración). Wiebe prescrita sigue
siendo la formulación **predeterminada**; la turbulenta es opt-in.

Modelo (todo explícito, sin coeficientes inventados como universales):

- Velocidad laminar de Metghalchi–Keck para iso-octano
  (`ConditionedBurn.LaminarSpeed`, Ec. 16–18 del ajuste): dominio práctico
  350–700 K, 1–50 atm, φ 0,8–1,5, residuo solo con φ≈1.
- Turbulencia: `S_T = S_L + C_turb·c_m`, con `C_turb` **declarado por el
  usuario** (parámetro del modelo, sin valor universal) y `c_m` velocidad
  media del pistón.
- Duración: `t_b = (fracción·Ø)/S_T`, en grados `×6N`. La forma de la
  fracción quemada es la de Wiebe configurada (exponente del proyecto).
- Entradas al SOC (desde el estado fusionado en la integración):
  T y p del gas atrapado, φ atrapada estimada de fuel/O₂, fracción residual
  estimada del marcador fresco; φ/residuo se saturan a los bordes del ajuste
  solo para no divergir, marcando **FUERA DE DOMINIO**.

## Por qué es experimental y no predeterminada

1. El estado al SOC de un 2T de competición (≈850–950 K, φ rica, residuo
   presente) queda **fuera del dominio práctico** del ajuste laminar:
   casi siempre operará con aviso FUERA DE DOMINIO (las pruebas lo
   verifican a 900 K y lo confirman en dominio a 600 K/φ=1,1/residuo 0).
2. `C_turb` no tiene valor publicado transferible a 2T sin medición:
   el modelo no ajusta ese coeficiente contra potencia en ninguna parte.
3. No traslada el escalado 4T de duración de referencia (de la etapa 2):
   aquí la duración nace del estado, pero la turbulencia sigue siendo una
   hipótesis de un parámetro.

## Verificación (sin ajuste a potencia)

- Core: S_L idéntica a la correlación de referencia en dominio, banderas de
  dominio correctas, duración decreciente al subir C_turb, S_T > S_L.
- Simulación (matriz de aceptación, 5 000 rpm): periódica, CA10<CA50<CA90
  finitas (CA50 = 11,13° ATDC frente a 1,13° de la Wiebe prescrita de la
  base: la duración turbulenta calculada es mucho mayor en ese punto
  suave), presión pico 38,4 bar frente a 54,3 bar, potencia −4,5 %
  (6,23 frente a 6,52 kW). Conservación y periodicidad iguales que con
  Wiebe (suite 2T verde). El contraste es de presión/fase, no de potencia:
  no se ha ajustado C_turb para igualar ninguna potencia.

## Límites

Sin modelo de inflamación por zonas, sin fracción quemada integrada por
entrainment (el frente no se propaga en el solver: solo se predice la
duración), sin dependencia de φ/residuo más allá de la saturación MK, y sin
validación experimental 2T. Clasificación: **EXPERIMENTAL** (implementado y
verificado numéricamente; no contrastado experimentalmente; fuera de
dominio en el punto de operación típico de competición).
