using System.Diagnostics;
using System.Globalization;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.TwoStroke;
using Dino2.Storage;

/// <summary>
/// Generador reproducible de la evidencia Dino2 1.3 (modo --stage13-evidence).
/// Escribe CSV crudos y configuraciones en el directorio indicado. No ajusta
/// ningún parámetro a potencia: las variantes son las declaradas en cada método.
/// </summary>
public static class Stage13Evidence
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string F(double v) => v.ToString("R", Inv);
    private static string Csv(string? value) => "\"" + value?.Replace("\"", "\"\"") + "\"";
    private static string F(double? v) => v is null ? "" : F(v.Value);

    private static void WriteCsv(string path, string header, IEnumerable<string> rows)
    {
        File.WriteAllLines(path, [header, .. rows]);
        Console.WriteLine($"Wrote {path}");
    }

    private static TwoStrokeConfiguration FastBase() =>
        TwoStrokeConfiguration.RecoveryExample with
        {
            Speeds = new(5000, 5000, 1000),
            Expansion = TwoStrokeConfiguration.RecoveryExample.Expansion with { Cells = 24 }
        };

    private static TwoStrokeConfiguration Save(string dir, string name, TwoStrokeConfiguration cfg)
    {
        TwoStrokeFiles.Save(Path.Combine(dir, name), new TwoStrokeProject(cfg, null));
        return cfg;
    }

    public static void Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        PowervalveRuns(outDir);
        AdvancedRuns(outDir);
        BoostRuns(outDir);
        KnockRuns(outDir);
        CombustionRuns(outDir);
        ScavengingCurve(outDir);
        ScavengingSolver(outDir);
        CdDomainRuns(outDir);
        MeshRuns(outDir);
        HighSpeedRuns(outDir);
        ArchitectureTable(outDir);
        X30Comparative(outDir);
    }

    public static void FinalRuns(string dir)
    {
        Directory.CreateDirectory(dir);
        var cfg = FastBase() with { Blair1990Scavenging = Blair1990ScavengingProfile.Yamaha6 };
        var port = new PistonPort(.034, .016, .020, .0003, .72);
        var duct = new DuctGeometry(.12, .030, .030, 12);
        var auxiliary = new AuxiliaryExhaustPort("aux-rama", port, duct);
        var direct = new AuxiliaryExhaustPort("aux-directo", port with { WidthM = .010 });
        var boost = new BoostPortDefinition("boost", new PistonPort(.048, .004, .030, .0002, .70));
        var transfers = new TransferDuctSet([
            new(new DuctGeometry(.15, .08, .08, 10), .5) { Jet = new TransferJetGeometry("A", 320, 35, 15) },
            new(new DuctGeometry(.19, .07, .07, 12), .5) { Jet = new TransferJetGeometry("B", 40, 35, -15) }]);
        var valve = new Powervalve(4000, 8000, .3) { AppliesToAuxiliary = true };
        var complete = cfg with
        {
            AdvancedExhaust = new(.0012, [auxiliary, direct], duct),
            BoostPorts = [boost], IndependentTransfers = transfers,
            Powervalve = valve, BlairExtraction = new(ByVolume: true)
        };
        var variants = new (string Name, TwoStrokeConfiguration Config)[]
        {
            ("principal", cfg),
            ("aux-directo", cfg with { AdvancedExhaust = new(.0012, [direct]) }),
            ("aux-rama", cfg with { AdvancedExhaust = new(.0012, [auxiliary]) }),
            ("boost", cfg with { BoostPorts = [boost] }),
            ("powervalve", cfg with { Powervalve = valve with { AppliesToAuxiliary = false } }),
            ("jetreach", cfg with { IndependentTransfers = transfers, BlairExtraction = new(false, new(.09, 40, 3)) }),
            ("completa", complete),
            ("orden-invertido", complete with { AdvancedExhaust = complete.AdvancedExhaust! with { Auxiliary = [direct, auxiliary] },
                IndependentTransfers = new(transfers.Paths.Reverse().ToArray()) }),
            ("paso-mitad", complete with { Numerics = complete.Numerics with {
                MaximumStepDeg = complete.Numerics.MaximumStepDeg / 2, Courant = complete.Numerics.Courant / 2 } })
        };
        var rows = new List<string>();
        foreach (var (name, model) in variants)
        {
            var file = Path.Combine(dir, "blair-" + name + ".json");
            Save(dir, Path.GetFileName(file), model);
            var timer = Stopwatch.StartNew();
            try
            {
                var point = TwoStrokeSimulator.Simulate(TwoStrokeFiles.Load(file).Current, 5000);
                var b = point.Balance;
                rows.Add($"{name},periodic,{F(point.ShaftPowerW)},{F(point.PeriodicError)},{F(b.MassKg)},{F(b.EnergyJ)},{F(b.FreshMarkerKg)},{F(b.CarbonKg)},{F(b.HydrogenKg)},{F(b.OxygenKg)},{F(b.NitrogenKg)},{timer.ElapsedMilliseconds},{F(point.BoostFreshMassKg)}");
                if (name is "completa" or "jetreach")
                    WriteCsv(Path.Combine(dir, "blair-" + name + "-caras.csv"), "angulo_deg,cara,masa_kg_s",
                        point.Trace.SelectMany(sample =>
                        {
                            var faces = new List<(string Id, double Flow)> { ("boost", sample.BoostKgPerS ?? 0) };
                            if (sample.ExhaustBranches is { } exhaust) faces.AddRange(exhaust.Select(face => (face.Id, face.MassKgPerS)));
                            if (sample.TransferJets is { } jets) faces.AddRange(jets.Select(face => (face.Geometry.Id, face.MassKgPerS)));
                            return faces.Select(face => $"{F(sample.AngleDeg)},{face.Id},{F(face.Flow)}");
                        }));
            }
            catch (Exception ex)
            {
                rows.Add($"{name},{Csv($"{ex.GetType().Name}: {ex.Message}")}");
            }
            WriteCsv(Path.Combine(dir, "blair-combinations.csv"),
                "caso,estado,potencia_w,error_periodico,masa_kg,energia_j,trazador_kg,C_kg,H_kg,O_kg,N_kg,ms,boost_fresco_kg", rows);
        }
        var multi = MultiTwoStrokeConfiguration.Example(2, ExteriorBoundary.PressureReservoir) with
        {
            Cylinder = cfg
        };
        var run = TwoStrokeSimulator.Sweep(multi, trace: false).Runs.Single();
        WriteCsv(Path.Combine(dir, "blair-multicylinder.csv"), "rpm,estado,potencia_w,masa_kg,energia_j,trazador_kg,detalle",
            [$"5000,{run.Status},{F(run.Point?.ShaftPowerW)},{F(run.Point?.Balance.MassKg)},{F(run.Point?.Balance.EnergyJ)},{F(run.Point?.Balance.FreshMarkerKg)},{Csv(run.Failure)}"]);
        var entrainment = new[]
        {
            ("dominio-MK", EntrainmentBurn2T.Estimate(cfg.Geometry, 8000, 330, 580, 1.1e6, 1, .08, 3.2e-4, 287, 1.33, new(1.5), endAngleDeg: 440)),
            ("fuera-MK", EntrainmentBurn2T.Estimate(cfg.Geometry, 8000, 340, 880, 1.8e6, 1.05, .18, 3.2e-4, 287, 1.33, new(1.5), endAngleDeg: 440))
        };
        WriteCsv(Path.Combine(dir, "entrainment-banco.csv"), "caso,angulo_deg,Me_M,Mb_M",
            entrainment.SelectMany(item => item.Item2.BurnedFractionByAngle.Select((burned, i) =>
                $"{item.Item1},{F(item.Item2.FirstAngleDeg + i * item.Item2.AngleStepDeg)},{F(item.Item2.EntrainedFractionByAngle[i])},{F(burned)}")));
        WriteCsv(Path.Combine(dir, "entrainment-estado.csv"), "caso,angulo_final,CA10,CA50,CA90,fraccion_quemada,avisos",
            entrainment.Select(item => $"{item.Item1},{F(item.Item2.LastAngleDeg)},{F(item.Item2.Ca10Deg)},{F(item.Item2.Ca50Deg)},{F(item.Item2.Ca90Deg)},{F(item.Item2.BurnedFractionAtLastAngle)},{Csv(string.Join(" | ", item.Item2.Avisos))}"));
    }

    private static void PowervalveRuns(string dir)
    {
        var valve = new Powervalve(4000, 8000, .45);
        var rows = new List<string>();
        foreach (int rpm in new[] { 4000, 6000, 8000, 10000 })
        {
            var baseline = TwoStrokeSimulator.Simulate(FastBase(), rpm);
            var law = TwoStrokeSimulator.Simulate(FastBase() with { Powervalve = valve }, rpm);
            var open = TwoStrokeSimulator.Simulate(FastBase() with
            { Powervalve = valve with { FixedOpenFraction = 1 } }, rpm);
            var closed = TwoStrokeSimulator.Simulate(FastBase() with
            { Powervalve = valve with { FixedOpenFraction = 0 } }, rpm);
            double trappedFixed = FastBase().TrappedCompressionRatio;
            double trappedLaw = (FastBase() with { Powervalve = valve }).TrappedCompressionRatioAt(rpm);
            double trappedClosed = (FastBase() with { Powervalve = valve with { FixedOpenFraction = 0 } }).TrappedCompressionRatioAt(rpm);
            string Row(string variant, TwoStrokePoint p, double trapped) =>
                $"{rpm},{variant},{F(p.ShaftPowerW)},{F(p.ShaftTorqueNm)},{F(trapped)},{F(p.PeakPressurePa)},{F(p.Balance.EnergyJ)},{F(valve.OpenFraction(rpm))}";
            rows.Add(Row("fija", baseline, trappedFixed));
            rows.Add(Row("ley", law, trappedLaw));
            rows.Add(Row("fija-abierta", open, trappedFixed));
            rows.Add(Row("fija-cerrada", closed, trappedClosed));
        }
        WriteCsv(Path.Combine(dir, "powervalve.csv"),
            "rpm,variante,potencia_eje_w,par_eje_nm,cr_atrapada,presion_pico_pa,balance_energia_j,fraccion_apertura", rows);
        Save(dir, "powervalve-law.json", FastBase() with { Powervalve = valve });
    }

    private static void AdvancedRuns(string dir)
    {
        var auxPort = new PistonPort(.034, .016, .020, .0003, .72);
        var variants = new (string Name, TwoStrokeConfiguration Config)[]
        {
            ("base", FastBase()),
            ("aux-directo", FastBase() with { AdvancedExhaust = new(.0012, [new("aux-der", auxPort)]) }),
            ("aux-rama1d", FastBase() with { AdvancedExhaust = new(.0012, [new("aux-der", auxPort, new DuctGeometry(.12, .030, .030, 12))]) }),
            ("principal-rama-y-aux", FastBase() with { AdvancedExhaust = new(.0012, [new("aux-der", auxPort, new DuctGeometry(.12, .030, .030, 12))], new DuctGeometry(.08, .035, .035, 10)) })
        };
        var rows = new List<string>();
        foreach (var (name, cfg) in variants)
        {
            Save(dir, $"advanced-{name}.json", cfg);
            foreach (int rpm in new[] { 5000, 7000 })
            {
                var point = TwoStrokeSimulator.Simulate(cfg, rpm);
                double junctionPeak = point.Trace.Count == 0 ? 0 : point.Trace.Max(s => s.ExhaustJunctionPressurePa ?? 0);
                rows.Add($"{name},{rpm},{F(point.ShaftPowerW)},{F(point.FreshDeliveredKg)},{F(point.Balance.MassKg)},{F(point.Balance.EnergyJ)}," +
                    $"{F(point.ExhaustBranchMassKg?[0])},{F(point.ExhaustBranchMassKg?[1])},{F(junctionPeak)}");
            }
        }
        WriteCsv(Path.Combine(dir, "advanced-exhaust.csv"),
            "variante,rpm,potencia_eje_w,entregado_kg,balance_masa_kg,balance_energia_j,masa_principal_kg,masa_auxiliar_kg,presion_colector_max_pa", rows);
    }

    private static void BoostRuns(string dir)
    {
        var variants = new (string Name, TwoStrokeConfiguration Config)[]
        {
            ("sin-boost", FastBase()),
            ("con-boost", FastBase() with { BoostPorts = [new("boost", new PistonPort(.048, .004, .030, .0002, .70))] })
        };
        var rows = new List<string>();
        foreach (var (name, cfg) in variants)
        {
            foreach (int rpm in new[] { 5000, 7000 })
            {
                var point = TwoStrokeSimulator.Simulate(cfg, rpm);
                rows.Add($"{name},{rpm},{F(point.ShaftPowerW)},{F(point.BoostFreshMassKg)},{F(point.FreshDeliveredKg)},{F(point.TrappingEfficiency)},{F(point.ScavengingEfficiency)},{F(point.Balance.EnergyJ)}");
            }
        }
        WriteCsv(Path.Combine(dir, "boost.csv"),
            "variante,rpm,potencia_eje_w,boost_fresco_kg,entregado_kg,ef_atrapamiento,ef_barrido,balance_energia_j", rows);
        Save(dir, "boost.json", variants[1].Config);
    }

    private static void KnockRuns(string dir)
    {
        var rows = new List<string>();
        foreach (double on in new[] { 90.0, 95, 100 })
        foreach (double advance in new[] { 15.0, 19, 23 })
        {
            var cfg = FastBase() with
            {
                Knock = new TwoStrokeKnockOptions(on),
                Combustion = FastBase().Combustion with { AdvanceDeg = advance }
            };
            var point = TwoStrokeSimulator.Simulate(cfg, 7000);
            double? onset = null;
            foreach (var sample in point.Trace)
                if (sample.KnockIntegral is >= 1) { onset = sample.AngleDeg; break; }
            rows.Add($"{F(on)},{F(advance)},{F(point.KnockIntegral)},{F(onset)},{F(point.ShaftPowerW)},{F(point.PeakPressurePa)}");
        }
        WriteCsv(Path.Combine(dir, "knock.csv"),
            "on_declarado,avance_deg,integral_livengood_wu,angulo_onset_muestra_deg,potencia_eje_w,presion_pico_pa", rows);
        Save(dir, "knock-on95.json", FastBase() with { Knock = new TwoStrokeKnockOptions(95) });
    }

    private static void CombustionRuns(string dir)
    {
        var variants = new (string Name, TwoStrokeConfiguration Config)[]
        {
            ("wiebe", FastBase()),
            ("mk-turbulenta", FastBase() with { TurbulentCombustion = new TwoStrokeTurbulentCombustion(1.5) }),
            ("entrainment", FastBase() with { EntrainmentCombustion = new TwoStrokeEntrainmentCombustion(1.5) }),
            ("entrainment-C3", FastBase() with { EntrainmentCombustion = new TwoStrokeEntrainmentCombustion(3.0) })
        };
        var rows = new List<string>();
        foreach (var (name, cfg) in variants)
        {
            Save(dir, $"combustion-{name}.json", cfg);
            foreach (int rpm in new[] { 5000, 7000 })
            {
                var point = TwoStrokeSimulator.Simulate(cfg, rpm);
                var phases = point.CombustionPhases;
                rows.Add($"{name},{rpm},{F(point.ShaftPowerW)},{F(point.IndicatedPowerW)},{F(phases?.Ca10DegAtdc)},{F(phases?.Ca50DegAtdc)},{F(phases?.Ca90DegAtdc)},{F(point.Balance.EnergyJ)}");
            }
        }
        WriteCsv(Path.Combine(dir, "combustion.csv"),
            "variante,rpm,potencia_eje_w,potencia_indicada_w,ca10_deg,ca50_deg,ca90_deg,balance_energia_j", rows);
    }

    private static void ScavengingCurve(string dir)
    {
        var geometry = FastBase().Geometry;
        var exhaust = FastBase().Exhaust;
        var jets = new[]
        {
            new ScavengingJetInput(50, .047, .34, 22, 18),
            new ScavengingJetInput(-50, .047, .33, 22, -18),
            new ScavengingJetInput(120, .047, .33, 25, 30)
        };
        var (access, direct) = GeometricScavenging2T.Aggregate(geometry, exhaust, jets, .0012, 30, 2.0, 1.1);
        var curve = GeometricScavenging2T.ScavengingEfficiencyCurve(access, direct, 1.8);
        var scre = Blair1990Scavenging.Integrate(Blair1990Scavenging.Scre, .01, 1.8);
        var yam6 = Blair1990Scavenging.Integrate(Blair1990Scavenging.Yamaha6, .01, 1.8);
        double SeAt(IReadOnlyList<Blair1990Scavenging.State> states, double sr) =>
            sr <= 0 ? 0 : states[Math.Min(states.Count - 1, Math.Max(0, (int)Math.Round(sr / .01) - 1))].ScavengingEfficiency;
        var rows = new List<string>();
        foreach (var point in curve.Where((_, i) => i % 10 == 0))
            rows.Add($"{F(point.Sr)},{F(point.Se)},{F(SeAt(scre, point.Sr))},{F(SeAt(yam6, point.Sr))}");
        WriteCsv(Path.Combine(dir, "scavenging-curve.csv"), $"sr,sev_geometrico_{F(access)},sev_scre,sev_yamaha6", rows);
        Console.WriteLine($"Geometric access={F(access)} direct={F(direct)}");
    }

    public static void ScavengingSolver(string dir)
    {
        var geometry = FastBase().Geometry;
        var exhaust = FastBase().Exhaust;
        var jets = new[]
        {
            new ScavengingJetInput(50, .047, .34, 22, 18),
            new ScavengingJetInput(-50, .047, .33, 22, -18),
            new ScavengingJetInput(120, .047, .33, 25, 30)
        };
        var geometric = GeometricScavenging2T.BuildProfile("geom-1.3", geometry, exhaust, jets, .0012, 30, 2.0, 1.1);
        var variants = new (string Name, TwoStrokeConfiguration Config)[]
        {
            ("scre", FastBase() with { Blair1990Scavenging = Blair1990ScavengingProfile.Scre }),
            ("geometrico-original", FastBase() with { CustomBlairProfile = geometric with { GeometricRouting = null, Source = geometric.Source with { Reference = "Reproducción del operador tabulado inicial" } } }),
            ("geometrico", FastBase() with { CustomBlairProfile = geometric })
        };
        var rows = new List<string>();
        foreach (var (name, cfg) in variants)
        {
            foreach (int rpm in new[] { 5000, 7000 })
            {
                try
                {
                    var point = TwoStrokeSimulator.Simulate(cfg, rpm);
                    rows.Add($"{name},{rpm},{F(point.ShaftPowerW)},{F(point.DeliveryRatio)},{F(point.ScavengingEfficiency)},{F(point.TrappingEfficiency)},{F(point.Balance.EnergyJ)}");
                }
                catch (Exception ex)
                {
                    rows.Add($"{name},{rpm},,,,,{ex.GetType().Name}: {ex.Message.Replace(",", ";")}");
                }
            }
        }
        WriteCsv(Path.Combine(dir, "scavenging-solver.csv"),
            "variante,rpm,potencia_eje_w,delivery_ratio,ef_barrido,ef_atrapamiento,balance_energia_j", rows);
    }

    private static void CdDomainRuns(string dir)
    {
        var rows = new List<string>();
        var scalar = FastBase();
        var mapped = FastBase() with
        {
            Exhaust = FastBase().Exhaust with { DischargeMap = CdLibrary.ExhaustScalarAssumption(.74) }
        };
        foreach (var (name, cfg) in new[] { ("cd-escalar", scalar), ("cd-mapa-biblioteca", mapped) })
        {
            try
            {
                var point = TwoStrokeSimulator.Simulate(cfg, 5000);
                var domain = point.CdDomain?.FirstOrDefault(d => d.Face == "exhaust");
                rows.Add($"{name},5000,ok,{F(point.ShaftPowerW)},{domain?.QueriedSamples},{domain?.OutsideDomainSamples},{F(domain?.OutsideDomainFraction)}");
            }
            catch (Exception ex)
            {
                rows.Add($"{name},5000,rechazado-fuera-de-dominio,,,,{ex.GetType().Name}: {ex.Message.Replace(",", ";")}");
            }
        }
        WriteCsv(Path.Combine(dir, "cd-domain.csv"),
            "variante,rpm,estado,potencia_eje_w,muestras_consultadas,muestras_fuera_dominio,fraccion_fuera_dominio_o_error", rows);
    }

    private static void MeshRuns(string dir)
    {
        var rows = new List<string>();
        foreach (int cells in new[] { 12, 24, 48, 96 })
        {
            var cfg = FastBase() with { Expansion = FastBase().Expansion with { Cells = cells } };
            var timer = Stopwatch.StartNew();
            var point = TwoStrokeSimulator.Simulate(cfg, 6000);
            timer.Stop();
            rows.Add($"escape-celdas,{cells},{F(point.ShaftPowerW)},{timer.Elapsed.TotalMilliseconds:0},{F(point.PeriodicError)},{F(point.Balance.EnergyJ)}");
        }
        foreach (int cells in new[] { 8, 12, 24, 48 })
        {
            var cfg = FastBase() with { IntakeDuct = FastBase().IntakeDuct with { Cells = cells } };
            var timer = Stopwatch.StartNew();
            var point = TwoStrokeSimulator.Simulate(cfg, 6000);
            timer.Stop();
            rows.Add($"admision-celdas,{cells},{F(point.ShaftPowerW)},{timer.Elapsed.TotalMilliseconds:0},{F(point.PeriodicError)},{F(point.Balance.EnergyJ)}");
        }
        WriteCsv(Path.Combine(dir, "mesh.csv"),
            "familia,celdas,potencia_eje_w,ms,error_periodico,balance_energia_j", rows);
    }

    private static void HighSpeedRuns(string dir)
    {
        var cfg = FastBase() with
        {
            Speeds = new(12000, 15000, 1500),
            Numerics = FastBase().Numerics with { ResearchHighSpeed = true }
        };
        var rows = new List<string>();
        foreach (var run in TwoStrokeSimulator.Sweep(cfg, trace: false).Runs)
            rows.Add($"{run.Rpm},{run.Status},{F(run.Point?.ShaftPowerW)},{F(run.Convergence?.Residual)},{run.Convergence?.Dominant ?? ""},{run.Convergence?.Cycles ?? 0},{(run.Failure ?? "").Replace(",", ";")}");
        WriteCsv(Path.Combine(dir, "highspeed-periodicity.csv"),
            "rpm,estado,potencia_eje_w,residuo_periodico,componente_dominante,ciclos,fallo", rows);
    }

    private static void ArchitectureTable(string dir)
    {
        var geometry = new CylinderGeometry(.054, .0545, .110, 14);
        var candidates = new (string Name, MulticylinderArchitecture Arch)[]
        {
            ("V90-pines-compartidos-A", MulticylinderArchitecture.Vee(2, 90, [0, 90], true, 1)),
            ("V90-pines-independientes-B", MulticylinderArchitecture.Vee(2, 90, [225, 45, 135, 135], false, 1)),
            ("inline4-plano-referencia", new(CrankLayout.Inline, 0,
                [new(0, 0, 0, 1), new(0, 180, .06, 1), new(0, 180, .12, 1), new(0, 0, .18, 1)])),
            ("boxer-twin", MulticylinderArchitecture.Boxer(1, [0], 1)),
            ("inline4-uniforme-2T", MulticylinderArchitecture.InlineEvenFiring2T(4, 1))
        };
        var rows = new List<string>();
        foreach (var (name, arch) in candidates)
        {
            var balance = arch.Sweep(geometry, 12000);
            rows.Add($"{name},{F(balance.PrimaryMaxN)},{F(balance.PrimaryRelativeToSingleCylinder)},{F(balance.SecondaryMaxN)},{F(balance.SecondaryRelativeToSingleCylinder)},{F(balance.FourthMaxN)},{F(balance.TotalMaxN)},{F(balance.RockingMomentMaxNm)}," +
                $"\"[{string.Join(";", balance.FiringIntervalsDeg.Select(F))}]\"");
            // Par instantáneo por cilindro (inercia + gas sintético triangular) en una vuelta.
            var gas = arch.Cylinders.Select((_, i) => (Func<double, double>)(θ =>
                2e6 * .00229 * Math.Max(0, Math.Sin((θ - arch.FiringEventsDeg()[i]) * Math.PI / 180)))).ToArray();
            double torqueMax = double.NegativeInfinity, torqueMin = double.PositiveInfinity;
            for (int j = 0; j < 360; j++)
            {
                double torque = arch.At(geometry, j, 12000, gas).Sum(s => s.InertiaTorqueNm + s.GasTorqueNm);
                torqueMax = Math.Max(torqueMax, torque); torqueMin = Math.Min(torqueMin, torque);
            }
            rows.Add($"{name}-par,* ,*,*,*,*,*,*,rango_par_inercia_gas_Nm=[{F(torqueMin)};{F(torqueMax)}]");
        }
        WriteCsv(Path.Combine(dir, "architecture.csv"),
            "candidato,primaria_max_n_por_kg,primaria_x_un_cilindro,secundaria_max_n_por_kg,secundaria_x_un_cilindro,cuarta_max_n_por_kg,total_max_n_por_kg,momento_vuelco_max_nm,intervalos_encendido_deg", rows);
    }

    public static void X30Comparative(string dir)
    {
        string configPath = @"E:\V4-2T-viabilidad\biblioteca-validacion\auditoria-focalizada-20261209\Senior-1D-zones-original-port.json";
        var rows = new List<string>();
        if (!File.Exists(configPath))
        {
            rows.Add("sin-configuracion,,configuración externa no encontrada en esta máquina");
            WriteCsv(Path.Combine(dir, "x30-comparative.csv"), "variante,rpm,nota", rows);
            return;
        }
        TwoStrokeConfiguration basis;
        try { basis = TwoStrokeFiles.Load(configPath).Current; }
        catch (Exception ex)
        {
            rows.Add($"carga-fallida,,{ex.GetType().Name}: {ex.Message.Replace(",", ";")}");
            WriteCsv(Path.Combine(dir, "x30-comparative.csv"), "variante,rpm,nota", rows);
            return;
        }
        Save(dir, "x30-senior-basis.json", basis);
        var jets = new[]
        {
            new ScavengingJetInput(55, basis.Transfer.RoofM + basis.Transfer.HeightM / 2, .5, 22, 20),
            new ScavengingJetInput(-55, basis.Transfer.RoofM + basis.Transfer.HeightM / 2, .5, 22, -20)
        };
        TwoStrokeBlairProfile? geometric = null;
        try { geometric = GeometricScavenging2T.BuildProfile("x30-geom-1.3", basis.Geometry, basis.Exhaust, jets, .0012, 30, 2.0, 1.1); }
        catch (Exception ex) { rows.Add($"perfil-geometrico,,rechazado: {ex.Message.Replace(",", ";")}"); }
        var variants = new List<(string, TwoStrokeConfiguration)>
        {
            ("base-zonas", basis)
        };
        if (geometric is not null && basis.IndependentTransfers is not null)
        {
            // El acoplamiento Blair multicara exige un TransferJet identificado por runner:
            // se declaran azimuts simétricos ±55° (hipótesis declarada, sin geometría de chorro del X30).
            var paths = basis.IndependentTransfers.Paths.Select((p, i) => p with
            {
                Jet = new TransferJetGeometry($"jet-{i + 1}", i % 2 == 0 ? 55 : 305, 22, i % 2 == 0 ? 20 : -20)
            }).ToArray();
            variants.Add(("perfil-geometrico", basis with
            {
                Blair1990Scavenging = null, CustomBlairProfile = geometric, Scavenging = null,
                BlairExtraction = null, FreshExtractionRatio = 1,
                IndependentTransfers = new TransferDuctSet(paths)
            }));
        }
        else if (geometric is not null)
            rows.Add("perfil-geometrico,,sin transfers independientes en la base: no aplicable");
        var measured = new Dictionary<int, double>();
        string measuredPath = Path.Combine(AppContext.BaseDirectory, "evidence", "real-engines", "x30-measured.csv");
        if (!File.Exists(measuredPath)) measuredPath = "evidence/real-engines/x30-measured.csv";
        if (File.Exists(measuredPath))
            foreach (string line in File.ReadAllLines(measuredPath).Skip(1))
            {
                var parts = line.Split(',');
                if (parts.Length > 2 && int.TryParse(parts[1], out int rpm) && double.TryParse(parts[2], Inv, out double kw))
                    measured[rpm] = kw * 1000;
            }
        foreach (var (name, cfg) in variants)
        {
            foreach (int rpm in new[] { 7000, 8500, 10000 })
            {
                try
                {
                    var point = TwoStrokeSimulator.Simulate(cfg, rpm);
                    string error = measured.TryGetValue(rpm, out double bank) ? F(point.ShaftPowerW - bank) : "";
                    rows.Add($"{name},{rpm},{F(point.ShaftPowerW)},{F(point.DeliveryRatio)},{F(point.ScavengingEfficiency)},{F(point.TrappingEfficiency)},{error},periodic");
                }
                catch (Exception ex)
                {
                    rows.Add($"{name},{rpm},,,,{ex.GetType().Name}: {ex.Message.Replace(",", ";")}");
                }
            }
        }
        WriteCsv(Path.Combine(dir, "x30-comparative.csv"),
            "variante,rpm,potencia_eje_w,delivery_ratio,ef_barrido,ef_atrapamiento,error_vs_banco_w,estado", rows);
    }
}
