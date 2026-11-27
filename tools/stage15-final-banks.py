"""Bancos independientes de la etapa 15. Escriben resultados junto al expediente."""
import csv
from pathlib import Path
import sys

import numpy as np
from numpy.polynomial.legendre import leggauss
from scipy.integrate import solve_ivp
from scipy.optimize import brentq

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = Path(r"E:\dino2-research\stage15-final")
RESULTS = ROOT / "evidence" / "stage15-final" / "campaigns"
sys.path.insert(0, str(RESEARCH / ".deps"))
import cantera as ct


def save(name, rows):
    with (RESULTS / name).open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def contact():
    rows = []
    for label, thickness, density, modulus in [
        ("polimero", 0.001, 1000, 2e9), ("acero", 0.002, 7800, 2e11)
    ]:
        length = width = 0.02
        mass = 0.236 * density * length * width * thickness
        stiffness = 3 * modulus * width * thickness**3 / (12 * length**3)
        omega = np.sqrt(stiffness / mass)
        zeta = 0.9
        damping = 2 * zeta * mass * omega
        wd = omega * np.sqrt(1 - zeta**2)
        q0 = 9e-6
        force = -22000 * 2e-4
        equilibrium = force / stiffness

        def reference(t):
            transient = (q0 - equilibrium) * np.exp(-zeta * omega * t)
            q = equilibrium + transient * (np.cos(wd * t) + zeta * omega / wd * np.sin(wd * t))
            v = -transient * omega**2 / wd * np.sin(wd * t)
            return q, v

        tref = brentq(lambda t: reference(t)[0], 0, np.pi / wd, xtol=1e-16)
        jref = -mass * reference(tref)[1]
        for divisions in (8, 16, 32, 64):
            q, v, t, viscous = q0, 0., 0., 0.
            nominal = tref / (divisions + 0.4)
            while q > 0:
                def advance(dt):
                    vm = (v + 0.5 * dt * (force - stiffness * q) / mass) / (
                        1 + dt * damping / (2 * mass) + dt**2 * stiffness / (4 * mass)
                    )
                    return q + dt * vm, 2 * vm - v, vm
                dt = nominal
                if advance(dt)[0] <= 0:
                    dt = brentq(lambda h: advance(h)[0], 0, dt, xtol=1e-19)
                    hit = True
                else:
                    hit = False
                q, v, vm = advance(dt)
                t += dt
                viscous += damping * vm**2 * dt
                if hit:
                    break
            impulse = -mass * v
            impact = 0.5 * mass * v**2
            available = 0.5 * stiffness * q0**2 - force * q0
            rows.append(dict(material=label, subdivisions=divisions, reference_time_s=tref,
                             reference_impulse_Ns=jref, relative_time_error=abs(t/tref-1),
                             relative_impulse_error=abs(impulse/jref-1),
                             viscous_J=viscous, impact_J=impact,
                             balance_J=available-viscous-impact))
            assert abs(available-viscous-impact) < 1e-13
        assert rows[-1]["relative_impulse_error"] < rows[-2]["relative_impulse_error"] / 3.8
    save("contacto-impulso.csv", rows)


def thermal_cd():
    gas = ct.Solution("gri30.yaml")
    rows = []
    for mixture in ("O2:0.21,N2:0.79", "N2:0.72,CO2:0.13,H2O:0.14,O2:0.01"):
        for tw in (350., 900., 1600.):
            pw = 200_000.
            gas.TPX = tw, pw, mixture
            sw, hw = gas.entropy_mass, gas.enthalpy_mass
            R = ct.gas_constant / gas.mean_molecular_weight

            def state(p):
                gas.SP = sw, p
                return gas.T, gas.enthalpy_mass, gas.density, gas.sound_speed

            from scipy.integrate import quad
            for ratio in (.98, .85, .65, .40):
                pb = pw * ratio
                tb, hb, rhob, ab = state(pb)
                sufficient = 2 * (hw - hb) / (R * tb)
                area = []
                face_mach = []
                throat_mach = []
                for p in np.linspace(pb, pw, 101):
                    _, h, rho, a = state(p)
                    v = quad(lambda pressure: 1 / np.prod(state(pressure)[2:]), p, pw,
                             epsabs=1e-10)[0]
                    u_throat = np.sqrt(max(0., 2 * (h + .5 * v*v - hb)))
                    area.append(rho * v / (rhob * u_throat))
                    face_mach.append(v/a)
                    throat_mach.append(u_throat/ab)
                delta_max = max(np.diff(area))
                if sufficient < 1:
                    assert max(face_mach + throat_mach) < 1 and delta_max < 0
                rows.append(dict(mixture=mixture, wall_temperature_K=tw, ratio=ratio,
                                 bound_index=sufficient, certified=int(sufficient < 1),
                                 maximum_face_mach=max(face_mach), maximum_throat_mach=max(throat_mach),
                                 maximum_area_ratio_increment=delta_max, cantera=ct.__version__))
    save("cd-termico-cantera.csv", rows)


def radiation():
    # Presión y caudal conjugados normalizados a impedancia 1.
    resistance, inertance = 3.0, 0.002
    gain = resistance / (1 + resistance)
    decay = gain / inertance
    nodes, weights = leggauss(8)
    rows = []
    for temp in (350., 1000.):
        c = np.sqrt(1.35 * 287 * temp)
        rho = 100_000 / (287 * temp)
        area = 3e-4
        for mach in (-.4, 0., .4):
            for dt in (20e-6, 10e-6, 5e-6):
                t = np.arange(0, .025, dt) + .5 * dt
                p_plus = 400 * np.exp(-((t-.006)/.0025)**2) * np.sin(2*np.pi*240*t)
                plus = np.sqrt((1+mach)*area/(rho*c))
                minus = np.sqrt((1-mach)*area/(rho*c))
                state = incoming = outgoing = loss = reconstructed = 0.
                exp_nodes = np.exp(-decay * (nodes + 1) * dt / 2)
                for p in p_plus:
                    incident = plus * p
                    pressure = gain * (2*incident-state) * exp_nodes
                    reflected = pressure-incident
                    incoming += incident**2 * dt
                    outgoing += (weights @ reflected**2) * dt/2
                    loss += (weights @ pressure**2) * dt/(2*resistance)
                    p_ref = reflected/minus
                    pp = p + p_ref
                    uu = (p-p_ref)/(rho*c)
                    ea = pp**2/(2*rho*c*c) + rho*uu**2/2
                    reconstructed += (weights @ (area*(pp*uu + mach*c*ea))) * dt/2
                    state = 2*incident + (state-2*incident)*np.exp(-decay*dt)
                storage = .5 * inertance * state**2
                error = incoming-outgoing-loss-storage
                assert abs(error/incoming) < 2e-13
                assert abs((reconstructed-incoming+outgoing)/incoming) < 2e-13
                angular_frequency = 2*np.pi*240
                impedance = 1j*angular_frequency*inertance/(1+1j*angular_frequency*inertance/resistance)
                reflection = (impedance-1)/(impedance+1)
                rows.append(dict(T_K=temp, mach=mach, dt_s=dt, incident_J=incoming,
                                 reflected_fraction=outgoing/incoming, radiated_fraction=loss/incoming,
                                 storage_J=storage, relative_error=error/incoming,
                                 face_flux_relative_error=(reconstructed-incoming+outgoing)/incoming,
                                 reflection_at_240_Hz=abs(reflection),
                                 naive_pressure_reflection_flux_ratio=(1-mach)/(1+mach)))
    save("acustica-media-congelada.csv", rows)


def scavenge():
    rows = []
    jet, bulk = .25, .75
    fresh = np.array([1., .23, .77, 0.])
    burned = np.array([0., .09, .91, 1.])
    reverse = np.array([.4, .14, .86, .6])
    # Capacidad total fija. Acceso alfa y flujo de recirculación dentro del cilindro.
    for alpha in (0., .25, 1.):
        for tau in (.02, .2, 2.):
            for wall in (.2, 2.):
                def rate(t, y):
                    j, b = y[:4], y[4:8]
                    mixing = (jet*bulk/tau) * (j/jet-b/bulk)
                    inflow = fresh if t < .8 or t >= 1.0 else reverse
                    # En el tramo inverso entra donante por el escape al bulk y sale mezcla por el transfer.
                    if .8 <= t < 1.0:
                        ej, eb = j/jet, np.zeros(4)
                        dj = -ej + b/bulk - mixing
                        db = inflow - b/bulk + mixing
                    else:
                        ej, eb = alpha*j/jet, (1-alpha)*b/bulk
                        dj = inflow - ej - (1-alpha)*j/jet - mixing
                        db = (1-alpha)*j/jet - eb + mixing
                    power = wall*(1.4-y[12])
                    volume = 1.+.1*np.sin(2*np.pi*t)
                    pressure = .35*y[12]/volume
                    work = pressure*.2*np.pi*np.cos(2*np.pi*t)
                    donor_h = 2.1 if .8 <= t < 1.0 else 1.75
                    outgoing_h = 1.35*y[12]
                    return np.r_[dj, db, ej+eb, donor_h-outgoing_h+power-work,
                                 power, work, donor_h-outgoing_h]
                y0 = np.r_[jet*burned, bulk*burned, np.zeros(4), 1., 0., 0., 0.]
                y = y0
                min_inventory = 0.
                for lo, hi in ((0., .8), (.8, 1.), (1., 1.2)):
                    samples = solve_ivp(rate, (lo, hi), y, rtol=3e-10, atol=1e-12).y
                    min_inventory = min(min_inventory, np.min(samples[:8]))
                    y = samples[:, -1]
                closure = max(abs(y[:4]+y[4:8]+y[8:12]-burned-fresh-.2*reverse))
                energy = y[12]-1-y[13]+y[14]-y[15]
                split_error = max(abs(y[1]+y[2]-jet), abs(y[5]+y[6]-bulk))
                assert closure < 1e-8 and abs(energy) < 1e-12 and min_inventory >= -1e-12
                rows.append(dict(alpha=alpha, tau=tau, wall=wall, trapped_fresh=y[0]+y[4],
                                 exit_marker=y[11], internal_energy=y[12], wall_heat=y[13],
                                 mechanical_work=y[14], transport_error=closure,
                                 energy_error=energy, zone_mass_error=split_error))
    save("barrido-transporte.csv", rows)
    pressure_jump = 1e-10*287*410/50e-6
    save("barrido-umbral.csv", [dict(mass_kg=1e-10, gas_R=287, T_K=410,
                                     V_m3=50e-6, pressure_jump_Pa=pressure_jump,
                                     ratio_at_1_bar=pressure_jump/1e5)])


def duct_radiation():
    temperature, mach, length = 1000., .3, 1.4
    soundspeed = np.sqrt(1.35*287*temperature)
    forward_speed = soundspeed*(1+mach)
    backward_speed = soundspeed*(1-mach)
    advective_roundtrip = length/forward_speed+length/backward_speed
    inertance, resistance = .002, 3.
    gain = resistance/(1+resistance)
    rate = gain/inertance
    rows = []
    for cells in (48, 96, 192):
        dx = length/cells
        dt = .8*dx/forward_speed
        cf, cb = forward_speed*dt/dx, backward_speed*dt/dx
        decay = np.exp(-rate*dt)
        pressure_first = -np.expm1(-rate*dt)/(rate*dt)
        pressure_second = -np.expm1(-2*rate*dt)/(2*rate*dt)
        forward, backward = np.zeros(cells), np.zeros(cells)
        state = 0.
        source = emitted = absorbed = numerical_loss = hold_loss = input_time = outgoing_time = 0.
        for t in np.arange(0., .025, dt):
            mid = t+.5*dt
            inlet = np.exp(-((mid-.004)/.0015)**2)*np.sin(2*np.pi*450*mid)
            incident = forward[-1]
            p_initial = gain*(2*incident-state)
            pressure = p_initial*pressure_first
            pressure_squared = p_initial**2*pressure_second
            exact_reflection = pressure_squared-2*incident*pressure+incident**2
            b_in = pressure-incident
            hold_loss += dt*max(0., exact_reflection-b_in**2)
            absorbed += dt*pressure_squared/resistance
            state = 2*incident+(state-2*incident)*decay
            upwind_f = np.r_[inlet, forward[:-1]]
            upwind_b = np.r_[backward[1:], b_in]
            numerical_loss += dt*((1-cf)*np.sum((upwind_f-forward)**2)
                                  +(1-cb)*np.sum((upwind_b-backward)**2))
            source += dt*inlet**2
            emitted += dt*backward[0]**2
            input_time += dt*mid*inlet**2
            outgoing_time += dt*mid*backward[0]**2
            forward += cf*(upwind_f-forward)
            backward += cb*(upwind_b-backward)
        stored = dx*(sum(forward**2)/forward_speed+sum(backward**2)/backward_speed)
        load = .5*inertance*state**2
        error = (source-emitted-absorbed-stored-load-numerical_loss-hold_loss)/source
        assert abs(error) < 1e-13
        delay = outgoing_time/emitted-input_time/source
        assert delay > .9*advective_roundtrip
        rows.append(dict(cells=cells, time_step_s=dt, gas_temperature_K=temperature, mach=mach,
                         incident_energy=source, reflected_at_inlet_fraction=emitted/source,
                         radiated_fraction=absorbed/source, wave_storage=stored, load_storage=load,
                         upwind_loss_fraction=numerical_loss/source,
                         temporal_average_loss_fraction=hold_loss/source,
                         energy_error=error, centroid_delay_s=delay,
                         pure_advective_roundtrip_s=advective_roundtrip))
    assert rows[-1]["upwind_loss_fraction"] < rows[0]["upwind_loss_fraction"]
    save("acustica-ducto-caliente.csv", rows)


def moving_aperture():
    rows = []
    for phase in (0., np.pi/3, np.pi/2):
        n = 4000
        t = (np.arange(n)+.5)/n
        area = 1+.2*np.sin(2*np.pi*t+phase)
        area_rate = .4*np.pi*np.cos(2*np.pi*t+phase)
        inertance = 1/area
        inertance_rate = -area_rate/area**2
        q = 1+.5*np.sin(2*np.pi*t)
        q_rate = np.pi*np.cos(2*np.pi*t)
        pressure = inertance*q_rate+.15*q
        work = np.mean(pressure*q)
        loss = .15*np.mean(q*q)
        geometry = -.5*np.mean(inertance_rate*q*q)
        assert abs(work-loss-geometry) < 2e-15
        rows.append(dict(phase_rad=phase, boundary_work=work, dissipation=loss,
                         geometric_work=geometry, energy_error=work-loss-geometry))
    save("acustica-apertura-variable.csv", rows)


def classical_limits():
    rows = []
    for delivery in (.25, .5, 1., 1.5, 2.):
        homogeneous = solve_ivp(lambda _, x: 1-x, (0., delivery), [0.],
                                rtol=1e-11, atol=1e-13).y[0, -1]
        homogeneous_error = homogeneous - (1-np.exp(-delivery))
        assert abs(homogeneous_error) < 1e-11
        rows.append(dict(delivery_ratio=delivery, homogeneous_fresh=homogeneous,
                         homogeneous_error=homogeneous_error,
                         ideal_displacement_fresh=min(delivery, 1.)))
    save("barrido-limites.csv", rows)


if __name__ == "__main__":
    contact()
    thermal_cd()
    radiation()
    scavenge()
    duct_radiation()
    moving_aperture()
    classical_limits()
