using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>
/// Детерминированный каталог научных лабораторий и мини-игр Phase 0.
/// </summary>
/// <remarks>
/// Каталог описывает активности как данные: сложность, фазы, допуск, длительность, награды,
/// провал и связь с теориями. Никакого UI и 3D-представления в Phase 0 нет.
/// </remarks>
public static class TheoryLabCatalog
{
    /// <summary>Идентификатор лаборатории «Калаби—Яу».</summary>
    public const string CalabiYauLabId = "lab-calabi-yau";

    /// <summary>Идентификатор «Струнного резонатора».</summary>
    public const string StringResonatorLabId = "lab-string-resonator";

    /// <summary>Идентификатор «Настройки браны».</summary>
    public const string BraneTuningLabId = "lab-brane-tuning";

    /// <summary>Идентификатор «Калибровки E₈».</summary>
    public const string E8CalibrationLabId = "lab-e8-calibration";

    /// <summary>Идентификатор «Суперсимметричных пар».</summary>
    public const string SupersymmetricPairsLabId = "lab-supersymmetric-pairs";

    /// <summary>Идентификатор «Голографической проекции».</summary>
    public const string HolographicProjectionLabId = "lab-holographic-projection";

    private static readonly TheoryLabActivity[] Entries = BuildAll();
    private static readonly ReadOnlyDictionary<string, TheoryLabActivity> Index = BuildIndex();

    /// <summary>Все активности каталога в стабильном порядке.</summary>
    public static IReadOnlyList<TheoryLabActivity> All => Entries;

    /// <summary>Индекс активностей по идентификатору (ordinal, только чтение).</summary>
    public static IReadOnlyDictionary<string, TheoryLabActivity> ById => Index;

    /// <summary>Число активностей в каталоге.</summary>
    public static int Count => Entries.Length;

    /// <summary>Находит активность по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="labId">Идентификатор активности.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="labId"/> равен <see langword="null"/>.</exception>
    public static TheoryLabActivity? Find(string labId)
    {
        ArgumentNullException.ThrowIfNull(labId);
        return Index.TryGetValue(labId, out TheoryLabActivity? activity) ? activity : null;
    }

    /// <summary>Пытается найти активность по идентификатору.</summary>
    /// <param name="labId">Идентификатор активности.</param>
    /// <param name="activity">Найденная активность или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="labId"/> равен <see langword="null"/>.</exception>
    public static bool TryGet(string labId, out TheoryLabActivity? activity)
    {
        ArgumentNullException.ThrowIfNull(labId);
        return Index.TryGetValue(labId, out activity);
    }

    /// <summary>Возвращает активность по идентификатору или бросает исключение.</summary>
    /// <param name="labId">Идентификатор активности.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="labId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если активность отсутствует в каталоге.</exception>
    public static TheoryLabActivity Get(string labId)
    {
        ArgumentNullException.ThrowIfNull(labId);
        if (!Index.TryGetValue(labId, out TheoryLabActivity? activity) || activity is null)
        {
            throw new KeyNotFoundException($"Лаборатория '{labId}' отсутствует в каталоге.");
        }

        return activity;
    }

    /// <summary>Возвращает активности, связанные с теорией.</summary>
    /// <param name="theoryId">Идентификатор теории.</param>
    /// <returns>Неизменяемый список активностей в порядке каталога.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="theoryId"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<TheoryLabActivity> ForTheory(string theoryId)
    {
        ArgumentNullException.ThrowIfNull(theoryId);
        var result = new List<TheoryLabActivity>();
        foreach (TheoryLabActivity activity in Entries)
        {
            foreach (string related in activity.RelatedTheoryIds)
            {
                if (string.Equals(related, theoryId, StringComparison.Ordinal))
                {
                    result.Add(activity);
                    break;
                }
            }
        }

        return result;
    }

    private static ReadOnlyDictionary<string, TheoryLabActivity> BuildIndex()
    {
        var map = new Dictionary<string, TheoryLabActivity>(StringComparer.Ordinal);
        foreach (TheoryLabActivity activity in Entries)
        {
            if (!map.TryAdd(activity.Id, activity))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор лаборатории: {activity.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, TheoryLabActivity>(map);
    }

    private static TheoryLabActivity[] BuildAll()
    {
        return new[]
        {
            new TheoryLabActivity(
                CalabiYauLabId,
                "Визуализация Калаби—Яу",
                TheoryLabKind.CalabiYauVisualization,
                "Вращение и развёртка шестимерного многообразия: найти допустимую проекцию и удержать её.",
                "Ты крутишь сложную фигуру и ищешь ракурс, в котором видны все складки. Ошибка — тень показывает измерение, которого нет.",
                new[]
                {
                    TheoryCatalog.CalabiYauSpaceId,
                    TheoryCatalog.SuperstringTheoryId,
                    TheoryCatalog.MTheoryId,
                },
                4,
                4,
                0.12,
                900.0,
                3,
                new TheoryLabReward(900.0, 120.0, 2, 2, new[] { TheoryTree.CalabiYauNodeId }),
                0.10,
                new TheoryLabPenalty(300.0, 40.0, 0, TheoryRiskLevel.Moderate),
                new[]
                {
                    "Начни с зеркальной симметрии: у многообразия есть двойник.",
                    "Следи за числами Ходжа, а не за красотой.",
                    "Если тень симметрична — проверь, не потерял ли ты измерение.",
                },
                new[]
                {
                    "Слишком ранняя проекция скрывает складки.",
                    "Красивый ракурс не гарантирует допустимую компактификацию.",
                }),

            new TheoryLabActivity(
                StringResonatorLabId,
                "Струнный резонатор",
                TheoryLabKind.StringResonator,
                "Настройка мод и резонанса: поймать нужную частоту, не сорвав натяжение.",
                "Резонатор гудит как струна. Нужно попасть в резонанс, но не перетянуть: слишком сильный сигнал рвёт контур.",
                new[]
                {
                    TheoryCatalog.StringTheoryId,
                    TheoryCatalog.BosonicStringTheoryId,
                    TheoryCatalog.QuantumStringTheoryId,
                },
                2,
                3,
                0.20,
                420.0,
                3,
                new TheoryLabReward(400.0, 60.0, 1, 1, new[]
                {
                    TheoryTree.StringsModesNodeId,
                    TheoryTree.StringsTensionNodeId,
                }),
                0.06,
                new TheoryLabPenalty(100.0, 15.0, 0, TheoryRiskLevel.Low),
                new[]
                {
                    "Сначала грубая настройка, потом точная.",
                    "Следи за гармониками: третья мода выдаёт перегрузку.",
                    "Натяжение важнее громкости.",
                },
                new[] { "Перетянутый контур даёт ложный резонанс.", "Слишком слабый сигнал тонет в шуме." }),

            new TheoryLabActivity(
                BraneTuningLabId,
                "Настройка браны",
                TheoryLabKind.BraneTuning,
                "Согласование натяжения и граничных условий браны и D-браны.",
                "Ты натягиваешь мембрану и закрепляешь на ней концы струн. Если натяжение не то, концы соскакивают и бьют по оборудованию.",
                new[]
                {
                    TheoryCatalog.BraneTheoryId,
                    TheoryCatalog.DBraneTheoryId,
                    TheoryCatalog.MTheoryId,
                },
                4,
                4,
                0.10,
                780.0,
                3,
                new TheoryLabReward(1000.0, 140.0, 2, 2, new[] { TheoryTree.DBranesNodeId }),
                0.12,
                new TheoryLabPenalty(350.0, 45.0, 0, TheoryRiskLevel.High),
                new[]
                {
                    "Сначала закрепи границы, потом натягивай.",
                    "D-брана любит симметрию: проверь число концов.",
                    "Не ставь брану поперёк гравитационного градиента.",
                },
                new[] { "Стопка бран теряет калибровку.", "Слишком сильное натяжение рвёт крепления." }),

            new TheoryLabActivity(
                E8CalibrationLabId,
                "Калибровка E₈",
                TheoryLabKind.E8Calibration,
                "Сведение корней E₈ и проверка решётки: 240 корней, 8 рангов, ноль права на ошибку.",
                "Перед тобой 240 точек. Нужно разложить их по корням E₈ так, чтобы симметрия сошлась. Ошибка — и сканер показывает группу, которой нет.",
                new[]
                {
                    TheoryCatalog.E8LieGroupId,
                    TheoryCatalog.HeteroticStringTheoryId,
                    TheoryCatalog.KacMoodyAlgebraId,
                },
                5,
                5,
                0.08,
                1200.0,
                4,
                new TheoryLabReward(1600.0, 220.0, 3, 2, new[] { TheoryTree.E8CalibrationNodeId }),
                0.14,
                new TheoryLabPenalty(500.0, 70.0, 0, TheoryRiskLevel.High),
                new[]
                {
                    "Начни с картановской подалгебры: восемь осей.",
                    "Корни идут парами; потерянная пара — признак ошибки.",
                    "Если симметрия идеальна слишком рано — проверь знаки.",
                },
                new[] { "Калибровка сходится к чужой решётке.", "Потерянные корни дают ложную размерность." }),

            new TheoryLabActivity(
                SupersymmetricPairsLabId,
                "Суперсимметричные пары",
                TheoryLabKind.SupersymmetricPairs,
                "Подбор бозон-фермионных пар с одинаковой массой и проверка нарушения симметрии.",
                "Нужно собрать пары частиц: бозон и фермион с одной массой. В реальном мире пары не совпадают, поэтому важно понять, где именно симметрия ломается.",
                new[]
                {
                    TheoryCatalog.SupersymmetryId,
                    TheoryCatalog.SupergravityId,
                    TheoryCatalog.SuperstringTheoryId,
                },
                3,
                4,
                0.15,
                600.0,
                3,
                new TheoryLabReward(700.0, 100.0, 2, 1, new[] { TheoryTree.SuperPairsNodeId }),
                0.08,
                new TheoryLabPenalty(200.0, 30.0, 0, TheoryRiskLevel.Moderate),
                new[]
                {
                    "Пара должна совпадать по массе до нарушения.",
                    "Не путай спин с зарядом.",
                    "Если пара не находится — это тоже результат.",
                },
                new[] { "Ложная пара даёт неверную шкалу нарушения.", "Слишком сильная связь маскирует симметрию." }),

            new TheoryLabActivity(
                HolographicProjectionLabId,
                "Голографическая проекция",
                TheoryLabKind.HolographicProjection,
                "Проекция границы на объём: восстановить трёхмерную сцену по двумерным данным.",
                "У тебя есть двумерная граница и объём, который по ней восстанавливается. Если проекция врёт, объём получается больше или меньше, чем нужно.",
                new[]
                {
                    TheoryCatalog.HolographicPrincipleId,
                    TheoryCatalog.QuantumGravityId,
                    TheoryCatalog.DBraneTheoryId,
                },
                5,
                4,
                0.10,
                1000.0,
                4,
                new TheoryLabReward(1400.0, 200.0, 3, 2, new[]
                {
                    TheoryTree.HolographyNodeId,
                    TheoryTree.HolographicProjectionNodeId,
                }),
                0.12,
                new TheoryLabPenalty(450.0, 60.0, 0, TheoryRiskLevel.High),
                new[]
                {
                    "Сначала считай площадь границы, потом объём.",
                    "Энтропия не может превышать предел Bekenstein—Hawking.",
                    "Если проекция идеальна — проверь, не потерял ли ты данные.",
                },
                new[] { "Перевёрнутая проекция показывает границу вместо объёма.", "Потеря данных границы искажает восстановление." }),
        };
    }
}