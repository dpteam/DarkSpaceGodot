using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты иерархических возмущений: вклад соседних планет, приливное поле станции,
/// детерминизм, отсутствие возмущений у одиночной планеты и физические границы.
/// </summary>
public sealed class HierarchicalPerturbationTests
{
    [Fact]
    public void SinglePlanet_HasNoHeliocentricPerturbation()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 1, seed: 0x51A7UL);
        var perturbations = new HierarchicalPerturbationModel(model);

        Assert.Equal(Vector3D.Zero, perturbations.HeliocentricPerturbation(0, 0.0));
        Assert.Equal(0.0, perturbations.RelativeStrength(0, 0.0));
        Assert.Equal(-1, perturbations.DominantPerturber(0, 0.0, out double magnitude));
        Assert.Equal(0.0, magnitude);
    }

    [Fact]
    public void MultiPlanetPerturbations_AreDeterministicFiniteAndSmall()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 10, seed: 0x0B17A1UL);
        var perturbations = new HierarchicalPerturbationModel(model);

        for (int i = 0; i < model.BodyCount; i++)
        {
            Vector3D first = perturbations.HeliocentricPerturbation(i, 123.456);
            Vector3D second = perturbations.HeliocentricPerturbation(i, 123.456);
            Assert.Equal(first, second);
            Assert.True(double.IsFinite(first.X) && double.IsFinite(first.Y) && double.IsFinite(first.Z));

            double relative = perturbations.RelativeStrength(i, 123.456);
            Assert.True(double.IsFinite(relative));
            // В плотной системе в момент соединения сосед может давать заметную долю поля звезды;
            // это мгновенная добавка к аналитической орбите, а не замена базовой модели.
            Assert.InRange(relative, 0.0, 1.0);

            int dominant = perturbations.DominantPerturber(i, 123.456, out double contribution);
            Assert.NotEqual(i, dominant);
            Assert.True(contribution > 0.0);
        }

        Vector3D[] all = perturbations.PerturbationsAt(123.456);
        Assert.Equal(model.BodyCount, all.Length);
        Assert.All(all, vector => Assert.True(double.IsFinite(vector.Length)));
    }

    [Fact]
    public void Perturbation_IsSmallerThanStellarGravity_ForAtLeastOneBody()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 8, seed: 0x0B17A1UL);
        var perturbations = new HierarchicalPerturbationModel(model);

        double minimum = double.PositiveInfinity;
        int body = -1;
        for (int i = 0; i < model.BodyCount; i++)
        {
            double relative = perturbations.RelativeStrength(i, 10.0);
            Assert.True(relative < 1.0);
            if (relative < minimum)
            {
                minimum = relative;
                body = i;
            }
        }

        Assert.InRange(body, 0, model.BodyCount - 1);
        Assert.True(minimum < 5e-2, $"Минимальное возмущение {minimum:E2} должно быть меньше нескольких процентов гравитации звезды.");
    }

    [Fact]
    public void StationTidalPerturbation_IsFiniteAndDeterministic()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 6, hasStation: true, seed: 0x51A7UL);
        Assert.True(model.HasStation);
        var perturbations = new HierarchicalPerturbationModel(model);

        Vector3D first = perturbations.StationTidalPerturbation(77.7);
        Vector3D second = perturbations.StationTidalPerturbation(77.7);
        Assert.Equal(first, second);
        Assert.True(double.IsFinite(first.Length));

        Vector3D station = model.StationPosition(77.7);
        double stellar = model.Mu / (station.Length * station.Length);
        Assert.True(stellar > 0.0);
        Assert.True(first.Length < stellar * 1e-2, "Приливное поле станции должно быть мало по сравнению с полем звезды.");
    }

    [Fact]
    public void NoStation_StationTidalPerturbationIsZero()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 4, hasStation: false);
        var perturbations = new HierarchicalPerturbationModel(model);
        Assert.Equal(Vector3D.Zero, perturbations.StationTidalPerturbation(10.0));
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 4);
        var perturbations = new HierarchicalPerturbationModel(model);
        Assert.Throws<ArgumentNullException>(() => new HierarchicalPerturbationModel(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => perturbations.HeliocentricPerturbation(-1, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => perturbations.HeliocentricPerturbation(model.BodyCount, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => perturbations.HeliocentricPerturbation(0, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => perturbations.RelativeStrength(0, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => perturbations.StationTidalPerturbation(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => perturbations.PerturbationsAt(double.NaN));
    }
}