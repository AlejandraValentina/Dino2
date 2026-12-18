# Validación de componentes B1/B2

Los grupos `Two-zone common pressure, interzone transfer, reaction and RK4 refinement` y `Two-zone flame geometry couples pending fresh volume and flags correlation limits` verifican: presión común y volumen, compresión/expansión con trabajo p dV, transferencia y reacción con cierres de especies/elementos/energía, refinamiento RK4, volumen del frente `Vb+(Me-Mb)/rho_u`, inversión geométrica, tasa y área positivas, rechazo fuera de dominio y rechazo de un estado sin inventario suficiente para el kernel mínimo.

Ejecución reproducible: `scripts/verify-two-zone.ps1`; salida cruda: `two-zone-focused.log`. Las pruebas analíticas previas de geometría y masa siguen presentes. No se cubre propagación de llama en trazas de motor ni validación experimental.
