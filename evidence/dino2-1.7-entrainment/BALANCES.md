# Balances y conservaciones

El núcleo de dos zonas mantiene `0 <= Mb <= Me <= Mavailable`; los inventarios no quemados y de la zona de llama suman la masa disponible. La incorporación transfiere la mezcla fresca completa por especie. El consumo mueve especies con `SpeciesThermodynamics.ReactionMassRatio`, que conserva masa y elementos. NASA `U/H` incluye entalpía de formación, por lo que no se suma PCI adicional.

Para cada zona, la energía considera calor aplicado, entalpía que cruza la interfaz y trabajo `p dVzona`. Al sumar las dos zonas, las entalpías de transferencia se cancelan y queda `d(Uu+Ub)/dt = Qu+Qb-p dVcilindro/dt`. La ecuación de presión común junto con volúmenes ideales zonales impone la derivada total de volumen. El banco verifica compresión y expansión con trabajo `p dV`, transferencia sin reacción y reacción con volumen constante. Los residuos se comparan con tolerancias de prueba; no hay corrección de energía para ajustar presión.

La prueba no cubre todavía calor de pared zonal, fugas, purga, equilibrio/disociación, reacción inversa ni escape durante combustión. La conversión química y el balance del cilindro no se han conectado a ningún motor anfitrión. El componente exacto de masa `EntrainmentMassState.Advance` conserva su solución analítica previa; el núcleo termodinámico integra Me/Mb junto con las especies mediante RK4, por lo que aún no reutiliza el paso exacto en su mecanismo de aceptación temporal.
# Integración de motor 4T

La primera traza integrada y su configuración están en `VALIDACION-4T-1500RPM.csv` y `CONFIG-4T-1500RPM.json`. La contabilidad del motor usa la caída real de inventario de combustible conciliada con flujo firmado del ciclo para estimar combustible reaccionado; el cierre de especies se evalúa contra las razones estequiométricas NASA. En el caso aceptado: masa/especies residual <`2e-9 kg`; energía cíclica residual `6.35e-8 J`. El máximo residuo de energía se verifica con prueba focalizada.

La fuente térmica total de pared en 4T se divide entre zona U y zona incorporada en proporción a volumen. Trabajo `p dV` usa la presión común zonal. La transición a mezcla global suma los inventarios y energías sin energía artificial. La entropía generada por la hipótesis de mezcla instantánea aún no se cuantifica; esa magnitud no se declara cerrada.
# Integración de motor 2T

En 2T el anfitrión ya dispone de siete especies NASA y energía `Uc`; no se reconstruye ninguna composición. Al SOC se crea el núcleo por transferencia de inventario, y la evolución zonal reemplaza en el paso aceptado especies del cilindro, Uc, trabajo de pistón y calor a pared. El estado es reunido conservativamente al EVO antes del siguiente flujo de escape.

Para el caso reproducible de 3000 RPM, el balance de masa es `−3.44e−19 kg`, el mayor residual de especie `2.99e−19 kg`, el mayor residual elemental `2.99e−19 kg` y el residual de energía `6.79e−8 J`. El residual periódico fue `7.58e−6`. El combustible consumido es el cambio del inventario físico de combustible, no el avance Me/Mb. El combustible pendiente permanece como especie combustible del estado global y sale por el anfitrión cuando corresponda.
