# Dino2 1.5

Dino2 1.5 incorpora sobrealimentación mecánica en los motores 4T multicilíndricos y
acoplamiento de ciclo medio para motores 2T y 4T monocilíndricos:

- compresores Roots, de tornillo y centrífugos con mapas CSV/JSON y procedencia explícita;
- intercooler por efectividad o ε-NTU, bypass y potencia mecánica absorbida;
- red gaseosa 4T con compresor por grupo/bancada/fila o común, balances por ciclo;
- editor Desktop, estado de mapa, resultados brutos/netos, gráficas, persistencia y CSV;
- plantillas reproducibles V8 Roots e 2T Roots+intercooler en `examples/`.

Los casos 2T/4T monocilíndricos usan acoplamiento medio del ciclo, no resuelven pulsaciones
instantáneas del compresor. Los mapas de demostración son sintéticos; no se incluyen datos
medidos de fabricante ni validación experimental de boost. Consulte
`evidence/dino2-1.5-supercharging/DICTAMEN-FINAL.md` y
`evidence/dino2-1.5-supercharging/LIMITACIONES-CIENTIFICAS.md`. La distribución
validada y su SHA-256 están registrados en
`evidence/dino2-1.5-supercharging/DISTRIBUCION.md`.

Para reproducir la regresión: `scripts/verify.ps1`. Para publicar y validar el portable:
`scripts/publish-dino2-1.5.ps1` y `scripts/verify-dino2-1.5-portable.ps1`.
