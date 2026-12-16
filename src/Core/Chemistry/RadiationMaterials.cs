using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chemistry;

/// <summary>Параметры наведённой активности материала при нейтронном облучении.</summary>
/// <param name="MaterialId">Идентификатор материала.</param>
/// <param name="IsotopeId">Радионуклид, определяющий наведённую активность.</param>
/// <param name="RadiationKind">Вид излучения наведённой активности.</param>
/// <param name="SaturationActivityBqPerKg">Активность насыщения, Бк/кг.</param>
/// <param name="SaturationFluencePerCm2">Характерная флюенс-насыщение, нейтрон/см².</param>
public sealed record MaterialActivationSpec(
    string MaterialId,
    string IsotopeId,
    RadiationKind RadiationKind,
    double SaturationActivityBqPerKg,
    double SaturationFluencePerCm2);

/// <summary>Каталог материалов, активируемых нейтронным облучением.</summary>
public static class ActivationModel
{
    private static readonly Dictionary<string, MaterialActivationSpec> Specs = MaterialRadiationEffects.BuildSpecs();

    /// <summary>Все описания активации в детерминированном порядке регистрации.</summary>
    public static IReadOnlyList<MaterialActivationSpec> All
    {
        get
        {
            var list = new List<MaterialActivationSpec>(Specs.Values);
            list.Sort((a, b) => string.CompareOrdinal(a.MaterialId, b.MaterialId));
            return list;
        }
    }

    /// <summary>Пытается получить описание активации материала (без учёта регистра).</summary>
    /// <param name="materialId">Идентификатор материала.</param>
    /// <param name="spec">Описание или <see langword="null"/>.</param>
    public static bool TryGetSpec(string? materialId, out MaterialActivationSpec? spec)
    {
        spec = null;
        if (string.IsNullOrWhiteSpace(materialId))
        {
            return false;
        }

        if (Specs.TryGetValue(materialId.Trim(), out MaterialActivationSpec? found))
        {
            spec = found;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Вычисляет наведённую активность материала после флюенса нейтронов:
    /// <c>A₀ = A_нас·(1 − exp(−Φ/Φ_нас))</c>, Бк/кг.
    /// </summary>
    /// <param name="materialId">Идентификатор материала.</param>
    /// <param name="neutronFluencePerCm2">Флюенс нейтронов, нейтрон/см².</param>
    public static ActivatedMaterial Activate(string? materialId, double neutronFluencePerCm2)
    {
        string id = materialId?.Trim() ?? string.Empty;
        double fluence = double.IsFinite(neutronFluencePerCm2) && neutronFluencePerCm2 > 0.0
            ? neutronFluencePerCm2
            : 0.0;
        if (fluence <= 0.0 || !TryGetSpec(id, out MaterialActivationSpec? spec) || spec is null)
        {
            return new ActivatedMaterial(id, string.Empty, RadiationKind.None, false, fluence, 0.0, 0.0, double.PositiveInfinity);
        }

        RadionuclideData isotope = RadionuclideCatalog.Resolve(spec.IsotopeId);
        double safeSaturation = double.IsFinite(spec.SaturationFluencePerCm2) && spec.SaturationFluencePerCm2 > 0.0
            ? spec.SaturationFluencePerCm2
            : 1.0e16;
        double ratio = Math.Min(fluence / safeSaturation, 700.0);
        double factor = 1.0 - Math.Exp(-ratio);
        double activity = spec.SaturationActivityBqPerKg * factor;
        if (!double.IsFinite(activity) || activity <= 0.0)
        {
            activity = 0.0;
        }

        return new ActivatedMaterial(
            id,
            isotope.IsotopeId,
            spec.RadiationKind,
            activity > 0.0,
            fluence,
            activity,
            spec.SaturationActivityBqPerKg,
            isotope.HalfLifeSeconds);
    }
}

/// <summary>Результат нейтронной активации материала.</summary>
/// <param name="MaterialId">Идентификатор материала.</param>
/// <param name="IsotopeId">Наведённый радионуклид или пустая строка.</param>
/// <param name="Kind">Вид наведённого излучения.</param>
/// <param name="IsActivated">Есть ли наведённая активность.</param>
/// <param name="NeutronFluencePerCm2">Флюенс нейтронов, нейтрон/см².</param>
/// <param name="InitialActivityBqPerKg">Начальная наведённая активность, Бк/кг.</param>
/// <param name="SaturationActivityBqPerKg">Активность насыщения, Бк/кг.</param>
/// <param name="HalfLifeSeconds">Период полураспада наведённого изотопа, с.</param>
public sealed record ActivatedMaterial(
    string MaterialId,
    string IsotopeId,
    RadiationKind Kind,
    bool IsActivated,
    double NeutronFluencePerCm2,
    double InitialActivityBqPerKg,
    double SaturationActivityBqPerKg,
    double HalfLifeSeconds)
{
    /// <summary>Активность материала через указанное время с учётом распада, Бк/кг.</summary>
    /// <param name="elapsedSeconds">Прошедшее время, с.</param>
    public double ActivityBqPerKgAfter(double elapsedSeconds)
        => IsActivated
            ? DecayModel.ActivityAfter(InitialActivityBqPerKg, HalfLifeSeconds, elapsedSeconds)
            : 0.0;
}

/// <summary>Результат радиационной деградации материала.</summary>
/// <param name="MaterialId">Идентификатор материала.</param>
/// <param name="AbsorbedDoseGy">Поглощённая доза, Гр.</param>
/// <param name="ToleranceGy">Табличный ресурс стойкости, Гр.</param>
/// <param name="Integrity01">Остаточная целостность 0..1.</param>
/// <param name="IsEmbrittled">Порог охрупчивания (≥ половины ресурса).</param>
public sealed record MaterialDegradation(
    string MaterialId,
    double AbsorbedDoseGy,
    double ToleranceGy,
    double Integrity01,
    bool IsEmbrittled);

/// <summary>Упрощённые эффекты радиации на материалы: наведённая активность и деградация.</summary>
public static class MaterialRadiationEffects
{
    /// <summary>Ресурс стойкости материала к поглощённой дозе, Гр.</summary>
    /// <param name="materialId">Идентификатор материала.</param>
    public static double DoseToleranceGy(string? materialId)
    {
        string id = (materialId ?? string.Empty).Trim().ToLowerInvariant();
        return id switch
        {
            "electronics" or "chip" or "circuit" or "microchip" => 1.0e3,
            "polymer" or "plastic" or "spacesuit" or "rubber" or "fabric" => 1.0e5,
            "water" or "food" or "medicine" or "organics" => 1.0e5,
            "concrete" or "regolith" or "stone" or "glass" or "ceramic" => 1.0e7,
            "steel" or "iron" or "metal" or "aluminum" or "titanium" or "copper" => 1.0e8,
            _ => 1.0e6,
        };
    }

    /// <summary>Оценивает потерю целостности материала от поглощённой дозы.</summary>
    /// <param name="materialId">Идентификатор материала.</param>
    /// <param name="absorbedDoseGy">Поглощённая доза, Гр.</param>
    public static MaterialDegradation Evaluate(string? materialId, double absorbedDoseGy)
    {
        string id = materialId?.Trim() ?? string.Empty;
        double dose = double.IsFinite(absorbedDoseGy) && absorbedDoseGy > 0.0 ? absorbedDoseGy : 0.0;
        double tolerance = DoseToleranceGy(id);
        double ratio = tolerance > 0.0 ? Math.Clamp(dose / tolerance, 0.0, 1.0) : 1.0;
        return new MaterialDegradation(id, dose, tolerance, 1.0 - ratio, dose >= tolerance * 0.5);
    }

    internal static Dictionary<string, MaterialActivationSpec> BuildSpecs()
    {
        var map = new Dictionary<string, MaterialActivationSpec>(StringComparer.OrdinalIgnoreCase);
        Add(map, "steel", "Co-60", RadiationKind.Gamma, 1.0e9, 1.0e16);
        Add(map, "iron", "Co-60", RadiationKind.Gamma, 1.0e9, 1.0e16);
        Add(map, "metal", "Co-60", RadiationKind.Gamma, 1.0e9, 1.0e16);
        Add(map, "aluminum", "Na-24", RadiationKind.Gamma, 1.0e8, 1.0e16);
        Add(map, "copper", "Cu-64", RadiationKind.Gamma, 1.0e10, 1.0e16);
        Add(map, "gold", "Au-198", RadiationKind.Gamma, 1.0e11, 1.0e16);
        Add(map, "silicon", "P-32", RadiationKind.Beta, 1.0e8, 1.0e16);
        Add(map, "glass", "P-32", RadiationKind.Beta, 1.0e8, 1.0e16);
        Add(map, "water", "H-3", RadiationKind.Beta, 1.0e5, 1.0e16);
        Add(map, "regolith", "Na-24", RadiationKind.Gamma, 1.0e7, 1.0e16);
        Add(map, "soil", "Na-24", RadiationKind.Gamma, 1.0e7, 1.0e16);
        Add(map, "basalt", "Na-24", RadiationKind.Gamma, 1.0e7, 1.0e16);
        Add(map, "granite", "Na-24", RadiationKind.Gamma, 1.0e7, 1.0e16);
        return map;
    }

    private static void Add(
        Dictionary<string, MaterialActivationSpec> map,
        string materialId,
        string isotopeId,
        RadiationKind kind,
        double saturationActivity,
        double saturationFluence)
    {
        map.Add(materialId, new MaterialActivationSpec(materialId, isotopeId, kind, saturationActivity, saturationFluence));
    }

}
