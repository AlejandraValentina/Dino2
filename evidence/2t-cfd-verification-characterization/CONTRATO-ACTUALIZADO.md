# Contrato CFD actualizado (compatibilidad con `CONTRATO-CFD.md` de Codex)

El perfil exportado (`configuraciones/perfil_slice_v2.json`) cumple el contrato:
- `source.class="Cfd"`, incertidumbre SEv declarada, método con malla/balance/agregación.
- Representación `curve` (sr,se) desde (0,0), SR creciente, SE no decreciente
  (cummax solo ante wiggle numérico, documentado), pendientes por verificar en importador.
- `exhaustPurity` como tabla SR separada.
- Observables extendidos como **evidencia adjunta** (el importador los retiene, no infiere):
  cortocircuito operativo por edad, extracción de residual, inventarios puro/mezclado,
  verificación (bancos canónicos + órdenes) y validación: NINGUNA (explícito).
- SHA-256 del CSV origen incluido.

Pendiente honesto (no inferir): TE(SR) y S(SR) de Blair desde CFD exigen definiciones
con denominador acordado (F2 previo) y flujo firmado en salida (corregir clipping de
flujo positivo del diagnóstico zonal antes de exportar TE). La edad del fluido es
observable CFD útil pero su difusión numérica la degrada: reportarla con su definición.
El perfil es slice 2D sintético: etiqueta `Cfd` documenta origen, no valida motor.
