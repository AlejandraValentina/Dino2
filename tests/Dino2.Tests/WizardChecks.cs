using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;
using Dino2.Core.Wizard;

/// <summary>Comprobaciones del núcleo del asistente (WIZ-02, Core sin UI): pasos, validación progresiva,
/// procedencia medida/estimada y serialización para guardar/reanudar.</summary>
public static class WizardChecks
{
    private static void Assert(bool c, string m) { if (!c) throw new Exception(m); }
    private static void Near(double a, double e, double tol, string m) =>
        Assert(Math.Abs(a - e) <= tol, $"{m}: {a:R} != {e:R} (tol {tol:R})");

    private static void Throws<T>(Action operation, string m) where T : Exception
    {
        try { operation(); }
        catch (T) { return; }
        throw new Exception($"{m}: esperaba {typeof(T).Name}.");
    }

    /// <summary>Como <see cref="Throws{T}"/> pero exige además la subcadena de la regla de origen (dictamen WIZ-04: el tipo solo no basta).</summary>
    private static void ThrowsWithMessage<T>(Action operation, string expected, string m) where T : Exception
    {
        try { operation(); }
        catch (T ex)
        {
            Assert(ex.Message?.Contains(expected) == true,
                $"{m}: el mensaje esperaba «{expected}», fue «{ex.Message}».");
            return;
        }
        throw new Exception($"{m}: esperaba {typeof(T).Name}.");
    }

    public static void Register(Action<string, Action> check)
    {
        check("Wizard advanced: every declared field can be read for both engine types", () =>
        {
            foreach (var engine in Enum.GetValues<WizardEngineKind>())
            {
                var s = WizardSession.Start(engine);
                foreach (var f in WizardAdvanced.Fields(engine))
                {
                    Assert(WizardAdvanced.Display(s, f.Key).Length > 0, "Missing " + f.Key);
                    Assert(WizardAdvanced.TypeHint(f).Length > 0, "Missing schema " + f.Key);
                }
            }
        });
        check("Wizard advanced 2T: edits propagate and draft round-trips", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.TwoT);
            s = WizardAdvanced.Set(s, "freshExtractionRatio", "0.9");
            s = WizardAdvanced.Set(s, "combustion.productEquilibrium", "false");
            var restored = WizardSerialization.FromJson(WizardSerialization.ToJson(s));
            var config = WizardAdvanced.BuildTwo(restored);
            Near(config.FreshExtractionRatio, .9, 0, "Advanced 2T disappeared");
            Assert(!config.Combustion.ProductEquilibrium, "Combustion selection disappeared");
            Assert(TwoStrokeConfiguration.Example.Combustion.ProductEquilibrium, "Template mutated");
            Throws<ArgumentException>(() => WizardAdvanced.Set(s, "supercharging.notAField", "null"), "Unknown override accepted");
            Throws<JsonException>(() => WizardAdvanced.Set(s, "freshExtractionRatio", "\"abc\""), "Invalid type accepted");
        });
        check("Wizard advanced 2T: intake selection rejects incompatible combinations", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.TwoT);
            s = WizardAdvanced.Set(s, "pistonIntake", "{\"port\":{\"roofM\":0.048,\"heightM\":0.01,\"widthM\":0.028,\"throatM2\":0.00028,\"cd\":0.72},\"skirtLengthM\":0.03,\"reverseCd\":0.65}");
            Assert(WizardAdvanced.BuildTwo(s).PistonIntake is not null, "Piston intake not applied");
            s = WizardAdvanced.Set(s, "rotaryIntake", "{\"opensDeg\":0,\"closesDeg\":180,\"innerRadiusM\":0.01,\"outerRadiusM\":0.03,\"windowWidthDeg\":40,\"forwardCd\":0.7,\"reverseCd\":0.7}");
            Assert(!s.ValidationFor(WizardStep.Intake).IsValid, "Incompatible intake not flagged at step");
            Assert(!s.GoToReview().CanCreate, "Incompatible intake allowed creation");
        });
        check("Wizard advanced 4T: import/edit, invalid configurations block creation", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.FourT);
            var example = FourStrokeConfiguration.Example;
            var config = example with { Thermal = example.Thermal with { WallTemperatureK = 475 } };
            s = WizardAdvanced.ImportStep(s, WizardStep.Operating, config);
            s = WizardAdvanced.Set(s, "combustion.durationDeg", "50");
            var restored = WizardSerialization.FromJson(WizardSerialization.ToJson(s));
            Near(WizardAdvanced.BuildFour(restored).Thermal.WallTemperatureK, 475, 0, "Advanced 4T disappeared");
            Assert(WizardAdvanced.BuildFour(restored).Combustion.DurationDeg == 50, "Duration selection lost");
            var invalid = WizardAdvanced.Set(restored, "thermal", "{\"wallTemperatureK\":100,\"hohenbergMultiplier\":1}").GoToReview();
            Assert(!invalid.CanCreate, "Invalid advanced setting allowed creation");
            Assert(!invalid.ValidationFor(WizardStep.Operating).IsValid, "Invalid setting not assigned to step");
        });

        check("Wizard advanced 4T: MUSCL requires compatible thermochemistry and round-trips", () =>
        {
            var source = Dino2.Storage.FourStrokeFiles.Load(Path.Combine("examples", "4t-ducts-muscl-ab.json")).Current;
            var s = WizardSession.Start(WizardEngineKind.FourT)
                .SetField(WizardFields.AirFuelRatio, source.Combustion.AirFuelRatio)
                .SetField(WizardFields.LowerHeatingValue, source.Combustion.LowerHeatingValueJPerKg)
                .SetField(WizardFields.HeatReleaseEfficiency, source.Combustion.HeatReleaseEfficiency)
                .SetField(WizardFields.RpmStart, source.Speeds.Start)
                .SetField(WizardFields.RpmEnd, source.Speeds.End)
                .SetField(WizardFields.RpmStep, source.Speeds.Step);
            s = WizardAdvanced.ImportStep(s, WizardStep.Intake, source);
            Assert(!s.GoToReview().CanCreate, "Ducts without equilibrium allowed");
            s = WizardAdvanced.ImportStep(s, WizardStep.Combustion, source);
            s = WizardAdvanced.ImportStep(s, WizardStep.Operating, source);
            var restored = WizardSerialization.FromJson(WizardSerialization.ToJson(s));
            var built = WizardAdvanced.BuildFour(restored);
            Assert(built.Ducts?.Scheme == DuctScheme.Muscl && built.Thermochemistry?.UsesEquilibrium == true, "Coupled options lost");
            Assert(restored.GoToReview().CanCreate, "Valid coupled example blocked");
            built.Validate();
        });

        check("Wizard 4T: arranque Draft, defaults Core y procedencia estimada", () =>
        {
            var example = FourStrokeConfiguration.Example;
            var s = WizardSession.Start(WizardEngineKind.FourT, now: DateTimeOffset.UnixEpoch);
            Assert(s.Engine == WizardEngineKind.FourT && s.Status == WizardStatus.Draft && s.CurrentStep == WizardStep.Template,
                "Arranque 4T no es Draft/Template.");
            Assert(s.TemplateId is null && s.DraftStamp == DateTimeOffset.UnixEpoch, "Arranque perdió templateId/sello.");
            Near(s.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Value, example.Geometry.BoreM, 0, "Bore default ≠ Example 4T");
            Assert(s.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Unit == "m", "Unidad del bore no es m.");
            var prov = s.Provenance[WizardFields.Bore];
            Assert(prov.Origin == ProvenanceOrigin.Estimated && prov.Reference == WizardFields.CoreDefaultReference,
                "Default 4T no es Estimated con referencia de default Core.");
            for (int i = 0; i <= (int)WizardStep.Operating; i++)
                Assert(s.ValidationFor((WizardStep)i).IsValid, $"Paso {i} inválido con defaults 4T.");
        });

        check("Wizard 2T: navegación completa Template→Review→Created", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.TwoT);
            for (int i = 0; i <= (int)WizardStep.Operating; i++)
                Assert(s.ValidationFor((WizardStep)i).IsValid, $"Paso {i} inválido con defaults 2T.");
            Assert(!s.CanCreate, "CanCreate true fuera de Review.");
            var nav = s;
            for (int i = 0; i < 7; i++) nav = nav.Advance();
            Assert(nav.CurrentStep == WizardStep.Review && nav.Status == WizardStatus.Review, "7 avances no llegan a Review.");
            Assert(nav.Advance().CurrentStep == WizardStep.Review, "Advance en Review no es no-op.");
            Assert(nav.CanCreate, "CanCreate false en Review con todo válido.");
            var created = nav.Confirm();
            Assert(created.Status == WizardStatus.Created, "Confirm no dejó Created.");
            Assert(nav.Status == WizardStatus.Review, "Confirm mutó la sesión original (inmutabilidad).");
        });

        check("Wizard puerta blanda: error no bloquea avance pero sí la creación", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.FourT);
            var bad = s.SetField(WizardFields.Bore, .25);
            Assert(!bad.ValidationFor(WizardStep.Geometry).IsValid && bad.ValidationFor(WizardStep.Geometry).Errors.Count > 0,
                "Bore .25 no marcó Geometry inválida.");
            // Start vive en Template (paso 0); dos avances salen de Geometry (el paso con error) hacia Valvetrain.
            var advanced = bad.Advance().Advance();
            Assert(advanced.CurrentStep == WizardStep.Valvetrain && advanced.Status == WizardStatus.Editing,
                "La puerta blanda bloqueó el avance.");
            var review = advanced.GoToReview();
            Assert(!review.CanCreate, "CanCreate true con Geometry inválida.");
            Throws<InvalidOperationException>(() => review.Confirm(), "Confirm pasó con pasos inválidos.");
            var fixedSession = review.SetField(WizardFields.Bore, .08);
            Assert(fixedSession.ValidationFor(WizardStep.Geometry).IsValid, "Corregir el bore no revalidó Geometry.");
            var review2 = fixedSession.GoToReview();
            Assert(review2.CanCreate && review2.Confirm().Status == WizardStatus.Created, "Fix→Review→Created falló.");
        });

        check("Wizard Back conserva valores y errores; inmutabilidad", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.FourT);
            var bad = s.SetField(WizardFields.Bore, .25);
            // Template→Geometry→Valvetrain; Back desde Valvetrain vuelve a Geometry (el paso con el error).
            var forward = bad.Advance().Advance();
            var back = forward.Back();
            Assert(back.CurrentStep == WizardStep.Geometry, "Back no volvió a Geometry.");
            Near(back.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Value, .25, 0, "Back perdió el valor editado.");
            Assert(!back.ValidationFor(WizardStep.Geometry).IsValid, "Back perdió el error registrado.");
            Near(s.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Value, FourStrokeConfiguration.Example.Geometry.BoreM, 0,
                "SetField mutó la sesión original.");
            Assert(s.CurrentStep == WizardStep.Template, "Advance mutó la sesión original.");
        });

        check("Wizard procedencia: edición manual, template y medido con referencia", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.FourT);
            var manual = s.SetField(WizardFields.Bore, .09);
            Assert(manual.Provenance[WizardFields.Bore].Origin == ProvenanceOrigin.Estimated &&
                manual.Provenance[WizardFields.Bore].Reference == WizardFields.ManualEditReference,
                "Edición manual sin Estimated/referencia «edición manual».");
            Throws<ArgumentException>(() => s.SetField(WizardFields.Bore, .09, ProvenanceOrigin.Measured),
                "Medido sin referencia fue aceptado.");
            var measured = s.SetField(WizardFields.Bore, .09, ProvenanceOrigin.Measured, "dinómetro");
            Assert(measured.Provenance[WizardFields.Bore].Origin == ProvenanceOrigin.Measured &&
                measured.Provenance[WizardFields.Bore].Reference == "dinómetro", "Medido con referencia no registrado.");

            var templated = manual.ApplyTemplate("tpl-4t", new Dictionary<string, WizardField>
            {
                [WizardFields.Bore] = new WizardField(WizardFields.Bore, .075, "m"),
                [WizardFields.Stroke] = new WizardField(WizardFields.Stroke, .085, "m"),
                ["clave.agena"] = new WizardField("clave.agena", 1, "m"),
            });
            Near(templated.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Value, .09, 0, "Template sobrescribió edición manual.");
            Near(templated.FieldsFor(WizardStep.Geometry)[WizardFields.Stroke].Value, .085, 0, "Template no aplicó stroke.");
            Assert(templated.TemplateId == "tpl-4t", "TemplateId no registrado.");
            var strokeProv = templated.Provenance[WizardFields.Stroke];
            Assert(strokeProv.Origin == ProvenanceOrigin.Estimated && strokeProv.Reference == "tpl-4t",
                "Valor de template no es Estimated con referencia del template.");
            Assert(!templated.Provenance.ContainsKey("clave.agena"), "Clave ajena fue registrada.");
        });

        check("Wizard JSON: ida y vuelta preserva estado, campos y procedencia", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.FourT, templateId: "tpl", now: DateTimeOffset.UnixEpoch)
                .SetField(WizardFields.Bore, .09, ProvenanceOrigin.Measured, "dinómetro")
                .Advance();
            var json = WizardSerialization.ToJson(s);
            var restored = WizardSerialization.FromJson(json);
            Assert(restored.Engine == s.Engine && restored.Status == s.Status && restored.CurrentStep == s.CurrentStep &&
                restored.TemplateId == s.TemplateId && restored.DraftStamp == s.DraftStamp, "Round-trip perdió cabecera.");
            Near(restored.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Value, .09, 0, "Round-trip perdió el bore.");
            Assert(restored.Provenance[WizardFields.Bore].Origin == ProvenanceOrigin.Measured &&
                restored.Provenance[WizardFields.Bore].Reference == "dinómetro", "Round-trip perdió procedencia.");
            Assert(restored.ValidationFor(WizardStep.Geometry).IsValid == s.ValidationFor(WizardStep.Geometry).IsValid,
                "Round-trip perdió validación.");
            Assert(json.Contains("geometry.boreM"), "JSON sin claves canónicas.");
        });

        check("Wizard archivo atómico: escribir, sobrescribir, reanudar, confirmar y recuperar con error", () =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "Dino2-wizard-" + Guid.NewGuid().ToString("N"));
            try
            {
                var path = Path.Combine(dir, "sesion.json");
                var s = WizardSession.Start(WizardEngineKind.TwoT, now: DateTimeOffset.UnixEpoch);
                WizardSerialization.WriteAtomic(s, path);
                Assert(File.Exists(path), "WriteAtomic no creó el archivo.");
                var resumed = WizardSerialization.Load(path);
                Assert(resumed.Engine == WizardEngineKind.TwoT && resumed.Status == WizardStatus.Draft, "Load no reanudó el borrador.");
                WizardSerialization.WriteAtomic(resumed.GoToReview(), path);
                var again = WizardSerialization.Load(path);
                Assert(again.Status == WizardStatus.Review, "Sobrescritura atómica no preservó el estado.");
                Assert(again.CanCreate && again.Confirm().Status == WizardStatus.Created, "Reanudar→Confirm falló.");

                // Guardar en Editing con error, reanudar (conserva el error), corregir y confirmar.
                var path2 = Path.Combine(dir, "error.json");
                var bad = WizardSession.Start(WizardEngineKind.FourT, now: DateTimeOffset.UnixEpoch)
                    .Advance().SetField(WizardFields.Bore, .25);
                Assert(bad.Status == WizardStatus.Editing && !bad.ValidationFor(WizardStep.Geometry).IsValid,
                    "Se esperaba Editing con Geometry inválida.");
                WizardSerialization.WriteAtomic(bad, path2);
                var resumedBad = WizardSerialization.Load(path2);
                Assert(resumedBad.Status == WizardStatus.Editing && !resumedBad.ValidationFor(WizardStep.Geometry).IsValid,
                    "Reanudar perdió el estado de error.");
                var fixedBad = resumedBad.SetField(WizardFields.Bore, .08);
                Assert(fixedBad.ValidationFor(WizardStep.Geometry).IsValid, "Corregir el bore no revalidó Geometry.");
                WizardSerialization.WriteAtomic(fixedBad.GoToReview(), path2);
                var final = WizardSerialization.Load(path2);
                Assert(final.Status == WizardStatus.Review && final.CanCreate && final.Confirm().Status == WizardStatus.Created,
                    "Recuperar con error→Confirm falló.");

                // Guardar en Review con Operating inválida: reanudar conserva el bloqueo y permite corregir.
                var path3 = Path.Combine(dir, "operating.json");
                var badOperating = WizardSession.Start(WizardEngineKind.FourT, now: DateTimeOffset.UnixEpoch)
                    .SetField(WizardFields.RpmEnd, 12000).GoToReview();
                WizardSerialization.WriteAtomic(badOperating, path3);
                var resumedOperating = WizardSerialization.Load(path3);
                Assert(resumedOperating.Status == WizardStatus.Review && !resumedOperating.ValidationFor(WizardStep.Operating).IsValid,
                    "Reanudar perdió Review u el error de Operating.");
                Assert(!resumedOperating.CanCreate, "CanCreate true con Operating inválida reanudada.");
                Throws<InvalidOperationException>(() => resumedOperating.Confirm(), "Confirm creó con Operating inválida reanudada.");
                var fixedOperating = resumedOperating.SetField(WizardFields.RpmEnd,
                    WizardSession.Start(WizardEngineKind.FourT).FieldsFor(WizardStep.Operating)[WizardFields.RpmEnd].Value);
                WizardSerialization.WriteAtomic(fixedOperating.GoToReview(), path3);
                var finalOperating = WizardSerialization.Load(path3);
                Assert(finalOperating.Status == WizardStatus.Review && finalOperating.CanCreate && finalOperating.Confirm().Status == WizardStatus.Created,
                    "Reanudar→corregir→Confirm falló.");
                Assert(Directory.GetFiles(dir, "*.tmp-*").Length == 0, "Quedó archivo temporal.");
            }
            finally { Directory.Delete(dir, recursive: true); }
        });

        check("Wizard 4T: rangos cotejados contra el comportamiento real de Core", () =>
        {
            // Bore .25: wizard inválido y Core rechaza la misma geometría.
            var s = WizardSession.Start(WizardEngineKind.FourT).SetField(WizardFields.Bore, .25);
            Assert(!s.ValidationFor(WizardStep.Geometry).IsValid, "Wizard aceptó bore .25.");
            Throws<ArgumentException>(() => FourStrokeConfiguration.ValidateGeometry(
                new CylinderGeometry(.25, .08, .135, 10)), "Core aceptó bore .25.");
            // Válvula con diámetro > .7·bore: wizard y Core rechazan.
            var valve = WizardSession.Start(WizardEngineKind.FourT)
                .SetField(WizardFields.IntakeValveDiameter, .06);
            Assert(!valve.ValidationFor(WizardStep.Valvetrain).IsValid, "Wizard aceptó válvula .06 con bore .08.");
            Throws<ArgumentException>(() => (FourStrokeConfiguration.Example with
                { IntakeValve = FourStrokeConfiguration.Example.IntakeValve with { DiameterM = .06 } }).Validate(),
                "Core aceptó válvula .06 con bore .08.");
            // Régimen fuera de 500–10000: wizard y RpmRange rechazan.
            var speeds = WizardSession.Start(WizardEngineKind.FourT).SetField(WizardFields.RpmEnd, 12000);
            Assert(!speeds.ValidationFor(WizardStep.Operating).IsValid, "Wizard aceptó 12000 RPM.");
            Throws<ArgumentException>(() => new RpmRange(1000, 12000, 500).Validate(), "RpmRange aceptó 12000 RPM.");
            // Caso válido: wizard y Core coinciden en aceptar.
            var ok = WizardSession.Start(WizardEngineKind.FourT);
            Assert(ok.ValidationFor(WizardStep.Operating).IsValid, "Wizard rechazó (1000,6000,500).");
            new RpmRange(1000, 6000, 500).Validate();
        });

        check("Wizard 4T: validación progresiva del punto de operación (regla cruzada del Core)", () =>
        {
            // Positivo: los defaults 4T pasan Operating y coinciden con OperatingPointError del Core.
            var ok = WizardSession.Start(WizardEngineKind.FourT);
            Assert(ok.ValidationFor(WizardStep.Operating).IsValid, "Wizard rechazó Operating con defaults 4T.");
            var example = FourStrokeConfiguration.Example;
            foreach (int rpm in example.Speeds.Values())
                Assert(example.OperatingPointError(rpm) is null, $"Core marcó punto de operación inválido en {rpm} RPM con defaults.");

            // Negativo: BurnDuration .006 saca la combustión del intervalo con válvulas cerradas (Configuration.cs:202-210).
            // SetField solo revalida el paso dueño (Combustion); la regla cruzada se evalúa al refrescar Operating.
            // GoToReview revalida 0..Operating contra el mapa completo y la puerta dura CanCreate revalida fresco.
            var bad = ok.SetField(WizardFields.BurnDuration, .006);
            var refreshed = bad.RevalidateStep(WizardStep.Operating);
            Assert(!refreshed.ValidationFor(WizardStep.Operating).IsValid, "Wizard aceptó BurnDuration .006 que cruza la apertura de escape.");
            Assert(refreshed.ValidationFor(WizardStep.Operating).Errors.Any(e => e.Key == "speeds"),
                "El error del punto de operación no se agrupa en «speeds».");
            // Puerta dura: en Review con el punto de operación inválido, CanCreate debe bloquear la creación.
            var review = bad.GoToReview();
            Assert(!review.ValidationFor(WizardStep.Operating).IsValid, "GoToReview no dejó Operating inválida.");
            Assert(!review.CanCreate, "CanCreate true con punto de operación inválido (la puerta dura no lo detecta).");
            // Cotejo con Core: la misma configuración debe marcar 4500 RPM y seguir aceptando 4000 RPM.
            var badConfig = example with { Combustion = example.Combustion with { DurationS = .006 } };
            Assert(badConfig.OperatingPointError(4500) is not null, "Core no marcó 4500 RPM con BurnDuration .006.");
            Assert(badConfig.OperatingPointError(4000) is null, "Core marcó 4000 RPM que debería seguir válido.");

            // Límite: un rango 4T inválido (RpmEnd 12000) debe fallar por el rango del campo, no por la regla cruzada.
            var badRange = ok.SetField(WizardFields.RpmEnd, 12000);
            Assert(!badRange.ValidationFor(WizardStep.Operating).IsValid, "Wizard aceptó RpmEnd 12000.");
            Assert(badRange.ValidationFor(WizardStep.Operating).Errors.Any(e => e.Key == WizardFields.RpmEnd),
                "El error de RpmEnd 12000 no señala speeds.end.");
            Assert(badRange.ValidationFor(WizardStep.Operating).Errors.All(e => e.Key != "speeds"),
                "La regla cruzada del punto de operación se evaluó con un rango 4T inválido.");
        });

        check("Wizard 2T: rangos cotejados contra el comportamiento real de Core", () =>
        {
            // Bore .13 fuera de .02–.12: wizard y Core rechazan.
            var bore = WizardSession.Start(WizardEngineKind.TwoT).SetField(WizardFields.Bore, .13);
            Assert(!bore.ValidationFor(WizardStep.Geometry).IsValid, "Wizard aceptó bore .13 2T.");
            Throws<ArgumentException>(() => (TwoStrokeConfiguration.Example with
                { Geometry = TwoStrokeConfiguration.Example.Geometry with { BoreM = .13 } }).Validate(),
                "Core aceptó bore .13 2T.");
            // Techo de escape ≥ techo de transfer: wizard y Core rechazan (escape debe abrir antes).
            var roof = WizardSession.Start(WizardEngineKind.TwoT)
                .SetField(WizardFields.ExhaustPortRoof, .044)
                .SetField(WizardFields.ExhaustPortHeight, .004);
            Assert(!roof.ValidationFor(WizardStep.Valvetrain).IsValid, "Wizard aceptó techo de escape .044 ≥ transfer .043.");
            Assert(roof.ValidationFor(WizardStep.Valvetrain).Errors.Any(e => e.Key == WizardFields.ExhaustPortRoof),
                "El error de techo de escape no señala exhaust.roofM.");
            Throws<ArgumentException>(() => (TwoStrokeConfiguration.Example with
                { Exhaust = TwoStrokeConfiguration.Example.Exhaust with { RoofM = .044, HeightM = .004 } }).Validate(),
                "Core aceptó techo de escape .044 ≥ transfer .043.");
            // Cárter fuera de .7–5× cilindrada: wizard y Core rechazan.
            var crank = WizardSession.Start(WizardEngineKind.TwoT).SetField(WizardFields.CrankcaseMinimum, .00001);
            Assert(!crank.ValidationFor(WizardStep.Intake).IsValid, "Wizard aceptó cárter .00001 m³.");
            Throws<ArgumentException>(() => (TwoStrokeConfiguration.Example with { CrankcaseMinimumM3 = .00001 }).Validate(),
                "Core aceptó cárter .00001 m³.");
        });

        check("Wizard puerta dura: revalidación fresca detecta dependencia entre pasos", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.FourT);
            var review = s.GoToReview();
            Assert(review.CanCreate, "CanCreate false con defaults 4T válidos en Review.");
            // Bore .03 deja Geometry válida (.02–.2) pero invalida Valvetrain (diámetro .04 > .7·.03).
            var bad = review.SetField(WizardFields.Bore, .03);
            Assert(bad.ValidationFor(WizardStep.Geometry).IsValid, "Geometry debería seguir válida con bore .03.");
            Assert(!bad.CanCreate, "CanCreate true con Valvetrain desactualizada inválida (puerta dura no fresca).");
            Throws<InvalidOperationException>(() => bad.Confirm(), "Confirm pasó con puerta dura desactualizada.");
            var refreshed = bad.GoToReview();
            Assert(!refreshed.ValidationFor(WizardStep.Valvetrain).IsValid, "GoToReview no refrescó Valvetrain.");
            Assert(!refreshed.CanCreate, "CanCreate true tras refrescar con Valvetrain inválida.");
        });

        check("Wizard puerta dura: Operating inválido bloquea creación y Confirm (4T y 2T)", () =>
        {
            // Régimen fuera de 500–10000: Operating inválida; la puerta dura debe incluir el paso 6 (WIZ-01 §3.2).
            var fourDefaultEnd = WizardSession.Start(WizardEngineKind.FourT).FieldsFor(WizardStep.Operating)[WizardFields.RpmEnd].Value;
            var four = WizardSession.Start(WizardEngineKind.FourT, now: DateTimeOffset.UnixEpoch)
                .SetField(WizardFields.RpmEnd, 12000);
            Assert(!four.ValidationFor(WizardStep.Operating).IsValid, "Wizard aceptó 12000 RPM en Operating.");
            var review = four.GoToReview();
            Assert(!review.ValidationFor(WizardStep.Operating).IsValid, "GoToReview no dejó Operating inválida.");
            Assert(!review.CanCreate, "CanCreate true con Operating inválida (la puerta dura omite el paso 6).");
            Throws<InvalidOperationException>(() => review.Confirm(), "Confirm creó con Operating inválida.");
            var fixedSession = review.SetField(WizardFields.RpmEnd, fourDefaultEnd);
            Assert(fixedSession.ValidationFor(WizardStep.Operating).IsValid, "Corregir RpmEnd no revalidó Operating.");
            var review2 = fixedSession.GoToReview();
            Assert(review2.CanCreate && review2.Confirm().Status == WizardStatus.Created, "Fix→Review→Created falló.");
            Assert(review.Status == WizardStatus.Review, "Confirm/SetField mutó la sesión inválida original.");

            // 2T: Operating y CanCreate son compartidos; la misma secuencia debe bloquear y permitir la corrección.
            var twoDefaultEnd = WizardSession.Start(WizardEngineKind.TwoT).FieldsFor(WizardStep.Operating)[WizardFields.RpmEnd].Value;
            var two = WizardSession.Start(WizardEngineKind.TwoT, now: DateTimeOffset.UnixEpoch)
                .SetField(WizardFields.RpmEnd, 12000);
            var reviewTwo = two.GoToReview();
            Assert(!reviewTwo.ValidationFor(WizardStep.Operating).IsValid, "GoToReview 2T no dejó Operating inválida.");
            Assert(!reviewTwo.CanCreate, "CanCreate true con Operating inválida en 2T.");
            Throws<InvalidOperationException>(() => reviewTwo.Confirm(), "Confirm creó con Operating inválida en 2T.");
            var fixedTwoSession = reviewTwo.SetField(WizardFields.RpmEnd, twoDefaultEnd);
            var reviewTwoFixed = fixedTwoSession.GoToReview();
            Assert(reviewTwoFixed.CanCreate && reviewTwoFixed.Confirm().Status == WizardStatus.Created,
                "Fix→Review→Created falló en 2T.");
        });

        check("Wizard SetField: rechaza claves ajenas al motor y valores no finitos", () =>
        {
            var four = WizardSession.Start(WizardEngineKind.FourT);
            Throws<ArgumentException>(() => four.SetField(WizardFields.TransferRoof, .01), "4T aceptó clave 2T (transfer.roofM).");
            Throws<ArgumentException>(() => four.SetField(WizardFields.ReedThroat, .001), "4T aceptó clave 2T (reed.throatM2).");
            Throws<ArgumentException>(() => four.SetField(WizardFields.Bore, double.NaN), "4T aceptó NaN.");
            Throws<ArgumentException>(() => four.SetField(WizardFields.Bore, double.PositiveInfinity), "4T aceptó infinito.");
            var two = WizardSession.Start(WizardEngineKind.TwoT);
            Throws<ArgumentException>(() => two.SetField(WizardFields.IntakeValveDiameter, .04), "2T aceptó clave 4T (intakeValve.diameterM).");
            Throws<ArgumentException>(() => two.SetField(WizardFields.SparkAdvance, 20), "2T aceptó clave 4T (combustion.sparkAdvanceDeg).");
            Throws<ArgumentException>(() => two.SetField(WizardFields.Bore, double.NaN), "2T aceptó NaN.");
            // Claves compartidas entre ambos motores se aceptan.
            var shared = two.SetField(WizardFields.AirFuelRatio, 15);
            Near(shared.FieldsFor(WizardStep.Combustion)[WizardFields.AirFuelRatio].Value, 15, 0, "Clave compartida rechazada en 2T.");
            // Claves desconocidas siguen rechazadas.
            Throws<ArgumentException>(() => four.SetField("clave.inexistente", 1), "Clave desconocida fue aceptada.");
        });

        check("Wizard combustible/combustión: dominio fijo y opciones con causa (WIZ-04)", () =>
        {
            // 2T: dominio iso-octano fijo citado del ModelId y modelos alternativos bloqueados con causa.
            var two = WizardCombustionOptions.For(WizardEngineKind.TwoT);
            var domain = two.Single(o => o.Key == "fuel.domain");
            Assert(domain.State == WizardOption.FixedState && domain.Label.Contains("iso-octano"),
                "2T no declara el dominio fijo iso-octano con causa.");
            Assert(domain.Reason.Contains(TwoStrokeConfiguration.ModelId),
                "La causa del dominio 2T no cita el ModelId del Core.");
            var wiebe = two.Single(o => o.Key == "combustion.model.wiebe");
            Assert(wiebe.State == WizardOption.AvailableState && !wiebe.IsBlocked, "Wiebe 2T no está disponible.");
            var galindo = two.Single(o => o.Key == "combustion.model.galindo2011");
            Assert(galindo.State == WizardOption.AvailableState && galindo.Reason.Contains("1/2,06") &&
                WizardAdvanced.Fields(WizardEngineKind.TwoT).Any(f => f.Key == "combustion.correlation"),
                "Galindo 2011 se presenta como alternativa 2T seleccionable con dominio y referencia");
            var selected = WizardAdvanced.Set(WizardSession.Start(WizardEngineKind.TwoT),
                "combustion.correlation", "\"Galindo2011Global\"");
            Assert(WizardAdvanced.BuildTwo(selected).Combustion.Correlation == TwoStrokeCombustionCorrelation.Galindo2011Global,
                "El asistente aplica la correlación Galindo seleccionada al proyecto editable");
            foreach (string key in new[] { "combustion.model.turbulent", "combustion.model.knock",
                     "combustion.model.entrainment", "combustion.model.twoZone" })
            {
                var option = two.Single(o => o.Key == key);
                Assert(option.IsBlocked && option.Reason.Length > 0, $"La opción 2T {key} no está bloqueada con causa.");
            }
            // Coteja la exclusividad citada: entrainment y turbulenta no pueden declararse a la vez (2TC:704-705).
            // Caso positivo: cada modelo por separado pasa la validación individual (PistonIntake.cs:58-64, AdvancedPorts.cs:166-171).
            (TwoStrokeConfiguration.Example with { TurbulentCombustion = new(.001, .5) }).Validate();
            (TwoStrokeConfiguration.Example with { EntrainmentCombustion = new(2) }).Validate();
            // Caso negativo: juntos los rechaza la regla de exclusividad misma, no la validación individual; se exige el mensaje de la regla.
            ThrowsWithMessage<ArgumentException>(() => (TwoStrokeConfiguration.Example with
            {
                TurbulentCombustion = new(.001, .5),
                EntrainmentCombustion = new(2),
            }).Validate(), "excluyentes", "Core aceptó turbulenta + entrainment a la vez.");

            // 4T: dominio fijo con PCI editable y Wiebe disponible; sobrealimentación bloqueada con causa.
            var four = WizardCombustionOptions.For(WizardEngineKind.FourT);
            var fourDomain = four.Single(o => o.Key == "fuel.domain");
            Assert(fourDomain.State == WizardOption.FixedState && fourDomain.Label.Contains("iso-octano"),
                "4T no declara el dominio fijo iso-octano con causa.");
            Assert(fourDomain.Reason.Contains("ModelOptions.cs"),
                "La causa del dominio 4T no cita ModelOptions.cs (trazabilidad del dominio iso-octano, dictamen WIZ-04).");
            Assert(four.Single(o => o.Key == "combustion.model.wiebe").State == WizardOption.AvailableState,
                "Wiebe 4T no está disponible.");
            var boost = four.Single(o => o.Key == "combustion.supercharging");
            Assert(boost.IsBlocked && boost.Reason.Length > 0, "Sobrealimentación 4T no está bloqueada con causa.");
        });

        check("Wizard secciones heredadas: manifiesto declarado con causa citada (WIZ-04)", () =>
        {
            // 4T: las secciones que CreateFourStroke hereda de Example están declaradas con causa.
            var four = WizardInheritedDefaults.For(WizardEngineKind.FourT);
            foreach (string key in new[] { "thermal", "friction", "solver", "thermochemistry", "ducts", "supercharging" })
            {
                var section = four.SingleOrDefault(s => s.Key == key);
                Assert(section is not null, $"4T no declara la sección heredada {key}.");
                Assert(section!.Reason.Contains("Configuration.cs") && section.Value.Length > 0,
                    $"La sección {key} 4T no declara valor heredado con causa que cita Configuration.cs.");
            }
            // Coteja con Core: los valores declarados coinciden con Example (el manifiesto no inventa).
            var example = FourStrokeConfiguration.Example;
            Near(example.Thermal.WallTemperatureK, 450, 0, "Térmica 4T de Example ≠ 450 K declarada.");
            Near(example.Thermal.HohenbergMultiplier, 1, 0, "Hohenberg 4T de Example ≠ 1 declarado.");
            Near(example.Friction.ConstantPa, 50000, 0, "Fricción constante 4T de Example ≠ 50000 declarada.");
            Assert(example.Thermochemistry is null && example.Ducts is null && example.Supercharging is null,
                "Example 4T no deja termoquímica/conductos/sobrealimentación nulos como declara el manifiesto.");
            Assert(example.Solver.MaximumStepDeg == SolverSettings.Default.MaximumStepDeg,
                "Solver 4T de Example ≠ SolverSettings.Default declarado.");

            // 2T: las secciones que CreateTwoStroke hereda de Example están declaradas con causa.
            var two = WizardInheritedDefaults.For(WizardEngineKind.TwoT);
            foreach (string key in new[] { "intakeDuct", "expansion", "freshExtraction", "thermal", "friction",
                     "numerics", "chamberWalls", "cylinderHeatTransfer", "advancedOptions" })
            {
                var section = two.SingleOrDefault(s => s.Key == key);
                Assert(section is not null, $"2T no declara la sección heredada {key}.");
                Assert(section!.Reason.Contains("TwoStrokeConfiguration.cs") && section.Value.Length > 0,
                    $"La sección {key} 2T no declara valor heredado con causa que cita TwoStrokeConfiguration.cs.");
            }
            // Coteja con Core: los valores declarados coinciden con Example.
            var twoExample = TwoStrokeConfiguration.Example;
            Near(twoExample.Thermal.WallTemperatureK, 440, 0, "Térmica 2T de Example ≠ 440 K declarada.");
            Near(twoExample.FreshExtractionRatio, 1, 0, "Extracción fresca 2T de Example ≠ 1 declarada.");
            Assert(twoExample.ChamberWalls is null && twoExample.CylinderHeatTransfer is null,
                "Example 2T no deja paredes/calor nulos como declara el manifiesto.");
            Assert(twoExample.Numerics.Scheme == DuctScheme.Muscl && twoExample.Numerics.MaximumCycles == 160,
                "Numérica 2T de Example ≠ Muscl/160 ciclos declarados.");
            Assert(twoExample.AdvancedExhaust is null && twoExample.Powervalve is null && twoExample.BoostPorts is null
                && twoExample.TurbulentCombustion is null && twoExample.Knock is null,
                "Example 2T no deja opciones avanzadas nulas como declara el manifiesto.");

            // Determinismo: dos llamadas dan la misma cantidad y el mismo orden de claves.
            Assert(four.Select(s => s.Key).SequenceEqual(WizardInheritedDefaults.For(WizardEngineKind.FourT).Select(s => s.Key)),
                "El manifiesto 4T no es determinista.");
            Assert(two.Select(s => s.Key).SequenceEqual(WizardInheritedDefaults.For(WizardEngineKind.TwoT).Select(s => s.Key)),
                "El manifiesto 2T no es determinista.");

            // Caso negativo: cada manifiesto solo declara secciones de su motor (sin claves cruzadas).
            Assert(four.All(s => s.Key != "intakeDuct" && s.Key != "freshExtraction"),
                "El manifiesto 4T incluye claves propias de 2T.");
            Assert(two.All(s => s.Key != "thermochemistry" && s.Key != "ducts"),
                "El manifiesto 2T incluye claves propias de 4T.");
        });

        check("Wizard JSON: round-trip determinista y rechazo de datos corruptos", () =>
        {
            var s = WizardSession.Start(WizardEngineKind.FourT, templateId: "tpl", now: DateTimeOffset.UnixEpoch)
                .SetField(WizardFields.Bore, .09, ProvenanceOrigin.Measured, "dinómetro")
                .RevalidateAll();
            var json = WizardSerialization.ToJson(s);
            var restored = WizardSerialization.FromJson(json);
            Assert(WizardSerialization.ToJson(restored) == json, "ToJson∘FromJson∘ToJson no es punto fijo.");
            Assert(restored.Engine == s.Engine && restored.Status == s.Status && restored.CurrentStep == s.CurrentStep &&
                restored.TemplateId == s.TemplateId && restored.DraftStamp == s.DraftStamp, "Round-trip perdió cabecera.");
            Near(restored.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Value, .09, 0, "Round-trip perdió el bore.");
            Assert(restored.Provenance[WizardFields.Bore].Origin == ProvenanceOrigin.Measured &&
                restored.Provenance[WizardFields.Bore].Reference == "dinómetro", "Round-trip perdió procedencia.");
            Throws<InvalidDataException>(() => WizardSerialization.FromJson("{"), "'{' fue aceptado.");
            Throws<InvalidDataException>(() => WizardSerialization.FromJson("{}"), "'{}' fue aceptado.");
            // Falta el paso Operating.
            var doc = JsonNode.Parse(json)!.AsObject();
            Assert(doc["fields"] is not null, "No se encontró la propiedad fields en el JSON.");
            var fields = doc["fields"]!.AsObject();
            string? operatingKey = null;
            foreach (var (k, v) in fields)
                if (v!.AsObject().ContainsKey("speeds.start")) { operatingKey = k; break; }
            Assert(operatingKey is not null, "No se pudo ubicar el paso Operating en el JSON.");
            fields.Remove(operatingKey!);
            Throws<InvalidDataException>(() => WizardSerialization.FromJson(doc.ToJsonString()), "Falta el paso Operating fue aceptado.");
            // Medido sin referencia.
            var doc2 = JsonNode.Parse(json)!.AsObject();
            Assert(doc2["provenance"] is not null, "No se encontró la propiedad provenance en el JSON.");
            var boreProv = doc2["provenance"]!.AsObject()["geometry.boreM"]!.AsObject();
            boreProv["reference"] = JsonValue.Create("");
            Throws<InvalidDataException>(() => WizardSerialization.FromJson(doc2.ToJsonString()), "Medido sin referencia fue aceptado.");
        });
    }
}
