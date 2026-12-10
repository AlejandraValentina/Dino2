# Plan de desarrollo priorizado (sin ejecutar — solo evidencia en esta investigación)

## Imprescindibles (antes que cualquier optimización de motor nuevo)
1. **P0** Commitear la integración de Codex como unidad separada y verificable.
   Hasta entonces todo lo demás se construye sobre arena (F0).
2. **P10** Indicadores armonizados (F2). Coste trivial, desbloquea comparaciones válidas.
3. **P3** Traducción fiel del Vibe de Blair (exponer `a`, Cburn explícito).
   Cierra la mitad «presión» del error compensatorio de Cartwright.
4. **P5** Calor por zonas con T_media y reparto por superficie.
5. **P2** Familia de salida Lj/H con default geométrico y banda exportada.
   Sustituye el debate estéril protegido-vs-volumen por una magnitud estimable.
6. **P1** Curva SEv(SR) propia por motor (rig o CFD validado). Es el trabajo de datos
   mayor; empieza con YAM14 como candidato a contrastar (no a imponer).
7. **P6** Política Cd honesta: datos en casco o Throw. Nada de plateau silencioso
   en predicciones.
8. **P11** Protocolo de validación cruzada + sensibilidad global como puerta de
   aceptación de todo lo anterior. Sin él, cada mejora es una nueva calibración.

## Recomendables
- **P4** Escalado MK en 2T (segunda ley de combustión seleccionable).
- **P9** Transfers 1D con barrido por conducto → multicilíndrico (retirar el rechazo
  de `MultiTwoStrokeConfiguration.cs:68` solo tras esto + periodicidad por cilindro).
- **P7** Estimador geométrico de Cd con banda etiquetada `Estimated`.
- **P5b** Annand opcional para bandas de incertidumbre térmica.

## Opcionales
- **P8** Segundo modo de lámina y mapa de disco.
- **P12** Guardas de dominio del complemento; entrainment cuasi-3D (Ortenzi) cuando
  haya p(θ) que lo discrimine.

## Secuencia sugerida y criterios de salida
P0 → P10+P3+P5 (semana de código, riesgo bajo) → re-auditoría Cartwright/X30
con p(θ) simultáneo → P2+P6 (bancos, riesgo medio) → P1 (datos, riesgo cero de
código, alto de laboratorio) → P4+P9 (arquitectura). **Criterio de «predictivo»**:
predecir un motor no usado en ningún ajuste con potencia ±10 %, pico ±250 rpm y
p(θ) dentro de banda, publicando la predicción *antes* de ver el dato.
El V4 de 500 cc no entra en este plan hasta cerrar P0–P6/P11: simularlo antes
sería optimizar con un instrumento no validado (y la consigna lo prohíbe).
