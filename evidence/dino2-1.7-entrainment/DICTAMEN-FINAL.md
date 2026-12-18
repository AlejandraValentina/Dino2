# Dictamen de Dino2 1.7 — Ronda B

**Ronda B queda parcialmente implementada; 1.7 no está aceptada.** Se entregó B1 (núcleo termoquímico de dos zonas) y B2 (acoplamiento de geometría confinada, estado de zonas y velocidad de incorporación) como componentes reutilizables, con banco automatizado y conservación de masa/especies/energía verificada. Los radios requeridos menores al volumen del kernel declarado y los estados fuera del dominio se rechazan explícitamente.

La aceptación como motor sigue bloqueada. No se implementaron adaptadores B3 4T ni B4 2T dentro de los integradores reales. En 4T, `ReactiveSimulator` acepta un estado global de especies/energía, integra intercambio por válvulas/ductos y realiza eventos de reacción analítica Wiebe; alojar las zonas exige ampliar el estado transaccional de cada etapa adaptativa, el flujo de admisión/escape, eventos y residuos periódicos. Un subsolver de combustión aislado o una curva impuesta no cumplirían el contrato físico. En 2T, además, la combustión necesita transferir masa, energía y especies por las zonas cuando abren lumbreras y coordinarlo con el gran estado periódico de barrido/ductos.

No se reportan resultados de motor entrainment: CA10/50/90, contacto físico de pared, periodicidad, comparación cuantitativa, persistencia Desktop o validación experimental. Wiebe sigue como predeterminada; MK y modelos existentes no se sustituyen. Se conserva el bloqueo histórico 2T y no se genera portable 1.7.

La verificación focalizada de B1/B2 está en `two-zone-focused.log`; la regresión completa con Desktop habilitado, después del último cambio funcional, está en `verify-full.log`. Este dictamen es de implementación y verificación numérica de componentes, no de validez experimental ni de motor.
