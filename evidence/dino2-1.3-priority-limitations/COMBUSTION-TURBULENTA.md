# Combustión turbulenta cuasidemensional (B3, L05)

## Implementado (experimental, no predeterminado)

`EntrainmentBurn2T` (Blizard–Keck simplificado): masa incorporada
`dm_e/dt = ρ_u·A_f·S_T` (llama hemisférica en cámara de disco, área desde el
volumen incorporado) y quemado `dm_b/dt = m_e/τ_b`, `τ_b=λ/S_L`,
`S_T=S_L+u'`, `u'=C_turb·c_m`, `λ=λ_frac·B` (defecto 0,03·B, escala de
remolinos incorporados declarada). `S_L` por Metghalchi–Keck (iso-octano,
ya auditada) o Rhodes–Keck (gasolina, coeficientes de la bibliografía).
El gas no quemado sigue compresión isentrópica para su densidad; `S_L` se
evalúa a la temperatura al encendido (la sobrepresión real de la combustión
mantiene `T_u` alta; ese acoplamiento no se resuelve — limitación declarada).
Fuera del dominio práctico se marca `FUERA DE DOMINIO` y se satura φ/residuo
solo para computar.

Acoplamiento con el solver: al encendido se integra el modelo con el estado
atrapado real, se obtienen CA10/50/90 y se ajustan duración y exponente de
una **Wiebe equivalente** que reproduce esas fases (error de CA50 reportado
si >3°). La ley de quemado integrada sigue siendo la maquinaria Wiebe
existente; lo nuevo es el origen físico de duración/exponente. Contraste por
CA10/CA50/CA90 y trabajo indicado, no solo potencia (`combustion.csv`):

| Variante (5000 / 7000 rpm) | CA10 | CA50 | CA90 | Potencia eje |
|---|---|---|---|---|
| Wiebe prescrita (ref.) | −6,0° / −0,8° | +1,1° / +9,2° | +8,7° / +19,7° | 5090,9 / 5018,5 W |
| MK turbulenta 1.2 (C=1,5) | −0,6° / +1,5° | +11,2° / +13,6° | +23,7° / +26,2° | 4913,0 / 4646,3 W |
| Entrainment (C=1,5) | +29,8° / +39,0° | +46,0° / +57,9° | +59,3° / +73,4° | 2325,5 / 716,5 W |
| Entrainment (C=3,0) | +17,4° / +179,2° | +33,9° / +249,8° | +48,5° / +307,7° | 3381,7 / **−2454,6 W** |

## Lectura honesta

Con los parámetros declarados (λ=0,03·B y `S_L` al estado atrapado de este
caso sintético) el entrainment quema **mucho más tarde** que la Wiebe
prescrita y, a 7000 rpm con C=3, no completa la combustión antes de la
descarga (potencia negativa por quemar en expansión). El cuello de botella es
`τ_b=λ/S_L` con `S_L≈1 m/s`: hacen falta ~ms de quemado de remolinos que un
2T de competición no tiene. Ajustar (C_turb, λ) para igualar la Wiebe sería
calibración sin observable independiente — no se hace. La conclusión es que
el entrainment, tal como está formulado y parametrizado, **no** mejora la
capacidad predictiva sobre Wiebe ni sobre la duración MK de 1.2 en este caso;
sí aporta la estructura (entrainment, quemado, fases) para cuando exista
p(θ) del motor para identificar (C_turb, λ) por familia de cámara.

La turbulencia deja de modificar «solo la duración» en el modelo puro
(afecta entrainment, quemado y forma), pero su traducción al solver es una
equivalencia de fases: la limitación L05 queda así **caracterizada**, no
resuelta predictivamente.

## Estado

**MODELO EXPERIMENTAL IMPLEMENTADO** — no predeterminado; Wiebe sigue siendo
la referencia. Requiere p(θ) por familia de cámara para identificar
parámetros (sin ese ajuste su predicción es peor que la referencia).
