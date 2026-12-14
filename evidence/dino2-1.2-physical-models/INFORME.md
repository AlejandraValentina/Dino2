# Dino2 1.2 — Consolidación y ampliación de modelos físicos 2T

Rama `feature/dino2-1.2-physical-models` desde Dino2 1.1 (`2d82c42`).
Sin tocar las ecuaciones del solver existentes salvo los puntos de
integración de las cuatro funcionalidades; el proyecto V4 y las versiones
1.0/1.1 quedan intactas. Sin push ni integración en main.

## Qué se entrega

1. **Admisión por pistón** — `PistonIntake` completo: ventana controlada por
   la falda (área desde el borde inferior, perfil de anchura, garganta,
   Cd directo/inverso, eventos de falda en el integrador), integrado con el
   conducto de admisión y el cárter existentes, incompatible con disco y
   lámina dinámica (rechazo en validación). Selector y editor en Desktop.
2. **Disco rotativo consolidado** — modelo verificado (ley trapezoidal,
   cruce por 0°, duración, validación) sin cambiar su física; `DurationDeg`
   y `Validate` pasan a ser contrato público para herramientas/pruebas, y
   la pestaña de admisión incorpora su editor con área instantánea.
3. **Láminas dinámicas consolidadas** — el modelo modal existente se
   verifica contra la viga exacta (frecuencia dentro del 2 %) y el
   oscilador amortiguado analítico; editor gráfico con masa, rigidez,
   frecuencia, área modal, alzada estática y aplicación directa.
   Sin segundo modo: no hay evidencia ni datos que lo justifiquen.
4. **Combustión turbulenta reducida** — duración calculada del estado al
   SOC (MK + `C_turb` declarado), forma Wiebe conservada, advertencias de
   dominio explícitas. EXPERIMENTAL; Wiebe sigue predeterminada.

## Evidencia

- Suites: Core 51/51, 2T completa verde (con casos piston/turbulenta),
  compilación Release 0/0, prueba Desktop real con 4 capturas.
- Matriz de aceptación CLI (un punto por caso a 5 000 rpm): 6/6 periódicos.
  Configuraciones y resultados crudos reproducibles en esta carpeta
  (`campana_aceptacion.py`).
- Clasificación en `MATRIZ-VERIFICACION.csv`: predeterminados (láminas
  estáticas, Wiebe), alternativos (dinámicas, disco, pistón), experimental
  (turbulenta), fuera de dominio (escalado 4T en 2T).

## Portable

`artifacts/dino2-1.2/distribucion/Dino2-1.2-win-x64.zip` (68 468 702 bytes,
427 hashes internos verificados, SHA-256 externo
`1343A6507D9A6983E9A3E0D648217D21B176A388B00AB7DD7615D0EB1F0A30F3`;
detalle en `VERIFICACION-PORTABLE.md`).
