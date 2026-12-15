# Modelos seleccionados (ronda 1 → implementación)

Criterio: formulación físicamente fundamentada, integrable en el solver 1D
existente sin duplicar estados, con dominio e incertidumbre declarables.
Ningún modelo nuevo es predeterminado: SCRE, Wiebe y los Cd escalares
históricos siguen siendo la referencia hasta demostrar mejora consistente
(no demostrada en 1.3 para barrido ni combustión; ver dictamen).

| Bloque | Modelo adoptado | Alternativas descartadas y por qué |
|---|---|---|
| A1 escapes auxiliares | Ramas 1D propias (`DuctMesh` MUSCL existente) + colector bien mezclado 0D; descarga directa = cara 0D al colector (`PistonPort.Area` con Cd/mapas 0D) | Sumar áreas a la cara del escape (sin conductos ni colector): viola el requisito de unión antes de la cámara y oculta la dinámica de rama |
| A1 boost | Cara 0D cárter→cilindro en paralelo a transfers (paquete conservado) | Rama 1D boost: los transfers 1D ya cubren esa topología; duplicarla sin datos no aporta |
| A2 powervalve | Ley `u(rpm)` lineal por tramos con posición intermedia y fija; modos `RoofShift` (YPVS) y `HeightScale` | Curvas de servo concretas de fabricantes: sin datos públicos suficientes por motor |
| A3 arquitectura | Cinemática exacta + Fourier (k=1,2,4) + momento `p×F`; fases 2T y orden de encendido; par de gas declarado `F·ds/dψ` | Aproximación `λ·cos2ψ` del script V4: se conserva solo como referencia histórica (error ~1,6 % en secundaria) |
| B1 barrido | (a) JetReach multicara por runner en el solver; (b) curva SEv(SR) desde accesos geométricos (banco isotermo de Blair) como perfil personalizado experimental | Coeficientes geométricos ajustados a potencia: prohibidos por el encargo y sin identificabilidad |
| B2 Cd | Biblioteca con dominio/fuente/clase (`CdLibrary`); rechazo fuera del casco (sin plateau salvo declaración explícita preexistente) | Mapas sintéticos «de literatura» sin fuente trazable por puerto: no existen en el repositorio para transfers/láminas/disco de estos motores |
| B3 combustión | Entrainment Blizard–Keck simplificado (entrainment + quemado de remolinos), `S_T=S_L+u'`, MK iso-octano o Rhodes gasolina; acoplado como equivalencia Wiebe (duración + exponente) | G-equation/Peters completo: requiere campo de turbulencia y escala integral no disponibles en 0D; química detallada: fuera de alcance |
| B4 detonación | Integral de Livengood–Wu + Douaud–Eyzat sobre gas no quemado (p actual, T_u isentrópica desde SOC) | Cinética detallada de gasolina: composición desconocida (95 RON ≠ mezcla conocida); correlaciones con φ/EGR de la literatura 4T sin datos 2T propios |

Restricciones de combinación declaradas en validación (nunca silenciosas):
escape avanzado solo con ports-v4 y sin barrido zonal en 1.3; boost sin
barrido zonal; entrainment excluyente con la turbulencia MK de 1.2;
powervalve-en-auxiliares requiere escape avanzado; red multicilíndrica sin
escape avanzado ni entrainment (monocilíndrico primero).
