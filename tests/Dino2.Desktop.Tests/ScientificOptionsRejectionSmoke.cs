using System.Text.Json;
using Dino2.Desktop;

namespace Dino2.Desktop.Tests;

/// <summary>
/// Fija el rechazo de miembros no mapeados (p. ej. BurnLaw.EntrainmentTwoZone) por el editor de
/// opciones físicas de Desktop vía UnmappedMemberHandling.Disallow (ScientificOptionsWindow.cs:94).
/// Garantiza que «entrainment no activable desde Desktop» (docs/manual-desktop.md:17,
/// evidence/dino2-1.7-entrainment/DESKTOP.md:3, MATRIZ-LIMITACIONES.csv:14 E13) no derive
/// silencosamente si en el futuro se expone BurnLaw en el editor sin actualizar la documentación.
/// Solo prueba la frontera de serialización del editor; no valida la física de entrainment.
/// </summary>
internal static class ScientificOptionsRejectionSmoke
{
    /// <summary>Miembro no mapeado que debe rechazarse en ambas variantes (2T y 4T).</summary>
    private const string UnmappedMember = "\"burnLaw\":\"EntrainmentTwoZone\"";

    internal static void Run()
    {
        // Baselines válidos con todos los parámetros de constructor presentes
        // (RespectRequiredConstructorParameters = true, ScientificOptionsWindow.cs:93):
        // 2T: los 8 de ScientificOptionsWindow.cs:13-15; 4T: los 3 de :63-64.
        ExpectRejection<TwoStrokeScientificOptions>(
            """{"rotaryIntake":null,"exhaustRestriction":null,"intakeRadialMouth":null,"exhaustRadialMouth":null,"chamberWalls":null,"partialOxidation":null,"intakeSections":null,"researchHighSpeed":false}""",
            "2T");
        ExpectRejection<FourStrokeScientificOptions>(
            """{"partialOxidation":null,"intakeSections":null,"exhaustSections":null}""",
            "4T");
        var galindo = ScientificOptionsWindow.Read<TwoStrokeScientificOptions>(
            """{"rotaryIntake":null,"exhaustRestriction":null,"intakeRadialMouth":null,"exhaustRadialMouth":null,"chamberWalls":null,"partialOxidation":null,"intakeSections":null,"researchHighSpeed":false,"combustionCorrelation":"Galindo2011Global"}""");
        var applied = galindo.Apply(Dino2.Core.TwoStroke.TwoStrokeConfiguration.Example);
        Check(applied.Combustion.Correlation == Dino2.Core.TwoStroke.TwoStrokeCombustionCorrelation.Galindo2011Global,
            "Galindo 2011 model selection deserializes and applies through Desktop scientific options");
        applied.Validate();
    }

    /// <summary>
    /// Control positivo: el baseline deserializa sin lanzar y no devuelve null.
    /// Caso negativo: el mismo baseline más el miembro no mapeado lanza JsonException
    /// (UnmappedMemberHandling.Disallow), con el nombre del miembro en el mensaje.
    /// </summary>
    private static void ExpectRejection<T>(string baseline, string label) where T : class
    {
        var positive = ScientificOptionsWindow.Read<T>(baseline);
        Check(positive is not null, $"control positivo {label}: el baseline válido deserializa sin error");

        string negative = baseline[..^1] + "," + UnmappedMember + "}";
        try
        {
            ScientificOptionsWindow.Read<T>(negative);
            Check(false, $"negative {label}: se esperaba JsonException por miembro no mapeado, pero deserializó");
        }
        catch (JsonException ex)
        {
            Check(ex.Message.Contains("burnLaw"),
                $"negative {label}: JsonException por Disallow menciona el miembro no mapeado (mensaje real: {ex.Message})");
        }
    }

    private static void Check(bool pass, string label)
    {
        if (!pass) throw new Exception(label);
        Console.WriteLine("PASS options-reject " + label);
    }
}
