"""Isolated reed-petal bench (SI): beam references, free decay with contact, periodic forcing.

Petals: Cartwright glass-fibre 38 x 22.7 x 0.42 mm; Blair 1996 s6.3.2 (Fleck [1.13]):
E=21.5 GPa, rho=1850 kg/m3. Reduced model replicated from Dino2.Core ReedDynamics:
k_tip = 3EI/L^3, modal mass = 0.236*M_total (static-shape Rayleigh pairing),
first-mode shape (beta=1.8751040687) for the pressure-area integral.
"""
import csv, math, os

HERE = os.path.dirname(__file__)
L, W, T = 0.038, 0.0227, 0.00042
E, RHO, ZETA = 21.5e9, 1850.0, 0.05
LIMIT = 0.013
PORT_A, PORT_L, PORT_W = 0.004, 0.032, 0.0196
I = W * T ** 3 / 12
K_TIP = 3 * E * I / L ** 3
M_TOT = RHO * W * T * L
M_MOD = 0.236 * M_TOT
C_MOD = 2 * ZETA * math.sqrt(M_MOD * K_TIP)
BETA = 1.875104068711961
SIGMA = (math.sinh(BETA) - math.sin(BETA)) / (math.cosh(BETA) + math.cos(BETA))

def shape(xi):
    return ((math.cosh(BETA * xi) - math.cos(BETA * xi)) - SIGMA * (math.sinh(BETA * xi) - math.sin(BETA * xi))) / 2

def simpson(f, a, b, n=2000):
    h = (b - a) / n
    s = f(a) + f(b) + sum((2 if i % 2 == 0 else 4) * f(a + i * h) for i in range(1, n))
    return h / 3 * s

int_phi = simpson(shape, 0, 1)
int_phi2 = simpson(lambda x: shape(x) ** 2, 0, 1)
f_exact = BETA ** 2 * math.sqrt(E * I / (RHO * W * T * L ** 4)) / (2 * math.pi)
f_reduced = math.sqrt(K_TIP / M_MOD) / (2 * math.pi)
aeff_port = PORT_W * L * simpson(shape, PORT_A / L, (PORT_A + PORT_L) / L)
aeff_full = W * L * int_phi

def beam_tip_deflection(dp, a, b, width):
    """Unit-load integral for uniform pressure dp over strip [a,b] (x from clamp), width-wide load."""
    q = dp * width
    def integrand(x):
        if x >= b: return 0.0
        lo = max(x, a)
        moment = q * (b - lo) * (lo + b - 2 * x) / 2 if lo > x else q * (b - x) ** 2 / 2 - 0.0
        # moment at x from load on [lo,b]: int_lo^b q (s-x) ds
        moment = q * ((b - x) ** 2 - (lo - x) ** 2) / 2
        return moment * (L - x) / (E * I)
    return simpson(integrand, 0, L, 4000)

def accel(x, v, dp, aeff):
    return (dp * aeff - K_TIP * x - C_MOD * v) / M_MOD

def energy(x, v):
    return 0.5 * M_MOD * v * v + 0.5 * K_TIP * x * x

def rk4_step(x, v, dp, aeff, dt):
    def f(xx, vv): return vv, accel(xx, vv, dp, aeff)
    k1x, k1v = f(x, v); k2x, k2v = f(x + dt/2*k1x, v + dt/2*k1v)
    k3x, k3v = f(x + dt/2*k2x, v + dt/2*k2v); k4x, k4v = f(x + dt*k3x, v + dt*k3v)
    x2 = x + dt/6*(k1x+2*k2x+2*k3x+k4x); v2 = v + dt/6*(k1v+2*k2v+2*k3v+k4v)
    # perfectly inelastic contact (matches ReedDynamics.ResolveImpact)
    if x2 <= 0: x2, v2 = 0.0, max(0.0, v2)
    if x2 >= LIMIT: x2, v2 = LIMIT, min(0.0, v2)
    return x2, v2

def main():
    rows = []
    rows.append(("int_phi_tip_normalized", int_phi, "exact first mode (expect ~0.3915)"))
    rows.append(("int_phi2_tip_normalized", int_phi2, "exact first mode (expect 0.25)"))
    rows.append(("f_exact_beam_Hz", f_exact, "Blair Prog.6.4 reports 160 Hz"))
    rows.append(("f_reduced_model_Hz", f_reduced, "Dino pairing k_tip + 0.236*M"))
    rows.append(("k_tip_N_per_m", K_TIP, ""))
    rows.append(("aeff_port_m2", aeff_port, "modal integral over port strip"))
    rows.append(("aeff_full_petal_m2", aeff_full, "modal integral over whole petal"))
    rows.append(("aeff_historical_plan_m2", PORT_L * PORT_W, "plan port area used in old dynreed case"))
    for dp in (6385.0, 10000.0):
        modal = dp * aeff_port / K_TIP
        beam = beam_tip_deflection(dp, PORT_A, PORT_A + PORT_L, PORT_W)
        rows.append((f"strip_tip_deflection_modal_dp{int(dp)}_m", modal, ""))
        rows.append((f"strip_tip_deflection_beam_dp{int(dp)}_m", beam, "unit-load integral"))
        rows.append((f"strip_modal_vs_beam_ratio_dp{int(dp)}", modal / beam, ""))
    # Free decay with seat contact
    x, v, dt, t_end = 0.010, 0.0, 1e-6, 0.05
    e_prev, e_max_increase, contacts = energy(x, v), 0.0, 0
    t = 0.0
    while t < t_end:
        x, v = rk4_step(x, v, 0.0, aeff_port, dt)
        e = energy(x, v)
        e_max_increase = max(e_max_increase, e - e_prev)
        e_prev = e; t += dt
        if x == 0.0: contacts += 1
    rows.append(("free_decay_max_energy_increase_J", e_max_increase, "must be <= ~0"))
    rows.append(("free_decay_final_lift_m", x, ""))
    rows.append(("free_decay_seat_steps", contacts, ""))
    # Periodic forcing of the isolated petal (engine frequency, 40% duty pulse)
    freq = 11740 / 60.0
    period = 1 / freq
    def dp_forced(t):
        ph = (t * freq) % 1.0
        return 6000.0 * (math.sin(math.pi * ph / 0.45) ** 2) if ph < 0.45 else 0.0
    for label, dt in (("fine", 1e-6), ("heun_coarse", (0.5 / 360) / freq)):
        x, v, hist = 0.0, 0.0, []
        total = int(120 * period / dt)
        for n in range(total):
            t = n * dt
            if label == "fine":
                x, v = rk4_step(x, v, dp_forced(t), aeff_port, dt)
            else:  # Heun with projection, mimicking the engine integrator at 0.5 deg
                a1 = accel(x, v, dp_forced(t), aeff_port)
                xp, vp = x + dt * v, v + dt * a1
                a2 = accel(xp, vp, dp_forced(t + dt), aeff_port)
                x, v = x + dt * 0.5 * (v + vp), v + dt * 0.5 * (a1 + a2)
                if x <= 0: x, v = 0.0, max(0.0, v)
                if x >= LIMIT: x, v = LIMIT, min(0.0, v)
            if t > 118 * period: hist.append((t - 118 * period, x))
        # period-1 closure: last cycle vs previous cycle (hist spans exactly two periods)
        dev = 0.0
        half = len(hist) // 2
        for i in range(half):
            dev = max(dev, abs(hist[i + half][1] - hist[i][1]))
        rows.append((f"forced_{label}_period1_deviation_m", dev, "isolated petal under periodic forcing"))
        rows.append((f"forced_{label}_max_lift_m", max(h[1] for h in hist), ""))
    dest = os.path.join(HERE, "reed-bench-results.csv")
    with open(dest, "w", newline="") as f:
        w = csv.writer(f); w.writerow(["quantity", "value", "note"]); w.writerows(rows)
    for r in rows: print(r)
    print("wrote", dest)

if __name__ == "__main__":
    main()
