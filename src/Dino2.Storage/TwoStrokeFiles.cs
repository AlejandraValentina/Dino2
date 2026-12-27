using System.Globalization;
using System.Text.Json;
using Dino2.Core;
using Dino2.Core.TwoStroke;

namespace Dino2.Storage;

public sealed record TwoStrokeProject(TwoStrokeConfiguration Current, TwoStrokeConfiguration? Original,
    TwoStrokeSweep? CurrentResult = null, TwoStrokeSweep? OriginalResult = null,
    TwoStrokeComparisonEvidence? Resolution = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<TwoStrokeSweep>? HistoricalResults = null);

public static partial class TwoStrokeFiles
{
    private const string LegacyFormat = "dino2-two-stroke-project-v1";
    private const string Format = "dino2-two-stroke-project-v2";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private static readonly JsonSerializerOptions CompactJson = new(Json) { WriteIndented = false };
    private static readonly JsonSerializerOptions IntegrityJson = new(Json) { WriteIndented = false, IgnoreReadOnlyProperties = true };

    public static bool IsScientificallyCurrent(TwoStrokeSweep? sweep) => sweep is not null &&
        sweep.Configuration is not null &&
        ScientificCompatibility.Evaluate(sweep.Provenance, TwoStrokeConfiguration.ModelId,
            sweep.Configuration.Revision, sweep.Configuration.Revision, sweep.Provenance?.ResultSchema ?? 0).IsCompatible &&
        sweep.NumericalRevision == sweep.Configuration.Revision;

    public static bool CanCompare(TwoStrokeSweep? a, TwoStrokeSweep? b) =>
        IsScientificallyCurrent(a) && IsScientificallyCurrent(b) &&
        StringComparer.Ordinal.Equals(a!.NumericalRevision, b!.NumericalRevision);

    public static bool SameConfiguration(TwoStrokeConfiguration? a, TwoStrokeConfiguration? b) =>
        a == b || a is not null && b is not null && SameStoredConfiguration(a, b);

    private static bool SameStoredConfiguration<T>(T a, T b) =>
        JsonSerializer.SerializeToUtf8Bytes(a, IntegrityJson).AsSpan()
            .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(b, IntegrityJson));

    private static void RequireCurrent(TwoStrokeSweep sweep, string use)
    {
        if (!IsScientificallyCurrent(sweep))
            throw new InvalidDataException($"No se puede usar un resultado histÃ³rico/incompatible para {use}; conservÃ¡ su procedencia y recalculÃ¡ con el operador vigente.");
    }
    private sealed record Document(string Format, string Model, TwoStrokeProject Project, string? Integrity = null);

    public static TwoStrokeRestartState LoadRestart(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<TwoStrokeRestartState>(stream, Json)
            ?? throw new InvalidDataException("InstantÃ¡nea de reinicio 2T vacÃ­a.");
    }

    public static void SaveRestart(string path, TwoStrokeRestartState restart) => WriteJson(path, restart);

    public static MultiTwoStrokeRestartState LoadMultiRestart(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<MultiTwoStrokeRestartState>(stream, Json)
            ?? throw new InvalidDataException("InstantÃ¡nea de reinicio de red vacÃ­a.");
    }

    public static void SaveMultiRestart(string path, MultiTwoStrokeRestartState restart) => WriteJson(path, restart);

    public static TwoStrokeProject Load(string path)
    {
        using var stream = File.OpenRead(path);
        var doc = JsonSerializer.Deserialize<Document>(stream, Json);
        if (doc is null || doc.Format is not (Format or LegacyFormat) || doc.Model != TwoStrokeConfiguration.ModelId || doc.Project is null)
            throw new InvalidDataException("Archivo de proyecto 2T incompatible.");
        Validate(doc.Project);
        ProjectIntegrity.Check(doc.Project, doc.Integrity, doc.Format == Format, IntegrityJson, stream, "project");
        return doc.Project;
    }

    public static void Save(string path, TwoStrokeProject project)
    {
        Validate(project);
        WriteJson(path, new Document(Format, TwoStrokeConfiguration.ModelId, project, ProjectIntegrity.Digest(project, IntegrityJson)));
    }

    internal static void Validate(TwoStrokeProject project)
    {
        if (project.Current is null) throw new InvalidDataException("Falta la configuraciÃ³n 2T.");
        project.Current.Validate();
        project.Original?.Validate();
        CheckResult(project.Current, project.CurrentResult);
        CheckResult(project.Original, project.OriginalResult);
        if (project.HistoricalResults?.Any(result => result is null) == true)
            throw new InvalidDataException("El archivo contiene una curva histÃ³rica vacÃ­a.");
        if (project.HistoricalResults is { } historical)
            foreach (var result in historical) CheckResult(result.Configuration, result);
        if (project.Resolution is { } evidence &&
            (evidence.Check is null || evidence.Check.Levels is null || evidence.Check.Levels.Any(level => level is null) || evidence.Check.CandidateId != 1 || evidence.Check.ReferenceId != 0 ||
            project.OriginalResult?.Runs.Any(r => r.Rpm == evidence.Rpm && r.Point is not null) != true ||
            project.CurrentResult?.Runs.Any(r => r.Rpm == evidence.Rpm && r.Point is not null) != true))
            throw new InvalidDataException("El contraste necesita un rÃ©gimen periÃ³dico comÃºn a A y B.");
    }

    private static void CheckResult(TwoStrokeConfiguration? configuration, TwoStrokeSweep? sweep)
    {
        if (sweep is null) return;
        if (configuration is null || !SameConfiguration(sweep.Configuration, configuration) || sweep.Runs is null ||
            sweep.Runs.Any(run => run is null) ||
            !sweep.Runs.Select(r => r.Rpm).SequenceEqual(configuration!.SpeedValues().Take(sweep.Runs.Count)) ||
            sweep.Runs.Any(run => !Enum.IsDefined(run.Status) || (run.Point is { } point
                ? point.Rpm != run.Rpm || point.Trace is null || point.Balance is null || run.Status != TwoStrokeRunStatus.Periodic ||
                  run.Failure is not null || !Consistent(point, configuration)
                : run.Status == TwoStrokeRunStatus.Periodic || string.IsNullOrWhiteSpace(run.Failure))))
            throw new InvalidDataException("La curva 2T y su configuraciÃ³n deben corresponder.");
        // A well-formed result from an older operator remains inspectable. Its scientific
        // eligibility is decided centrally at use time, never by rewriting its provenance.
        if (sweep.Provenance is { } provenance &&
            (provenance.PhysicsModel != TwoStrokeConfiguration.ModelId || provenance.ResultSchema != 1 ||
             string.IsNullOrWhiteSpace(provenance.NumericalRevision) || string.IsNullOrWhiteSpace(provenance.Build)))
            throw new InvalidDataException("La procedencia declarada de la curva 2T estÃ¡ mal formada.");
    }

    private static bool Agree(double expected, double actual) => double.IsFinite(actual) && double.IsFinite(expected) &&
        Math.Abs(expected - actual) <= 1e-8 * Math.Max(1, Math.Max(Math.Abs(expected), Math.Abs(actual)));

    private static bool Consistent(TwoStrokePoint p, TwoStrokeConfiguration configuration)
    {
        double displacement = configuration.Geometry.DisplacementM3;
        double indicatedWork = p.CylinderWorkJ + p.CrankcaseWorkJ;
        double shaftWork = p.ShaftTorqueNm * 2 * Math.PI;
        double massScale = p.FreshDeliveredKg + p.FreshExhaustReturnKg + p.FreshTrappedKg + p.ResidualMassKg;
        double energyScale = 1 + Math.Abs(indicatedWork) + Math.Abs(p.WallHeatJ) + p.FuelMassKg * 45e6;
        return p.Balance is not null && Agree(indicatedWork * p.Rpm / 60, p.IndicatedPowerW) && Agree(shaftWork * p.Rpm / 60, p.ShaftPowerW) &&
            Agree(indicatedWork / displacement, p.ImepPa) && Agree(shaftWork / displacement, p.BmepPa) &&
            (p.ShaftPowerW <= p.IndicatedPowerW || Agree(p.ShaftPowerW, p.IndicatedPowerW)) &&
            p.PeakPressurePa > 0 && p.PeakTemperatureK is >= 200 and <= 6000 &&
            p.Cycles >= 1 && p.Cycles <= configuration.Numerics.MaximumCycles &&
            p.PeriodicError >= 0 && p.PeriodicError <= configuration.Numerics.PeriodicTolerance &&
            p.FuelMassKg >= 0 && p.FuelBurnedKg >= 0 &&
            p.DeliveryRatio >= 0 && p.ChargingEfficiency >= 0 && p.ScavengingEfficiency is >= 0 and <= 1.000001 &&
            (p.TrappingEfficiency is null or >= 0 and <= 1.000001) &&
            p.FreshDeliveredKg >= -1e-12 && p.FreshTransferReturnKg >= -1e-12 &&
            p.FreshExhaustOutKg >= -1e-12 && p.FreshExhaustReturnKg >= -1e-12 &&
            p.FreshTrappedKg >= -1e-12 && p.ResidualMassKg >= -1e-12 &&
            Math.Abs(p.Balance.MassKg) <= 1e-12 + massScale * 1e-6 &&
            Math.Abs(p.Balance.EnergyJ) <= 1e-6 * energyScale &&
            p.TrappedCompositionKg.ToArray(true).All(m => m >= -1e-12) &&
            p.ResidualCompositionKg.ToArray(true).All(m => m >= -1e-12) &&
            Agree(p.TrappedCompositionKg.Sum, p.FreshTrappedKg + p.ResidualMassKg) &&
            Agree(p.ResidualCompositionKg.Sum, p.ResidualMassKg);
    }

    private static void WriteJson<T>(string path, T value)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = File.Create(temporary)) JsonSerializer.Serialize(stream, value, Json);
            File.Move(temporary, path, true);
        }
        finally { File.Delete(temporary); }
    }

    public static void Export(string path, TwoStrokeSweep sweep, bool includeConfiguration = false)
    {
        using var csv = File.CreateText(path);
        string header = "model,rpm,status,diagnostic,pi_w,p_shaft_w,t_shaft_nm,imep_pa,bmep_pa,bsfc_g_kwh,delivery_ratio,trapping_efficiency,scavenging_efficiency,charging_efficiency,fresh_delivered_kg,fresh_transfer_return_kg,fresh_trapped_kg,fresh_exhaust_out_kg,fresh_exhaust_return_kg,residual_kg,peak_p_pa,peak_t_k,cycles,steps,periodic_error,mass_error_kg,energy_error_j,fresh_marker_error_kg,cycle_steps_total,rejected_steps,fuel_supplied_kg,fuel_burned_kg,work_cylinder_j,work_crankcase_j,wall_heat_j,residual_fuel_kg,residual_o2_kg,residual_n2_kg,residual_co2_kg,residual_h2o_kg,residual_co_kg,residual_h2_kg,numerical_revision,net_fresh_exhaust_kg,trapping_per_transfer_delivery,fresh_accounting_residual_kg,reed_viscous_loss_j,reed_impact_loss_j,reed_projection_correction_j,reed_projection_signed_j,reed_seat_impulse_ns,reed_stop_impulse_ns,support_reaction_impulse_ns,completed_cycles,final_periodic_residual,previous_periodic_residual,dominant_component,accepted_steps_diagnostic,rejected_steps_diagnostic,radiated_acoustic_energy_j,acoustic_energy_quadrature_correction_j,cd_exposure_json";
        bool oxidation = sweep.Configuration.Combustion.PartialOxidation is not null;
        if (oxidation) header += ",soc_residual_mass_fraction,seed_chemical_release_j,frozen_chemical_release_j";
        const string energyColumns = "fuel_admitted_kg,fuel_intake_returned_kg,fresh_fuel_exhausted_kg,fresh_fuel_exhaust_returned_kg,fuel_at_ignition_kg,oxygen_at_ignition_kg,chemical_at_ignition_j,admitted_fuel_energy_j,fresh_fuel_net_exhaust_energy_j,cycle_seed_release_j,cycle_frozen_release_j,chemical_inventory_change_j,intake_chemical_net_j,tail_chemical_net_j,exhaust_port_sensible_net_j,intake_sensible_net_j,tail_sensible_net_j,sensible_inventory_change_j,sensible_closure_j,mechanical_constant_j,mechanical_pressure_j,mechanical_linear_j,mechanical_quadratic_j,duct_wall_heat_into_system_j,trapped_fuel_kg,trapped_fresh_fuel_kg,trapped_o2_kg";
        bool exportEnergy = sweep.Runs.Any(run => run.Point?.CycleEnergy is not null);
        if (exportEnergy) header += "," + energyColumns;
        header += ",te_gross_transfer,te_net_supply,te_including_exhaust_return,te_metered,fresh_metered_net_kg,fresh_reed_net_kg,dr_metered_swept,dr_metered_blair,sr_fresh_transfer_at_inlet,sr_transfer_at_cylinder,ce_blair,swept_reference_kg,blair_reference_kg,exhaust_donor_temperature_mass_weighted_k,ca10_deg_atdc,ca50_deg_atdc,ca90_deg_atdc";
        header += ",te_gross_transfer_denominator_kg,te_net_supply_denominator_kg,te_including_exhaust_return_denominator_kg,te_metered_denominator_kg,cd_domain_json,combustion_correlation_json";
        bool exportTurbo = sweep.Configuration.Turbocharging is not null;
        if (exportTurbo) header += ",turbo_cycle_mean_json";
        csv.WriteLine(header);
        foreach (var run in sweep.Runs)
        {
            var d = run.Convergence;
            string snapshot = FormattableString.Invariant($"{d?.Cycles},{d?.Residual:R},{d?.PreviousResidual:R},{Quote(d?.Dominant ?? "")},{d?.AcceptedSteps},{d?.RejectedSteps}");
            if (run.Point is not { } p)
            {
                var columns = header.Split(',');
                var values = Enumerable.Repeat("", columns.Length).ToArray();
                void Set(string name, string value) => values[Array.IndexOf(columns, name)] = value;
                Set("model", sweep.ModelId); Set("rpm", run.Rpm.ToString(CultureInfo.InvariantCulture));
                Set("status", run.Status.ToString()); Set("diagnostic", Quote(run.Failure ?? ""));
                Set("numerical_revision", Quote(sweep.NumericalRevision ?? "stage6"));
                if (d is not null)
                {
                    Set("completed_cycles", d.Cycles.ToString(CultureInfo.InvariantCulture));
                    Set("final_periodic_residual", d.Residual.ToString("R", CultureInfo.InvariantCulture));
                    Set("previous_periodic_residual", d.PreviousResidual?.ToString("R", CultureInfo.InvariantCulture) ?? "");
                    Set("dominant_component", Quote(d.Dominant ?? ""));
                    Set("accepted_steps_diagnostic", d.AcceptedSteps.ToString(CultureInfo.InvariantCulture));
                    Set("rejected_steps_diagnostic", d.RejectedSteps.ToString(CultureInfo.InvariantCulture));
                }
                csv.WriteLine(string.Join(',', values));
                continue;
            }
            var residual = p.ResidualCompositionKg;
            csv.Write(FormattableString.Invariant($"{sweep.ModelId},{p.Rpm},periodic,,{p.IndicatedPowerW:R},{p.ShaftPowerW:R},{p.ShaftTorqueNm:R},{p.ImepPa:R},{p.BmepPa:R},{p.BsfcGPerKwh:R},{p.DeliveryRatio:R},{p.TrappingEfficiency:R},{p.ScavengingEfficiency:R},{p.ChargingEfficiency:R},{p.FreshDeliveredKg:R},{p.FreshTransferReturnKg:R},{p.FreshTrappedKg:R},{p.FreshExhaustOutKg:R},{p.FreshExhaustReturnKg:R},{p.ResidualMassKg:R},{p.PeakPressurePa:R},{p.PeakTemperatureK:R},{p.Cycles},{p.Steps},{p.PeriodicError:R},{p.Balance.MassKg:R},{p.Balance.EnergyJ:R},{p.Balance.FreshMarkerKg:R},{p.TotalAcceptedSteps},{p.TotalRejectedSteps},{p.FuelMassKg:R},{p.FuelBurnedKg:R},{p.CylinderWorkJ:R},{p.CrankcaseWorkJ:R},{p.WallHeatJ:R},{residual.FuelKg:R},{residual.OxygenKg:R},{residual.NitrogenKg:R},{residual.CarbonDioxideKg:R},{residual.WaterKg:R},{residual.CarbonMonoxideKg:R},{residual.HydrogenKg:R},{Quote(sweep.NumericalRevision ?? "stage6")},{p.NetFreshExhaustKg:R},{p.TrappingPerTransferDelivery:R},{p.FreshAccountingResidualKg:R},{p.Balance.ReedViscousDissipationJ:R},{p.Balance.ReedImpactDissipationJ:R},{p.Balance.ReedEnergyProjectionJ:R},{p.Balance.ReedEnergyProjectionSignedJ:R},{p.Balance.ReedSeatImpulseNs:R},{p.Balance.ReedStopImpulseNs:R},{p.Balance.SupportReactionImpulseNs:R},{snapshot},{p.Balance.RadiatedAcousticEnergyJ:R},{p.Balance.AcousticEnergyQuadratureCorrectionJ:R},{Quote(JsonSerializer.Serialize(p.CdExposure, Json))}"));
            var chemistry = p.Oxidation;
            if (oxidation)
                csv.Write(FormattableString.Invariant(
                    $",{chemistry?.SocResidualMassFraction:R},{chemistry?.SeedChemicalReleaseJ:R},{chemistry?.FrozenChemicalReleaseJ:R}"));
            if (p.CycleEnergy is { } e)
            {
                var trapped = p.TrappedCompositionKg;
                csv.Write(FormattableString.Invariant(
                    $",{e.FuelAdmittedKg:R},{e.FuelIntakeReturnedKg:R},{e.FreshFuelExhaustedKg:R},{e.FreshFuelExhaustReturnedKg:R},{e.FuelAtIgnitionKg:R},{e.OxygenAtIgnitionKg:R},{e.ChemicalAtIgnitionJ:R},{e.AdmittedFuelEnergyJ:R},{e.FreshFuelNetExhaustEnergyJ:R},{e.SeedChemicalReleaseJ:R},{e.FrozenChemicalReleaseJ:R},{e.ChemicalPotentialChangeJ:R},{e.IntakeChemicalNetJ:R},{e.TailChemicalNetJ:R},{e.ExhaustPortSensibleNetJ:R},{e.IntakeSensibleNetJ:R},{e.TailSensibleNetJ:R},{e.SensibleInventoryChangeJ:R},{e.SensibleClosureJ:R},{e.MechanicalConstantJ:R},{e.MechanicalPressureJ:R},{e.MechanicalLinearJ:R},{e.MechanicalQuadraticJ:R},{p.Balance.DuctWallHeatJ:R},{trapped.FuelKg:R},{trapped.FuelKg - residual.FuelKg:R},{trapped.OxygenKg:R}"));
            }
            else if (exportEnergy) csv.Write(new string(',', 1 + energyColumns.Count(ch => ch == ',')));
            var charge = p.ChargeIndicators;
            csv.Write(FormattableString.Invariant($",{charge?.TeGrossTransfer:R},{charge?.TeNetSupply:R},{charge?.TeIncludingExhaustReturn:R},{charge?.TeMetered:R},{charge?.FreshMeteredNetKg:R},{charge?.FreshReedNetKg:R},{charge?.DrMeteredSwept:R},{charge?.DrMeteredBlair:R},{charge?.SrFreshTransferAtInlet:R},{charge?.TransferSrInstantaneous:R},{charge?.CeBlair:R},{charge?.SweptReferenceKg:R},{charge?.BlairReferenceKg:R},{charge?.MeanExhaustDonorTemperatureK:R}"));
            var phases = p.CombustionPhases;
            csv.Write(FormattableString.Invariant($",{phases?.Ca10DegAtdc:R},{phases?.Ca50DegAtdc:R},{phases?.Ca90DegAtdc:R}"));
            csv.Write(FormattableString.Invariant($",{charge?.TeGrossTransferDenominatorKg:R},{charge?.TeNetSupplyDenominatorKg:R},{charge?.TeIncludingExhaustReturnDenominatorKg:R},{charge?.TeMeteredDenominatorKg:R}"));
            csv.Write("," + Quote(JsonSerializer.Serialize(p.CdDomain, CompactJson)));
            csv.Write("," + Quote(JsonSerializer.Serialize(p.CombustionCorrelation, CompactJson)));
            if (exportTurbo) csv.Write("," + (p.Turbocharging is null ? "" : Quote(JsonSerializer.Serialize(p.Turbocharging, CompactJson))));
            csv.WriteLine();
        }
        CsvProvenance(csv, sweep.Provenance, "provenance");
        if (includeConfiguration)
            csv.WriteLine("# configuration_SI=" + JsonSerializer.Serialize(sweep.Configuration, IntegrityJson));
    }

    public static void ExportTrace(string path, TwoStrokePoint point, ResultProvenance? provenance = null)
    {
        using var csv = File.CreateText(path);
        bool zoned = point.Trace.Any(s => s.JetMassKg is not null);
        csv.Write("rpm,angle_from_tdc_deg,p_cylinder_pa,t_cylinder_k,p_crankcase_pa,t_crankcase_k,reed_kg_s,transfer_kg_s,exhaust_out_kg_s,v_cylinder_m3,v_crankcase_m3,fresh_cylinder_kg,total_cylinder_kg,reed_face_pressure_pa,exhaust_face_pressure_pa,reed_lift_m,reed_map_cd,reed_map_mass_residual_kg_s,reed_map_capacity_limited,reed_map_out_of_domain_samples,exhaust_map_cd,exhaust_map_mass_residual_kg_s,exhaust_map_capacity_limited,exhaust_map_out_of_domain_samples,reed_seat_impulse_ns,reed_stop_impulse_ns,support_reaction_force_n,radiated_acoustic_power_w,acoustic_power_out_w,cd_face_diagnostics_json");
        bool access = point.Trace.Any(s => s.JetFreshExhaustKgPerS is not null);
        bool blair = point.Trace.Any(s => s.BlairScavengeRatio.HasValue);
        if (zoned) csv.Write(",jet_mass_kg,jet_temperature_k");
        bool ledger = point.Trace.Any(s => s.FreshIntakeKgPerS.HasValue);
        if (access) csv.Write(",jet_fresh_exhaust_kg_s");
        if (ledger) csv.Write(",fresh_intake_kg_s");
        bool waves = point.Trace.Any(s => s.ExhaustCellTemperatureK.HasValue);
        if (waves) csv.Write(",fresh_exhaust_out_kg_s,exhaust_first_cell_t_k,exhaust_first_cell_sound_speed_m_s");
        if (blair) csv.Write(",blair_sr,blair_displacement_mass_kg,blair_bypass_kg_s");
        bool jets = point.Trace.Any(s => s.TransferJets is not null);
        if (jets) csv.Write(",transfer_jets_json");
        csv.WriteLine();
        foreach (var s in point.Trace)
        {
            string mapCd = s.ExhaustMapCd?.ToString("R", CultureInfo.InvariantCulture) ?? "";
            string residual = s.ExhaustMapMassResidualKgPerS?.ToString("R", CultureInfo.InvariantCulture) ?? "";
            string reedMapCd = s.ReedMapCd?.ToString("R", CultureInfo.InvariantCulture) ?? "";
            string reedResidual = s.ReedMapMassResidualKgPerS?.ToString("R", CultureInfo.InvariantCulture) ?? "";
            csv.Write(FormattableString.Invariant($"{point.Rpm},{s.AngleDeg:R},{s.CylinderPressurePa:R},{s.CylinderTemperatureK:R},{s.CrankcasePressurePa:R},{s.CrankcaseTemperatureK:R},{s.ReedKgPerS:R},{s.TransferKgPerS:R},{s.ExhaustOutKgPerS:R},{s.CylinderVolumeM3:R},{s.CrankcaseVolumeM3:R},{s.FreshCylinderKg:R},{s.CylinderMassKg:R},{s.IntakeValvePressurePa:R},{s.ExhaustPortPressurePa:R},{s.ReedLiftM:R},{reedMapCd},{reedResidual},{s.ReedMapCapacityLimited},{s.ReedMapOutOfDomainSamples},{mapCd},{residual},{s.ExhaustMapCapacityLimited},{s.ExhaustMapOutOfDomainSamples},{s.ReedSeatImpulseNs:R},{s.ReedStopImpulseNs:R},{s.SupportReactionForceN:R},{s.RadiatedAcousticPowerW:R},{s.AcousticPowerOutW:R},{Quote(s.CdFacesJson ?? "[]")}"));
            if (zoned) csv.Write(FormattableString.Invariant($",{s.JetMassKg:R},{s.JetTemperatureK:R}"));
            if (access) csv.Write(FormattableString.Invariant($",{s.JetFreshExhaustKgPerS:R}"));
            if (ledger) csv.Write(FormattableString.Invariant($",{s.FreshIntakeKgPerS:R}"));
            if (waves) csv.Write(FormattableString.Invariant(
                $",{s.FreshExhaustOutKgPerS:R},{s.ExhaustCellTemperatureK:R},{s.ExhaustCellSoundSpeedMPerS:R}"));
            if (blair) csv.Write(FormattableString.Invariant(
                $",{s.BlairScavengeRatio:R},{s.BlairDisplacementMassKg:R},{s.BlairBypassKgPerS:R}"));
            if (jets) csv.Write("," + Quote(JsonSerializer.Serialize(s.TransferJets, new JsonSerializerOptions(Json) { WriteIndented = false })));
            csv.WriteLine();
        }
        CsvProvenance(csv, provenance, "provenance");
        if (point.EntrainmentTrace is { } entrainment)
        {
            var rows = new List<string> { "angle_deg,pressure_Pa,T_unburned_K,T_entrained_K,V_unburned_m3,V_entrained_m3,Me_kg,Mb_kg,burn_rate_kg_s,flame_area_m2,flame_radius_m,touches_head,touches_piston,touches_liner,work_J,wall_heat_J,fuel_consumed_kg,available_mass_kg,pending_mass_kg,available_fuel_kg,remaining_oxygen_kg,rho_unburned_kg_m3,laminar_speed_m_s,turbulence_intensity_m_s,effective_flame_speed_m_s,integral_scale_m,burnup_time_s,entrainment_rate_kg_s,fuel_consumption_rate_kg_s,chemical_heat_release_W,correlation_domain" };
            rows.AddRange(entrainment.Select(s => FormattableString.Invariant(
                $"{s.AngleDeg:R},{s.PressurePa:R},{s.UnburnedTemperatureK:R},{s.BurnedTemperatureK:R},{s.UnburnedVolumeM3:R},{s.EntrainedZoneVolumeM3:R},{s.EntrainedMassKg:R},{s.BurnedMassKg:R},{s.BurnRateKgPerS:R},{s.FlameAreaM2:R},{s.FlameRadiusM:R},{s.TouchesHead},{s.TouchesPiston},{s.TouchesLiner},{s.PistonWorkJ:R},{s.WallHeatJ:R},{s.FuelConsumedKg:R},{s.AvailableMassKg:R},{s.PendingMassKg:R},{s.AvailableFuelKg:R},{s.RemainingOxygenKg:R},{s.UnburnedDensityKgPerM3:R},{s.LaminarSpeedMPerS:R},{s.TurbulenceIntensityMPerS:R},{s.EffectiveFlameSpeedMPerS:R},{s.IntegralScaleM:R},{s.BurnUpTimeS:R},{s.EntrainmentRateKgPerS:R},{s.FuelConsumptionRateKgPerS:R},{s.ChemicalHeatReleaseW:R},{s.CorrelationDomain}")));
            File.WriteAllLines(path + ".entrainment.csv", rows);
        }
    }

    public static void ExportExhaustPressure(string path, TwoStrokeSweep sweep)
    {
        using var csv = File.CreateText(path);
        csv.WriteLine("rpm,angle_from_tdc_deg,distance_from_exhaust_port_m,pressure_pa");
        foreach (var run in sweep.Runs)
        {
            if (run.Point?.DuctPressure is not { } frames) continue;
            foreach (var frame in frames)
                for (int cell = 0; cell < frame.ExhaustPa.Length; cell++)
                    csv.WriteLine(FormattableString.Invariant(
                        $"{run.Rpm},{frame.AngleDeg:R},{(cell + .5) * frame.ExhaustStepM:R},{frame.ExhaustPa[cell]:R}"));
        }
        CsvProvenance(csv, sweep.Provenance, "provenance");
    }

    private static void CsvProvenance(TextWriter writer, ResultProvenance? provenance, string label)
    {
        if (provenance is not null) writer.WriteLine($"# {label}=" + JsonSerializer.Serialize(provenance, IntegrityJson));
    }

    public static void ExportComparison(string path, TwoStrokeSweep a, TwoStrokeSweep b)
    {
        RequireCurrent(a, "comparaciÃ³n A/B");
        RequireCurrent(b, "comparaciÃ³n A/B");
        if (!CanCompare(a, b)) throw new InvalidDataException("A y B usan revisiones de operador diferentes.");
        using var csv = File.CreateText(path);
        csv.WriteLine("rpm,a_shaft_w,b_shaft_w,delta_w,a_shaft_nm,b_shaft_nm,delta_nm,a_fresh_trapped_kg,b_fresh_trapped_kg,a_numerical_revision,b_numerical_revision");
        foreach (var (left, right) in a.Runs.Join(b.Runs, x => x.Rpm, x => x.Rpm, (a, b) => (a.Point, b.Point)))
        {
            if (left is null || right is null) continue;
            csv.WriteLine(FormattableString.Invariant($"{left.Rpm},{left.ShaftPowerW:R},{right.ShaftPowerW:R},{right.ShaftPowerW - left.ShaftPowerW:R},{left.ShaftTorqueNm:R},{right.ShaftTorqueNm:R},{right.ShaftTorqueNm - left.ShaftTorqueNm:R},{left.FreshTrappedKg:R},{right.FreshTrappedKg:R},{Quote(a.NumericalRevision ?? "stage6")},{Quote(b.NumericalRevision ?? "stage6")}"));
        }
        CsvProvenance(csv, a.Provenance, "A_provenance");
        CsvProvenance(csv, b.Provenance, "B_provenance");
    }
    public static void ExportComparisonResolution(string path, TwoStrokeComparisonEvidence evidence)
    {
        using var csv = File.CreateText(path);
        csv.WriteLine("model,rpm,scale,shaft_a_nm,shaft_b_nm,delta_nm,observed_band_nm,verdict,numerical_revision,diagnostic");
        foreach (var level in evidence.Check.Levels)
            csv.WriteLine(FormattableString.Invariant($"{TwoStrokeConfiguration.ModelId},{evidence.Rpm},{level.Scale},{level.ReferenceScore:R},{level.CandidateScore:R},{level.Advantage:R},{evidence.Check.ObservedBand:R},{evidence.Check.Verdict},{Quote(evidence.Check.NumericalRevision ?? "stage6")},{Quote(level.Error ?? "")}"));
    }
}
