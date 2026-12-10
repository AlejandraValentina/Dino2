# Plan de integración para Codex (CFD→Dino) — sin ejecutar en esta investigación

1. **Consumir perfiles tabulados**: aceptar `perfil_cilindro_slice.json`-like (tabla SEv(SR)
   + banda + procedencia) como selector nuevo, junto a B90/B96. La tabla evita la pérdida
   de reducción medida (B90: RMSE 0,082 sobre la curva CFD del slice).
2. **Geometría por transfer** (`TransferJet` de la investigación previa §07): posición,
   vector de salida, área(θ); el CFD futuro la consume tal cual desde la configuración.
3. **Intercambio**: implementar `dino_cfd_interface.json` como escritura de caso
   (geometría + condiciones impuestas) y lectura de resultados (SEv/pureza/banda).
   Nunca imponer caudal y presión a la vez en la frontera CFD.
4. **Guardas**: perfil con `medido:false` no puede presentarse como medido; dominio SR
   obligatorio; banda de incertidumbre exportada a resultados.
5. **Validación antes de optimizar**: cualquier perfil CFD exige A/B contra rig o motor
   con p(θ); prohibido ajustar la reducción contra potencia.

Orden sugerido: (1) tabla de usuario → (2) JSON de intercambio → (3) `TransferJet` →
(4) CFD 3D con pistón impuesto cuando haya disco/OpenFOAM. Nada de esto se ha implementado
en el solver (consigna de no interferencia con Codex).
